# R19 M2b5 — finite helper action allowance and independent command sampling

Base `7bffdee4a87f3d7da139ebe6a898422b392e79a9`. This expands M2b4's
authored neutral noncombat ordinary battle input mode; the native root
opening still rejects it.

## Evidence and bounded caller contract

Pinned public Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`:
`char.go` exact Git blob
`82c17cfd35a9a404979b97f0aa708b10a441e837`.
Static source anchor: `CharList.commandUpdate` (13861–13947) computes
`act` from the independent helper's SuperPause/Pause movetime, with Super
taking precedence. Existing independent command list sampling is not
skipped merely because act is false. Pause buffering is conditional on
!act and the relevant active pause's remaining time in its end window;
the extra credit is one. The normal/hitpause and WinMugen caller flags
are distinct. The native action movetime decrement at char.go 12331–12337
spends only positive budgets; the negative convention and overlapping
pause priority were already proved in F10. Positive MaxInt32 is finite.
We did not execute the whole native CharList caller; N audited it using
source anchors/model, and M2b1–3 executed actual native `Command.Step`
and query bodies under the supplied flags.

## Runtime

Allow explicit finite independent credits, including zero and positive
MaxInt32, without changing F10's action budget decrement or birth
semantics. No own hitpause on this neutral noncombat object. After
exhaustion, continue independent button/dollar clock sampling even though
its body cannot advance. The super end-window flag is authoritative
`RemainingFrames <= EndCommandBufferFrames` with active SuperPause;
ordinary one-tick scripted Pause uses the existing explicit
`BufferSourceCommandsThisTick` host flag. When both exist, Super rules
win. An acting helper receives no pause-end credit. Each definition's
buffer.pauseend flag continues to control its own timer. MAX remains a
distinct NewKOF host freeze, observing held levels without matching,
consuming allowance or aging buffers. A just-requested SuperPause becomes
active on the following authoritative step as established in F10.

This is the existing NewKOF host's explicit pause window mapping, NOT
general source Pause controller conversion, arbitrary timing or own
hitpause semantics. Native AI and source extra keys remain unadmitted.

## Live acceptance

Added actual sidecar→BattleSimulation tests for exhausted zero allowance
sampling inside/outside SuperPause end window; a one-frame finite actor
budget and MaxInt32 decrement; Scripted end-window and Super overlap
priority; per-variant pause-end flag (one name expires while the other
survives), thaw and mid-pause byte-identical rollback. The M2b4 assertion
that finite MaxInt32 was intentionally rejected is superseded by these
positive semantics tests; the unsupported missing creation budget still
has a negative test, and all other malformed profile/clock guards retain
their assertions. Red: three new finite budget tests rejected by the
former explicit unlimited-only gate. No test threshold or existing
historical regression expectation is weakened.

Remaining: actual native -1 root creation, source mode helper A
noncontact actor priority, live same-tick root synchronization and
State0 path; source c/z/s mappings and native AI eligibility; true
source character archive/link and Windows acceptance not performed.

## Same-host validation

Core focus **151/151**; full stable-JIT baseline **5393/5493** →
candidate **5397/5497**. Exactly four added passing test identities,
no deleted or skipped rows. All 100 historical private-fixture failures
have identical test identity, normalized error message and project stack.
No original-source or Windows acceptance claimed.
