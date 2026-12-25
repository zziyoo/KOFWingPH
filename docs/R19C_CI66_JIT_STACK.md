# CI #66: preserve strict same-host failure signatures

The two BusterWhiffAnimationTests rows flagged by workflow #66 were already
failing on the pinned baseline and on d2253ac, at the same missing manifest
before battle execution. Both suites reported exactly 100 failures. With
the same test source blob bb85f57e97983395f6d2f390cf42791914407702, the
candidate stack showed the local Read function where the baseline stack
inlined it. Thus exact project-frame equality correctly rejected the pair;
this is not evidence of a changed finisher outcome.

With release .NET SDK 8.0.419 on the cloud Linux host, the same unchanged
40 parameter rows produced two project frames each with tiering enabled,
one each in three independent processes with tiering disabled. All three
fixed-mode runs matched by name, outcome, error and project frames (40/40
each). The failures remain genuine missing-input failures, not passing
battle tests. Workflow #66 retains its original red status.

Only dotnet test child environments of the same-host acceptance runner pin
the two equivalent runtime-switch spellings to zero, for both checkout
paths. The game, exports and ordinary builds are unaffected. All existing
identity, failure, message and project-stack assertions remain unchanged,
including every observed project/local-function frame. Raw TRX data remain
available; never delete an observed project frame to force a match.
Original fixed checkout vs full candidate is exercised by the ordinary CI
push; a green replacement cannot be asserted before the run finishes.
