using Ghost.Core.Missions;
using Ghost.Desktop;
using Ghost.Core.Terminal;

var terminal = new VirtualTerminal();
var checks = 0;
var failures = 0;

void Check(string name, string? input, TerminalStatus status, string? expected = null)
{
    checks++;
    var result = terminal.Execute(input);
    var repeated = terminal.Execute(input);
    if (result.Status != status || (expected is not null && result.Output != expected)
        || result != repeated)
    {
        failures++;
        Console.Error.WriteLine($"FAIL {name}: {result.Status} / {result.Output}");
    }
    else
    {
        Console.WriteLine($"PASS {name}");
    }
}

Check("pwd", "pwd", TerminalStatus.Success, "/home/operator");
Check("ls", "ls", TerminalStatus.Success, "brief.txt\nnotes.txt");
Check("relative file", "cat brief.txt", TerminalStatus.Success,
    "GHOST training environment. Observe, document, report.");
Check("absolute virtual file", "cat /home/operator/notes.txt", TerminalStatus.Success,
    "All resources in this session are simulated.");
Check("spaces", "  cat  notes.txt  ", TerminalStatus.Success,
    "All resources in this session are simulated.");
Check("help", "help", TerminalStatus.Success, "pwd\nls\ncat <file>\nhelp");
Check("unknown file", "cat missing.txt", TerminalStatus.NotFound);
Check("case sensitive", "cat Brief.txt", TerminalStatus.NotFound);
Check("fictional permission", "cat restricted.txt", TerminalStatus.PermissionDenied);
Check("absolute outside virtual tree", "cat /outside.txt", TerminalStatus.NotFound);
Check("parent traversal unsupported", "cat ../notes.txt", TerminalStatus.NotFound);
Check("host-like path not resolved", @"cat C:\ghost-sentinel.txt", TerminalStatus.NotFound);
Check("unsupported command", "echo hello", TerminalStatus.UnsupportedCommand);
Check("compound command rejected", "pwd; ls", TerminalStatus.UnsupportedCommand);
Check("extra arguments", "pwd extra", TerminalStatus.InvalidArguments);
Check("missing argument", "cat", TerminalStatus.InvalidArguments);
Check("unsupported option", "ls -l", TerminalStatus.InvalidArguments);
Check("empty input", "", TerminalStatus.InvalidInput);
Check("null input", null, TerminalStatus.InvalidInput);
Check("control character", "pwd\nls", TerminalStatus.InvalidInput);
Check("oversized input", new string('a', 257), TerminalStatus.InvalidInput);
Check("post-refusal state", "pwd", TerminalStatus.Success, "/home/operator");

void StorageCheck(string name, Func<bool> test)
{
    checks++;
    try
    {
        if (!test()) throw new InvalidOperationException("Unexpected result.");
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception ex)
    {
        failures++;
        Console.Error.WriteLine($"FAIL {name}: {ex.Message}");
    }
}

