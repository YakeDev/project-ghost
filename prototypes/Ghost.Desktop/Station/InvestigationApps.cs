using System.Globalization;
using Godot;
using Ghost.Core.Operations;
using Ghost.Core.Station;
using static Ghost.Desktop.Station.StationTheme;

namespace Ghost.Desktop.Station;

/// <summary>The evidence of one case: which mission, and its files (read-only).</summary>
public sealed record CaseFiles(string Code, string Title, IReadOnlyList<OperationFile> Files);

internal static class Investigation
{
    public static Control Empty(string what)
    {
        var center = new CenterContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 8);
        center.AddChild(col);
        col.AddChild(Text(what, Large, Ink, Bold, false));
        col.AddChild(Text("Ouvre une mission : ses preuves se chargent ici.", Body, Muted, wrap: false));
        return center;
    }

    public static Label Cell(string text, int width, Color color)
    {
        var cell = Text(text, Small, color, wrap: false);
        cell.CustomMinimumSize = new Vector2(width, 0);
        cell.ClipText = true;
        if (width == 0) cell.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return cell;
    }

    public static PanelContainer Frame(Control content, int padding = 12)
    {
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", Box(Abyss, Line, padding: padding));
        panel.AddChild(content);
        return panel;
    }
}

/// <summary>File explorer over the case's evidence: tree on the left, contents on the right, copy to the notepad.</summary>
public partial class EvidenceExplorerView : PanelContainer
{
    private readonly StationApp _app;
    private readonly CaseFiles? _case;
    private Tree _tree = null!;
    private TextEdit _view = null!;
    private Label _path = null!;
    private string _selected = "";

    public EvidenceExplorerView(StationApp app, CaseFiles? files) { _app = app; _case = files; }

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", Box(Abyss, Line, padding: 10));
        if (_case is null) { AddChild(Investigation.Empty("Explorateur de preuves")); return; }
        var split = new HSplitContainer();
        AddChild(split);
        _tree = new Tree { HideRoot = false, CustomMinimumSize = new Vector2(220, 0), SizeFlagsVertical = SizeFlags.ExpandFill };
        _tree.AddThemeFontSizeOverride("font_size", Small);
        split.AddChild(_tree);
        var root = _tree.CreateItem();
        root.SetText(0, $"{_case.Code} · {_case.Title}");
        var folders = new Dictionary<string, TreeItem>(StringComparer.Ordinal) { ["/"] = root };
        TreeItem Folder(string path)
        {
            if (folders.TryGetValue(path, out var item)) return item;
            var cut = path.LastIndexOf('/');
            var parent = Folder(cut <= 0 ? "/" : path[..cut]);
            item = _tree.CreateItem(parent);
            item.SetText(0, path[(cut + 1)..] + "/");
            item.SetSelectable(0, false);
            return folders[path] = item;
        }
        foreach (var file in _case.Files)
        {
            var cut = file.Path.LastIndexOf('/');
            var leaf = _tree.CreateItem(Folder(cut <= 0 ? "/" : file.Path[..cut]));
            leaf.SetText(0, file.Path[(cut + 1)..]);
            leaf.SetMetadata(0, file.Path);
            leaf.SetTooltipText(0, $"{file.Path} · {file.Content.Length} octets · lecture seule");
        }
        _tree.ItemSelected += () =>
        {
            var path = _tree.GetSelected()?.GetMetadata(0).AsString() ?? "";
            if (path.Length > 0) Open(path);
        };

        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        right.AddThemeConstantOverride("separation", 6);
        split.AddChild(right);
        var bar = new HBoxContainer();
        bar.AddThemeConstantOverride("separation", 8);
        right.AddChild(bar);
        _path = Text("Choisis un fichier à gauche.", Small, Muted, wrap: false);
        _path.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _path.ClipText = true;
        bar.AddChild(_path);
        bar.AddChild(Button("Vers le bloc-notes", ButtonKind.Secondary, ToNotes));
        _view = new TextEdit { Editable = false, SizeFlagsVertical = SizeFlags.ExpandFill, WrapMode = TextEdit.LineWrappingMode.None, HighlightCurrentLine = true };
        _view.AddThemeFontOverride("font", Regular);
        _view.AddThemeFontSizeOverride("font_size", Small);
        right.AddChild(_view);
        right.AddChild(Text("Sélectionne des lignes puis « Vers le bloc-notes » pour les garder comme preuve, avec leur fichier.", Small, Faint));
        var first = _case.Files.FirstOrDefault(f => f.Path.StartsWith("/var/log/", StringComparison.Ordinal)) ?? _case.Files.FirstOrDefault();
        if (first is not null) Open(first.Path);
    }

    private void Open(string path)
    {
        var file = _case!.Files.FirstOrDefault(f => f.Path == path);
        if (file is null) return;
        _selected = path;
        _view.Text = file.Content;
        _path.Text = $"{path}  ·  {file.Content.Split('\n').Length} lignes  ·  {file.Owner}:{file.Group}  ·  lecture seule";
    }

    private void ToNotes()
    {
        if (_selected.Length == 0) return;
        var text = _view.HasSelection() ? _view.GetSelectedText() : _view.GetLine(_view.GetCaretLine());
        if (text.Trim().Length == 0) return;
        var note = $"\n[{_case!.Code} · {_selected}]\n{text.TrimEnd()}\n";
        var notes = _app.Profile.Notes + note;
        _app.Profile.Notes = notes.Length > OperatorProfile.MaxNotes ? notes[^OperatorProfile.MaxNotes..] : notes;
        _app.Save();
        _app.Notify("Ajouté au bloc-notes", $"{text.Split('\n').Length} ligne(s) de {_selected}", "Bloc-notes");
    }
}

