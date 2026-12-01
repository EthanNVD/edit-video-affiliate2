param(
    [switch]$Offline,
    [switch]$Zip,
    [string]$ArchiveName = 'CloneVoice-Portable-win-x64.zip',
    # Release builds encrypt the engine and require a license. -Plain builds the unprotected development app.
    [switch]$Plain,
    # License server URL baked into the app. Defaults to work\license-keys\server-url.txt, else the local dev server.
    [string]$LicenseServer = ''
)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
# -Plain: personal unprotected app (keeps its data/). Default: protected release for customers, never with data/.
$taskOutput = [IO.Path]::GetFullPath((Join-Path $taskRoot $(if ($Plain) { 'dist\CloneVoice' } else { 'dist\CloneVoice-Release' })))
if (-not $Plain -and $ArchiveName -eq 'CloneVoice-Portable-win-x64.zip') { $ArchiveName = 'CloneVoice-Release-win-x64.zip' }
if (-not $taskOutput.StartsWith($taskRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Output must remain within this workspace.'
}
$taskProject = Join-Path $taskRoot 'src\CloneVoice.App\CloneVoice.App.csproj'
$taskAppFolder = Join-Path $taskRoot 'src\CloneVoice.App'
$taskPackages = Join-Path $taskRoot 'work\packages'
$taskKeys = Join-Path $taskRoot 'work\license-keys'
# Publish into a clean staging folder, then copy over dist. Publishing straight into an existing dist folder let
# MSBuild's incremental clean delete content files (ui, legal, presets, assets) after an interrupted run.
$taskStage = [IO.Path]::GetFullPath((Join-Path $taskRoot 'work\publish-stage'))
if (Test-Path -LiteralPath $taskStage) { Remove-Item -LiteralPath $taskStage -Recurse -Force }
$taskPublishArgs = @('publish', $taskProject, '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true', '-p:PublishSingleFile=true',
    '-p:IncludeNativeLibrariesForSelfExtract=false', '-p:EnableCompressionInSingleFile=true', '-p:DebugType=None', '-p:DebugSymbols=false',
    "-p:RestorePackagesPath=$taskPackages", '-o', $taskStage)

if ($Plain) {
    & dotnet @taskPublishArgs
    if ($LASTEXITCODE -ne 0) { throw 'Portable publish failed.' }
    foreach ($taskRequired in @('CloneVoice.exe', 'ui\index.html', 'legal', 'presets\presets.json', 'assets\runtime-manifest.json')) {
        if (-not (Test-Path -LiteralPath (Join-Path $taskStage $taskRequired))) { throw "Publish output is missing $taskRequired." }
    }
} else {
    # ---- Protected release -------------------------------------------------------------------------------------
    if (-not $LicenseServer) {
        $taskServerFile = Join-Path $taskKeys 'server-url.txt'
        $LicenseServer = if (Test-Path -LiteralPath $taskServerFile) { (Get-Content -LiteralPath $taskServerFile -Raw).Trim() } else { 'http://127.0.0.1:8787' }
    }
    $LicenseServer = $LicenseServer.TrimEnd('/')
    # The public key in both the shell and the engine must match the server's signing key.
    $taskPublic = (Get-Content -LiteralPath (Join-Path $taskKeys 'public-key.spki.b64') -Raw).Trim()
    foreach ($taskSource in @('src\CloneVoice.App\Licensing\LicenseClient.cs', 'src\CloneVoice.Core\LicenseGate.cs')) {
        if (-not (Get-Content -LiteralPath (Join-Path $taskRoot $taskSource) -Raw).Contains($taskPublic)) {
            throw "$taskSource does not contain the public key in work\license-keys\public-key.spki.b64."
        }
    }
    $taskVersion = ([xml](Get-Content -LiteralPath $taskProject -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
    $taskRandom = New-Object byte[] 4
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($taskRandom)
    $taskRelease = "$taskVersion-" + ([BitConverter]::ToString($taskRandom) -replace '-', '').ToLowerInvariant()
    $taskPack = Join-Path $taskRoot 'work\pack'
    if (Test-Path -LiteralPath $taskPack) { Remove-Item -LiteralPath $taskPack -Recurse -Force }
    New-Item -ItemType Directory -Path (Join-Path $taskPack 'core'), (Join-Path $taskPack 'obf'), (Join-Path $taskRoot 'work\releases') -Force | Out-Null

    # 1. Engine with mandatory license check.
    & dotnet build (Join-Path $taskRoot 'src\CloneVoice.Core\CloneVoice.Core.csproj') -c Release -p:EnforceLicense=true "-p:RestorePackagesPath=$taskPackages" -o (Join-Path $taskPack 'core')
    if ($LASTEXITCODE -ne 0) { throw 'Engine build failed.' }

    # 2. Free obfuscation (Obfuscar): private names and string literals. Public API and property names are kept
    #    because the shell binds to them and JSON (library, ledger, provenance) depends on them.
    $taskDotnetShared = Join-Path (Split-Path -Parent (Get-Command dotnet).Source) 'shared\Microsoft.NETCore.App'
    $taskNetDir = Get-ChildItem -LiteralPath $taskDotnetShared -Directory | Where-Object Name -like '10.*' | Sort-Object Name -Descending | Select-Object -First 1
    $taskObfConfig = Join-Path $taskPack 'obfuscar.xml'
    @"
<?xml version="1.0"?>
<Obfuscator>
  <Var name="InPath" value="$(Join-Path $taskPack 'core')" />
  <Var name="OutPath" value="$(Join-Path $taskPack 'obf')" />
  <Var name="KeepPublicApi" value="true" />
  <Var name="HidePrivateApi" value="true" />
  <Var name="RenameProperties" value="false" />
  <Var name="RenameEvents" value="false" />
  <Var name="RenameFields" value="true" />
  <Var name="HideStrings" value="true" />
  <Var name="ReuseNames" value="true" />
  <AssemblySearchPath path="$($taskNetDir.FullName)" />
  <AssemblySearchPath path="$(Join-Path $taskPack 'core')" />
  <Module file="`$(InPath)\CloneVoice.Core.dll">
    <SkipType name="CloneVoice.Core.ApplicationService/PresetVoice" skipMethods="true" skipFields="true" skipProperties="true" />
    <!-- Anonymous types are serialized to JSON (ledger, WAV provenance): their constructor parameter names must stay. -->
    <SkipType rx="^&lt;&gt;f__AnonymousType.*" skipMethods="true" skipFields="true" skipProperties="true" />
  </Module>
</Obfuscator>
"@ | Set-Content -LiteralPath $taskObfConfig -Encoding utf8
    & (Join-Path $taskRoot 'work\tools\obfuscar.console.exe') $taskObfConfig
    if ($LASTEXITCODE -ne 0) { throw 'Obfuscation failed.' }

    # 3. Encrypt engine + ui + legal + presets with a fresh per-release key.
    $taskPayload = Join-Path $taskPack 'engine.bin'
    $taskReleaseFile = Join-Path $taskRoot "work\releases\$taskRelease.json"
    & dotnet run --project (Join-Path $taskRoot 'tools\CloneVoice.Packer') -c Release -- --release $taskRelease --core (Join-Path $taskPack 'obf\CloneVoice.Core.dll') --app $taskAppFolder --out $taskPayload --key-out $taskReleaseFile
    if ($LASTEXITCODE -ne 0) { throw 'Packing failed.' }

    # 4. Publish the shell with the encrypted archive embedded.
    & dotnet @taskPublishArgs '-p:EncryptEngine=true' "-p:EnginePayload=$taskPayload" "-p:ReleaseId=$taskRelease" "-p:LicenseServer=$LicenseServer"
    if ($LASTEXITCODE -ne 0) { throw 'Protected publish failed.' }

    # 5. Nothing readable may leak into the package.
    foreach ($taskForbidden in @('CloneVoice.Core.dll', 'ui', 'legal', 'presets')) {
        if (Test-Path -LiteralPath (Join-Path $taskStage $taskForbidden)) { throw "Protected build must not contain $taskForbidden." }
    }
    $taskExeText = [Text.Encoding]::Unicode.GetString([IO.File]::ReadAllBytes((Join-Path $taskStage 'CloneVoice.exe')))
    if ($taskExeText.Contains('Câu phụ đề số') -or [Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes((Join-Path $taskStage 'CloneVoice.exe'))).Contains('id="plan-title"')) {
        throw 'Engine or UI text found in plain form inside CloneVoice.exe.'
    }
    foreach ($taskOld in @('CloneVoice.Core.dll', 'ui', 'legal', 'presets')) {
        $taskOldPath = Join-Path $taskOutput $taskOld
        if (Test-Path -LiteralPath $taskOldPath) { Remove-Item -LiteralPath $taskOldPath -Recurse -Force }
    }

    # 6. Register the release key with the license server (admin API), when its token is available.
    $taskAdmin = Join-Path $taskKeys 'admin-token.txt'
    $taskReleaseKey = (Get-Content -LiteralPath $taskReleaseFile -Raw | ConvertFrom-Json).key
    if (Test-Path -LiteralPath $taskAdmin) {
        try {
            Invoke-RestMethod -Method Post -Uri "$LicenseServer/admin/api/releases" -ContentType 'application/json' `
                -Headers @{ Authorization = 'Bearer ' + (Get-Content -LiteralPath $taskAdmin -Raw).Trim() } `
                -Body (@{ id = $taskRelease; key = $taskReleaseKey; note = "CloneVoice $taskVersion" } | ConvertTo-Json) | Out-Null
            Write-Output "Release $taskRelease registered on $LicenseServer."
        } catch { Write-Warning "Could not register release $taskRelease on ${LicenseServer}: $($_.Exception.Message). Register it before shipping (work\releases\$taskRelease.json)." }
    } else { Write-Warning "No admin token: register work\releases\$taskRelease.json on the license server before shipping." }
}
New-Item -ItemType Directory -Path $taskOutput -Force | Out-Null
Get-ChildItem -LiteralPath $taskStage | Copy-Item -Destination $taskOutput -Recurse -Force

New-Item -ItemType Directory -Path (Join-Path $taskOutput 'licenses') -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $taskRoot 'assets\licenses\NLayer-LICENSE.txt') -Destination (Join-Path $taskOutput 'licenses\NLayer-LICENSE.txt') -Force
$taskLicense = Join-Path $taskRoot 'work\downloads\LICENSE-audio.cpp'
if (Test-Path -LiteralPath $taskLicense) { Copy-Item -LiteralPath $taskLicense -Destination (Join-Path $taskOutput 'licenses\audio.cpp-LICENSE.txt') -Force }
$taskModelCard = Join-Path $taskRoot 'work\downloads\omnivoice-upstream-card.md'
if (Test-Path -LiteralPath $taskModelCard) { Copy-Item -LiteralPath $taskModelCard -Destination (Join-Path $taskOutput 'licenses\OmniVoice-model-card.md') -Force }
Copy-Item -LiteralPath (Join-Path $taskRoot 'docs\USER_GUIDE.md') -Destination (Join-Path $taskOutput 'HUONG-DAN.md') -Force
$taskNugetLicense = Join-Path $taskPackages 'microsoft.web.webview2\1.0.4258.31\LICENSE.txt'
if (Test-Path -LiteralPath $taskNugetLicense) { Copy-Item -LiteralPath $taskNugetLicense -Destination (Join-Path $taskOutput 'licenses\WebView2-SDK-LICENSE.txt') -Force }

# CPU is bundled even in the first-download package, so no GPU SDK is required.
$taskCpuSource = Join-Path $taskRoot 'work\runtime\cpu'
if (-not (Test-Path -LiteralPath (Join-Path $taskCpuSource 'audiocpp_server.exe'))) { throw 'Prepare the verified CPU pack before packaging.' }
$taskCpuDestination = Join-Path $taskOutput 'engines\cpu'
New-Item -ItemType Directory -Path $taskCpuDestination -Force | Out-Null
Get-ChildItem -LiteralPath $taskCpuSource | Where-Object Name -Ne 'tools' | Copy-Item -Destination $taskCpuDestination -Recurse -Force

$taskManifest = Get-Content -LiteralPath (Join-Path $taskRoot 'assets\runtime-manifest.json') -Raw | ConvertFrom-Json
$taskReceipts = Join-Path $taskOutput 'downloads\receipts'
New-Item -ItemType Directory -Path $taskReceipts -Force | Out-Null
function Write-PackReceipt($taskAsset, $taskDirectory) {
    $taskInventory = @(Get-ChildItem -LiteralPath $taskDirectory -Recurse -File | ForEach-Object {
        @{path=$_.FullName.Substring($taskOutput.Length + 1).Replace('\','/');bytes=$_.Length}
    })
    @{sha256=$taskAsset.sha256;lastWriteTicks=0;files=$taskInventory} | ConvertTo-Json -Depth 6 -Compress | Set-Content -LiteralPath (Join-Path $taskReceipts ($taskAsset.id + '.json')) -Encoding utf8
}
Write-PackReceipt $taskManifest.profiles.cpu[0] $taskCpuDestination

if ($Offline) {
    $taskVulkanSource = Join-Path $taskRoot 'work\runtime\vulkan'
    $taskVulkanDestination = Join-Path $taskOutput 'engines\vulkan'
    New-Item -ItemType Directory -Path $taskVulkanDestination -Force | Out-Null
    Get-ChildItem -LiteralPath $taskVulkanSource | Where-Object Name -Ne 'tools' | Copy-Item -Destination $taskVulkanDestination -Recurse -Force
    Write-PackReceipt $taskManifest.profiles.vulkan[0] $taskVulkanDestination
    $taskModel = Join-Path $taskRoot 'work\downloads\omnivoice-q8_0.gguf'
    if (-not (Test-Path -LiteralPath $taskModel)) { throw 'The offline package requires the verified model.' }
    if ((Get-FileHash -LiteralPath $taskModel -Algorithm SHA256).Hash.ToLowerInvariant() -ne $taskManifest.model.sha256) { throw 'Model checksum mismatch.' }
    $taskModelTarget = Join-Path $taskOutput $taskManifest.model.destination
    New-Item -ItemType Directory -Path ([IO.Path]::GetDirectoryName($taskModelTarget)) -Force | Out-Null
    # Same volume: a hard link avoids a second 1.35 GB copy (the ZIP still contains the full file).
    if (Test-Path -LiteralPath $taskModelTarget) { Remove-Item -LiteralPath $taskModelTarget -Force }
    try { New-Item -ItemType HardLink -Path $taskModelTarget -Target $taskModel -ErrorAction Stop | Out-Null }
    catch { Copy-Item -LiteralPath $taskModel -Destination $taskModelTarget -Force }
    @{sha256=$taskManifest.model.sha256;lastWriteTicks=[IO.File]::GetLastWriteTimeUtc($taskModelTarget).Ticks} | ConvertTo-Json -Compress | Set-Content -LiteralPath (Join-Path $taskReceipts ($taskManifest.model.id + '.json')) -Encoding utf8
    $taskBrowserSource = Join-Path $taskRoot 'work\runtime\webview2'
    $taskBrowserTarget = Join-Path $taskOutput 'runtime\webview2'
    New-Item -ItemType Directory -Path $taskBrowserTarget -Force | Out-Null
    # The pinned WebView2 runtime rarely changes; copy only missing or different files so a DLL that Windows
    # (or antivirus) holds open does not fail the whole package.
    Get-ChildItem -LiteralPath $taskBrowserSource -Recurse -File | ForEach-Object {
        $taskBrowserFile = Join-Path $taskBrowserTarget $_.FullName.Substring($taskBrowserSource.Length + 1)
        $taskBrowserExisting = Get-Item -LiteralPath $taskBrowserFile -ErrorAction SilentlyContinue
        if (-not $taskBrowserExisting -or $taskBrowserExisting.Length -ne $_.Length) {
            New-Item -ItemType Directory -Path ([IO.Path]::GetDirectoryName($taskBrowserFile)) -Force | Out-Null
            Copy-Item -LiteralPath $_.FullName -Destination $taskBrowserFile -Force
        }
    }
    Write-PackReceipt $taskManifest.webView2 $taskBrowserTarget
}

if ($Zip) {
    if ([IO.Path]::GetFileName($ArchiveName) -ne $ArchiveName -or $ArchiveName -notmatch '^[a-zA-Z0-9][a-zA-Z0-9._-]*\.zip$') {
        throw 'ArchiveName must be a ZIP file name without a directory.'
    }
    $taskArchive = [IO.Path]::GetFullPath((Join-Path (Join-Path $taskRoot 'dist') $ArchiveName))
    $taskStagedArchive = [IO.Path]::GetFullPath((Join-Path (Join-Path $taskRoot 'dist') ($ArchiveName + '.partial')))
    foreach ($taskArchiveTarget in @($taskArchive, $taskStagedArchive)) {
        if (-not $taskArchiveTarget.StartsWith($taskRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
            throw 'Archive must remain within this workspace.'
        }
    }
    if (Test-Path -LiteralPath $taskStagedArchive) { Remove-Item -LiteralPath $taskStagedArchive }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($taskOutput, $taskStagedArchive, [IO.Compression.CompressionLevel]::Fastest, $true)
    Move-Item -LiteralPath $taskStagedArchive -Destination $taskArchive -Force
    Write-Output $taskArchive
}
Write-Output (Join-Path $taskOutput 'CloneVoice.exe')
