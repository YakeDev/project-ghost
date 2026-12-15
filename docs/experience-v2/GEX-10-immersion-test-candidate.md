# GEX-10 — SIGNAL immersion and local test candidate
2026-12-15

Implemented in native Godot source: a skippable interactive opening screen for The Invisible War / Genesis, with an original emblem, a brief fade, French/English text and explicit entry to HQ. Headless startup bypasses the screen. It does not imply network access, booting a real OS, or verified security checks. The underlying navigation is hidden while the introduction is shown.

Four short original synthesized audio cues are available, including success, warning and communication feedback; audio is opt-in (off by default), playback uses the local audio player, and no external media is fetched. Settings expose sound, reduced motion and replay introduction. Sound, motion, language, font size and terminal theme are saved in a separate local signal-preferences.cfg. Compact layout remains session-only. The preferences file is separate from both campaign save locations.

The workstation hides the redundant taskbar to reserve vertical space for terminal output. The terminal now displays actual mission counters (sources/evidence, virtual clock/hosts/observations/logs, or inspected artifacts). No host CPU/network monitoring and no fabricated telemetry.

## Test candidate
Use the SIGNAL branch, not the older Genesis branch. No merge or CI. On Windows, close Godot, check git status --short, fetch origin, switch to design/ghost-experience-v2 (create local tracking branch only if absent), pull --ff-only. Run dotnet build Ghost.slnx; dotnet run --project tests/Ghost.Core.Checks --no-build; dotnet build prototypes/Ghost.Desktop/Ghost.Desktop.csproj. Open the existing project.godot with Godot .NET 4.8, F5. Do not continue on a failed build. 257 prior core checks are written; none executed here. Local SDK and Godot unavailable in this environment. No new automated tests for the audiovisual changes.

Verify introduction, keyboard focus, reduced-motion and audio settings after restart, sound off by default, five mandates, terminal telemetry, optional contract progression, import and SIGNAL save/load, and window sizing (especially 916x600 and 1280x720). Run a fresh campaign for the first user-experience test. Preserve original Genesis save; old executable cannot replay SIGNAL contract actions. No final release/installer, Android test, or performance certification.

Further work: richer actual scenario mechanics, autonomous world (still deterministic), specialist gameplay, original soundtrack/ambient effects, refined animation, full localization and accessibility validation. No spoilers.
