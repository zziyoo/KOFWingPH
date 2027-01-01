# Q399 — exact-ID delayed foreign launch and landing

An authored normal HitDef can leave a ground receiver in its pending common
hit entry, then transfer the exact target to a foreign shake state before that
receiver runs. The admitted additional shape is a three-controller airborne
H/N entry (zero velocity, source ChangeAnim2, then ChangeState when
GetHitVar(hitshaketime) reaches zero) and an authored airborne successor with
entry animation and negative vertical impulse. TargetState keeps its exact
native hit ID and ordered receiver checks.

The pinned native engine copies the fall group independently from the
ground/air fall flag. A non-falling ground hit with negative vertical
velocity and a proved matching delayed launch now retains those fields without
fabricating a fall flag, fall-time advance, juggle debit or second payment.
A borrowed floor exit may also include an authored AnimElem lower bound; the
actual foreign AIR clock must satisfy it, and the subsequent executed
SelfState and receiver floor reset are verified. Existing ground/air guard
policy is unchanged.

The targeted checker exercises actual role-2 light/heavy command input against
role 3 in both seats and at two spacings; light's far route whiffs and heavy's
far route hits only with its fourth authored contact. It asserts exact hit ID
order, original nonfall launch receipt, authored receiver states, recovery,
and rollback on every frame. No native window or rendered audiovisual parity
is asserted.

Build private banks from the Q376/Q380 pipeline. Run:
```
dotnet run --project tools/Q399/Check -c Release -- <private-data> --role 2 --motion '~F,DF,D,DB,B,a' --both --strict --q399
dotnet run --project tools/Q399/Check -c Release -- <private-data> --role 2 --motion '~F,DF,D,DB,B,b' --both --strict --q399
```
