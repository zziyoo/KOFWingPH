# R19-F54A: native root integers and exact round retention

## Source-owned scope

The optional root-neutral v2 domain selects a bounded list of literal source
integer slots (0–59) that have actual owned root-controller references. It
does not supply values. The unified importer derives the reset boundary from
the one DEF-selected CNS `[Data]` section, rejects ambiguous/localized or
invalid policies, and records authored versus source-default provenance. An
absent `IntPersistIndex` resets all admitted slots; oversized positive values
have the same effect on this deliberately bounded subset. Float variables,
unknown owners and slots outside the proved scope do not acquire a default.
No synthetic `VarSet` is emitted.

Pinned Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`:
- [Fresh and unset root integers](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L8246-L8266) have a separate owner's map and valid absence is integer zero.
- [Reset boundary](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L2534-L2541) clears the half-open interval below the first retained index; see the [CNS setting](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L4409-L4416) and the [missing-key default](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L344-L346).

The battle snapshot already represents two seat-owned variable banks. The new
optional plan policy changes the fingerprint only for opted-in plans, and
requires the admitted keys in their runtime checkpoints. Birth materializes
known zero before any input-only opening or eligible controller tick. A
completed round holds the native-owned subset and preserves its final already
evaluated `-2` writes. It does not execute a late helper or activate a reserved
creation to manufacture a value after the round ended. The next round keeps
only slots at or above the authored boundary, and only for a stable fighter
id, root combatant id and exact *same-seat* source corpus; an identical reload
still matches, and replacing the opponent does not erase the unchanged owner.
The previous whole-roster snapshot is validated against its original plan.
A fresh match or explicit restart never borrows an old slot.

## Validation and limits

Owned source ZIPs exercise the same CLI as the importer, followed by the typed
sidecar loader and actual BattleCore/MatchSession. Tests distinguish proven
zero from unresolved ownership, canonical and padded source slot indices,
reset boundary, the timeout frame's last root assignment, reloads, changed
corpora, replaced opposing roots, rematch and snapshots. Conditional fixture
writers use the existing NewKOF test frame clock; this is not a new claim
about original GameTime across rounds. No live original character or Windows
gameplay is claimed. Original intro/parent palette-driven mode initialization
is a separate dependency; native zero alone is not proof that its mode has
already been selected.
