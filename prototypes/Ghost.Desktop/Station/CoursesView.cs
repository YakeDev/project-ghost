using Godot;
using Ghost.Core.Station;
using static Ghost.Desktop.Station.StationTheme;

namespace Ghost.Desktop.Station;

/// <summary>
/// The course library: modules and lessons on the left, the lesson on the right with commands to try in the
/// desktop terminal, the key points and a short quiz. Progress is kept in the profile.
/// </summary>
public partial class CoursesView : PanelContainer
{
    private readonly StationApp _app;
    private Lesson _lesson;
    private VBoxContainer _list = null!;
    private VBoxContainer _page = null!;
    private ScrollContainer _scroll = null!;
    private readonly Dictionary<int, int> _answers = new();
    private VBoxContainer? _quizBody;

    public CoursesView(StationApp app, string? lessonId = null)
    {
        _app = app;
        _lesson = (lessonId is null ? null : Courses.Get(lessonId))
                  ?? Courses.All.FirstOrDefault(l => !app.Profile.LessonsMastered.Contains(l.Id)) ?? Courses.All[0];
    }

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", Box(Abyss, Line, padding: 0));
        var split = new HBoxContainer();
        split.AddThemeConstantOverride("separation", 0);
        AddChild(split);
        var side = new PanelContainer { CustomMinimumSize = new Vector2(270, 0) };
        side.AddThemeStyleboxOverride("panel", Flat(Surface, 10));
        split.AddChild(side);
        var sideScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        side.AddChild(sideScroll);
        _list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 2);
        sideScroll.AddChild(_list);
        _scroll = new ScrollContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        split.AddChild(_scroll);
        var margin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var s in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride("margin_" + s, 26);
        _scroll.AddChild(margin);
        _page = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _page.AddThemeConstantOverride("separation", 12);
        margin.AddChild(_page);
        Open(_lesson);
    }

    public void Open(Lesson lesson)
    {
        _lesson = lesson;
        _answers.Clear();
        Courses.Read(_app.Profile, lesson);
        _app.Save();
        FillList();
        Render();
        _scroll.ScrollVertical = 0;
    }

    private void FillList()
    {
        foreach (var child in _list.GetChildren()) child.QueueFree();
        var p = _app.Profile;
        _list.AddChild(Text($"Cours · {p.LessonsMastered.Count}/{Courses.All.Count} réussis", Body, Accent, Bold, false));
        foreach (var module in Courses.Modules)
        {
            _list.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6) });
            _list.AddChild(Text(module.ToUpperInvariant(), Small, Muted, Bold, false));
            foreach (var l in Courses.All.Where(x => x.Module == module))
            {
                var mark = p.LessonsMastered.Contains(l.Id) ? "✓" : p.Lessons.Contains(l.Id) ? "•" : " ";
                var b = Button($"{mark}  {l.Title}", l.Id == _lesson.Id ? ButtonKind.Secondary : ButtonKind.Quiet, () => Open(l));
                b.Alignment = HorizontalAlignment.Left;
                b.ClipText = true;
                b.TooltipText = $"{l.Title} · {l.Minutes} min" + (l.Missions.Count > 0 ? " · " + string.Join(", ", l.Missions) : "");
                if (p.LessonsMastered.Contains(l.Id)) b.AddThemeColorOverride("font_color", Ok);
                _list.AddChild(b);
            }
        }
    }

    private void Render()
    {
        foreach (var child in _page.GetChildren()) child.QueueFree();
        var l = _lesson;
        _page.AddChild(Text(l.Module.ToUpperInvariant(), Small, Accent, Bold, false));
        _page.AddChild(Text(l.Title, Title, Ink, Bold));
        _page.AddChild(Text($"{l.Minutes} min de lecture" + (l.Missions.Count > 0 ? " · utile pour " + string.Join(", ", l.Missions) : ""), Small, Faint));
        foreach (var section in l.Sections)
        {
            if (section.StartsWith("## ", StringComparison.Ordinal)) _page.AddChild(Text(section[3..], Large, Ink, Bold));
            else if (section.StartsWith("Dec ", StringComparison.Ordinal) || char.IsDigit(section[0]) && section.Contains(" - - [", StringComparison.Ordinal))
            {
                var sample = Text(section, Small, Ok);
                var box = new PanelContainer();
                box.AddThemeStyleboxOverride("panel", Box(Surface, Line, padding: 10));
                box.AddChild(sample);
                _page.AddChild(box);
            }
            else _page.AddChild(Text(section, Body, Ink));
        }

        if (l.Try.Count > 0)
        {
            var (panel, body) = Section(">_", "À essayer dans ton terminal", Ok);
            _page.AddChild(panel);
            foreach (var command in l.Try)
            {
                var b = Button(command, ButtonKind.Quiet, () => _app.TryInTerminal(command));
                b.Alignment = HorizontalAlignment.Left;
                b.TooltipText = "Place la commande dans le Terminal du bureau (Entrée pour la lancer)";
                body.AddChild(b);
            }
        }

        var (keys, keyBody) = Section("★", "À retenir", Accent);
        _page.AddChild(keys);
        foreach (var point in l.KeyPoints) keyBody.AddChild(Text("· " + point, Body, Ink));

        var (quiz, quizBody) = Section("?", "Vérifie que tu as compris", LineBright);
        _page.AddChild(quiz);
        _quizBody = quizBody;
        for (var i = 0; i < l.Quiz.Count; i++)
        {
            var q = l.Quiz[i];
            var index = i;
            quizBody.AddChild(Text($"{i + 1}. {q.Text}", Body, Ink, Bold));
            for (var o = 0; o < q.Options.Count; o++)
            {
                var option = o;
                var chosen = _answers.TryGetValue(index, out var a) && a == option;
                var b = Button((chosen ? "◉  " : "○  ") + q.Options[o], chosen ? ButtonKind.Secondary : ButtonKind.Quiet, () =>
                {
                    _answers[index] = option;
                    Render();
                });
                b.Alignment = HorizontalAlignment.Left;
                quizBody.AddChild(b);
            }
        }
        var validate = Button("Valider mes réponses", ButtonKind.Primary, Validate, 240);
        validate.Disabled = _answers.Count < l.Quiz.Count;
        validate.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        quizBody.AddChild(validate);
        if (_app.Profile.LessonsMastered.Contains(l.Id)) quizBody.AddChild(Text("✓ Cours réussi.", Body, Ok, Bold));

        var next = Courses.All.SkipWhile(x => x.Id != l.Id).Skip(1).FirstOrDefault();
        if (next is not null)
        {
            var go = Button($"Cours suivant : {next.Title}  ›", ButtonKind.Secondary, () => Open(next));
            go.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            _page.AddChild(go);
        }
    }

    private void Validate()
    {
        var l = _lesson;
        var answers = Enumerable.Range(0, l.Quiz.Count).Select(i => _answers.TryGetValue(i, out var a) ? a : -1).ToArray();
        var learned = Courses.Answer(_app.Profile, l, answers);
        _app.Save();
        Render();
        // Corrections under the quiz, one per question.
        var quizBody = _quizBody;
        for (var i = 0; i < l.Quiz.Count; i++)
        {
            var right = answers[i] == l.Quiz[i].Answer;
            quizBody?.AddChild(Text($"{i + 1}. {(right ? "Juste" : "Pas tout à fait")} · {l.Quiz[i].Explanation}", Small, right ? Ok : Warning));
        }
        StationAudio.Play(answers.Select((a, i) => a == l.Quiz[i].Answer).All(x => x) ? Cue.Success : Cue.Error);
        FillList();
        if (learned) _app.Notify("Cours réussi", l.Title, "Cours");
        _app.CallDeferred(StationApp.MethodName.CheckProgressNow);
    }
}
