# Q397C — native same-tick super effect Helper

Terry's state 3000/3010 pays its own meter and creates an authored DM
Helper (state 7000) on the SuperPause request tick. The legacy helper's
explicit size.xscale/size.yscale are accepted only as literal unit
overrides and only with verified unit parent dimensions, preserving the
native collision/body scale. Arbitrary scale overrides remain refused.

Pinned engine Explod positioning converts legacy BACK to the appropriate
screen edge according to the creator's facing, sets the effect facing to
that creator and does not bind to a fighter's world position. This
candidate admits only a positive helper BACK at zero offset and one-tick
bind time, with the original effect identity and native facing retained.
Anonymous positive helper P1 effects with one-tick bind are permitted as
unaddressable instances. Root multiframe bind correction does not
reinterpret these as root-owned effects. The helper BACK RemoveOnGetHit
flag is parent-specific; its root being hit cannot remove it, and
unsupported competing helper projectile contact is refused rather than
silently clearing the wrong effect. No renderer parity is claimed.

During the stopped world a moving key-controlled source helper may also allocate a real positive-budget command-helper child; the child runs after its already-processed live parent, not before the root. Other newborn forms remain refused. Both initial normal root scan and moving-owner SuperPause carry the
original helper's global assertions and sound receipts with source
instance/native identity. This does not claim actual audio playback or
renderer changes. Helper budget and the original effect age clock are
independent of one another. The candidate remains neutral and no-contact
during the super-stop phase; aerial guarding is not introduced.

Run against rebuilt private Q376/Q380 banks:
```
dotnet run --project tools/Q397C/Check -- <private-data>
PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p 'test_q397*.py'
```

The targeted test binds the source meter spend, creator ownership, 28
world ticks, DM lifetime, source effects and sound receipts, and
checkpoint/receipt replay. Full super attack, damage and recovery remain
a later gate.
