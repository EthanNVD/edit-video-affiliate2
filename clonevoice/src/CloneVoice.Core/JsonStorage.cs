using System.Text.Json;

namespace CloneVoice.Core;

internal static class JsonStorage
{
    internal static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    internal static T Read<T>(string path, T fallback, long? maxBytes = 20L * 1024 * 1024)
    {
        if (!File.Exists(path)) return fallback;
        try
        {
            var info = new FileInfo(path);
            if (maxBytes is not null && info.Length > maxBytes.Value) throw new InvalidDataException("Tệp thông tin quá lớn.");
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options)
                   ?? throw new InvalidDataException("Tệp thông tin trống.");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Không đọc được thông tin trong {Path.GetFileName(path)}. Hãy giữ lại tệp để khôi phục dữ liệu.", exception);
        }
    }

    internal static void Write<T>(string path, T value)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, value, Options);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
