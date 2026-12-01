using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using CloneVoice.Core;
using Microsoft.Win32;

namespace CloneVoice.App;

public sealed record RuntimeAsset(string Id, string Url, string Sha256, long SizeBytes,
    string Kind, string FileName, string Destination);
public sealed record RuntimeManifest(string Version, string EngineVersion,
    Dictionary<string, RuntimeAsset[]> Profiles, RuntimeAsset Model, RuntimeAsset? WebView2);

/// <summary>Installs only version-pinned, hash-verified packages in the portable directory.</summary>
public sealed class RuntimeProvisioner : IRuntimeProvisioner, IDisposable
{
    private readonly PortablePaths paths;
    private readonly RuntimeManifest manifest;
    private readonly HttpClient http;
    private readonly SemaphoreSlim gate = new(1, 1);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public RuntimeProvisioner(PortablePaths paths, string manifestFile, HttpMessageHandler? downloadHandler = null)
    {
        this.paths = paths;
        http = downloadHandler is null ? new HttpClient() : new HttpClient(downloadHandler);
        http.Timeout = TimeSpan.FromMinutes(30);
        manifest = JsonSerializer.Deserialize<RuntimeManifest>(File.ReadAllText(manifestFile), Json)
            ?? throw new InvalidDataException("Không đọc được danh sách thành phần của app.");
        http.DefaultRequestHeaders.UserAgent.ParseAdd("CloneVoice-Portable/0.1");
        foreach (var asset in manifest.Profiles.Values.SelectMany(x => x).Append(manifest.Model)
                     .Concat(manifest.WebView2 is null ? [] : new[] { manifest.WebView2 })) Validate(asset);
    }