/// <summary>SIEM console: query bar, hourly timeline, top values and the matching events.</summary>
public partial class SiemView : PanelContainer
{
    private readonly CaseFiles? _case;
    private EvidenceIndex? _index;
    private LineEdit _query = null!;
    private HBoxContainer _timeline = null!;
    private VBoxContainer _rows = null!;
    private Label _status = null!;
    private Label _top = null!;

    public SiemView(CaseFiles? files) => _case = files;

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", Box(Abyss, Line, padding: 12));
        if (_case is null) { AddChild(Investigation.Empty("Console SIEM")); return; }
        _index = new EvidenceIndex(_case.Files);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 8);
        AddChild(col);
        var bar = new HBoxContainer();
        bar.AddThemeConstantOverride("separation", 8);
        col.AddChild(bar);
        bar.AddChild(Text($"SIEM · {_case.Code}", Body, Accent, Bold, false));
        _query = new LineEdit
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 34),
            PlaceholderText = "ex. process:sshd Failed -user:root   ·   ip:203.0.113.*   ·   status:404"
        };
        _query.AddThemeFontOverride("font", Regular);
        _query.TextSubmitted += _ => Run();
        bar.AddChild(_query);
        bar.AddChild(Button("Chercher", ButtonKind.Primary, Run));
        col.AddChild(Text("Termes obligatoires séparés par des espaces · champ:valeur (host, source, process, ip, user, src, status…) · * joker · -terme pour exclure", Small, Faint));
        _timeline = new HBoxContainer { CustomMinimumSize = new Vector2(0, 64) };
        _timeline.AddThemeConstantOverride("separation", 2);
        col.AddChild(Investigation.Frame(_timeline, 6));
        _top = Text("", Small, Muted);
        col.AddChild(_top);
        var header = new HBoxContainer();
        header.AddChild(Investigation.Cell("HEURE", 130, Muted));
        header.AddChild(Investigation.Cell("MACHINE", 110, Muted));
        header.AddChild(Investigation.Cell("PROCESSUS", 110, Muted));
        header.AddChild(Investigation.Cell("ÉVÉNEMENT", 0, Muted));
        col.AddChild(header);
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        col.AddChild(scroll);
        _rows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(_rows);
        _status = Text("", Small, Faint);
        col.AddChild(_status);
        Run();
    }

    public void Search(string query)
    {
        _query.Text = query;
        Run();
    }

    private void Run()
    {
        if (_index is null) return;
        var hits = Siem.Search(_index, _query.Text, out var error);
        foreach (var child in _rows.GetChildren()) child.QueueFree();
        foreach (var child in _timeline.GetChildren()) child.QueueFree();
        if (error.Length > 0) { _status.Text = error; return; }
        var buckets = Siem.Timeline(hits);
        var max = Math.Max(1, buckets.Max());
        for (var h = 0; h < 24; h++)
        {
            var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.End, TooltipText = $"{h:00} h · {buckets[h]} événement(s)" };
            column.AddChild(new ColorRect { Color = buckets[h] == max && max > 1 ? Danger : Ok.Darkened(0.2f), CustomMinimumSize = new Vector2(0, 2 + 44f * buckets[h] / max), MouseFilter = MouseFilterEnum.Ignore });
            column.AddChild(Text(h % 3 == 0 ? $"{h:00}" : "", Small - 2, Faint, wrap: false));
            _timeline.AddChild(column);
        }
        var src = Siem.Top(hits, "src", 3);
        var users = Siem.Top(hits, "user", 3);
        _top.Text = (src.Count > 0 ? "Sources principales : " + string.Join("  ", src.Select(t => $"{t.Value} ({t.Count})")) : "") +
                    (users.Count > 0 ? "    Comptes : " + string.Join("  ", users.Select(t => $"{t.Value} ({t.Count})")) : "");
        foreach (var e in hits.Take(300))
        {
            var row = new HBoxContainer { TooltipText = $"{e.Source}\n{e.Raw}" };
            row.AddChild(Investigation.Cell(e.At?.ToString("dd/MM HH:mm:ss", CultureInfo.InvariantCulture) ?? "—", 130, Faint));
            row.AddChild(Investigation.Cell(e.Host, 110, Muted));
            row.AddChild(Investigation.Cell(e.Process, 110, Muted));
            row.AddChild(Investigation.Cell(e.Message, 0, e.Message.Contains("Failed", StringComparison.Ordinal) || e.Message.Contains("404", StringComparison.Ordinal) ? Warning : Ink));
            _rows.AddChild(row);
        }
        _status.Text = $"{hits.Count} événement(s) sur {_index.Events.Count}" + (hits.Count > 300 ? " · 300 affichés, affine ta recherche" : "");
    }

    public void Focus() => _query?.CallDeferred(Control.MethodName.GrabFocus);
}

