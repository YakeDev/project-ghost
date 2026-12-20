using Ghost.Core.Presentation;
using Ghost.Core.World;
using Ghost.Core.Missions;
using Ghost.Desktop;
using Ghost.Core.Terminal;

namespace Ghost.Core.Checks;

/// <summary>Outcome of one deterministic check.</summary>
public sealed record CheckOutcome(string Name, bool Passed, string? Detail);

/// <summary>
/// The ordered GHOST core check suite. Checks share state and must run in sequence,
/// so the suite runs once and reports every outcome. Used by the console runner and by xUnit.
/// </summary>
public static class CoreChecks
{
    public static IReadOnlyList<CheckOutcome> Run()
    {
        var results = new List<CheckOutcome>();

        var terminal = new VirtualTerminal();

        void Check(string name, string? input, TerminalStatus status, string? expected = null)
        {
            var result = terminal.Execute(input);
            var repeated = terminal.Execute(input);
            if (result.Status != status || (expected is not null && result.Output != expected)
                || result != repeated)
            {
                results.Add(new(name, false, $"{result.Status} / {result.Output}"));
            }
            else
            {
                results.Add(new(name, true, null));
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
            try
            {
                if (!test()) throw new InvalidOperationException("Unexpected result.");
                results.Add(new(name, true, null));
            }
            catch (Exception ex)
            {
                results.Add(new(name, false, ex.Message));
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


        var timeline = new MissionTimeline();
        StorageCheck("timeline starts at tick zero", () => timeline.Events().Count == 0);
        StorageCheck("accept creates first event", () => timeline.Accept(Difficulty.Standard).IsSuccess &&
            timeline.Events().Single() is { Tick: 1, Attempt: 1, Kind: MissionActionKind.Accept });
        StorageCheck("refused command does not advance clock", () =>
            !timeline.Execute("unknown").IsSuccess && timeline.Events().Count == 1);
        StorageCheck("read creates second event", () => timeline.Execute("cat brief.txt").IsSuccess &&
            timeline.Events().Last() is { Tick: 2, Kind: MissionActionKind.Inspect });
        StorageCheck("duplicate read does not advance clock", () =>
            timeline.InspectDocument("brief.txt").IsSuccess && timeline.Events().Count == 2);
        StorageCheck("evidence creates third event", () => timeline.RecordEvidence("doc:brief", "Synthetic observation.").IsSuccess &&
            timeline.Events().Last().Tick == 3);
        StorageCheck("failed assessment is recorded", () => timeline.Submit(Report("E99")).IsSuccess &&
            timeline.Snapshot().Assessment is { Passed: false } && timeline.Events().Last().Tick == 4);
        StorageCheck("checkpoint round trip", () =>
        {
            var data = CheckpointCodec.Encode(timeline);
            return CheckpointCodec.TryDecode(data, out var restored) && restored is not null &&
                restored.Events().SequenceEqual(timeline.Events()) &&
                restored.Snapshot().Evidence.SequenceEqual(timeline.Snapshot().Evidence) &&
                restored.Snapshot().Assessment == timeline.Snapshot().Assessment &&
                restored.Snapshot().Revision == timeline.Snapshot().Revision;
        });
        StorageCheck("incompatible version rejected", () =>
            !MissionTimeline.TryRestore(timeline.Checkpoint() with { Version = 999 }, out _));
        StorageCheck("foreign scenario rejected", () =>
            !MissionTimeline.TryRestore(timeline.Checkpoint() with { ScenarioId = "unknown" }, out _));
        StorageCheck("forged action sequence rejected", () =>
            !MissionTimeline.TryRestore(timeline.Checkpoint() with
            { Actions = new[] { new MissionAction(MissionActionKind.RecordEvidence, SourceId: "doc:brief", Observation: "test") } }, out _));
        StorageCheck("unknown action rejected", () =>
            !MissionTimeline.TryRestore(timeline.Checkpoint() with
            { Actions = new[] { new MissionAction((MissionActionKind)999) } }, out _));
        StorageCheck("invalid JSON rejected", () =>
            !CheckpointCodec.TryDecode(new byte[] { 123, 125, 125 }, out _));
        StorageCheck("oversize checkpoint rejected", () =>
            !CheckpointCodec.TryDecode(new byte[CheckpointCodec.MaxBytes + 1], out _));
        StorageCheck("replay history restored with XP", () =>
        {
            if (!timeline.Submit(Report("E01")).IsSuccess || !timeline.Replay().IsSuccess) return false;
            return CheckpointCodec.TryDecode(CheckpointCodec.Encode(timeline), out var restored) &&
                restored is not null && restored.Snapshot() is
                { Phase: MissionPhase.Active, Attempt: 2, Experience: 100, BestScore: 100 } &&
                restored.Snapshot().Evidence.Count == 0 && restored.Events().SequenceEqual(timeline.Events());
        });
        StorageCheck("checkpoint copy cannot modify live journal", () =>
        {
            var checkpoint = timeline.Checkpoint();
            checkpoint.Actions[0] = new(MissionActionKind.Replay);
            return timeline.Checkpoint().Actions[0].Kind == MissionActionKind.Accept;
        });


        var genesisSandbox = Path.Combine(Path.GetTempPath(), "ghost-genesis-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(genesisSandbox);
        try
        {
            var store = new Ghost.ConsolePrototype.GenesisStore(genesisSandbox);
            var checkpointFile = Path.Combine(genesisSandbox, "genesis-v1.json");
            var firstTimeline = new MissionTimeline();
            firstTimeline.Accept(Difficulty.Standard);
            StorageCheck("new genesis store has no checkpoint", () => !store.TryLoad(out _, out _));
            StorageCheck("genesis disk round trip", () => store.TrySave(firstTimeline, out _) &&
                store.TryLoad(out var loaded, out _) && loaded is not null &&
                loaded.Events().SequenceEqual(firstTimeline.Events()));
            firstTimeline.InspectDocument("brief.txt");
            StorageCheck("genesis backup after primary corruption", () =>
            {
                if (!store.TrySave(firstTimeline, out _)) return false;
                File.WriteAllText(checkpointFile, "invalid");
                return store.TryLoad(out var loaded, out _) && loaded is not null && loaded.Events().Count == 1;
            });
            StorageCheck("genesis invalid primary and backup refused", () =>
            {
                File.WriteAllText(checkpointFile + ".bak", "invalid");
                return !store.TryLoad(out var loaded, out _) && loaded is null;
            });
        }
        finally { Directory.Delete(genesisSandbox, recursive: true); }


        var world = new VirtualWorld();
        var worldTerminal = new WorldTerminal(world);
        StorageCheck("world starts in virtual home", () => worldTerminal.Execute("pwd").Output == "/home/operator");
        StorageCheck("virtual identity", () => worldTerminal.Execute("whoami").Output == "operator");
        StorageCheck("directory sorted", () => worldTerminal.Execute("ls").Output == "brief.txt\nnotes.txt\nreports");
        StorageCheck("owner read", () => worldTerminal.Execute("cat brief.txt").IsSuccess);
        StorageCheck("group read", () => worldTerminal.Execute("cat /shared/readme.txt").IsSuccess);
        StorageCheck("other read", () => worldTerminal.Execute("cat /etc/world.txt").IsSuccess);
        StorageCheck("private file denied", () => worldTerminal.Execute("cat /shared/private.txt").Status == WorldStatus.PermissionDenied);
        StorageCheck("parent traversal permission enforced", () => worldTerminal.Execute("cat /restricted/hidden.txt").Status == WorldStatus.PermissionDenied);
        StorageCheck("denied directory does not change cwd", () => worldTerminal.Execute("cd /restricted").Status == WorldStatus.PermissionDenied &&
            worldTerminal.WorkingDirectory == "/home/operator");
        StorageCheck("relative directory navigation", () => worldTerminal.Execute("cd reports").IsSuccess &&
            worldTerminal.WorkingDirectory == "/home/operator/reports");
        StorageCheck("parent navigation", () => worldTerminal.Execute("cd ..").IsSuccess &&
            worldTerminal.WorkingDirectory == "/home/operator");
        StorageCheck("root traversal remains virtual", () => worldTerminal.Execute("cd /../../..").IsSuccess &&
            worldTerminal.WorkingDirectory == "/");
        StorageCheck("file cannot be cwd", () => worldTerminal.Execute("cd /home/operator/brief.txt").Status == WorldStatus.NotDirectory);
        StorageCheck("directory cannot be read as file", () => worldTerminal.Execute("cat /home").Status == WorldStatus.IsDirectory);
        StorageCheck("host path syntax rejected", () => worldTerminal.Execute(@"cat C:\sentinel.txt").Status == WorldStatus.InvalidInput);
        StorageCheck("unknown resource", () => worldTerminal.Execute("cat /not-present.txt").Status == WorldStatus.NotFound);
        StorageCheck("literal search", () => worldTerminal.Execute("grep GENESIS /etc/world.txt").Output == "GENESIS / 2026 / SIMULATION");
        StorageCheck("literal search no match", () => worldTerminal.Execute("grep absent /etc/world.txt").Output == "");
        StorageCheck("arbitrary command refused", () => !worldTerminal.Execute("unknown").IsSuccess);
        StorageCheck("oversized input refused", () => !worldTerminal.Execute(new string('a', 257)).IsSuccess);
        StorageCheck("inventory scoped", () => world.Inventory().Count == 3 && world.Inventory().All(h => h.Id != "private"));
        StorageCheck("links scoped", () => world.Topology().Count == 2 && world.Topology().All(l => l.From != "private" && l.To != "private"));
        StorageCheck("outside mandate not inspectable", () => world.InspectHost("private") is null && world.ServicesFor("private").Count == 0);
        StorageCheck("service state projected", () => world.ServicesFor("monitor").Single().State == ServiceState.Degraded);
        StorageCheck("session directory independent", () => new WorldTerminal(world).WorkingDirectory == "/home/operator");


        var dynamicWorld = new DynamicWorldSession();
        var duplicateWorld = new DynamicWorldSession();
        StorageCheck("dynamic scenario initial clock", () => dynamicWorld.Tick == 0 && dynamicWorld.Events().Count == 0);
        StorageCheck("scenario catalog includes Atlas", () => WorldScenarioCatalog.Available().Any(s => s.Id == "GEN-02"));
        StorageCheck("paused world clock remains stable", () =>
        {
            dynamicWorld.Pause();
            return !dynamicWorld.Advance() && dynamicWorld.Tick == 0;
        });
        StorageCheck("resume world clock", () =>
        {
            dynamicWorld.Resume();
            return dynamicWorld.Advance() && dynamicWorld.Tick == 1;
        });
        StorageCheck("no transition before schedule", () => dynamicWorld.Events().Count == 0);
        StorageCheck("initial observation", () => dynamicWorld.ObserveService("documents") is { Tick: 1 });
        StorageCheck("duplicate observation stable", () => dynamicWorld.ObserveService("documents")?.Id ==
            dynamicWorld.Observations().Single().Id);
        StorageCheck("scheduled transition", () => dynamicWorld.Advance() &&
            dynamicWorld.ServicesFor("archive").Single().State == ServiceState.Degraded);
        StorageCheck("transition emits event", () => dynamicWorld.Events().Single() is
            { Tick: 2, Previous: ServiceState.Available, Current: ServiceState.Degraded });
        StorageCheck("previous observation immutable", () => dynamicWorld.Observations().Single().Service.State == ServiceState.Available);
        StorageCheck("new observation captures current state", () => dynamicWorld.ObserveService("documents") is
            { Tick: 2, Service.State: ServiceState.Degraded });
        StorageCheck("restricted service not observed", () => dynamicWorld.ObserveService("private-service") is null &&
            dynamicWorld.ServicesFor("private").Count == 0);
        StorageCheck("world snapshots independent", () => duplicateWorld.Tick == 0 &&
            duplicateWorld.ServicesFor("archive").Single().State == ServiceState.Available);
        StorageCheck("deterministic schedule", () =>
        {
            duplicateWorld.Advance(); duplicateWorld.Advance();
            return dynamicWorld.Events().SequenceEqual(duplicateWorld.Events());
        });
        StorageCheck("bounded logical duration", () =>
        {
            for (var i = 0; i < 20; i++) dynamicWorld.Advance();
            return dynamicWorld.Tick == dynamicWorld.Scenario.DurationTicks && !dynamicWorld.Advance();
        });
        var atlasMission = new NetworkAtlasSession();
        StorageCheck("Atlas locked before acceptance", () => !atlasMission.Advance() &&
            atlasMission.Inventory().Count == 0 && atlasMission.ObserveService("documents") is null);
        StorageCheck("Atlas accept", () => atlasMission.Accept(Difficulty.Standard).IsSuccess &&
            atlasMission.Inventory().Count == 3);
        StorageCheck("Atlas duplicate acceptance refused", () => !atlasMission.Accept(Difficulty.Standard).IsSuccess);
        StorageCheck("Atlas invalid references not rewarded", () =>
            atlasMission.Submit(new("OBS-999", "OBS-998", "LOG-999", ServiceState.Available, "Synthetic note.")).IsSuccess &&
            atlasMission.Snapshot().Assessment is { Passed: false } && atlasMission.Snapshot().Experience == 0);
        var atlasFirst = atlasMission.ObserveService("documents");
        atlasMission.Advance(); atlasMission.Advance();
        var atlasSecond = atlasMission.ObserveService("documents");
        var atlasEvent = atlasMission.Events().FirstOrDefault();
        StorageCheck("Atlas valid evidence correlation", () => atlasFirst is not null && atlasSecond is not null && atlasEvent is not null &&
            atlasMission.Submit(new(atlasFirst.Id, atlasSecond.Id, atlasEvent.Id, atlasSecond.Service.State, "Synthetic report.")).IsSuccess &&
            atlasMission.Snapshot().Assessment is { Passed: true, Score: 100 });
        StorageCheck("completed Atlas freezes world", () => !atlasMission.Advance() &&
            atlasMission.ObserveService("documents") is null);
        StorageCheck("Atlas replay preserves XP", () => atlasMission.Replay().IsSuccess &&
            atlasMission.Snapshot() is { Tick: 0, Experience: 100, Phase: MissionPhase.Active } &&
            atlasMission.Observations().Count == 0 && atlasMission.Events().Count == 0);
        StorageCheck("Atlas expert hint blocked", () =>
        {
            var expertAtlas = new NetworkAtlasSession();
            return expertAtlas.Accept(Difficulty.Expert).IsSuccess && expertAtlas.RequestHint() is null;
        });


        var campaign = new GenesisCampaign();
        CampaignResult Act(string id, CampaignActionKind kind, string? target = null, string? note = null) =>
            campaign.Apply(new(id, kind, Target: target, Note: note));
        StorageCheck("campaign exposes five mandates", () => campaign.Missions().Count == 5 &&
            campaign.Missions().Count(m => m.Unlocked) == 1);
        StorageCheck("locked mission cannot start", () => !campaign.Apply(new("GEN-05", CampaignActionKind.Accept, Difficulty.Standard)).Success);
        StorageCheck("campaign accepts first mandate", () => campaign.Apply(new("GEN-01", CampaignActionKind.Accept, Difficulty.Standard)).Success);
        StorageCheck("campaign first mission evidence", () => Act("GEN-01", CampaignActionKind.ReadDocument, "brief.txt").Success &&
            Act("GEN-01", CampaignActionKind.RecordEvidence, "doc:brief", "Synthetic observation.").Success);
        StorageCheck("campaign first mission unlocks next", () => campaign.Apply(new("GEN-01", CampaignActionKind.SubmitFirst,
            FirstReport: Report("E01"))).Success && campaign.Missions()[1].Unlocked && campaign.Experience == 100);
        StorageCheck("campaign Atlas accepts", () => campaign.Apply(new("GEN-02", CampaignActionKind.Accept, Difficulty.Standard)).Success);
        StorageCheck("one active mandate", () => !Act("GEN-01", CampaignActionKind.Replay).Success);
        StorageCheck("Atlas observations in campaign", () => Act("GEN-02", CampaignActionKind.ObserveService, "documents").Success &&
            Act("GEN-02", CampaignActionKind.Advance).Success && Act("GEN-02", CampaignActionKind.Advance).Success &&
            Act("GEN-02", CampaignActionKind.ObserveService, "documents").Success);
        StorageCheck("campaign Atlas completion", () => campaign.Apply(new("GEN-02", CampaignActionKind.SubmitAtlas,
            AtlasReport: new("OBS-001", "OBS-002", "LOG-001", ServiceState.Degraded, "Synthetic report."))).Success &&
            campaign.Missions()[2].Unlocked && campaign.Experience == 200);
        foreach (var fixture in new[]
        {
            (Id: "GEN-03", First: "L01", Second: "L02", Conclusion: "B", Recommendation: "A"),
            (Id: "GEN-04", First: "P01", Second: "P02", Conclusion: "C", Recommendation: "B"),
            (Id: "GEN-05", First: "S01", Second: "S02", Conclusion: "A", Recommendation: "C")
        })
        {
            StorageCheck(fixture.Id + " accepts", () => campaign.Apply(new(fixture.Id, CampaignActionKind.Accept, Difficulty.Expert)).Success);
            StorageCheck(fixture.Id + " refuses uninspected evidence", () =>
                campaign.Apply(new(fixture.Id, CampaignActionKind.SubmitInvestigation,
                    InvestigationReport: new(fixture.First, fixture.Second, fixture.Conclusion, fixture.Recommendation, "Synthetic report."))).Success &&
                campaign.InvestigationState(fixture.Id)?.Assessment is { Passed: false });
            StorageCheck(fixture.Id + " scope enforced", () => !Act(fixture.Id, CampaignActionKind.InspectArtifact, "UNKNOWN").Success);
            StorageCheck(fixture.Id + " evidence and assessment", () =>
                Act(fixture.Id, CampaignActionKind.InspectArtifact, fixture.First).Success &&
                Act(fixture.Id, CampaignActionKind.InspectArtifact, fixture.Second).Success &&
                campaign.Apply(new(fixture.Id, CampaignActionKind.SubmitInvestigation,
                    InvestigationReport: new(fixture.First, fixture.Second, fixture.Conclusion, fixture.Recommendation, "Synthetic report."))).Success &&
                campaign.InvestigationState(fixture.Id)?.Assessment is { Passed: true, Score: 100 });
        }
        StorageCheck("campaign completion 500 XP", () => campaign.Experience == 500 &&
            campaign.Missions().All(m => m.Phase == MissionPhase.Completed));
        StorageCheck("campaign checkpoint round trip", () => CampaignCodec.TryDecode(CampaignCodec.Encode(campaign), out var loaded) &&
            loaded is not null && loaded.Experience == 500 && loaded.Missions().SequenceEqual(campaign.Missions()));
        StorageCheck("campaign invalid checkpoint version", () =>
            !GenesisCampaign.TryRestore(campaign.Checkpoint() with { Version = 999 }, out _));
        StorageCheck("campaign invalid action sequence", () =>
            !GenesisCampaign.TryRestore(new(GenesisCampaign.Version, new[]
                { new CampaignAction("GEN-05", CampaignActionKind.Accept, Difficulty.Standard) }), out _));
        StorageCheck("campaign replay no extra XP", () => Act("GEN-05", CampaignActionKind.Replay).Success &&
            Act("GEN-05", CampaignActionKind.InspectArtifact, "S01").Success &&
            Act("GEN-05", CampaignActionKind.InspectArtifact, "S02").Success &&
            campaign.Apply(new("GEN-05", CampaignActionKind.SubmitInvestigation,
                InvestigationReport: new("S01", "S02", "A", "C", "Synthetic replay."))).Success &&
            campaign.Experience == 500);
        StorageCheck("campaign rejects extraneous fields", () => !campaign.Apply(new("GEN-05", CampaignActionKind.Replay, Target: "extra")).Success);
        StorageCheck("campaign malformed JSON refused", () => !CampaignCodec.TryDecode(new byte[] { 123 }, out _));


        var campaignSandbox = Path.Combine(Path.GetTempPath(), "ghost-campaign-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(campaignSandbox);
        try
        {
            var store = new Ghost.ConsolePrototype.CampaignStore(campaignSandbox);
            var file = Path.Combine(campaignSandbox, "campaign-v1.json");
            StorageCheck("campaign disk initial absence", () => !store.Load(out _, out _));
            StorageCheck("campaign disk round trip", () => store.Save(campaign) &&
                store.Load(out var loaded, out var backup) && !backup && loaded is not null && loaded.Experience == 500);
            StorageCheck("campaign disk fallback", () =>
            {
                if (!store.Save(new GenesisCampaign())) return false;
                File.WriteAllText(file, "invalid");
                return store.Load(out var loaded, out var backup) && backup && loaded is not null && loaded.Experience == 500;
            });
            StorageCheck("campaign disk corrupt copies refused", () =>
            {
                File.WriteAllText(file + ".bak", "invalid");
                return !store.Load(out var loaded, out _) && loaded is null;
            });
        }
        finally { Directory.Delete(campaignSandbox, recursive: true); }


        var graphicalCampaign = new GenesisCampaign();
        StorageCheck("GOE terminal requires active mandate", () => !graphicalCampaign.ExecuteFirstTerminal("pwd").IsSuccess);
        StorageCheck("GOE terminal activation", () =>
            graphicalCampaign.Apply(new("GEN-01", CampaignActionKind.Accept, Difficulty.Standard)).Success &&
            graphicalCampaign.ExecuteFirstTerminal("pwd").IsSuccess);
        StorageCheck("GOE invalid terminal input is not journaled", () =>
        {
            var count = graphicalCampaign.Checkpoint().Actions.Length;
            return !graphicalCampaign.ExecuteFirstTerminal("unknown").IsSuccess &&
                graphicalCampaign.Checkpoint().Actions.Length == count;
        });
        StorageCheck("GOE successful document read committed", () =>
            graphicalCampaign.ExecuteFirstTerminal("cat /home/operator/brief.txt").IsSuccess &&
            graphicalCampaign.FirstState().ConsultedSources.Contains("doc:brief") &&
            graphicalCampaign.Checkpoint().Actions.Last() is { Kind: CampaignActionKind.ReadDocument, Target: "brief.txt" });
        StorageCheck("GOE terminal provenance survives checkpoint", () =>
            CampaignCodec.TryDecode(CampaignCodec.Encode(graphicalCampaign), out var loaded) &&
            loaded is not null && loaded.FirstState().ConsultedSources.Contains("doc:brief"));


        var narrativeCampaign = new GenesisCampaign();
        StorageCheck("narrative begins with one unread message", () => narrativeCampaign.Inbox().Count == 1 &&
            narrativeCampaign.Inbox().Single() is { Id: "GEN-01-brief", Read: false });
        StorageCheck("narrative initial profile", () => narrativeCampaign.Profile() is
            { Rank: "Recruit", Experience: 0, CompletedMandates: 0 });
        StorageCheck("narrative locked message refused", () =>
            !narrativeCampaign.Apply(new("GEN-02", CampaignActionKind.ReadMessage, Target: "GEN-02-brief")).Success);
        StorageCheck("narrative wrong message scope refused", () =>
            !narrativeCampaign.Apply(new("GEN-02", CampaignActionKind.ReadMessage, Target: "GEN-01-brief")).Success);
        StorageCheck("narrative receipt recorded", () =>
            narrativeCampaign.Apply(new("GEN-01", CampaignActionKind.ReadMessage, Target: "GEN-01-brief")).Success &&
            narrativeCampaign.Inbox().Single().Read);
        StorageCheck("narrative duplicate receipt refused", () =>
            !narrativeCampaign.Apply(new("GEN-01", CampaignActionKind.ReadMessage, Target: "GEN-01-brief")).Success);
        StorageCheck("narrative early choice refused", () => narrativeCampaign.FollowUpChoices().Count == 0 &&
            !narrativeCampaign.Apply(new("GEN-05", CampaignActionKind.NarrativeDecision, Target: "reliability")).Success);
        StorageCheck("narrative progression unlocks messages", () =>
            narrativeCampaign.Apply(new("GEN-01", CampaignActionKind.Accept, Difficulty.Standard)).Success &&
            narrativeCampaign.Apply(new("GEN-01", CampaignActionKind.ReadDocument, Target: "brief.txt")).Success &&
            narrativeCampaign.Apply(new("GEN-01", CampaignActionKind.RecordEvidence, Target: "doc:brief", Note: "Synthetic observation.")).Success &&
            narrativeCampaign.Apply(new("GEN-01", CampaignActionKind.SubmitFirst, FirstReport: Report("E01"))).Success &&
            narrativeCampaign.Inbox().Any(m => m.Id == "GEN-02-brief") &&
            narrativeCampaign.Profile().CompletedMandates == 1);
        StorageCheck("narrative completed campaign options", () => campaign.Inbox().Count == 11 &&
            campaign.FollowUpChoices().Count == 2 && campaign.Profile().CompletedMandates == 5);
        StorageCheck("narrative unsupported choice refused", () =>
            !Act("GEN-05", CampaignActionKind.NarrativeDecision, "unknown").Success);
        StorageCheck("narrative active replay hides choice", () => Act("GEN-02", CampaignActionKind.Replay).Success &&
            campaign.FollowUpChoices().Count == 0 && !Act("GEN-05", CampaignActionKind.NarrativeDecision, "reliability").Success);
        StorageCheck("Atlas restart preserves earned XP and clears observations", () =>
            Act("GEN-02", CampaignActionKind.Advance).Success &&
            Act("GEN-02", CampaignActionKind.ObserveService, "documents").Success &&
            Act("GEN-02", CampaignActionKind.Restart).Success &&
            campaign.AtlasState() is { Tick: 0, Experience: 100, Phase: MissionPhase.Active } &&
            campaign.Observations().Count == 0 && campaign.Events().Count == 0);
        StorageCheck("Atlas restart survives checkpoint", () =>
            CampaignCodec.TryDecode(CampaignCodec.Encode(campaign), out var loaded) &&
            loaded is not null && loaded.AtlasState().Tick == 0 && loaded.Experience == 500 &&
            loaded.Observations().Count == 0);
        StorageCheck("Atlas replay can complete after restart", () =>
            Act("GEN-02", CampaignActionKind.ObserveService, "documents").Success &&
            Act("GEN-02", CampaignActionKind.Advance).Success && Act("GEN-02", CampaignActionKind.Advance).Success &&
            Act("GEN-02", CampaignActionKind.ObserveService, "documents").Success &&
            campaign.Apply(new("GEN-02", CampaignActionKind.SubmitAtlas,
                AtlasReport: new("OBS-001", "OBS-002", "LOG-001", ServiceState.Degraded, "Synthetic report."))).Success &&
            campaign.FollowUpChoices().Count == 2 && campaign.Experience == 500);
        StorageCheck("narrative choice recorded once without bonus XP", () =>
            Act("GEN-05", CampaignActionKind.NarrativeDecision, "reliability").Success &&
            campaign.Profile().FollowUpPriority == "reliability" &&
            campaign.FollowUpChoices().Count == 0 && campaign.Inbox().Count == 12 &&
            !Act("GEN-05", CampaignActionKind.NarrativeDecision, "documentation").Success && campaign.Experience == 500);
        StorageCheck("narrative receipts and choice survive checkpoint", () =>
            Act("GEN-01", CampaignActionKind.ReadMessage, "GEN-01-brief").Success &&
            CampaignCodec.TryDecode(CampaignCodec.Encode(campaign), out var loaded) && loaded is not null &&
            loaded.Inbox().SequenceEqual(campaign.Inbox()) && loaded.Profile() == campaign.Profile());


        var desktopNavigation = new WorkspaceNavigation();
        StorageCheck("desktop initially shows mission board", () => desktopNavigation.Active == "Mission Board" &&
            desktopNavigation.Snapshot().OpenApps.SequenceEqual(new[] { "Mission Board" }));
        StorageCheck("desktop app catalog has unique identities", () => WorkspaceNavigation.Apps.Count == 16 &&
            WorkspaceNavigation.Apps.Select(a => a.Name).Distinct(StringComparer.Ordinal).Count() == 16);
        StorageCheck("desktop rejects unknown apps", () => !desktopNavigation.Open("unknown") && desktopNavigation.Active == "Mission Board");
        StorageCheck("desktop opens application", () => desktopNavigation.Open("Terminal") && desktopNavigation.Active == "Terminal" &&
            desktopNavigation.Snapshot().OpenApps.Count == 2);
        StorageCheck("desktop reopening does not duplicate task", () => desktopNavigation.Open("Terminal") &&
            desktopNavigation.Snapshot().OpenApps.Count == 2);
        StorageCheck("desktop switches app", () => desktopNavigation.Open("Files") && desktopNavigation.Active == "Files");
        StorageCheck("desktop close returns to recent app", () => desktopNavigation.Close("Files") && desktopNavigation.Active == "Terminal");
        StorageCheck("desktop mission board cannot close", () => !desktopNavigation.Close("Mission Board"));
        StorageCheck("desktop closing inactive task preserves active app", () =>
            desktopNavigation.Open("Inbox") && desktopNavigation.Close("Terminal") && desktopNavigation.Active == "Inbox");
        StorageCheck("desktop closing final task returns home", () => desktopNavigation.Close("Inbox") && desktopNavigation.Active == "Mission Board");
        StorageCheck("desktop compact width", () => desktopNavigation.LayoutFor(360) == WorkspaceLayout.Compact);
        StorageCheck("desktop intermediate width", () => desktopNavigation.LayoutFor(800) == WorkspaceLayout.Medium);
        StorageCheck("desktop wide width", () => desktopNavigation.LayoutFor(1440) == WorkspaceLayout.Wide);
        StorageCheck("desktop invalid width safe fallback", () => desktopNavigation.LayoutFor(float.NaN) == WorkspaceLayout.Compact);
        StorageCheck("desktop compact override", () => desktopNavigation.SetPreference(LayoutPreference.Compact) &&
            desktopNavigation.LayoutFor(1440) == WorkspaceLayout.Compact);
        StorageCheck("desktop invalid preference refused", () => !desktopNavigation.SetPreference((LayoutPreference)999) &&
            desktopNavigation.Preference == LayoutPreference.Compact);
        StorageCheck("desktop reset clears apps and preserves layout preference", () =>
        {
            desktopNavigation.Open("Notifications");
            desktopNavigation.Reset();
            return desktopNavigation.Active == "Mission Board" &&
                desktopNavigation.Snapshot().OpenApps.Count == 1 && desktopNavigation.Preference == LayoutPreference.Compact;
        });


        var learning = new GenesisCampaign();
        StorageCheck("knowledge starts unassessed", () => learning.Knowledge().Count == 5 &&
            learning.Knowledge().All(k => k.Submissions == 0 && k.HighestPassedDifficulty is null));
        StorageCheck("director recommends first unlocked mandate", () =>
            learning.RecommendedMission() is { MissionId: "GEN-01", SuggestedDifficulty: Difficulty.Guided });
        StorageCheck("mentor does not reveal locked mandate", () =>
            learning.Mentor("GEN-05").Title == "Mandate unavailable");
        StorageCheck("mentor requests do not mutate history", () =>
        {
            var count = learning.Checkpoint().Actions.Length;
            _ = learning.Mentor("GEN-01"); _ = learning.Knowledge(); _ = learning.RecommendedMission();
            return learning.Checkpoint().Actions.Length == count && learning.Experience == 0;
        });
        StorageCheck("director respects active difficulty", () =>
            learning.Apply(new("GEN-01", CampaignActionKind.Accept, Difficulty.Standard)).Success &&
            learning.RecommendedMission() is { MissionId: "GEN-01", SuggestedDifficulty: null } &&
            learning.FirstState().Difficulty == Difficulty.Standard);
        StorageCheck("invalid report is not a practice result", () =>
            !learning.Apply(new("GEN-01", CampaignActionKind.SubmitFirst)).Success &&
            learning.Knowledge()[0].Submissions == 0);
        StorageCheck("failed assessment recorded without mastery", () =>
            learning.Apply(new("GEN-01", CampaignActionKind.SubmitFirst, FirstReport: Report("E99"))).Success &&
            learning.Knowledge()[0] is { Submissions: 1, Passed: 0, HighestPassedDifficulty: null });
        StorageCheck("mentor provides objective-category feedback", () =>
            learning.Mentor("GEN-01").Title == "Review the objective" &&
            learning.Mentor("GEN-01").NextTool == "Workspace");
        StorageCheck("second unsuccessful submission recorded", () =>
            learning.Apply(new("GEN-01", CampaignActionKind.SubmitFirst, FirstReport: Report("E99"))).Success &&
            learning.Knowledge()[0].Submissions == 2);
        StorageCheck("successful report updates knowledge", () =>
            learning.Apply(new("GEN-01", CampaignActionKind.ReadDocument, Target: "brief.txt")).Success &&
            learning.Apply(new("GEN-01", CampaignActionKind.RecordEvidence, Target: "doc:brief", Note: "Synthetic observation.")).Success &&
            learning.Apply(new("GEN-01", CampaignActionKind.SubmitFirst, FirstReport: Report("E01"))).Success &&
            learning.Knowledge()[0] is { Submissions: 3, Passed: 1, BestScore: 100, HighestPassedDifficulty: Difficulty.Standard });
        StorageCheck("director suggests more scaffolding after repeated failures", () =>
            learning.RecommendedMission() is { MissionId: "GEN-02", SuggestedDifficulty: Difficulty.Guided } &&
            learning.Experience == 100);
        StorageCheck("mentor supports post-mission reflection", () =>
            learning.Mentor("GEN-01").NextTool == "Debrief");
        StorageCheck("player can override difficulty suggestion", () =>
            learning.Apply(new("GEN-02", CampaignActionKind.Accept, Difficulty.Expert)).Success &&
            learning.AtlasState().Difficulty == Difficulty.Expert);
        StorageCheck("expert operational coaching disabled", () =>
            learning.Mentor("GEN-02") is { Title: "Expert mode", NextTool: null } &&
            learning.Hint("GEN-02") is null);
        StorageCheck("practice projections restored deterministically", () =>
            CampaignCodec.TryDecode(CampaignCodec.Encode(learning), out var restored) && restored is not null &&
            restored.Knowledge().SequenceEqual(learning.Knowledge()) &&
            restored.RecommendedMission() == learning.RecommendedMission() &&
            restored.Mentor("GEN-02") == learning.Mentor("GEN-02"));
        StorageCheck("completed campaign keeps practice record distinct from XP", () =>
            campaign.Knowledge().All(k => k.Passed >= 1) &&
            campaign.Knowledge().Sum(k => k.Passed) > 5 && campaign.Experience == 500);


        StorageCheck("alpha duplicate document read does not consume journal", () =>
        {
            var count = graphicalCampaign.Checkpoint().Actions.Length;
            return graphicalCampaign.ExecuteFirstTerminal("cat brief.txt").IsSuccess &&
                graphicalCampaign.Checkpoint().Actions.Length == count;
        });
        StorageCheck("alpha duplicate observation does not consume journal", () =>
        {
            if (!learning.Apply(new("GEN-02", CampaignActionKind.ObserveService, Target: "documents")).Success) return false;
            var count = learning.Checkpoint().Actions.Length;
            return learning.Apply(new("GEN-02", CampaignActionKind.ObserveService, Target: "documents")).Success &&
                learning.Checkpoint().Actions.Length == count && learning.Observations().Count == 1;
        });
        StorageCheck("alpha new tick observation is journaled", () =>
        {
            var count = learning.Checkpoint().Actions.Length;
            return learning.Apply(new("GEN-02", CampaignActionKind.Advance)).Success &&
                learning.Apply(new("GEN-02", CampaignActionKind.ObserveService, Target: "documents")).Success &&
                learning.Checkpoint().Actions.Length == count + 2 && learning.Observations().Count == 2;
        });
        StorageCheck("alpha duplicate artifact inspection does not consume journal", () =>
        {
            if (!campaign.Apply(new("GEN-03", CampaignActionKind.Replay)).Success ||
                !campaign.Apply(new("GEN-03", CampaignActionKind.InspectArtifact, Target: "L01")).Success) return false;
            var count = campaign.Checkpoint().Actions.Length;
            return campaign.Apply(new("GEN-03", CampaignActionKind.InspectArtifact, Target: "L01")).Success &&
                campaign.Checkpoint().Actions.Length == count && campaign.InvestigationState("GEN-03")!.Inspected.Count == 1;
        });
        StorageCheck("alpha legacy redundant read checkpoint remains readable", () =>
        {
            var checkpoint = graphicalCampaign.Checkpoint();
            var duplicate = checkpoint.Actions.Append(new CampaignAction("GEN-01", CampaignActionKind.ReadDocument, Target: "brief.txt")).ToArray();
            return GenesisCampaign.TryRestore(checkpoint with { Actions = duplicate }, out var restored) &&
                restored is not null && restored.Checkpoint().Actions.Length == checkpoint.Actions.Length &&
                restored.FirstState().ConsultedSources.SequenceEqual(graphicalCampaign.FirstState().ConsultedSources);
        });


        var onboarding = new GenesisCampaign();
        StorageCheck("onboarding unavailable mandate reveals no steps", () =>
            MissionOnboarding.Build(onboarding, "GEN-05").Steps.Count == 0);
        StorageCheck("onboarding first action is acceptance", () =>
            MissionOnboarding.Build(onboarding, "GEN-01").Next is { Tool: "Workspace", Done: false });
        StorageCheck("onboarding guided starts at inbox", () =>
            onboarding.Apply(new("GEN-01", CampaignActionKind.Accept, Difficulty.Guided)).Success &&
            MissionOnboarding.Build(onboarding, "GEN-01").Next is { Tool: "Inbox" });
        StorageCheck("onboarding message receipt advances guidance", () =>
            onboarding.Apply(new("GEN-01", CampaignActionKind.ReadMessage, Target: "GEN-01-brief")).Success &&
            MissionOnboarding.Build(onboarding, "GEN-01").Next is { Tool: "Terminal" });
        StorageCheck("onboarding terminal consultation advances guidance", () =>
            onboarding.ExecuteFirstTerminal("cat brief.txt").IsSuccess &&
            MissionOnboarding.Build(onboarding, "GEN-01").Next is { Tool: "Evidence Journal" });
        StorageCheck("onboarding recorded observation advances guidance", () =>
            onboarding.Apply(new("GEN-01", CampaignActionKind.RecordEvidence, Target: "doc:brief", Note: "Synthetic observation.")).Success &&
            MissionOnboarding.Build(onboarding, "GEN-01").Next is { Tool: "Report Desk" });
        StorageCheck("onboarding projections preserve checkpoint", () =>
        {
            var count = onboarding.Checkpoint().Actions.Length;
            var fr = MissionOnboarding.Build(onboarding, "GEN-01");
            var en = MissionOnboarding.Build(onboarding, "GEN-01", false);
            return fr.Goal != en.Goal && fr.Next?.Tool == en.Next?.Tool &&
                onboarding.Checkpoint().Actions.Length == count;
        });
        StorageCheck("onboarding restores guidance from existing checkpoint", () =>
            CampaignCodec.TryDecode(CampaignCodec.Encode(onboarding), out var restored) && restored is not null &&
            MissionOnboarding.Build(restored, "GEN-01").Steps.SequenceEqual(MissionOnboarding.Build(onboarding, "GEN-01").Steps));
        StorageCheck("onboarding completed report closes milestones", () =>
            onboarding.Apply(new("GEN-01", CampaignActionKind.SubmitFirst, FirstReport: Report("E01"))).Success &&
            MissionOnboarding.Build(onboarding, "GEN-01").Next is null);
        StorageCheck("onboarding expert has no detailed steps", () =>
            onboarding.Apply(new("GEN-02", CampaignActionKind.Accept, Difficulty.Expert)).Success &&
            MissionOnboarding.Build(onboarding, "GEN-02") is { Detailed: false, Next: null });


        StorageCheck("SIGNAL headquarters and operational stages", () =>
            SignalExperience.StageFor("Mission Board") == SignalStage.Headquarters &&
            SignalExperience.StageFor("Workspace") == SignalStage.Operations &&
            SignalExperience.StageFor("Debrief") == SignalStage.Operations);
        StorageCheck("SIGNAL tools remain in workstation", () =>
            new[] { "Terminal", "Files", "Network Atlas", "Event Viewer", "Evidence Journal", "Report Desk", "Echo Mentor", "Inbox" }
                .All(v => SignalExperience.StageFor(v) == SignalStage.Workstation));
        StorageCheck("SIGNAL First Contact tool selection", () =>
            SignalExperience.PrimaryTool("GEN-01") == "Terminal" &&
            SignalExperience.ToolsFor("GEN-01").Contains("Files") && !SignalExperience.ToolsFor("GEN-01").Contains("Network Atlas"));
        StorageCheck("SIGNAL Atlas tool selection", () =>
            SignalExperience.PrimaryTool("GEN-02") == "Network Atlas" &&
            SignalExperience.ToolsFor("GEN-02").Contains("Event Viewer") && SignalExperience.ToolsFor("GEN-02").Contains("Terminal"));
        StorageCheck("SIGNAL investigation tool selection", () =>
            new[] { "GEN-03", "GEN-04", "GEN-05" }.All(id => SignalExperience.PrimaryTool(id) == "Files" &&
                SignalExperience.ToolsFor(id).Contains("Report Desk") && SignalExperience.ToolsFor(id).Contains("Terminal")));
        StorageCheck("SIGNAL tool catalog references existing apps", () =>
            new[] { "GEN-01", "GEN-02", "GEN-03", "GEN-04", "GEN-05" }.All(id =>
                SignalExperience.ToolsFor(id).Distinct().Count() == SignalExperience.ToolsFor(id).Count &&
                SignalExperience.ToolsFor(id).All(v => WorkspaceNavigation.Apps.Any(a => a.Name == v))));
        StorageCheck("SIGNAL all mission transmissions bilingual", () =>
            new[] { "GEN-01", "GEN-02", "GEN-03", "GEN-04", "GEN-05" }.All(id =>
                SignalExperience.Hook(id, true) != SignalExperience.Hook(id, false) &&
                SignalExperience.Transmission(id, true).Length > 0 &&
                SignalExperience.Transmission(id, true) != SignalExperience.Transmission(id, false)));
        StorageCheck("SIGNAL presentation does not mutate campaign", () =>
        {
            var count = onboarding.Checkpoint().Actions.Length;
            _ = SignalExperience.ToolsFor("GEN-01");
            _ = SignalExperience.Transmission("GEN-01", true);
            return onboarding.Checkpoint().Actions.Length == count;
        });


        var storyCampaign = new GenesisCampaign();
        StorageCheck("story hides locked dossiers and hooks", () =>
        {
            var dossiers = SignalStory.Dossiers(storyCampaign);
            return dossiers.Count == 5 && dossiers.Count(d => d.Available) == 1 &&
                dossiers.Where(d => !d.Available).All(d => d.Hook is null && d.Title == "Dossier classifié");
        });
        StorageCheck("story respects availability of first transmission", () =>
            SignalStory.Messages(storyCampaign).Single() is { Id: "GEN-01-brief", Read: false } &&
            SignalStory.Debrief(storyCampaign, "GEN-01") is null);
        StorageCheck("story locale preserves existing message identifiers", () =>
            SignalStory.Messages(storyCampaign).Select(m => (m.Id, m.Read))
                .SequenceEqual(storyCampaign.Inbox().Select(m => (m.Id, m.Read))) &&
            SignalStory.Messages(storyCampaign).Single().Body != SignalStory.Messages(storyCampaign, false).Single().Body);
        StorageCheck("story acknowledgement persists across presentation languages", () =>
            storyCampaign.Apply(new("GEN-01", CampaignActionKind.ReadMessage, Target: "GEN-01-brief")).Success &&
            SignalStory.Messages(storyCampaign).Single().Read &&
            SignalStory.Messages(storyCampaign, false).Single().Read);
        StorageCheck("story completion unlocks next narrative dossier", () =>
        {
            var dossiers = SignalStory.Dossiers(onboarding);
            return dossiers[0].Completed && dossiers[1].Available && dossiers[1].Hook is not null &&
                dossiers.Skip(2).All(d => !d.Available && d.Hook is null) &&
                SignalStory.Debrief(onboarding, "GEN-01") is not null &&
                SignalStory.Debrief(onboarding, "GEN-02") is null;
        });
        StorageCheck("story projection does not modify save journal", () =>
        {
            var count = onboarding.Checkpoint().Actions.Length;
            _ = SignalStory.Dossiers(onboarding);
            _ = SignalStory.Messages(onboarding);
            _ = SignalStory.Debrief(onboarding, "GEN-01");
            return count == onboarding.Checkpoint().Actions.Length;
        });
        StorageCheck("story projection reconstructs from same checkpoint", () =>
            CampaignCodec.TryDecode(CampaignCodec.Encode(onboarding), out var restoredStory) && restoredStory is not null &&
            SignalStory.Messages(onboarding).SequenceEqual(SignalStory.Messages(restoredStory)) &&
            SignalStory.Dossiers(onboarding).SequenceEqual(SignalStory.Dossiers(restoredStory)));


        var shellCampaign = new GenesisCampaign();
        StorageCheck("operations shell unavailable without active mandate", () =>
            OperationsShell.Execute(shellCampaign, "GEN-01", "help").Status == TerminalStatus.PermissionDenied);
        StorageCheck("operations shell first contact identity and provenance", () =>
            shellCampaign.Apply(new("GEN-01", CampaignActionKind.Accept, Difficulty.Guided)).Success &&
            OperationsShell.Execute(shellCampaign, "GEN-01", "whoami").Output == "operator" &&
            OperationsShell.Execute(shellCampaign, "GEN-01", "cat brief.txt").SourceId == "doc:brief" &&
            shellCampaign.FirstState().ConsultedSources.Contains("doc:brief"));
        StorageCheck("operations shell refuses cross-mandate and compound inputs", () =>
            !OperationsShell.Execute(shellCampaign, "GEN-02", "hosts").IsSuccess &&
            !OperationsShell.Execute(shellCampaign, "GEN-01", "pwd; ls").IsSuccess &&
            !OperationsShell.Execute(shellCampaign, "GEN-01", "pwd\nls").IsSuccess);
        StorageCheck("operations shell advances into Atlas through existing mandate rules", () =>
            shellCampaign.Apply(new("GEN-01", CampaignActionKind.RecordEvidence, Target: "doc:brief", Note: "Synthetic observation.")).Success &&
            shellCampaign.Apply(new("GEN-01", CampaignActionKind.SubmitFirst, FirstReport: Report("E01"))).Success &&
            shellCampaign.Apply(new("GEN-02", CampaignActionKind.Accept, Difficulty.Standard)).Success);
        StorageCheck("operations shell inventories only authorized hosts", () =>
            OperationsShell.Execute(shellCampaign, "GEN-02", "hosts").IsSuccess &&
            !OperationsShell.Execute(shellCampaign, "GEN-02", "services private").IsSuccess &&
            !OperationsShell.Execute(shellCampaign, "GEN-02", "observe private-service").IsSuccess);
        StorageCheck("operations shell records real virtual observation once per tick", () =>
        {
            var service = shellCampaign.Inventory().SelectMany(h => shellCampaign.ServicesFor(h.Id)).First();
            var before = shellCampaign.Checkpoint().Actions.Length;
            return OperationsShell.Execute(shellCampaign, "GEN-02", "observe " + service.Id).IsSuccess &&
                OperationsShell.Execute(shellCampaign, "GEN-02", "observe " + service.Id).IsSuccess &&
                shellCampaign.Observations().Count == 1 && shellCampaign.Checkpoint().Actions.Length == before + 1;
        });
        StorageCheck("operations shell logical clock persists through checkpoint", () =>
            OperationsShell.Execute(shellCampaign, "GEN-02", "advance").IsSuccess &&
            OperationsShell.Execute(shellCampaign, "GEN-02", "clock").Output == "T0001" &&
            CampaignCodec.TryDecode(CampaignCodec.Encode(shellCampaign), out var restoredShell) &&
            restoredShell is not null && restoredShell.AtlasState().Tick == 1 &&
            restoredShell.Observations().SequenceEqual(shellCampaign.Observations()));
        StorageCheck("operations shell inspection commands do not mutate journal", () =>
        {
            var count = shellCampaign.Checkpoint().Actions.Length;
            return OperationsShell.Execute(shellCampaign, "GEN-02", "events").IsSuccess &&
                OperationsShell.Execute(shellCampaign, "GEN-02", "observations").IsSuccess &&
                shellCampaign.Checkpoint().Actions.Length == count;
        });
        StorageCheck("operations shell refuses unsupported host commands", () =>
            !OperationsShell.Execute(shellCampaign, "GEN-02", "curl example.com").IsSuccess &&
            !OperationsShell.Execute(shellCampaign, "GEN-02", "observe 192.0.2.20").IsSuccess &&
            !OperationsShell.Execute(shellCampaign, "GEN-02", new string('x', 257)).IsSuccess);


        var careerCampaign = new GenesisCampaign();
        StorageCheck("career starts with no skill levels or reputation", () =>
        {
            var career = Ghost.Core.Intelligence.CareerEngine.Build(careerCampaign);
            return career.Skills.All(s => s.Level == 0) && career.Reputation == 0 && career.Tracks.Count == 6;
        });
        StorageCheck("contracts are locked before prerequisite", () =>
            careerCampaign.Contracts().All(c => !c.Available && c.Sources.Count == 0) &&
            !careerCampaign.Apply(new("GEN-01", CampaignActionKind.InspectContract, Target: "CTR-01:manifest")).Success);
        StorageCheck("career skill and contract availability derive from validated mandate", () =>
            careerCampaign.Apply(new("GEN-01", CampaignActionKind.Accept, Difficulty.Guided)).Success &&
            careerCampaign.ExecuteFirstTerminal("cat brief.txt").IsSuccess &&
            careerCampaign.Apply(new("GEN-01", CampaignActionKind.RecordEvidence, Target: "doc:brief", Note: "Synthetic observation.")).Success &&
            careerCampaign.Apply(new("GEN-01", CampaignActionKind.SubmitFirst, FirstReport: Report("E01"))).Success &&
            Ghost.Core.Intelligence.CareerEngine.Build(careerCampaign).Skills[0].Level == 1 &&
            careerCampaign.Contracts()[0].Available && !careerCampaign.Contracts()[1].Available);
        StorageCheck("contract cannot resolve without inspecting evidence", () =>
            !careerCampaign.Apply(new("GEN-01", CampaignActionKind.ResolveContract, Target: "CTR-01:hold")).Success &&
            !careerCampaign.Apply(new("GEN-02", CampaignActionKind.InspectContract, Target: "CTR-01:manifest")).Success);
        StorageCheck("contract inspections are authorized and non-duplicable", () =>
            careerCampaign.Apply(new("GEN-01", CampaignActionKind.InspectContract, Target: "CTR-01:manifest")).Success &&
            !careerCampaign.Apply(new("GEN-01", CampaignActionKind.InspectContract, Target: "CTR-01:manifest")).Success &&
            careerCampaign.Apply(new("GEN-01", CampaignActionKind.InspectContract, Target: "CTR-01:receipt")).Success);
        StorageCheck("contract wrong decision rejected and valid resolution earns reputation once", () =>
            !careerCampaign.Apply(new("GEN-01", CampaignActionKind.ResolveContract, Target: "CTR-01:close")).Success &&
            careerCampaign.Apply(new("GEN-01", CampaignActionKind.ResolveContract, Target: "CTR-01:hold")).Success &&
            !careerCampaign.Apply(new("GEN-01", CampaignActionKind.ResolveContract, Target: "CTR-01:hold")).Success &&
            Ghost.Core.Intelligence.CareerEngine.Build(careerCampaign).Reputation == 25 &&
            careerCampaign.Experience == 100);
        StorageCheck("career and contracts reconstruct from extended checkpoint", () =>
            CampaignCodec.TryDecode(CampaignCodec.Encode(careerCampaign), out var restoredCareer) &&
            restoredCareer is not null && restoredCareer.Contracts()[0].Completed &&
            restoredCareer.Contracts()[0].Inspected.SequenceEqual(careerCampaign.Contracts()[0].Inspected) &&
            Ghost.Core.Intelligence.CareerEngine.Build(restoredCareer).Reputation == 25 &&
            restoredCareer.Experience == careerCampaign.Experience);
        StorageCheck("contract actions rejected during active main operation", () =>
            careerCampaign.Apply(new("GEN-02", CampaignActionKind.Accept, Difficulty.Standard)).Success &&
            !careerCampaign.Apply(new("GEN-01", CampaignActionKind.InspectContract, Target: "CTR-01:receipt")).Success &&
            careerCampaign.Contracts().All(c => !c.Available));

        return results;
    }
}
