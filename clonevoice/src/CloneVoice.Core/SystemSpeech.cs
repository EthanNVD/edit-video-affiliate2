using System.Security.Cryptography;
using System.Text;

namespace CloneVoice.Core;

/// <summary>A text-to-speech voice installed in the operating system (Microsoft voices on Windows).</summary>
public sealed record SystemVoice(string Id, string Name, string Language, string Gender, string NativeId)
{
    /// <summary>Stable 32-hex id derived from the OS voice id, so plans and drafts keep pointing to it.</summary>
    public static string StableId(string nativeId) =>
        new Guid(MD5.HashData(Encoding.UTF8.GetBytes("system-voice:" + nativeId))).ToString("N");
}

/// <summary>
/// The operating system's own speech synthesizer. No voice is cloned and nothing is redistributed: the app asks
/// Windows to read the text with a voice already installed on this computer.
/// </summary>
public interface ISystemSpeech
{
    IReadOnlyList<SystemVoice> Voices();

    /// <summary>Writes a WAV file. When <paramref name="targetSeconds"/> is set the speech is sped up to fit it.</summary>
    Task SynthesizeAsync(SystemVoice voice, string text, double speed, string destination, CancellationToken token,
        double? targetSeconds = null);
}
