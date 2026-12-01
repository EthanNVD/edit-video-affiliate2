using CloneVoice.Core;
using Windows.Media.SpeechSynthesis;

namespace CloneVoice.App;

/// <summary>
/// Microsoft voices installed in Windows (OneCore: David, Zira, Mark, and "An" for Vietnamese once the Vietnamese
/// speech pack is added in Windows Settings). Runs offline; the app only asks Windows to read the text.
/// </summary>
public sealed class WindowsSpeech : ISystemSpeech
{
    public IReadOnlyList<SystemVoice> Voices() => SpeechSynthesizer.AllVoices
        .Select(voice => new SystemVoice(SystemVoice.StableId(voice.Id), voice.DisplayName, voice.Language,
            voice.Gender == VoiceGender.Female ? "female" : "male", voice.Id))
        .OrderBy(voice => voice.Language.StartsWith("vi", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
        .ThenBy(voice => voice.Language, StringComparer.OrdinalIgnoreCase)
        .ThenBy(voice => voice.Name, StringComparer.OrdinalIgnoreCase)
        .ToArray();

    public async Task SynthesizeAsync(SystemVoice voice, string text, double speed, string destination, CancellationToken token,
        double? targetSeconds = null)
    {
        var info = SpeechSynthesizer.AllVoices.FirstOrDefault(item => item.Id == voice.NativeId)
            ?? throw new InvalidOperationException($"Windows không còn giọng \"{voice.Name}\". Hãy chọn giọng khác.");
        var rate = Math.Clamp(speed, 0.5, 6);
        await WriteAsync(info, text, rate, destination, token);
        if (targetSeconds is not double target || target <= 0) return;
        var natural = WavFile.Inspect(destination).DurationSeconds;
        if (natural <= target + 0.05) return;
        // Too long for its subtitle window: read faster in proportion (Windows allows up to 6x).
        var fitted = Path.ChangeExtension(destination, ".fit.wav");
        if (File.Exists(fitted)) File.Delete(fitted);
        await WriteAsync(info, text, Math.Clamp(rate * natural / target * 1.03, 0.5, 6), fitted, token);
        File.Move(fitted, destination, overwrite: true);
    }

    private static async Task WriteAsync(VoiceInformation voice, string text, double rate, string destination, CancellationToken token)
    {
        using var synthesizer = new SpeechSynthesizer { Voice = voice };
        synthesizer.Options.SpeakingRate = rate;
        using var stream = await synthesizer.SynthesizeTextToStreamAsync(text).AsTask(token);
        await using var input = stream.AsStreamForRead();
        await using (var output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None))
            await input.CopyToAsync(output, token);
        _ = WavFile.Inspect(destination);
    }
}
