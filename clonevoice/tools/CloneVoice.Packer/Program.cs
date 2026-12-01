using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

// Packs the engine and app resources into one AES-256-GCM archive for a release.
// Usage: CloneVoice.Packer --release <id> --core <CloneVoice.Core.dll> --app <src/CloneVoice.App> --out <engine.bin> --key-out <release.json>
// The key goes only to the license server (admin API "releases"); it is never shipped in the app.
var options = new Dictionary<string, string>();
for (var index = 0; index + 1 < args.Length; index += 2) options[args[index].TrimStart('-')] = args[index + 1];
string Need(string name) => options.TryGetValue(name, out var value) ? value : throw new ArgumentException("Missing --" + name);

var release = Need("release");
var appFolder = Path.GetFullPath(Need("app"));
using var zipped = new MemoryStream();
using (var zip = new ZipArchive(zipped, ZipArchiveMode.Create, leaveOpen: true))
{
    void Add(string entryName, string file)
    {
        var entry = zip.CreateEntry(entryName.Replace('\\', '/'), CompressionLevel.Optimal);
        using var target = entry.Open();
        using var source = File.OpenRead(file);
        source.CopyTo(target);
    }
    Add("CloneVoice.Core.dll", Need("core"));
    foreach (var folder in new[] { "ui", "legal", "presets" })
        foreach (var file in Directory.EnumerateFiles(Path.Combine(appFolder, folder), "*", SearchOption.AllDirectories))
            Add(Path.GetRelativePath(appFolder, file), file);
}
var clear = zipped.ToArray();
var key = RandomNumberGenerator.GetBytes(32);
var nonce = RandomNumberGenerator.GetBytes(12);
var tag = new byte[16];
var cipher = new byte[clear.Length];
using (var aes = new AesGcm(key, 16)) aes.Encrypt(nonce, clear, cipher, tag, Encoding.UTF8.GetBytes(release));
using (var output = File.Create(Need("out")))
{
    output.Write("CVPK1"u8);
    output.Write(nonce);
    output.Write(tag);
    output.Write(cipher);
}
File.WriteAllText(Need("key-out"), JsonSerializer.Serialize(new { id = release, key = Convert.ToBase64String(key), created = DateTimeOffset.Now }));
Console.WriteLine($"Packed {clear.Length / 1024} KB for release {release}.");
