# Q397B — source-owned moving SuperPause clock

Q397A admitted bounded evaluated SuperPause operands but atomically refused
the funded command. This step executes the original positive controller and
its PowerAdd, starts a separate world-clock transaction on the next tick,
and advances the owner with its actual ordered source while the neutral
peer's action, AIR and position do not advance. Both world and input clocks
continue. A normal scripted Pause is independent and old snapshots omit the
new nullable field.

Admission is intentionally limited to an authored neutral ground domain with
full owner movement (movetime=time), no pending reaction, active hit or
reversal, projectiles, nested pause, overlap/push, or borrowed state.
The default P2 defense multiplier is not applied to this neutral target;
already-hit targets and attacks during the freeze remain unsupported. The
unhittable and darken operands are retained in the source receipt; the
candidate does not claim a renderer or an invulnerability implementation
outside this no-contact domain. No aerial guard is introduced.

Existing idle helpers execute only while their own positive super budget
allows; the normal Pause budget is not consumed. Candidate Explod uses the
native age-based comparison (pinned engine char.go pauseStatus), not a
helper-style decrementing allowance. The old Explod supermove flag maps
to supermovetime -1, with explicit supermovetime taking priority. For root
positive Explod, removeongethit provenance is retained; committed
non-guarded contacts remove it, unsupported simultaneous trade refuses.
The latter removal path is not covered by this clock test. The original
NOFG/NOBG and white environment flash are represented by source-owned
visual receipts, not a rendered stage.

Eight real Kyo X/Y command routes against Rugal (both seats and two
distances) exercise state 2000, actual 1000 power debit, the 32 stopped
world ticks with moving owner, Rugal's existing source helper, authored
Explod effects and visual receipts. Every tick is checkpoint-replay checked.
This test stops at the end of the SuperPause; it is not a full super
strike, recovery, native-engine trace or window/renderer acceptance.

Private banks are compiled with the same Q376/Q380 pipeline; none are
committed. Run:
```
dotnet run --project tools/Q397B/Check -- <private-data>
PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p 'test_q397*.py'
```

Still pending: Kyo's follow-up source state/contact, Terry's genuine
same-tick DM helper, remaining funded routes, and full matrix.
