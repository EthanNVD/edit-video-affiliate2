using System.Buffers.Binary;
using System.Text;

namespace CloneVoice.Core;

public sealed record WavSegment(long Offset, long Length);
public sealed record TimelineClip(string File, double Start, double MaxSeconds);
public sealed record WavInfo(ushort Format, ushort Channels, int SampleRate, ushort BitsPerSample,
    ushort BlockAlign, int ByteRate, byte[] FormatPayload, IReadOnlyList<WavSegment> Segments)
{
    public long DataLength => Segments.Sum(segment => segment.Length);
    public double DurationSeconds => (double)DataLength / ByteRate;
}

/// <summary>Parses RIFF chunks instead of assuming the common, but optional, 44-byte header.</summary>
public static class WavFile
{
    public static WavInfo Inspect(string path)
    {
        using var stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream, Encoding.ASCII, leaveOpen: true);
        if (stream.Length < 12 || new string(reader.ReadChars(4)) != "RIFF")
            throw Invalid("Tệp không phải WAV RIFF.");
        var end = (long)reader.ReadUInt32() + 8;
        if (new string(reader.ReadChars(4)) != "WAVE" || end > stream.Length || end < 12)
            throw Invalid("WAV bị thiếu dữ liệu hoặc có kích thước sai.");
        byte[]? fmt = null;
        var segments = new List<WavSegment>();
        while (stream.Position + 8 <= end)
        {
            var name = new string(reader.ReadChars(4));
            var length = (long)reader.ReadUInt32();
            var offset = stream.Position;
            var next = checked(offset + length + (length & 1));
            if (next > end) throw Invalid("Một khối dữ liệu WAV bị cắt ngắn.");
            if (name == "fmt ")
            {
                if (fmt is not null || length < 16 || length > 4096) throw Invalid("Khối định dạng WAV không hợp lệ.");
                fmt = reader.ReadBytes((int)length);
            }
            else if (name == "data") segments.Add(new(offset, length));
            stream.Position = next;
        }
        if (stream.Position != end || fmt is null || segments.Count == 0)
            throw Invalid("WAV thiếu khối định dạng hoặc âm thanh.");
        var span = fmt.AsSpan();
        var format = BinaryPrimitives.ReadUInt16LittleEndian(span);
        var channels = BinaryPrimitives.ReadUInt16LittleEndian(span[2..]);
        var sampleRate = BinaryPrimitives.ReadInt32LittleEndian(span[4..]);
        var byteRate = BinaryPrimitives.ReadInt32LittleEndian(span[8..]);
        var block = BinaryPrimitives.ReadUInt16LittleEndian(span[12..]);
        var bits = BinaryPrimitives.ReadUInt16LittleEndian(span[14..]);
        if (format == 0xfffe)
        {
            if (span.Length < 40 || BinaryPrimitives.ReadUInt16LittleEndian(span[16..]) < 22 ||
                BinaryPrimitives.ReadUInt16LittleEndian(span[18..]) != bits)
                throw Invalid("WAV extensible có định dạng không được hỗ trợ.");
            var subtype = new Guid(span.Slice(24, 16));
            format = subtype == new Guid("00000001-0000-0010-8000-00aa00389b71") ? (ushort)1 :
                subtype == new Guid("00000003-0000-0010-8000-00aa00389b71") ? (ushort)3 : (ushort)0;
        }
        if ((format != 1 && format != 3) || (format == 1 && bits is not (8 or 16 or 24 or 32)) ||
            (format == 3 && bits != 32) || channels is < 1 or > 8 || sampleRate is < 8000 or > 192000 ||
            block != channels * bits / 8 || byteRate != sampleRate * block ||
            segments.Any(s => s.Length % block != 0) || segments.Sum(s => s.Length) == 0)
            throw Invalid("WAV phải là PCM 8/16/24/32-bit hoặc float 32-bit, có dữ liệu âm thanh đầy đủ.");
        return new(format, channels, sampleRate, bits, block, byteRate, fmt, segments);
    }

    /// <summary>Reference audio is staged as portable mono PCM16, accepted consistently by native WAV readers.</summary>
    public static WavInfo NormalizeReference(string source, string destination, CancellationToken token = default)
    {
        var info = Inspect(source);
        if (new FileInfo(source).Length > 64L * 1024 * 1024 || info.DurationSeconds > 120)
            throw Invalid("Mẫu giọng quá dài. Hãy dùng bản thu tối đa 2 phút và 64 MB; mẫu 5–20 giây thường phù hợp hơn.");
        var dataLength = checked(info.DataLength / info.BlockAlign * 2);
        using var input = File.OpenRead(source);
        using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var writer = new BinaryWriter(output, Encoding.ASCII, leaveOpen: true);
        WriteHeader(writer, Pcm16Format(info.SampleRate), dataLength);
        var frame = new byte[info.BlockAlign];
        foreach (var segment in info.Segments)
        {
            input.Position = segment.Offset;
            for (long remaining = segment.Length; remaining > 0; remaining -= frame.Length)
            {
                token.ThrowIfCancellationRequested();
                input.ReadExactly(frame);
                double sample = 0;
                var bytesPerSample = info.BitsPerSample / 8;
                for (var channel = 0; channel < info.Channels; channel++)
                    sample += Decode(frame.AsSpan(channel * bytesPerSample, bytesPerSample), info.Format, info.BitsPerSample);
                sample /= info.Channels;
                if (!double.IsFinite(sample)) throw Invalid("Mẫu WAV chứa giá trị âm thanh không hợp lệ.");
                writer.Write((short)Math.Clamp(Math.Round(sample * 32768), short.MinValue, short.MaxValue));
            }
        }
        writer.Flush();
        output.Flush(flushToDisk: true);
        return new(1, 1, info.SampleRate, 16, 2, info.SampleRate * 2, Pcm16Format(info.SampleRate), [new(44, dataLength)]);
    }

    public static async Task<WavInfo> MergeAsync(IReadOnlyList<string> sources, string destination,
        CancellationToken token = default)
    {
        if (sources.Count == 0) throw new ArgumentException("Chưa có đoạn âm thanh để ghép.", nameof(sources));
        var infos = sources.Select(Inspect).ToArray();
        var first = infos[0];
        if (infos.Any(i => i.Format != first.Format || i.Channels != first.Channels ||
            i.SampleRate != first.SampleRate || i.BitsPerSample != first.BitsPerSample || i.BlockAlign != first.BlockAlign))
            throw Invalid("Các đoạn âm thanh có định dạng khác nhau nên không thể ghép an toàn.");
        var length = infos.Sum(i => i.DataLength);
        var headerLength = 12L + 8 + first.FormatPayload.Length + (first.FormatPayload.Length & 1) + 8;
        if (headerLength + length + (length & 1) - 8 > uint.MaxValue)
            throw Invalid("Âm thanh vượt giới hạn WAV RIFF 4 GB. Hãy chia nội dung thành nhiều lượt.");
        using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        using (var writer = new BinaryWriter(output, Encoding.ASCII, leaveOpen: true)) WriteHeader(writer, first.FormatPayload, length);
        var buffer = new byte[65536];
        for (var index = 0; index < sources.Count; index++)
        {
            using var input = new FileStream(sources[index], FileMode.Open, FileAccess.Read, FileShare.Read, 65536,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
            foreach (var segment in infos[index].Segments)
            {
                input.Position = segment.Offset;
                var remaining = segment.Length;
                while (remaining > 0)
                {
                    var read = await input.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, remaining)), token);
                    if (read == 0) throw Invalid("Đoạn WAV đã bị thay đổi trong khi ghép.");
                    await output.WriteAsync(buffer.AsMemory(0, read), token);
                    remaining -= read;
                }
            }
        }
        if ((length & 1) != 0) await output.WriteAsync(new byte[1], token);
        await output.FlushAsync(token);
        output.Flush(flushToDisk: true);
        return first with { Segments = [new(headerLength, length)] };
    }

    /// <summary>
    /// Places each clip at its start time on a silent track of <paramref name="totalSeconds"/>. A clip longer than
    /// its window is cut with a short fade so it never runs into the next clip.
    /// </summary>
    public static async Task<WavInfo> ComposeTimelineAsync(IReadOnlyList<TimelineClip> clips, double totalSeconds,
        string destination, CancellationToken token = default)
    {
        if (clips.Count == 0) throw new ArgumentException("Chưa có câu nào để ghép.", nameof(clips));
        var infos = clips.Select(clip => Inspect(clip.File)).ToArray();
        var first = infos[0];
        if (infos.Any(i => i.Format != first.Format || i.Channels != first.Channels ||
            i.SampleRate != first.SampleRate || i.BitsPerSample != first.BitsPerSample || i.BlockAlign != first.BlockAlign))
            throw Invalid("Các câu có định dạng âm thanh khác nhau nên không thể ghép an toàn.");
        var block = first.BlockAlign;
        long Frames(double seconds) => (long)Math.Round(Math.Max(0, seconds) * first.SampleRate);
        var order = Enumerable.Range(0, clips.Count).OrderBy(index => clips[index].Start).ToArray();
        var totalFrames = Math.Max(Frames(totalSeconds), order.Max(index => Frames(clips[index].Start) + 1));
        var length = checked(totalFrames * block);
        var headerLength = 12L + 8 + first.FormatPayload.Length + (first.FormatPayload.Length & 1) + 8;
        if (headerLength + length + (length & 1) - 8 > uint.MaxValue)
            throw Invalid("Âm thanh vượt giới hạn WAV RIFF 4 GB.");
        var fadeFrames = Math.Max(1, first.SampleRate * 15 / 1000);
        var canFade = first.Format == 1 && first.BitsPerSample == 16;
        using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        using (var writer = new BinaryWriter(output, Encoding.ASCII, leaveOpen: true)) WriteHeader(writer, first.FormatPayload, length);
        var silence = new byte[65536 - 65536 % block];
        long written = 0;
        async Task SilenceUntilAsync(long frame)
        {
            for (var remaining = (frame - written) * block; remaining > 0;)
            {
                var count = (int)Math.Min(silence.Length, remaining);
                await output.WriteAsync(silence.AsMemory(0, count), token);
                remaining -= count;
            }
            written = Math.Max(written, frame);
        }
        for (var position = 0; position < order.Length; position++)
        {
            var index = order[position];
            var startFrame = Math.Max(written, Frames(clips[index].Start));
            var nextStart = position + 1 < order.Length ? Frames(clips[order[position + 1]].Start) : totalFrames;
            var limitFrames = Math.Min(Math.Min(Frames(clips[index].Start + clips[index].MaxSeconds), nextStart), totalFrames) - startFrame;
            if (limitFrames <= 0) continue;
            await SilenceUntilAsync(startFrame);
            var clipFrames = infos[index].DataLength / block;
            var take = Math.Min(clipFrames, limitFrames);
            var bytes = new byte[checked((int)(take * block))];
            using (var input = File.OpenRead(clips[index].File))
            {
                var filled = 0;
                foreach (var segment in infos[index].Segments)
                {
                    if (filled >= bytes.Length) break;
                    input.Position = segment.Offset;
                    var count = (int)Math.Min(segment.Length, bytes.Length - filled);
                    await input.ReadExactlyAsync(bytes.AsMemory(filled, count), token);
                    filled += count;
                }
            }
            if (take < clipFrames && canFade)
            {
                var fade = (int)Math.Min(fadeFrames, take);
                for (var frame = 0; frame < fade; frame++)
                {
                    var gain = (double)(fade - frame) / fade;
                    var at = (int)(take - fade + frame) * block;
                    for (var channel = 0; channel < first.Channels; channel++)
                    {
                        var offset = at + channel * 2;
                        var sample = BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(offset));
                        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(offset), (short)Math.Round(sample * gain));
                    }
                }
            }
            await output.WriteAsync(bytes, token);
            written = startFrame + take;
        }
        await SilenceUntilAsync(totalFrames);
        if ((length & 1) != 0) await output.WriteAsync(new byte[1], token);
        await output.FlushAsync(token);
        output.Flush(flushToDisk: true);
        return first with { Segments = [new(headerLength, length)] };
    }

    /// <summary>
    /// Machine-readable AI marking (Luật Trí tuệ nhân tạo, Điều 11 khoản 2): a standard LIST/INFO chunk that common
    /// players show, plus a "cvai" chunk with provenance JSON. Chunks are appended after the audio and the RIFF size
    /// is updated; audio samples are untouched.
    /// </summary>
    public static void AppendProvenance(string path, string comment, string software, string provenanceJson)
    {
        _ = Inspect(path);
        static byte[] Text(string value) { var bytes = Encoding.UTF8.GetBytes(value); return [.. bytes, 0]; }
        static void Chunk(BinaryWriter writer, string id, byte[] data)
        {
            writer.Write(Encoding.ASCII.GetBytes(id));
            writer.Write((uint)data.Length);
            writer.Write(data);
            if ((data.Length & 1) != 0) writer.Write((byte)0);
        }
        using var info = new MemoryStream();
        using (var writer = new BinaryWriter(info, Encoding.ASCII, leaveOpen: true))
        {
            writer.Write("INFO"u8);
            Chunk(writer, "ICMT", Text(comment));
            Chunk(writer, "ISFT", Text(software));
            Chunk(writer, "ICRD", Text(DateTimeOffset.Now.ToString("yyyy-MM-dd")));
        }
        using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
        {
            stream.Position = stream.Length;
            if ((stream.Length & 1) != 0) writer.Write((byte)0);
            Chunk(writer, "LIST", info.ToArray());
            Chunk(writer, "cvai", Encoding.UTF8.GetBytes(provenanceJson));
            var riff = stream.Length - 8;
            if (riff > uint.MaxValue) throw Invalid("Âm thanh vượt giới hạn WAV RIFF 4 GB.");
            stream.Position = 4;
            writer.Write((uint)riff);
        }
        stream.Flush(flushToDisk: true);
    }

    /// <summary>Reads the "cvai" provenance JSON written by <see cref="AppendProvenance"/>, or null.</summary>
    public static string? ReadProvenance(string path)
    {
        using var stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream, Encoding.ASCII);
        stream.Position = 12;
        while (stream.Position + 8 <= stream.Length)
        {
            var id = new string(reader.ReadChars(4));
            var length = reader.ReadUInt32();
            if (id == "cvai") return Encoding.UTF8.GetString(reader.ReadBytes((int)Math.Min(length, 1 << 20)));
            stream.Position += length + (length & 1);
        }
        return null;
    }

    private static double Decode(ReadOnlySpan<byte> bytes, ushort format, ushort bits) => format == 3
        ? BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bytes))
        : bits switch
        {
            8 => (bytes[0] - 128) / 128.0,
            16 => BinaryPrimitives.ReadInt16LittleEndian(bytes) / 32768.0,
            24 => ((bytes[0] | bytes[1] << 8 | bytes[2] << 16) << 8 >> 8) / 8388608.0,
            32 => BinaryPrimitives.ReadInt32LittleEndian(bytes) / 2147483648.0,
            _ => throw Invalid("Định dạng WAV không được hỗ trợ.")
        };

    internal static byte[] Pcm16Format(int sampleRate)
    {
        var bytes = new byte[16];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, 1);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(2), 1);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), sampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), sampleRate * 2);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(12), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(14), 16);
        return bytes;
    }

    internal static void WriteHeader(BinaryWriter writer, byte[] fmt, long dataLength)
    {
        var riffLength = checked(12L + 8 + fmt.Length + (fmt.Length & 1) + 8 + dataLength + (dataLength & 1) - 8);
        writer.Write("RIFF"u8);
        writer.Write(checked((uint)riffLength));
        writer.Write("WAVEfmt "u8);
        writer.Write((uint)fmt.Length);
        writer.Write(fmt);
        if ((fmt.Length & 1) != 0) writer.Write((byte)0);
        writer.Write("data"u8);
        writer.Write(checked((uint)dataLength));
    }

    private static InvalidDataException Invalid(string message) => new(message);
}
