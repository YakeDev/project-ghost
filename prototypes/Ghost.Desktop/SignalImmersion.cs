using Godot;
using Ghost.Core.Missions;

namespace Ghost.Desktop;

public partial class CampaignWorkspace
{
    private bool _signalAudio, _reducedMotion;
    private AudioStreamPlayer? _signalPlayer;
    private readonly Dictionary<string, AudioStreamWav> _signalSounds = new(StringComparer.Ordinal);
    private Control? _introOverlay;

    private void ReadSignalPreferences()
    {
        var config = new ConfigFile();
        if (config.Load("user://signal-preferences.cfg") != Error.Ok) return;
        _signalAudio = config.GetValue("experience", "audio", false).AsBool();
        _reducedMotion = config.GetValue("experience", "reduced_motion", false).AsBool();
        _french = config.GetValue("experience", "french", true).AsBool();
        _fontSize = Math.Clamp(config.GetValue("experience", "font_size", 16).AsInt32(), 16, 20);
        _fontSize = 16 + (_fontSize - 16) / 2 * 2;
        _terminalTheme = Math.Clamp(config.GetValue("experience", "terminal_theme", 0).AsInt32(), 0, 2);
    }

    private void WriteSignalPreferences()
    {
        var config = new ConfigFile();
        config.SetValue("experience", "audio", _signalAudio);
        config.SetValue("experience", "reduced_motion", _reducedMotion);
        config.SetValue("experience", "french", _french);
        config.SetValue("experience", "font_size", _fontSize);
        config.SetValue("experience", "terminal_theme", _terminalTheme);
        if (config.Save("user://signal-preferences.cfg") != Error.Ok)
            _status.Text = L("Préférences conservées pour cette session seulement.", "Preferences retained for this session only.");
    }

    // Original short synthesized cues, not recordings or ambient system monitoring.
    private void PlaySignal(string cue)
    {
        if (!_signalAudio || DisplayServer.GetName() == "headless") return;
        if (_signalPlayer is null)
        {
            _signalPlayer = new AudioStreamPlayer { VolumeDb = -18 };
            AddChild(_signalPlayer);
        }
        if (!_signalSounds.TryGetValue(cue, out var sound))
        {
            int rate = 22050;
            double[] notes = cue switch
            {
                "success" => new[] { 440.0, 660.0, 880.0 },
                "warning" => new[] { 330.0, 247.0 },
                "message" => new[] { 520.0, 780.0 },
                _ => new[] { 440.0 }
            };
            int segment = rate / 10;
            byte[] pcm = new byte[segment * notes.Length * 2];
            for (int i = 0; i < notes.Length; i++)
                for (int j = 0; j < segment; j++)
                {
                    double t = (double)j / rate;
                    double envelope = Math.Min(1, j / 160.0) * Math.Max(0, 1 - (double)j / segment);
                    short sample = (short)(Math.Sin(2 * Math.PI * notes[i] * t) * envelope * 8500);
                    int index = (i * segment + j) * 2;
                    pcm[index] = (byte)(sample & 255);
                    pcm[index + 1] = (byte)((sample >> 8) & 255);
                }
            sound = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits,
                MixRate = rate, Stereo = false, Data = pcm };
            _signalSounds.Add(cue, sound);
        }
        _signalPlayer.Stream = sound;
        _signalPlayer.Play();
    }

    private void ShowSignalIntro()
    {
        if (DisplayServer.GetName() == "headless" || _introOverlay is not null) return;
        var overlay = new ColorRect { Color = Color.FromHtml("#080D13") };
        _introOverlay = overlay;
        _shellRoot.Hide();
        AddChild(overlay);
        overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer();
        overlay.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var panel = new VBoxContainer { CustomMinimumSize = new Vector2(280, 0) };
        panel.AddThemeConstantOverride("separation", 12);
        center.AddChild(panel);
        panel.AddChild(Text("GHOST / SIGNAL", 16, Accent));
        AddSignalMark(panel);
        panel.AddChild(Text("THE INVISIBLE WAR", 30, Ink));
        panel.AddChild(Text("CHAPTER I / GENESIS / 2026", 14, Muted));
        panel.AddChild(Text(L("Observe tout. Ne suppose rien.", "Observe everything. Assume nothing."), 16, Ink));
        panel.AddChild(Text(L("SESSION LOCALE • SIMULATION", "LOCAL SESSION • SIMULATION"), 12, Accent));
        var enter = new Button { Text = L("Accéder au quartier général", "Enter headquarters"),
            CustomMinimumSize = new Vector2(0, 48) };
        panel.AddChild(enter);
        enter.Pressed += () =>
        {
            _introOverlay = null;
            RemoveChild(overlay);
            overlay.QueueFree();
            _shellRoot.Show();
            PlaySignal("message");
        };
        enter.GrabFocus();
        if (!_reducedMotion)
        {
            panel.Modulate = new Color(1, 1, 1, 0);
            panel.CreateTween().TweenProperty(panel, "modulate", Colors.White, 0.22);
        }
    }

    private void AddImmersionSettings(Container card)
    {
        var audio = new CheckButton { Text = L("Signaux sonores", "Sound cues"), ButtonPressed = _signalAudio,
            CustomMinimumSize = new Vector2(0, 44) };
        card.AddChild(audio);
        audio.Toggled += enabled =>
        {
            _signalAudio = enabled;
            if (enabled) PlaySignal("message");
            else _signalPlayer?.Stop();
            WriteSignalPreferences();
        };
        var motion = new CheckButton { Text = L("Réduire les animations", "Reduce motion"), ButtonPressed = _reducedMotion,
            CustomMinimumSize = new Vector2(0, 44) };
        card.AddChild(motion);
        motion.Toggled += enabled => { _reducedMotion = enabled; WriteSignalPreferences(); };
        Action(card, L("Revoir l'introduction", "Replay introduction"), ShowSignalIntro);
    }
}
