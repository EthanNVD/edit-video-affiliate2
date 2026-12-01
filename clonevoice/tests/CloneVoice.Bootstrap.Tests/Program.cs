using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using CloneVoice.App;
using CloneVoice.Core;

var testBase = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../work/bootstrap-tests-" + Guid.NewGuid().ToString("N")));
Directory.CreateDirectory(testBase);
int passed = 0;
try
{
    await Check("missing DLL repairs from verified archive", async (paths, installer, asset, handler) =>
    {
        await installer.InstallAsync(asset, new Progress<SetupProgress>(), CancellationToken.None);
        var dll = paths.Resolve("engines/cpu/library.dll");
        File.Delete(dll);
        await installer.InstallAsync(asset, new Progress<SetupProgress>(), CancellationToken.None);
        Assert(File.Exists(dll) && File.ReadAllText(dll) == "bundled runtime", "Damaged pack not repaired.");
        Assert(handler.Requests == 1, "Repair unexpectedly downloaded another archive.");
    });
    await Check("partial download resumes with exact Range", async (paths, installer, asset, handler) =>
    {
        Directory.CreateDirectory(paths.Resolve("downloads"));
        await File.WriteAllBytesAsync(paths.Resolve("downloads/pack.zip.part"), handler.Payload[..12]);
        await installer.InstallAsync(asset, new Progress<SetupProgress>(), CancellationToken.None);
        Assert(handler.LastRange == 12, "Download did not resume.");
        Assert(File.Exists(paths.Resolve("engines/cpu/library.dll")), "Resumed ZIP was not installed.");
    });
    await Check("server ignoring Range restarts without duplicate bytes", async (paths, installer, asset, handler) =>
    {
        Directory.CreateDirectory(paths.Resolve("downloads"));
        await File.WriteAllBytesAsync(paths.Resolve("downloads/pack.zip.part"), handler.Payload[..12]);
        handler.IgnoreRange = true;
        await installer.InstallAsync(asset, new Progress<SetupProgress>(), CancellationToken.None);
        Assert(new FileInfo(paths.Resolve("downloads/pack.zip")).Length == asset.SizeBytes, "Restart appended duplicate bytes.");
    });
    await Check("ZIP traversal rejected without external writes", async (paths, installer, asset, handler) =>
    {
        handler.Payload = ZipPayload("../../outside.dll");
        asset = asset with { Sha256 = Hash(handler.Payload), SizeBytes = handler.Payload.Length };
        try { await installer.InstallAsync(asset, new Progress<SetupProgress>(), CancellationToken.None); throw new Exception("Traversal accepted."); }
        catch (InvalidDataException) { }
        Assert(!File.Exists(Path.Combine(paths.Root, "outside.dll")), "Traversal wrote a file.");
    });
    Console.WriteLine($"Bootstrap: {passed}/4 passed.");
    return 0;
}
finally
{
    // Only remove the random, test-owned directory checked against its intended workspace parent.
    var intended = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../work"));
    if (!testBase.StartsWith(intended + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new Exception("Unsafe test cleanup.");
    if (Directory.Exists(testBase)) Directory.Delete(testBase, true);
}

async Task Check(string name, Func<PortablePaths, RuntimeProvisioner, RuntimeAsset, FakeDownload, Task> test)
{
    var root = Path.Combine(testBase, Guid.NewGuid().ToString("N"));
    var paths = new PortablePaths(root);
    paths.Initialize();
    var handler = new FakeDownload { Payload = ZipPayload("library.dll") };
    var asset = new RuntimeAsset("audio-cpu", "https://github.com/test/pinned/pack.zip", Hash(handler.Payload),
        handler.Payload.Length, "zip", "pack.zip", "engines/cpu");
    var model = asset with { Id = "omnivoice-q8", Kind = "file", Destination = "models/model.gguf", FileName = "model.gguf" };
    var manifest = new RuntimeManifest("1", "test", new() { ["cpu"] = [asset] }, model, null);
    var file = Path.Combine(root, "manifest.json");
    File.WriteAllText(file, JsonSerializer.Serialize(manifest, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
    using var installer = new RuntimeProvisioner(paths, file, handler);
    await test(paths, installer, asset, handler);
    passed++;
    Console.WriteLine("PASS " + name);
}

static byte[] ZipPayload(string name)
{
    using var buffer = new MemoryStream();
    using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
    {
        var entry = zip.CreateEntry(name);
        using var writer = new StreamWriter(entry.Open());
        writer.Write("bundled runtime");
    }
    return buffer.ToArray();
}
static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
static void Assert(bool result, string message) { if (!result) throw new Exception(message); }

sealed class FakeDownload : HttpMessageHandler
{
    public byte[] Payload { get; set; } = [];
    public bool IgnoreRange { get; set; }
    public int Requests { get; private set; }
    public long? LastRange { get; private set; }
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests++;
        LastRange = request.Headers.Range?.Ranges.Single().From;
        var from = IgnoreRange ? 0 : (int)(LastRange ?? 0);
        var response = new HttpResponseMessage(from == 0 ? HttpStatusCode.OK : HttpStatusCode.PartialContent)
        { Content = new ByteArrayContent(Payload[from..]) };
        if (from > 0) response.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, Payload.Length - 1, Payload.Length);
        return Task.FromResult(response);
    }
}
