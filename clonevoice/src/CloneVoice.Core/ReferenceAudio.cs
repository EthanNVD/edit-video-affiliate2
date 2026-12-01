using System.Buffers.Binary;
using System.Text;
using NLayer;

namespace CloneVoice.Core;

/// <summary>Decodes input audio to the same portable mono PCM16 reference used by the native engine.</summary>
public static class ReferenceAudio
{
    public static WavInfo Normalize(string source, string destination, CancellationToken token = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        token.ThrowIfCancellationRequested();
        var extension = Path.GetExtension(source);
        if (extension.Equals(".wav", StringComparison.OrdinalIgnoreCase))
            return WavFile.NormalizeReference(source, destination, token);
        if (!extension.Equals(".mp3", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Chọn bản thu giọng mẫu dạng WAV hoặc MP3.");
        return DecodeMp3(source, destination, token);
    }

    private static WavInfo DecodeMp3(string source, string destination, CancellationToken token)
    {
        // Own the stream here so a failed decoder constructor cannot leave the source file open.
        using var input = File.OpenRead(source);
        if (input.Length == 0) throw new InvalidDataException("File MP3 chưa có dữ liệu âm thanh.");
        if (input.Length > 64L * 1024 * 1024)
            throw new InvalidDataException("Mẫu giọng vượt 64 MB. Hãy chọn bản thu tối đa 2 phút; mẫu 5–20 giây thường phù hợp hơn.");
        using var decoder = OpenMp3(input);
        var sampleRate = decoder.SampleRate;
        if (sampleRate is < 8000 or > 192000 || decoder.Channels is < 1 or > 2)
            throw new InvalidDataException("MP3 có định dạng âm thanh không được hỗ trợ.");
        decoder.StereoMode = StereoMode.DownmixToMono;
        var format = WavFile.Pcm16Format(sampleRate);
        var samples = new float[8192];
        var pcm = new byte[samples.Length * sizeof(short)];
        var maxSamples = sampleRate * 120L;
        long totalSamples = 0;
        using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var writer = new BinaryWriter(output, Encoding.ASCII, leaveOpen: true);
        WavFile.WriteHeader(writer, format, 0);
        while (true)
        {
            token.ThrowIfCancellationRequested();
            var count = ReadMp3(decoder, samples);
            if (count == 0) break;
            // Bound actual decoded audio, including VBR files whose duration metadata is missing or inaccurate.
            totalSamples += count;
            if (totalSamples > maxSamples)
                throw new InvalidDataException("Mẫu giọng quá dài. Hãy dùng WAV hoặc MP3 tối đa 2 phút; mẫu 5–20 giây thường phù hợp hơn.");
            for (var index = 0; index < count; index++)
            {
                var sample = samples[index];
                if (!float.IsFinite(sample)) throw new InvalidDataException("MP3 chứa dữ liệu âm thanh không hợp lệ.");
                var value = (short)Math.Clamp(Math.Round(sample * 32768.0), short.MinValue, short.MaxValue);
                BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(index * sizeof(short), sizeof(short)), value);
            }
            writer.Write(pcm, 0, count * sizeof(short));
        }
        if (totalSamples == 0) throw new InvalidDataException("Không đọc được âm thanh trong MP3. Hãy chọn bản thu khác.");
        var dataLength = totalSamples * sizeof(short);
        writer.Flush();
        output.Position = 0;
        WavFile.WriteHeader(writer, format, dataLength);
        writer.Flush();
        output.Flush(flushToDisk: true);
        return new(1, 1, sampleRate, 16, 2, sampleRate * 2, format, [new(44, dataLength)]);
    }

    private static MpegFile OpenMp3(Stream input)
    {
        try { return new MpegFile(input); }
        catch (Exception error) when (DecoderError(error)) { throw InvalidMp3(error); }
    }

    private static int ReadMp3(MpegFile decoder, float[] samples)
    {
        try { return decoder.ReadSamples(samples, 0, samples.Length); }
        catch (Exception error) when (DecoderError(error)) { throw InvalidMp3(error); }
    }

    private static bool DecoderError(Exception error) => error is InvalidDataException or EndOfStreamException
        or ArgumentException or InvalidOperationException or IndexOutOfRangeException or OverflowException;

    private static InvalidDataException InvalidMp3(Exception error) =>
        new("Không đọc được file MP3 này. Hãy chọn bản thu MP3 hoặc WAV hợp lệ.", error);
}
