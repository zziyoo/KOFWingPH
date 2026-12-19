# R19-F10 — Helper pause clocks: pinned reference evidence

**Scope:** character-like MUGEN `Helper` instances in **Ikemen GO commit
`5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`**. Not a statement about every
MUGEN version, Explod, Projectile, or NewKOF MAX. No original fighter data is
published. F9 Windows results are not a result of this experiment.

## Evidence identity and reproduction

The authorized reference checkout was checked against its actual Git tree,
not just a working-tree line number. The microprobe uses `git show COMMIT:path`
and refuses mismatching blobs:

| Path | Git blob |
| --- | --- |
| src/char.go | `82c17cfd35a9a404979b97f0aa708b10a441e837` |
| src/bytecode.go | `f8e6981c11a59f191220192473ba185c3e5bb9f1` |
| src/system.go | `3d1adce48d8ad64babb590fe865af41966612029` |

From this repo, with that public reference commit available and Go on PATH:
`python3 tools/R19F/reference_helper_clock.py /path/to/Ikemen-GO`.
Use `--go /path/to/go` if needed. **Cloud Linux, Go 1.27.0: 23/23**
assertions. Original test vectors run selected, unmodified Go conditional and
assignment blocks compiled into a small native harness, with synthetic inputs
and stubs for irrelevant systems. This is stronger than reimplementing the
arithmetic in a different language, but is **not a full match, controller
bytecode playback, Windows, or Vulkan test**. The command never opens an
original character archive and does not need network access.

The independent, read-in-place check of the previously authorized archive
matched SHA-256 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`;
`Terry-2-3.cns` member SHA-256
`90b83cdacd33a3800a825ee42bdbd6502b7989f4dec358126587edeb4495fdc4`.
Both audited creation sites (40000/99999) configure **2147483647 for each of
the ordinary and super budgets**. One has independent command input disabled,
the other enabled. These are finite budgets; neither value means infinity.
Clock-field representability alone proves neither body closure nor a port.

## Clock semantics

- [Helper parameter application](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L6220-L6223)
  directly takes the signed integer evaluation. A new or reused helper starts
  with independent zeroed fields ([Char.init](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L3829-L3855)).
- [Action gate](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12215-L12236)
  uses equals-zero, not nonpositive; [own-hitstop guard](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12282-L12290)
  encloses the [positive-only decrement](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12330-L12337).
  Thus 0 freezes an initialized helper, 1 grants this last tick, and a
  negative signed budget is inexhaustible **on this path in the absence of
  another writer**. The probe checks −1, −2, Int32.MinValue and the finite
  Int32.MaxValue decrement to 2147483646. Do not substitute semantics from
  the separate projectile/explod handlers.
- Budgets belong to the instance, not the input profile, seat or source ID.
  Another character starting a new pause does not refill existing helpers.
  Spending is suspended, not rewound, between episodes. Super wins when both
  types are active; ordinary allowance is preserved, even if the super budget
  is already exhausted. [System.action](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L2871-L2902)
  steps the old higher-priority timer, then applies buffered timers, then
  executes characters. A pause requested by a controller takes effect in a
  subsequent character pass, not by retroactively rewinding this tick.
- [Helper construction](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L7170-L7225)
  and [helperInit](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L7254-L7264):
  a newly added helper gets a preparation on the creator's tick. The
  [growing action list](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L14003-L14026)
  visits it afterward; a finite applicable budget is charged on that tick.
  Even a zero-budget helper gets its initial action preparation because its
  command structure is still nil. [Char.tick](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L13034-L13046)
  binds shared commands or initializes its independent buffer later.
  There is no second independent input sample on the birth tick.

## Separate operations, not one boolean

| Operation | Verified reference boundary |
| --- | --- |
| Physical commands | `CharList.commandUpdate` (char.go 13881–13940) runs before character preparation. Initialized independent command lists poll even when the action is not entitled. End-of-pause command buffering and own-hitstop buffering are separate from polling. Keyctrl-off helpers may share the root command list; no per-helper duplicate poll. |
| Controllers and state time | `actionRun` (12434–12470, 12495–12531) gates regular state execution on the global pause gate. During separately permitted own hitstop, `StateBlock.Run` (bytecode.go 5059–5074) still skips controllers lacking the applicable hitpause exemption. Controller visitation does **not** imply a state-time tick. Ikemen negative state −4 and post-state +1 are separate execution families, not a generic exemption for current-state controllers. |
| Animation and physics | Ordinary position, facing, state time in char.go 12509–12530 need global entitlement and no own hitstop. Animation has its own gates, including AnimateHitPause/AnimFreeze (12993–12999). Frozen physics does not accrue future displacement. |
| Own versus owner hitstop | `Char.hitPause` tests **that instance's** hitPauseTime (9530–9532). Own hitstop prevents spending its move budget, not the owner's/allies' budgets. Its own hitstop counter only decreases outside an effective global pause (13150–13153). |
| Contact | Player collision is its own pass (14936–14951), not the controller/update loop. Active attack eligibility is maintained during hitpause (12919–12922). HitDef, collision and target/contact guards (14059–14088; 14156–14180) still apply; a frozen state clock does not mean either automatic contact or blanket immunity. Preserve NewKOF contact-epoch dedup. The isolated clock microprobe does not play a collision. |
| Lifecycle | Constructor eligibility is governed by the invoking controller and execution phase. Active helper list expands during the pass. Destruction marks and later prune (7140–7167; 14035–14046) are separate; do not use the input-model flag to decide either creation or cleanup. |
| Other writers | The object that **itself issues** Pause/SuperPause can overwrite its own movement allowance (9404–9439). A hit getter during a global pause may be granted hitshake movement time (11886–11891); MoveType=H outside both pauses can clear the remaining budgets (12875–12885). Calling a negative initialization budget “inexhaustible” does not immunize it against such explicit writes. These are reference boundaries, not assertions of support for importing all related controllers or target reactions. |
| NewKOF MAX | Game-specific freeze, no claim of direct equivalence to an Ikemen Pause/SuperPause. Its mapping and no-extra-contact policy must be explicit in NewKOF configuration/testing. |

Non-clock linkages referenced above are code-level observations; the 23 cases
do not individually execute input bytecode, spawning/destruction, collision,
snapshot restore, Windows, or a full commercial character. Check the separate
NewKOF runtime matrix and coverage report for those claims.