    public async Task<RuntimeSelection> PrepareAsync(string requestedBackend, IProgress<SetupProgress> progress,
        CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            paths.Initialize();
            await EnsurePackAsync("cpu", progress, cancellationToken);
            await InstallAsync(manifest.Model, progress, cancellationToken);
            var selected = requestedBackend;
            string? notice = null;
            if (selected == "auto") selected = DetectGpuVendor() switch
            {
                "nvidia" => "cuda",
                "amd" => "vulkan",
                "intel" => "vulkan",
                _ => "cpu"
            };
            if (!new[] { "cpu", "cuda", "vulkan" }.Contains(selected))
                throw new ArgumentException("Chế độ xử lý không hợp lệ.");
            if (selected != "cpu")
            {
                try
                {
                    await EnsurePackAsync(selected, progress, cancellationToken);
                    if (!await ProbeGpuAsync(selected, cancellationToken))
                        throw new InvalidOperationException("Engine không tìm thấy GPU tương thích.");
                }
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    notice = "GPU chưa dùng được; app tiếp tục bằng CPU. " + Friendly(error);
                    selected = "cpu";
                }
            }
            var directory = paths.Resolve("engines/" + selected);
            return new RuntimeSelection(Path.Combine(directory, "audiocpp_server.exe"),
                paths.Resolve(manifest.Model.Destination), selected, directory, notice);
        }
        finally { gate.Release(); }
    }

    public string? FindFixedBrowser()
    {
        var folder = paths.Resolve("runtime/webview2");
        if (!Directory.Exists(folder)) return null;
        paths.EnsureOwned(folder);
        return Directory.EnumerateFiles(folder, "msedgewebview2.exe", SearchOption.AllDirectories)
            .Select(Path.GetDirectoryName).FirstOrDefault();
    }

    public async Task<string> EnsureBrowserAsync(IProgress<SetupProgress> progress, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            await InstallAsync(manifest.WebView2 ?? throw new InvalidDataException("Gói giao diện chưa có trong manifest."),
                progress, cancellationToken);
            var browser = FindFixedBrowser() ?? throw new IOException("Không tìm thấy bộ chạy giao diện sau khi giải nén.");
            // Microsoft requires these scoped read permissions for unpackaged Windows 10 apps.
            if (Environment.OSVersion.Version.Build < 22000)
            {
                foreach (var sid in new[] { "*S-1-15-2-2:(OI)(CI)(RX)", "*S-1-15-2-1:(OI)(CI)(RX)" })
                    await RunToolAsync(Path.Combine(Environment.SystemDirectory, "icacls.exe"),
                        [browser, "/grant", sid], cancellationToken);
            }
            return browser;
        }
        finally { gate.Release(); }
    }

    private async Task EnsurePackAsync(string backend, IProgress<SetupProgress> progress, CancellationToken token)
    {
        if (!manifest.Profiles.TryGetValue(backend, out var assets))
            throw new InvalidDataException("Chưa có gói engine cho chế độ này.");
        foreach (var asset in assets) await InstallAsync(asset, progress, token);
        var executable = paths.Resolve("engines/" + backend + "/audiocpp_server.exe");
        if (!File.Exists(executable)) throw new IOException("Gói engine thiếu chương trình xử lý âm thanh.");
    }

    private async Task<bool> ProbeGpuAsync(string backend, CancellationToken token)
    {
        var executable = paths.Resolve("engines/" + backend + "/audiocpp_cli.exe");
        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = Path.GetDirectoryName(executable)!, UseShellExecute = false,
            CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true
        };
        start.ArgumentList.Add("--list-devices");
        using var process = Process.Start(start) ?? throw new IOException("Không chạy được kiểm tra GPU.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        var stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
            var output = await stdout + await stderr;
            return process.ExitCode == 0 && output.Contains("[GPU]", StringComparison.OrdinalIgnoreCase);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        { throw new IOException("Kiểm tra GPU quá lâu; app sẽ dùng CPU."); }
        finally { if (!process.HasExited) process.Kill(true); }
    }

    public async Task InstallAsync(RuntimeAsset asset, IProgress<SetupProgress> progress, CancellationToken token)
    {
        Validate(asset);
        var destination = paths.Resolve(asset.Destination);
        var receipt = paths.Resolve("downloads/receipts/" + asset.Id + ".json");
        if (File.Exists(receipt))
        {
            try
            {
                var saved = JsonSerializer.Deserialize<InstallReceipt>(await File.ReadAllTextAsync(receipt, token), Json);
                if (saved?.Sha256 == asset.Sha256 && (asset.Kind != "file" ? PackIsIntact(saved, destination) :
                    File.Exists(destination) && new FileInfo(destination).Length == asset.SizeBytes &&
                    File.GetLastWriteTimeUtc(destination).Ticks == saved.LastWriteTicks)) return;
            }
            catch (Exception error) when (error is IOException or JsonException) { }
        }
        if (asset.Kind == "file" && File.Exists(destination) && new FileInfo(destination).Length == asset.SizeBytes)
        {
            progress.Report(new("verifying", "Đang kiểm tra model đã có…", null, null, asset.SizeBytes));
            if (await HashAsync(destination, token) == asset.Sha256)
            {
                await WriteReceiptAsync(receipt, asset, destination, token);
                return;
            }
        }
        Directory.CreateDirectory(paths.Resolve("downloads"));
        var archive = paths.Resolve("downloads/" + asset.FileName);
        if (!File.Exists(archive) || new FileInfo(archive).Length != asset.SizeBytes ||
            await HashAsync(archive, token) != asset.Sha256)
            await DownloadAsync(asset, archive, progress, token);
        token.ThrowIfCancellationRequested();
        if (asset.Kind == "file")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            paths.EnsureOwned(destination);
            File.Move(archive, destination, true);
        }
        else
        {
            progress.Report(new("extracting", "Đang chuẩn bị " + Display(asset) + "…"));
            var stage = paths.Resolve("downloads/extract-" + asset.Id + "-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try
            {
                if (asset.Kind == "zip")
                {
                    using var zip = ZipFile.OpenRead(archive);
                    foreach (var entry in zip.Entries)
                    {
                        token.ThrowIfCancellationRequested();
                        var name = entry.FullName.Replace('\\', '/');
                        if (name.StartsWith("tools/", StringComparison.OrdinalIgnoreCase)) continue;
                        if (name.StartsWith('/') || name.Contains(':') || name.Split('/').Contains("..") ||
                            ((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000)
                            throw new InvalidDataException("Gói tải chứa đường dẫn không hợp lệ.");
                        var target = Path.GetFullPath(Path.Combine(stage, name));
                        paths.EnsureOwned(target);
                        if (!target.StartsWith(stage + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("Đường dẫn giải nén không hợp lệ.");
                        if (name.EndsWith('/')) Directory.CreateDirectory(target);
                        else
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                            entry.ExtractToFile(target, true);
                        }
                    }
                }
                else if (asset.Kind == "cab")
                    await RunToolAsync(Path.Combine(Environment.SystemDirectory, "expand.exe"), [archive, "-F:*", stage], token);
                else throw new InvalidDataException("Định dạng thành phần chưa được hỗ trợ.");
                Directory.CreateDirectory(destination);
                foreach (var file in Directory.EnumerateFiles(stage, "*", SearchOption.AllDirectories))
                {
                    token.ThrowIfCancellationRequested();
                    paths.EnsureOwned(file);
                    var target = Path.GetFullPath(Path.Combine(destination, Path.GetRelativePath(stage, file)));
                    paths.EnsureOwned(target);
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.Move(file, target, true);
                }
            }
            finally
            {
                paths.EnsureOwned(stage);
                if (Directory.Exists(stage)) Directory.Delete(stage, true);
            }
        }
        await WriteReceiptAsync(receipt, asset, destination, token);
    }

    private async Task DownloadAsync(RuntimeAsset asset, string destination, IProgress<SetupProgress> progress, CancellationToken token)
    {
        var partial = destination + ".part";
        paths.EnsureOwned(partial);
        var free = new DriveInfo(Path.GetPathRoot(paths.Root)!).AvailableFreeSpace;
        var present = File.Exists(partial) ? new FileInfo(partial).Length : 0;
        if (free < asset.SizeBytes - present + 100 * 1024 * 1024L)
            throw new IOException("Ổ đĩa không đủ dung lượng để tải " + Display(asset) + ".");
        for (var attempt = 0; attempt < 3; attempt++)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                var offset = File.Exists(partial) ? new FileInfo(partial).Length : 0;
                if (offset > asset.SizeBytes) { File.Delete(partial); offset = 0; }
                if (offset != asset.SizeBytes)
                {
                    using var request = new HttpRequestMessage(HttpMethod.Get, asset.Url);
                    if (offset > 0) request.Headers.Range = new RangeHeaderValue(offset, null);
                    using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
                    response.EnsureSuccessStatusCode();
                    if (response.StatusCode != HttpStatusCode.PartialContent) offset = 0;
                    else if (response.Content.Headers.ContentRange?.From != offset)
                        throw new IOException("Máy chủ không tiếp tục tải đúng vị trí.");
                    await using var output = new FileStream(partial, offset == 0 ? FileMode.Create : FileMode.Append,
                        FileAccess.Write, FileShare.Read, 128 * 1024, true);
                    await using var input = await response.Content.ReadAsStreamAsync(token);
                    var buffer = new byte[128 * 1024];
                    var last = Stopwatch.StartNew();
                    while (true)
                    {
                        using var idleTimeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                        idleTimeout.CancelAfter(TimeSpan.FromSeconds(45));
                        int read;
                        try { read = await input.ReadAsync(buffer, idleTimeout.Token); }
                        catch (OperationCanceledException) when (!token.IsCancellationRequested)
                        { throw new IOException("Kết nối tải không phản hồi. Đang tiếp tục tải."); }
                        if (read == 0) break;
                        offset += read;
                        if (offset > asset.SizeBytes) throw new IOException("Dung lượng tải khác manifest.");
                        await output.WriteAsync(buffer.AsMemory(0, read), token);
                        if (last.ElapsedMilliseconds >= 200)
                        {
                            progress.Report(new("downloading", "Đang tải " + Display(asset) + "…", 100d * offset / asset.SizeBytes,
                                offset, asset.SizeBytes));
                            last.Restart();
                        }
                    }
                }
                if (new FileInfo(partial).Length != asset.SizeBytes) throw new IOException("Tải chưa đủ dữ liệu.");
                progress.Report(new("verifying", "Đang kiểm tra " + Display(asset) + "…", null, asset.SizeBytes, asset.SizeBytes));
                if (await HashAsync(partial, token) != asset.Sha256)
                {
                    File.Delete(partial);
                    throw new IOException("File tải không khớp checksum, app sẽ tải lại.");
                }
                paths.EnsureOwned(destination);
                File.Move(partial, destination, true);
                return;
            }
            catch (Exception error) when (attempt < 2 && error is HttpRequestException or IOException)
            {
                progress.Report(new("retrying", "Kết nối bị gián đoạn. Đang thử tiếp tục tải…"));
                await Task.Delay(TimeSpan.FromSeconds(attempt + 1), token);
            }
        }
    }

    private static async Task<string> HashAsync(string path, CancellationToken token)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024, true);
        return Convert.ToHexString(await SHA256.HashDataAsync(stream, token)).ToLowerInvariant();
    }

    private static string Display(RuntimeAsset asset) => asset.Id.Contains("omnivoice") ? "model OmniVoice Q8" :
        asset.Kind == "cab" ? "bộ chạy giao diện" : "engine " + asset.Id;
    private static string Friendly(Exception error) => error is HttpRequestException
        ? "Không tải được gói GPU. Bạn có thể thử lại khi có mạng." : error.Message;

    private static void Validate(RuntimeAsset asset)
    {
        if (!Uri.TryCreate(asset.Url, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            !new[] { "github.com", "huggingface.co", "msedge.sf.dl.delivery.mp.microsoft.com" }.Contains(uri.Host) ||
            asset.SizeBytes <= 0 || asset.Sha256.Length != 64 || !asset.Sha256.All(Uri.IsHexDigit) ||
            string.IsNullOrWhiteSpace(asset.Id) || asset.Id.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '.') ||
            Path.GetFileName(asset.FileName) != asset.FileName)
            throw new InvalidDataException("Manifest thành phần không hợp lệ.");
    }

    private static async Task RunToolAsync(string executable, string[] arguments, CancellationToken token)
    {
        var start = new ProcessStartInfo(executable)
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new IOException("Không chạy được bộ giải nén của Windows.");
        var output = process.StandardOutput.ReadToEndAsync(token);
        var error = process.StandardError.ReadToEndAsync(token);
        try
        {
            await process.WaitForExitAsync(token);
            await output;
            var message = await error;
            if (process.ExitCode != 0) throw new IOException("Windows không chuẩn bị được runtime: " + message);
        }
        finally { if (!process.HasExited) process.Kill(true); }
    }

    private async Task WriteReceiptAsync(string file, RuntimeAsset asset, string destination, CancellationToken token)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var files = asset.Kind == "file" ? null : Directory.EnumerateFiles(destination, "*", SearchOption.AllDirectories)
            .Select(file => { paths.EnsureOwned(file); return new InstalledFile(paths.Relative(file), new FileInfo(file).Length); }).ToArray();
        var receipt = new InstallReceipt(asset.Sha256, asset.Kind == "file" ? File.GetLastWriteTimeUtc(destination).Ticks : 0, files);
        await File.WriteAllTextAsync(file, JsonSerializer.Serialize(receipt, Json), token);
    }

    private bool PackIsIntact(InstallReceipt receipt, string destination)
    {
        if (!Directory.Exists(destination) || receipt.Files is not { Length: > 0 }) return false;
        foreach (var item in receipt.Files)
        {
            var file = paths.Resolve(item.Path);
            if (!file.StartsWith(destination + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(file) || new FileInfo(file).Length != item.Bytes) return false;
        }
        return true;
    }

    public static string DetectGpuVendor()
    {
        if (!OperatingSystem.IsWindows()) return "unknown";
        try
        {
            using var video = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Video");
            if (video is null) return "unknown";
            var names = new List<string>();
            foreach (var key in video.GetSubKeyNames())
            {
                using var adapter = video.OpenSubKey(key + @"\0000");
                var name = adapter?.GetValue("DriverDesc") as string ?? adapter?.GetValue("HardwareInformation.AdapterString") as string;
                if (name is not null) names.Add(name);
            }
            var all = string.Join(' ', names);
            if (all.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)) return "nvidia";
            if (all.Contains("Radeon", StringComparison.OrdinalIgnoreCase) || all.Contains("AMD", StringComparison.OrdinalIgnoreCase)) return "amd";
            if (all.Contains("Intel", StringComparison.OrdinalIgnoreCase)) return "intel";
        }
        catch (Exception error) when (error is System.Security.SecurityException or UnauthorizedAccessException or IOException) { }
        return "unknown";
    }

    private sealed record InstalledFile(string Path, long Bytes);
    private sealed record InstallReceipt(string Sha256, long LastWriteTicks, InstalledFile[]? Files = null);
    public void Dispose() { http.Dispose(); gate.Dispose(); }
}
