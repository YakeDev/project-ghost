using Godot;
using Ghost.Core.Station;

namespace Ghost.Desktop.Station;

public enum Cue { Click, Key, Confirm, Error, Alert, Boot, Open, Success, Message }

/// <summary>
/// Original synthesized sound: short interface cues and a quiet ambient drone (server room hum, slow pulse).
/// Everything is generated at start-up; no recordings are shipped.
/// </summary>
public static class StationAudio
{
    private const int Rate = 22050;
    private static Node? _host;
    private static StationSettings _settings = new();
    private static readonly Dictionary<(string, Cue), AudioStreamWav> Sounds = new();
    private static readonly List<AudioStreamPlayer> Voices = new();
    private static AudioStreamPlayer? _ambience;
    private static AudioStreamGeneratorPlayback? _playback;
    private static double _phaseA, _phaseB, _phaseC, _lfo, _noise;
    private static readonly Random Random = new(7);
    private static bool Enabled => _host is not null && DisplayServer.GetName() != "headless";

    public static void Attach(Node host, StationSettings settings)
    {
        _host = host;
        _settings = settings;
        if (!Enabled) return;
        for (var i = 0; i < 4; i++)
        {
            var voice = new AudioStreamPlayer();
            host.AddChild(voice);
            Voices.Add(voice);
        }
        _ambience = new AudioStreamPlayer { Stream = new AudioStreamGenerator { MixRate = Rate, BufferLength = 0.25f } };
        host.AddChild(_ambience);
        Apply(settings);
    }

    public static void Apply(StationSettings settings)
    {
        _settings = settings;
        if (!Enabled || _ambience is null) return;
        var db = settings.Muted || settings.Volume <= 0.001 ? -80f : (float)Mathf.LinearToDb(settings.Volume);
        foreach (var v in Voices) v.VolumeDb = db - 10;
        _ambience.VolumeDb = db - 20;
        var wantAmbience = settings.Ambience && !settings.Muted && settings.Volume > 0.001;
        if (wantAmbience && !_ambience.Playing)
        {
            _ambience.Play();
            _playback = (AudioStreamGeneratorPlayback)_ambience.GetStreamPlayback();
        }
        else if (!wantAmbience && _ambience.Playing) { _ambience.Stop(); _playback = null; }
    }

    public static void Play(Cue cue)
    {
        if (!Enabled || _settings.Muted || Voices.Count == 0) return;
        var theme = _settings.SoundTheme;
        if (!Sounds.TryGetValue((theme, cue), out var sound)) Sounds[(theme, cue)] = sound = Synthesize(cue, theme);
        var voice = Voices.FirstOrDefault(v => !v.Playing) ?? Voices[0];
        voice.Stream = sound;
        voice.PitchScale = cue == Cue.Key ? 0.9f + (float)Random.NextDouble() * 0.2f : 1f;
        voice.Play();
    }

    /// <summary>Feeds the ambient generator; call every frame.</summary>
    public static void Pump()
    {
        if (_playback is null) return;
        var frames = _playback.GetFramesAvailable();
        for (var i = 0; i < frames; i++)
        {
            _lfo += 0.08 / Rate;
            var swell = 0.55 + 0.45 * Math.Sin(2 * Math.PI * _lfo);
            _phaseA += 55.0 / Rate; _phaseB += 55.4 / Rate; _phaseC += 110.3 / Rate;
            _noise = _noise * 0.995 + (Random.NextDouble() * 2 - 1) * 0.005; // brown-ish air
            var s = (Math.Sin(2 * Math.PI * _phaseA) * 0.35 + Math.Sin(2 * Math.PI * _phaseB) * 0.35 +
                     Math.Sin(2 * Math.PI * _phaseC) * 0.12 * swell + _noise * 6) * 0.25;
            _playback.PushFrame(new Vector2((float)s, (float)s));
        }
        if (_phaseA > 1e6) { _phaseA = _phaseB = _phaseC = 0; }
    }

    /// <summary>Synthesizes a cue in a sound theme: Classique as designed, Doux rounder and lower, Rétro square and higher.</summary>
    private static AudioStreamWav Synthesize(Cue cue, string theme = "Classique")
    {
        // (frequency, duration in seconds, waveform: 0 sine, 1 square, 2 noise)
        (double F, double D, int W)[] notes = cue switch
        {
            Cue.Click => new[] { (1800.0, 0.018, 1) },
            Cue.Key => new[] { (2600.0, 0.012, 2) },
            Cue.Confirm => new[] { (660.0, 0.06, 0), (990.0, 0.09, 0) },
            Cue.Success => new[] { (523.0, 0.07, 0), (659.0, 0.07, 0), (784.0, 0.07, 0), (1046.0, 0.16, 0) },
            Cue.Error => new[] { (220.0, 0.09, 1), (165.0, 0.14, 1) },
            Cue.Alert => new[] { (880.0, 0.12, 1), (0.0, 0.06, 0), (880.0, 0.12, 1), (0.0, 0.06, 0), (660.0, 0.2, 1) },
            Cue.Boot => new[] { (110.0, 0.25, 0), (220.0, 0.2, 0), (440.0, 0.35, 0) },
            Cue.Open => new[] { (440.0, 0.04, 0), (880.0, 0.05, 0) },
            _ => new[] { (740.0, 0.05, 0), (1110.0, 0.08, 0) }
        };
        notes = theme switch
        {
            "Doux" => notes.Select(n => (n.F * 0.75, n.D * 1.3, n.W == 2 ? 2 : 0)).ToArray(),
            "Rétro" => notes.Select(n => (n.F * 1.25, n.D, n.W == 2 ? 2 : 1)).ToArray(),
            _ => notes,
        };
        var total = notes.Sum(n => (int)(n.D * Rate));
        var pcm = new byte[total * 2];
        var offset = 0;
        foreach (var (f, d, w) in notes)
        {
            var count = (int)(d * Rate);
            for (var j = 0; j < count; j++)
            {
                var t = (double)j / Rate;
                var env = Math.Min(1, j / 80.0) * Math.Pow(1 - (double)j / count, 1.6);
                var wave = f <= 0 ? 0 : w switch
                {
                    1 => Math.Sign(Math.Sin(2 * Math.PI * f * t)) * 0.45,
                    2 => Random.NextDouble() * 2 - 1,
                    _ => Math.Sin(2 * Math.PI * f * t)
                };
                var sample = (short)(wave * env * (theme == "Doux" ? 6500 : 9000));
                pcm[(offset + j) * 2] = (byte)(sample & 255);
                pcm[(offset + j) * 2 + 1] = (byte)((sample >> 8) & 255);
            }
            offset += count;
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Stereo = false, Data = pcm };
    }
}
