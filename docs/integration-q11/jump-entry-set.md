# Q11 — composed ground entry set + authored jump lifecycle

Parent: `99fa429ef4cf85e83e9c20249ed606224d313540`. This composes the
already validated Q8 2–4 exact-button owned entries with Q10's narrow
authored 40 → selected common 50 → authored 52 → selected common 0 in one
new opt-in dialect, `controlled-standing-authored-jump-set-v1`.
It is not a complete character compiler or an automatic roster admission.

The previous alternative hosts remain precisely as before. The new scope
uses the same canonical distinct entry set and strict source-state
inventory as the individual contracts; no extra controller, shared target
library, ambiguous button, extra state, uncovered velocity expression or
unsupported return is admitted. The single-entry authored-jump scope still
rejects multi-action packages; the new scope deliberately rejects a one-action
package. Runtime parsing composes both existing field schemas and validates
the same source clocks, entry ownership, exact command and AIR inventory.
No other BattleSimulation or snapshot format change is needed.

## Cloud-only verification

Red: importer rejected the unknown domain, real runtime loader rejected
the new fields. Green:

* 21 focused Python tests, including three new composition tests with
  2/3/4 entry counts for both original actors, malformed mixed sources and
  archive-gap revocation. 96 older fixture JSON documents byte-identical
  against Q10 (32 root, 32 entry-set, 16 flight, 16 authored jump).
* Six original synthetic ZIP variants (two distinct roles, each with
  2/3/4 commands). Actual BattleSimulation: 24 matches covering seats,
  roster order and near/far, 4,320 Step / 4,320 serialized restores,
  144 owned command starts and returns, 72 confirmed hits with each
  action's distinct damage, 24 preparations (84 ticks), 24 flights
  (528 ticks), 24 landings/returns, 936 attempts at locked input
  (during attacks/prep/flight/landing), ten invalid definitions and two
  invalid prep checkpoint rejects. Each command is exercised once before
  and once after the jump. No locked input steals a return.
* Actual two simultaneous-active matches with different 2/4-entry roles:
  200 Step / 200 serialized restores, four jump returns, four subsequent
  independent entry actions, 38 overlapping flight ticks. Each library
  keeps its own state and flight clock.
* Older actual checks: RootCheck 464/464; SetCheck 480+800/1280;
  AirCheck 720/720; JumpCheck 720/720.
* Existing CS8602 warning unchanged. No full Core / O2 / Godot / native
  Ikemen execution, no private five-package access. Whole original
  package closure remains 0/5, and no formal role or main is changed.

The existing Up entry is still host-owned, not a generalized native CMD
scheduler. State 40 in this dialect is still an authored literal vertical
departure, not the original external ZSS State 40; dynamic direction/constant
selection, other actions and incoming-hit/pause parity require separate
proof. Concurrency probe excludes collisions. No original package, asset,
binary or generated ZIP is committed.

```sh
export Q8_IKEMEN=/path/to/pinned-ikemen
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -v
python3 -B tools/Q8/jump_set_archive.py --out /tmp/q11-jump-set --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/JumpSetCheck/JumpSetCheck.csproj -c Release -- /tmp/q11-jump-set
```

Use Q9's public pinned three engine inputs; the legacy generator and
four legacy check projects can be rerun on their prior fixtures.
