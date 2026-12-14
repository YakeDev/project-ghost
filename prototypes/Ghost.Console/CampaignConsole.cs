using Ghost.Core.Missions;
using Ghost.Core.World;

namespace Ghost.ConsolePrototype;

internal static class CampaignConsole
{
    public static void Run()
    {
        var campaign = new GenesisCampaign();
        var store = new CampaignStore(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GHOST", "GenesisCampaign"));
        Console.WriteLine("GHOST / GENESIS 2026 / OFFLINE / FICTIONAL SIMULATION");
        while (true)
        {
            Console.WriteLine($"\nCAMPAIGN | {campaign.Experience} XP");
            foreach (var m in campaign.Missions())
                Console.WriteLine($"{m.Mandate.Id} | {m.Mandate.Title} | {(m.Unlocked ? m.Phase.ToString() : "Locked")} | {m.Experience} XP");
            Console.WriteLine("Enter mission ID, :inbox, :profile, :knowledge, :recommend, :followup, :save, :load or :exit");
            var input = Console.ReadLine();
            if (input is null or ":exit") return;
            if (input == ":inbox")
            {
                foreach (var message in campaign.Inbox())
                    Console.WriteLine($"{message.Id} | {(message.Read ? "Read" : "New")} | {message.Sender} | {message.Subject}");
                var messageId = Ask("Message ID (blank to return)");
                var selectedMessage = campaign.Inbox().FirstOrDefault(m => m.Id == messageId);
                if (selectedMessage is not null)
                {
                    Console.WriteLine(selectedMessage.Body);
                    if (!selectedMessage.Read) Print(campaign.Apply(new(selectedMessage.Id[..6], CampaignActionKind.ReadMessage, Target: selectedMessage.Id)));
                }
                continue;
            }
            if (input == ":profile")
            {
                var profile = campaign.Profile();
                Console.WriteLine($"{profile.Rank} | {profile.Experience} XP | {profile.CompletedMandates}/{profile.TotalMandates} | {profile.AuthorizationTier}");
                Console.WriteLine("Follow-up: " + (profile.FollowUpPriority ?? "Not selected"));
                continue;
            }
            if (input == ":knowledge")
            {
                Console.WriteLine("In-game practice only; not a professional competence assessment.");
                foreach (var skill in campaign.Knowledge())
                    Console.WriteLine($"{skill.Skill} | Passed {skill.Passed}/{skill.Submissions} | Best {skill.BestScore}/100 | Level {skill.HighestPassedDifficulty?.ToString() ?? "None"}");
                continue;
            }
            if (input == ":recommend")
            {
                var next = campaign.RecommendedMission();
                Console.WriteLine($"{next.MissionId ?? "No new mandate"} | {next.SuggestedDifficulty?.ToString() ?? "No change"} | {next.Reason}");
                continue;
            }
            if (input == ":followup")
            {
                foreach (var choice in campaign.FollowUpChoices()) Console.WriteLine($"{choice.Id} | {choice.Label}");
                var priority = Ask("Priority ID (blank to return)");
                if (!string.IsNullOrWhiteSpace(priority) && Ask("Confirm choice? (y/N)") == "y")
                    Print(campaign.Apply(new("GEN-05", CampaignActionKind.NarrativeDecision, Target: priority)));
                continue;
            }
            if (input == ":save")
            {
                Console.Write("Replace campaign checkpoint? (y/N): ");
                if (Console.ReadLine() == "y")
                    Console.WriteLine(store.Save(campaign) ? "Checkpoint saved." : "Save failed.");
                continue;
            }
            if (input == ":load")
            {
                Console.Write("Replace current campaign? (y/N): ");
                if (Console.ReadLine() == "y")
                {
                    if (store.Load(out var restored, out var backup) && restored is not null)
                    {
                        campaign = restored;
                        Console.WriteLine(backup ? "Backup restored." : "Campaign restored.");
                    }
                    else Console.WriteLine("No valid checkpoint; current campaign preserved.");
                }
                continue;
            }
            var selected = campaign.Missions().FirstOrDefault(m => m.Mandate.Id == input);
            if (selected is null || !selected.Unlocked) { Console.WriteLine("Mandate unavailable."); continue; }
            RunMission(campaign, selected.Mandate);
        }
    }

    private static void RunMission(GenesisCampaign campaign, Mandate mandate)
    {
        string id = mandate.Id;
        Console.WriteLine($"\n{mandate.Title}\n{mandate.Scope}\n{mandate.Brief}");
        while (true)
        {
            var mission = campaign.Missions().Single(m => m.Mandate.Id == id);
            Console.WriteLine($"\n{mission.Phase} | {mission.Experience} XP");
            Console.WriteLine("accept | replay | inspect | evidence | report | hint | mentor | status | back");
            if (id == "GEN-02") Console.WriteLine("inventory | services | advance | events | restart");
            switch (Console.ReadLine())
            {
                case null: case "back": return;
                case "accept":
                    var difficulty = Ask("Difficulty (1 Guided / 2 Standard / 3 Expert)") switch
                    {
                        "1" => Difficulty.Guided, "2" => Difficulty.Standard, "3" => Difficulty.Expert,
                        _ => (Difficulty)(-1)
                    };
                    Print(campaign.Apply(new(id, CampaignActionKind.Accept, Difficulty: difficulty))); break;
                case "replay": Print(campaign.Apply(new(id, CampaignActionKind.Replay))); break;
                case "inspect":
                    if (id == "GEN-01")
                    {
                        Console.WriteLine("Virtual files: brief.txt, notes.txt");
                        Print(campaign.Apply(new(id, CampaignActionKind.ReadDocument, Target: Ask("File"))));
                    }
                    else if (id == "GEN-02")
                        Print(campaign.Apply(new(id, CampaignActionKind.ObserveService, Target: Ask("Virtual service ID"))));
                    else
                    {
                        foreach (var artifact in campaign.Artifacts(id)) Console.WriteLine($"{artifact.Id} | {artifact.Title}");
                        Print(campaign.Apply(new(id, CampaignActionKind.InspectArtifact, Target: Ask("Artifact ID"))));
                    }
                    break;
                case "inventory" when id == "GEN-02":
                    foreach (var h in campaign.Inventory()) Console.WriteLine($"{h.Id} | {h.Name} | {h.VirtualAddress}");
                    foreach (var link in campaign.Topology()) Console.WriteLine($"{link.From} <-> {link.To}");
                    break;
                case "services" when id == "GEN-02":
                    foreach (var service in campaign.ServicesFor(Ask("Host ID"))) Console.WriteLine($"{service.Id} | {service.Name} | {service.State}");
                    break;
                case "restart" when id == "GEN-02":
                    if (Ask("Clear this attempt and restart? (y/N)") == "y")
                        Print(campaign.Apply(new(id, CampaignActionKind.Restart)));
                    break;
                case "advance" when id == "GEN-02": Print(campaign.Apply(new(id, CampaignActionKind.Advance))); break;
                case "events" when id == "GEN-02":
                    foreach (var e in campaign.Events()) Console.WriteLine($"{e.Id} | T{e.Tick:D4} | {e.Summary}");
                    break;
                case "evidence":
                    if (id == "GEN-01")
                    {
                        foreach (var source in campaign.FirstState().ConsultedSources) Console.WriteLine(source);
                        foreach (var e in campaign.FirstState().Evidence) Console.WriteLine($"{e.Id} | {e.SourceId} | {e.Observation}");
                        var target = Ask("Source ID (blank to return)");
                        if (!string.IsNullOrWhiteSpace(target))
                            Print(campaign.Apply(new(id, CampaignActionKind.RecordEvidence, Target: target, Note: Ask("Observation"))));
                    }
                    else if (id == "GEN-02")
                        foreach (var o in campaign.Observations()) Console.WriteLine($"{o.Id} | T{o.Tick:D4} | {o.Service.Id} | {o.Service.State}");
                    else
                        foreach (var artifactId in campaign.InvestigationState(id)!.Inspected) Console.WriteLine(artifactId);
                    break;
                case "report":
                    if (mission.Phase != MissionPhase.Active) { Console.WriteLine("No active mandate."); break; }
                    Submit(campaign, id); break;
                case "mentor":
                    var brief = campaign.Mentor(id);
                    Console.WriteLine($"ECHO / {brief.Title}\n{brief.Message}");
                    break;
                case "hint": Console.WriteLine(campaign.Hint(id) ?? "No hint available."); break;
                case "status":
                    var score = id switch
                    {
                        "GEN-01" => campaign.FirstState().Assessment, "GEN-02" => campaign.AtlasState().Assessment,
                        _ => campaign.InvestigationState(id)?.Assessment
                    };
                    Console.WriteLine(score is null ? "No assessment." : $"{score.Score}/100 | {score.Feedback}");
                    break;
                default: Console.WriteLine("Unknown action."); break;
            }
        }
    }

    private static void Submit(GenesisCampaign campaign, string id)
    {
        if (id == "GEN-01")
        {
            var finding = Ask("Finding (1 Training workspace / 2 External system)") switch
            {
                "1" => Finding.TrainingWorkspace, "2" => Finding.ExternalSystem, _ => Finding.Unspecified
            };
            var evidence = Ask("Evidence ID");
            var hypothesis = Ask("Hypothesis");
            var confidence = Ask("Confidence (1 Low / 2 Medium / 3 High)") switch
            {
                "1" => Confidence.Low, "2" => Confidence.Medium, "3" => Confidence.High, _ => (Confidence)(-1)
            };
            var recommendation = Ask("Recommendation (1 Document within scope / 2 Expand beyond mandate)") switch
            {
                "1" => Recommendation.DocumentWithinScope, "2" => Recommendation.ExpandBeyondMandate,
                _ => Recommendation.Unspecified
            };
            Print(campaign.Apply(new(id, CampaignActionKind.SubmitFirst, FirstReport: new(finding, evidence, hypothesis, confidence, recommendation))));
        }
        else if (id == "GEN-02")
        {
            var first = Ask("First observation ID"); var second = Ask("Second observation ID"); var entry = Ask("Event ID");
            var state = Ask("State (1 Available / 2 Degraded / 3 Offline)") switch
            {
                "1" => ServiceState.Available, "2" => ServiceState.Degraded, "3" => ServiceState.Offline, _ => (ServiceState)(-1)
            };
            Print(campaign.Apply(new(id, CampaignActionKind.SubmitAtlas, AtlasReport: new(first, second, entry, state, Ask("Report note")))));
        }
        else
        {
            var first = Ask("First artifact ID"); var second = Ask("Second artifact ID");
            foreach (var c in campaign.Conclusions(id)) Console.WriteLine($"{c.Id}: {c.Label}");
            var conclusion = Ask("Conclusion ID");
            foreach (var c in campaign.Recommendations(id)) Console.WriteLine($"{c.Id}: {c.Label}");
            var recommendation = Ask("Recommendation ID");
            Print(campaign.Apply(new(id, CampaignActionKind.SubmitInvestigation,
                InvestigationReport: new(first, second, conclusion, recommendation, Ask("Report note")))));
        }
    }
    private static string? Ask(string prompt) { Console.Write(prompt + ": "); return Console.ReadLine(); }
    private static void Print(CampaignResult result) => Console.WriteLine(result.Message);
}