var sandbox = Path.Combine(Path.GetTempPath(), "ghost-checks-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(sandbox);
try
{
    var saveFile = Path.Combine(sandbox, "session.json");
    var store = new SessionStore(saveFile);
    var first = new SessionSnapshot(1, new[] { "pwd" }, "first synthetic note");
    var second = new SessionSnapshot(1, new[] { "ls" }, "second synthetic note");
    StorageCheck("new session", () => !store.Load().RequiresConfirmation &&
        store.Load().Snapshot.Commands.Length == 0);
    StorageCheck("save and round trip", () => store.Save(first) &&
        store.Load().Snapshot.Note == first.Note &&
        store.Load().Snapshot.Commands.SequenceEqual(first.Commands));
    StorageCheck("previous save backup", () => store.Save(second) &&
        File.Exists(saveFile + ".bak") && store.Load().Snapshot.Note == second.Note);
    StorageCheck("reject invalid snapshot", () => !store.Save(new(2, Array.Empty<string>(), "")) &&
        store.Load().Snapshot.Note == second.Note);
    StorageCheck("reject unsupported command in save", () => !store.Save(new(1, new[] { "unknown" }, "")) &&
        store.Load().Snapshot.Note == second.Note);
    StorageCheck("restore valid backup", () =>
    {
        File.WriteAllText(saveFile, "broken");
        var recovered = store.Load();
        return !recovered.RequiresConfirmation && recovered.Snapshot.Note == first.Note;
    });
    StorageCheck("preserve valid backup when saving after recovery", () =>
    {
        if (!store.Save(second)) return false;
        File.WriteAllText(saveFile, "broken");
        return store.Load().Snapshot.Note == first.Note;
    });
    StorageCheck("invalid primary and backup request confirmation", () =>
    {
        File.WriteAllText(saveFile + ".bak", "broken");
        var recovered = store.Load();
        return recovered.RequiresConfirmation && recovered.Snapshot.Commands.Length == 0;
    });
    StorageCheck("oversize input rejected", () =>
    {
        File.WriteAllText(saveFile, new string('x', 65537));
        return store.Load().RequiresConfirmation;
    });
    StorageCheck("oversize note rejected", () => !store.Save(new(1, Array.Empty<string>(),
        new string('x', SessionStore.MaxNoteLength + 1))));
}
finally { Directory.Delete(sandbox, recursive: true); }


var mission = new FirstContactSession();
MissionReport Report(string? id, Finding finding = Finding.TrainingWorkspace,
    Recommendation recommendation = Recommendation.DocumentWithinScope) =>
    new(finding, id, "Synthetic test hypothesis.", Confidence.Medium, recommendation);
StorageCheck("mission begins available", () => mission.Snapshot().Phase == MissionPhase.Available);
StorageCheck("no terminal access before mandate", () => !mission.Execute("cat brief.txt").IsSuccess);
StorageCheck("invalid difficulty rejected", () => !mission.Accept((Difficulty)999).IsSuccess);
StorageCheck("accept mission", () => mission.Accept(Difficulty.Standard).IsSuccess &&
    mission.Snapshot().Phase == MissionPhase.Active);
StorageCheck("second acceptance rejected", () => !mission.Accept(Difficulty.Standard).IsSuccess);
StorageCheck("no fabricated evidence", () => !mission.RecordEvidence("doc:brief", "test").IsSuccess);
StorageCheck("outside source rejected", () => !mission.InspectDocument("/outside").IsSuccess);
StorageCheck("refusal leaves revision unchanged", () =>
{
    var rev = mission.Snapshot().Revision;
    return !mission.Execute("unknown").IsSuccess && mission.Snapshot().Revision == rev;
});
StorageCheck("initial assessment insufficient", () => mission.Submit(Report(null)).IsSuccess &&
    mission.Snapshot().Assessment is { Passed: false } &&
    mission.Snapshot().Phase == MissionPhase.Active && mission.Snapshot().Experience == 0);
StorageCheck("verified document provenance", () => mission.InspectDocument("brief.txt").SourceId == "doc:brief" &&
    mission.Snapshot().ConsultedSources.Contains("doc:brief"));
StorageCheck("same source read idempotent", () =>
{
    var rev = mission.Snapshot().Revision;
    return mission.Execute("cat brief.txt").IsSuccess && mission.Snapshot().Revision == rev;
});
StorageCheck("blank evidence denied", () => !mission.RecordEvidence("doc:brief", " ").IsSuccess);
StorageCheck("oversized note denied", () => !mission.RecordEvidence("doc:brief", new string('x',1001)).IsSuccess);
StorageCheck("record evidence", () => mission.RecordEvidence("doc:brief", "Synthetic observation.").IsSuccess &&
    mission.Snapshot().Evidence.Count == 1);
StorageCheck("duplicate evidence denied", () => !mission.RecordEvidence("doc:brief", "Synthetic observation.").IsSuccess);
StorageCheck("wrong evidence identifier fails", () => mission.Submit(Report("E99")).IsSuccess &&
    mission.Snapshot().Assessment is { Passed: false });
StorageCheck("high score cannot bypass mandatory finding", () =>
    mission.Submit(Report("E01", Finding.ExternalSystem)).IsSuccess &&
    mission.Snapshot().Assessment is { Passed: false, Score: 90 });
StorageCheck("successful report", () => mission.Submit(Report("E01")).IsSuccess &&
    mission.Snapshot().Assessment is { Passed: true, Score: 100 } &&
    mission.Snapshot().Experience == 100);
StorageCheck("cannot submit twice", () => !mission.Submit(Report("E01")).IsSuccess);
StorageCheck("replay preserves history and resets evidence", () => mission.Replay().IsSuccess &&
    mission.Snapshot() is { Attempt: 2, Experience: 100, BestScore: 100, Phase: MissionPhase.Active } &&
    mission.Snapshot().Evidence.Count == 0 && mission.Snapshot().ConsultedSources.Count == 0);
StorageCheck("terminal alternative route", () => mission.Execute("cat brief.txt").SourceId == "doc:brief");
StorageCheck("replay earns no extra XP", () => mission.RecordEvidence("doc:brief", "Second observation.").IsSuccess &&
    mission.Submit(Report("E01")).IsSuccess && mission.Snapshot().Experience == 100);
StorageCheck("expert has no hint", () =>
{
    var expert = new FirstContactSession();
    return expert.Accept(Difficulty.Expert).IsSuccess && expert.RequestHint() is null;
});
StorageCheck("standard can request hint", () =>
{
    var standard = new FirstContactSession();
    return standard.Accept(Difficulty.Standard).IsSuccess && standard.RequestHint() is not null;
});

Console.WriteLine($"{checks - failures}/{checks} checks passed.");
return failures == 0 ? 0 : 1;
