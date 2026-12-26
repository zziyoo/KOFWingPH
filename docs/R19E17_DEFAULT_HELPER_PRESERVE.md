# R19E17 — explicit default Helper round-reset policy

Baseline: `3932bac542bde3a0f4fee75ef0e8442b1b29ec05` (E16, all three CI gates passed).
This stage intentionally isolates literal `preserve=0` in the existing E16 bounded retained-neutral domain. Nonretiring neutral programs require a separate lifetime and snapshot proof; they are not admitted here.

## Source evidence

The pinned native engine is Ikemen-GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`. The independent [round-lifecycle audit](https://github.com/zziyoo/KOFWingPH/blob/7bdcc65bbfa6cbbcce52be006f3cfe7eb1a02a05/docs/R19_HELPER_ROUND_LIFECYCLE_AUDIT.md) anchors the parameter parsing in compiler_functions.go:782–785, bytecode.go:6244–6245, default false and instance construction in char.go:7170–7225, and actual round cleanup in system.go:2367–2381,2528–2537. The original direct creator sites omit preserve. Two mirrored original fixture measurements showed omitted/explicit zero reset, while explicit one retains the actor and its consumed pause budgets. The cited audit ran 2,704 frames over four scenarios; E17 does not claim a new native runtime measurement.

The compiler admits an explicit exact literal 0 only in the fully opted-in E16 isolated direct normal inputless -2 creator. The parser rejects duplicates, nonliteral/dynamic values, other integers, and unproved scopes. Existing implicit default and explicit zero lower to identical fighter, binding, and source-object-plan documents. No new runtime field or snapshot version is introduced. The actual round-reset path from E16 is reused, not supplemented with a synthetic timer or early removal. Explicit 1 remains blocked, as do nonretiring bodies, nested creation, arbitrary phase programs, and general cross-round persistence.

## Verification

- All 276 reconstructed production files matched the exact E16 Git blobs before edits.
- Original Python fixture: explicit zero failed before production change with the creator-field gate; after the narrow change passes. Unsupported values, duplicate keys and legacy scope remain rejected.
- Focused BattleCore: E16 baseline 355/355, E17 357/357, 0 failed/skipped. Added two mirrored actual MatchSession KO/outro/reset tests compare omitted and explicit-zero serialized checkpoints through the next round. Existing E16 and E15 checkpoint/clock/phase negative tests remain green.
- Python focused compiler tests: 70/70 including 2 new tests.
- Five privately authorized sources reverified, 14 matrix rows (standard 5, ordered 5, neutral 4), all cases, totals and common gap layers exactly equal E16. Compiler digest `fe13ddcf8b4e9d2cf0b00f9836ee02363c6fbe7842fb20abcbe392e3794f1ef1`. Fully linked/runtime verified/release accepted whole-character counts remain 0. See `docs/r19-e17-five-case`.
- No Windows, native or Godot run newly performed locally. Full same-host/historical import and Godot CI remain the required post-push acceptance gates. Main, official package, roster and role-specific import branch are outside the scope.
