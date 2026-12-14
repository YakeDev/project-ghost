# GHOST-P03-T05/T06 — Virtual World Lab v0.1
2026-12-14 | Experimental source; build and device verification pending.

## T05 — Virtual filesystem and identity
Read-only in-memory tree, thirteen nodes, one operator identity and group membership. POSIX-like owner/group/other read bits and directory traversal bits; canonical logical navigation including dot and parent, root remains virtual. No host filesystem APIs, writes, symlinks, elevation, real identity lookup, shell evaluation or network. Closed command subset: pwd, whoami, ls, cd, cat, literal grep and help. Simplifications: ASCII virtual paths, one identity, no quoting/options, grep no-match is successful with empty output, listing requires read and traversal. This is not Linux itself or a complete POSIX implementation. Existing GEN-01 interpreter remains unchanged for checkpoint compatibility; future integration requires versioned rules and tests.

## T06 — Network and services
Three visible fictional hosts, two visible logical links and three visible catalog services. Inventory, topology and service state projections apply the same mandate scope; out-of-scope nodes are not projected. Documentation-range IPv4 values are labels only. No sockets, discovery, connections, packet simulation or dynamic service transitions. Hosts and services are fixtures; not an operational network.

## Local usage
After cloning the private repository and checking out feat/p03-genesis-core:
```powershell
dotnet build Ghost.slnx
dotnet run --project tests/Ghost.Core.Checks --no-build
dotnet run --project prototypes/Ghost.Console --no-build -- --world
```
Use :exit to leave world mode. Existing --genesis mode remains separate. All values are synthetic.

## Verification
25 new written checks, total 101 including 76 previous checks. Tests cover owner/group/other reads, directory traversal, denied paths, cwd invariants, literal matching, bounded commands and scoped network views. No .NET execution or build evidence; no hosted CI requested. No claim of measured fidelity or runtime isolation. The lab is independent of mission progress and is not persisted. Next: connect scenario-specific world data to mission rules, versioned persistence and graphical workspace after technical gate evidence. Do not merge or release without validation.
