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

## Verification
- 317 xUnit cases pass (257 legacy checks + 60 new): parser refusals, every filter, permissions inside pipelines, and for six seeds an automated player that solves OP-01 using only shell commands.
- Godot client compiles. Not yet wired into the Godot workspace.

## Next
1. Wire operations into the SIGNAL workspace (mission board entry, terminal, objective panel).
2. Mentor port: rule-based by default, optional AI provider, never authoritative on scoring.
3. Move scenario text to validated JSON packs; more operations (web logs, privilege escalation, phishing triage, blue/red variants).
