using XrMusicViz.Audio;
using XrMusicViz.Core;
using Groove = XrMusicViz.Audio.ArcaneSynthInput.GroovePreset;
using PromoTrack = XrMusicViz.Audio.ArcaneSynthInput.PromoTrack;

// dotnet run --project tools/PromoAudioChecks
// Compile the runtime synth, ring, WAV writer and analyzer directly, without a sound device.
const int Frames = 22 * 30;
const int Samples = 1600;
const int BytesPerImage = Samples * 2 * sizeof(short);
string output = Path.Combine(Path.GetTempPath(), $"promo-check-{Guid.NewGuid():N}.wav");
try
{
    var first = Render(output, false);
    var second = Render(output, true);
    Require(first.SequenceEqual(second), "repeat takes must have byte-identical WAVs");
    CheckCue(output);
    CheckGain();
    Console.WriteLine($"PASS: two identical 22 s takes, {Frames * Samples:N0} stereo frames each. " +
                      "WAV, FFT alignment, callback isolation, cue timing, frame order and live gain passed.");
}
finally
{
    File.Delete(output);
}

static byte[] Render(string path, bool perturb)
{
    var analyzer = new SpectrumAnalyzer(44100);
    var window = new float[analyzer.FftSize];
    var take = new PromoTrack(Frames, Groove.Synthwave, analyzer, window);
    var synth = take.Synth;
    synth.Start();
    take.Begin();
    Require(analyzer.SampleRate == 48000 && synth.SampleRate == 48000, "capture rate");
    Require(synth.ReadLatest(new float[12 * Samples]) && !synth.ReadLatest(new float[12 * Samples + 1]),
            "warm-up must render exactly 12 blocks with no stale padding");
    Reject(take.Begin);
    Reject(() => take.Step(1));
    Reject(() => take.Save(path));
    Reject(() => synth.StepDeterministic(1f));
    var analysis = new float[Frames * Samples];
    var readback = new float[window.Length];
    var callback = new float[1024];
    for (int i = 0; i < Frames; i++)
    {
        // Exercise seeded percussion, chords, voice stealing, tempo changes and the harp.
        if (i % 7 == 0) synth.TriggerPad(i / 7 % 8);
        if (i % 79 == 17) synth.CycleGroove();
        if (i % 47 == 29) synth.CycleScale();
        synth.SetAirHarp(i % 100 > 60, i % 13 / 12f, 0.6f);
        take.Step(i);
        if (i == 0) Reject(() => take.Step(0));
        Array.Copy(window, window.Length - Samples, analysis, i * Samples, Samples);
        if (perturb)
        {
            if (i % 100 == 0) Thread.Sleep(3);
            synth.SetVolume(0f);
            synth.RenderStereo(callback, callback.Length, 2);
            Require(synth.ReadLatest(readback) && window.SequenceEqual(readback), "passive offline reads");
        }
    }
    Require(callback.All(x => x == 0), "offline callback must not emit audio");
    Reject(() => take.Step(Frames));
    take.Save(path);
    synth.Stop();

    byte[] wav = File.ReadAllBytes(path);
    Require(wav.Length == 44 + Frames * BytesPerImage, "exact payload, excluding warm-up");
    Require(wav.AsSpan(0, 4).SequenceEqual("RIFF"u8) && wav.AsSpan(8, 8).SequenceEqual("WAVEfmt "u8)
        && wav.AsSpan(36, 4).SequenceEqual("data"u8) && BitConverter.ToInt32(wav, 4) == wav.Length - 8
        && BitConverter.ToInt16(wav, 20) == 1 && BitConverter.ToInt16(wav, 22) == 2
        && BitConverter.ToInt32(wav, 24) == 48000 && BitConverter.ToInt16(wav, 34) == 16
        && BitConverter.ToInt32(wav, 40) == wav.Length - 44, "stereo PCM16 WAV header");
    bool stereo = false;
    for (int i = 0; i < analysis.Length; i++)
    {
        int left = BitConverter.ToInt16(wav, 44 + 4 * i);
        int right = BitConverter.ToInt16(wav, 46 + 4 * i);
        stereo |= left != right;
        // PCM16 rounding can move the downmix by half a quantization step.
        Require(Math.Abs(analysis[i] - (left + right) / 65534f) < 0.000016f, "FFT samples differ from WAV");
    }
    Require(stereo, "expected audible stereo output");
    return wav;
}

static void CheckCue(string path)
{
    var take = new PromoTrack(4, Groove.House, new SpectrumAnalyzer(48000), new float[2048]);
    take.Synth.SetBeatEnabled(false);
    take.Synth.Start();
    take.Begin();
    for (int i = 0; i < 4; i++)
    {
        if (i == 2) take.Synth.TriggerPad(0);
        take.Step(i);
    }
    take.Save(path);
    byte[] wav = File.ReadAllBytes(path);
    Require(wav.AsSpan(44, 2 * BytesPerImage).IndexOfAnyExcept((byte)0) == -1, "silence before cue");
    Require(BitConverter.ToInt16(wav, 44 + 2 * BytesPerImage) != 0, "cue starts on first sample of its frame");
}

static void CheckGain()
{
    static float[] RenderHit(float volume)
    {
        var synth = new ArcaneSynthInput();
        synth.SetVolume(volume);
        synth.Start();
        synth.TriggerPad(0);
        var data = new float[2048];
        synth.RenderStereo(data, data.Length, 2);
        synth.Stop();
        return data;
    }
    var full = RenderHit(1f);
    Require(full.Any(x => x != 0f), "live output");
    Require(RenderHit(0.25f).SequenceEqual(full.Select(x => x * 0.25f)), "user gain applied once");
    Require(RenderHit(-1f).All(x => x == 0f) && RenderHit(2f).SequenceEqual(full), "gain clamped");
}

static void Require(bool ok, string reason)
{
    if (!ok) throw new InvalidOperationException(reason);
}

static void Reject(Action action)
{
    try { action(); }
    catch (InvalidOperationException) { return; }
    throw new InvalidOperationException("Invalid capture operation was accepted");
}