/// <summary>Network analyzer: packets rebuilt from the case's logs, Wireshark-style filter, conversations.</summary>
public partial class CaptureView : PanelContainer
{
    private readonly CaseFiles? _case;
    private IReadOnlyList<CapturedPacket> _packets = Array.Empty<CapturedPacket>();
    private LineEdit _filter = null!;
    private VBoxContainer _rows = null!;
    private VBoxContainer _talks = null!;
    private Label _status = null!;

    public CaptureView(CaseFiles? files) => _case = files;

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", Box(Abyss, Line, padding: 12));
        if (_case is null) { AddChild(Investigation.Empty("Analyseur réseau")); return; }
        _packets = Capture.Build(new EvidenceIndex(_case.Files));
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 8);
        AddChild(col);
        var bar = new HBoxContainer();
        bar.AddThemeConstantOverride("separation", 8);
        col.AddChild(bar);
        bar.AddChild(Text($"Capture · {_case.Code}", Body, Accent, Bold, false));
        _filter = new LineEdit
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 34),
            PlaceholderText = "Filtre : ip.addr==203.0.113.7 && tcp.port==22   ·   proto==ssh   ·   ip.src!=10.20.0.41"
        };
        _filter.AddThemeFontOverride("font", Regular);
        _filter.TextSubmitted += _ => Apply();
        bar.AddChild(_filter);
        bar.AddChild(Button("Appliquer", ButtonKind.Primary, Apply));
        col.AddChild(Text("Capture reconstituée à partir des journaux du dossier : une ligne de journal = le paquet qui l'a provoquée. Analyse seulement, rien n'est envoyé.", Small, Faint));
        var split = new VSplitContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        col.AddChild(split);
        var list = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        split.AddChild(list);
        var header = new HBoxContainer();
        foreach (var (label, width) in new[] { ("N°", 50), ("HEURE", 80), ("SOURCE", 130), ("DESTINATION", 120), ("PROTO", 80), ("PORT", 50), ("OCTETS", 70), ("INFO", 0) })
            header.AddChild(Investigation.Cell(label, width, Muted));
        list.AddChild(header);
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(0, 160) };
        list.AddChild(scroll);
        _rows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(_rows);
        var talks = new VBoxContainer { CustomMinimumSize = new Vector2(0, 110) };
        split.AddChild(talks);
        talks.AddChild(Text("Conversations", Small, Ink, Bold));
        var talkScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        talks.AddChild(talkScroll);
        _talks = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        talkScroll.AddChild(_talks);
        _status = Text("", Small, Faint);
        col.AddChild(_status);
        Apply();
    }

    public void Filter(string expression)
    {
        _filter.Text = expression;
        Apply();
    }

    private void Apply()
    {
        var shown = Capture.Filter(_packets, _filter.Text, out var error);
        foreach (var child in _rows.GetChildren()) child.QueueFree();
        foreach (var child in _talks.GetChildren()) child.QueueFree();
        if (error.Length > 0) { _status.Text = error; _status.AddThemeColorOverride("font_color", Warning); return; }
        _status.AddThemeColorOverride("font_color", Faint);
        foreach (var p in shown.Take(300))
        {
            var row = new HBoxContainer { TooltipText = p.Info };
            var color = p.Protocol == "SSH" && p.Info.Contains("Failed", StringComparison.Ordinal) ? Warning : Ink;
            row.AddChild(Investigation.Cell(p.Number.ToString(CultureInfo.InvariantCulture), 50, Faint));
            row.AddChild(Investigation.Cell(p.At.ToString("HH:mm:ss", CultureInfo.InvariantCulture), 80, Faint));
            row.AddChild(Investigation.Cell(p.Source, 130, color));
            row.AddChild(Investigation.Cell(p.Destination, 120, Muted));
            row.AddChild(Investigation.Cell(p.Protocol, 80, Ok));
            row.AddChild(Investigation.Cell(p.Port.ToString(CultureInfo.InvariantCulture), 50, Muted));
            row.AddChild(Investigation.Cell(p.Length.ToString(CultureInfo.InvariantCulture), 70, Muted));
            row.AddChild(Investigation.Cell(p.Info, 0, color));
            _rows.AddChild(row);
        }
        foreach (var c in Capture.Conversations(shown).Take(12))
            _talks.AddChild(Text($"{c.Source,-16} → {c.Destination,-12} :{c.Port,-5}  {c.Packets,4} paquets  {c.Bytes,8} octets  {c.First:HH:mm:ss} – {c.Last:HH:mm:ss}", Small, Ink, wrap: false));
        _status.Text = $"{shown.Count} paquet(s) affiché(s) sur {_packets.Count}" + (shown.Count > 300 ? " · 300 premiers" : "");
    }

    public void Focus() => _filter?.CallDeferred(Control.MethodName.GrabFocus);
}
