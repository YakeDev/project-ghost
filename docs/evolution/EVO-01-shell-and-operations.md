# EVO-01 — Simulated shell and evidence-based operations
2026-12-20 | Branch feat/ghost-shell, stacked on fix/audit-corrections (PR #6)

## Why
The audit found that the terminal only knew pwd, ls, cd, cat, grep and whoami, and that missions ended in A/B/C choices.
A cyber range must make the player *find* evidence with real techniques. This increment gives the player a real-feeling shell
and a first operation where every answer is checked against generated evidence.

## Simulated shell (`src/Ghost.Core/Shell`)
- `ShellParser`: words, literal single/double quotes and `|`. Every other operator (`; & && || > < $ \` ( ) { }`) is refused with a clear message. Input ≤ 512 chars, ≤ 6 stages, ≤ 16 arguments.
- `CommandShell`: closed command registry, each stage's output piped into the next, output capped at 64 KB.
- File commands: `pwd`, `whoami`, `ls [-l]`, `cd`, `cat`, `find [path] [-name P] [-type f|d]`, all through the permission-checked virtual file system.
- Text filters: `grep [-i -v -c -n -o -E]` (regex uses .NET's non-backtracking engine with a 200 ms timeout, so no ReDoS), `head`, `tail`, `sort [-r -n -u]`, `uniq [-c]`, `wc [-l -w -c]`, `cut -f LIST [-d D]`.
- `WorldTerminal` and the campaign `OperationsShell` now run on it, so `events | grep T0003 | wc -l` works in GEN-02.
- The GEN-01 spike `VirtualTerminal` is kept as is (it is the legacy spike and its checks pin its exact outputs).

## OP-01 Night Shift (`src/Ghost.Core/Operations`)
An SSH brute force against the fictional gateway `kivu-gw`, reconstructed from `/var/log/auth.log` (about 100 to 160 lines depending on the seed).
- Generated from a seed with SplitMix64: attacker, victim account, timing, noise scanners and staff logins change every run. Same seed, same world.
- Only RFC 5737 documentation addresses and a private office range appear; all names are fictional.
- Objectives: attacker IP, compromised account, time of first successful login, number of failed attempts. The player proves them with `submit <id> <answer>`.
- Guided mode: three graded hints per objective (`hint <id>`). Expert mode: no hints, +200 bonus.
- Score: 250 per finding, −25 per wrong answer, −50 per hint.
- Checkpoint = seed + journal of submits and hints; restore replays it and rejects unknown entries.
- MITRE ATT&CK: T1110.001 Password Guessing, T1078 Valid Accounts.

Play it in text mode:
```
dotnet run --project prototypes/Ghost.Console -- --operation [--seed 2026] [--expert]
```

## Hybrid mentor (`src/Ghost.Core/Mentor`, `src/Ghost.Mentor.Claude`)
Owner decision (2026-12-20): hybrid. Offline rules by default, Claude optional.
- `IMentor` port in Core. A mentor only receives `MentorContext`: briefing, objective status, the last 8 commands (outputs capped at 1,500 chars) and the question. Never the expected answers, never write access, no authority over scoring.
- `RuleMentor` (offline, deterministic): explains commands (grep, uniq, sort, cut, pipes...) and, in Guided mode, suggests the next kind of step without giving answers. In Expert mode it only explains commands.
- `ClaudeMentor` lives in its own project so Core keeps zero network dependencies. Enabled with `GHOST_MENTOR=claude` and the player's own credentials (`ant auth login`, or `ANTHROPIC_API_KEY`). Model `claude-opus-5-5` at low effort, overridable with `GHOST_MENTOR_MODEL`. Server-side refusal fallback is on.
- `HybridMentor`: tries Claude with a 30 s timeout; any error, refusal, timeout or empty answer falls back to the rules with a short notice.
- In the text preview: `ask <question>`.

## Godot workspace
- New app **Operations** (navigation list, icon, and a card on the Mission Board). Start a Guided or Expert run; the page shows the briefing, ATT&CK techniques, objectives, score, a shell with history (Up/Down), and an "Ask Echo" box wired to the hybrid mentor.
- Runs are in memory for now (no save of operation checkpoints in the desktop yet).

## Verification
- 330 xUnit cases pass (257 legacy checks + 73 new): parser refusals, every filter, permissions inside pipelines, and for six seeds an automated player that solves OP-01 using only shell commands.
- Godot 4.8 .NET (Linux, headless): the campaign scene boots (GHOST_ALPHA_READY), and a temporary smoke hook opened Operations, ran three shell commands, and got an Echo answer inside the Godot runtime. Visual layout, fonts and resizing were not checked (no display); please check on Windows.

## Next
1. Save operation runs in the desktop; visual pass on Windows.
2. Mentor panel in the Godot workspace; a real Claude round-trip test with the owner's credentials.
3. Move scenario text to validated JSON packs; more operations (web logs, privilege escalation, phishing triage, blue/red variants).
