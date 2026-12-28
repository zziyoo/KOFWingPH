# Q144 — C# actor order, source detector and physical command bridge

Exact parent Q143: `d30249ef97fd3e8f7981b7786462202d5bb335f7`.
This candidate adds an **opt-in executable C# BattleCore subhost**. Main,
role visibility, assets and the five whole-package final links (0/5)
remain unchanged. It is not yet a complete Terry98 fighter.

## Production code

* `SourceOrderedActorQueue` separates runtime actor ID, source Helper ID,
  physical helper slot and immediate parent. Native runfirst/runlast
  priority, attacking/root/helper priority, ID tie order, dynamic append
  during the action pass, owner-wide live count, marked-versus-physically-
  freed slots and reverse prune all execute in the new C# queue.
  A transactional Execute callback uses the actual computed actor order,
  including new helpers. Exceptions roll back the queue domain (not other
  domains owned by a caller). Immutable actor records and explicit owner
  program/seat/clock/capacity/order/parent/slot checkpoint validation keep
  this new state separate from every historical BattleCheckpoint schema.
  A source detector body must run exactly once in the admitted tick domain.
* `SourceOrderedDetectorProgram` consumes the Q143 private source compiler
  product, checks the reviewed detector and command SHA-256, public native
  source pins and actual source site/body structure. It evaluates native
  trigger groups, short-circuit predicates and actual local/root/owner
  reads, does not replay an observed outcome. Site86 reads caller var59
  and live owner count; site95 reads the live detector and writes root
  var59; early accepted State200 exits before these sites, and only site95
  ignores hitpause. A new detector enters at I, then commits A after its
  negative pass. State30000's seven actual controllers emit ordered
  source requests, bank changes and its own mark. Invisible, HitBy and
  AttackDist are logical requests, not an independently installed visual
  or collision object.
* `SourceOrderedDetectorCommandClock` compiles the actual 33 one-step
  definitions for 13 names from the source CMD (including eleven AI and
  eleven /command variants). It checks native CMD pin, identity remap,
  defaults and exact variant membership; reuses the existing C# native
  button/dollar-cardinal clock, including c/z/start; /command is a local
  normalized identifier only. Sample state is bound to source product,
  owner seat and sample count; queue refuses foreign/stale input.
  It takes post-device/facing direction levels, not raw device or SOCD
  policy, and the admitted physical sampling gate is unpaused normal
  sampling. Other actor ownership/buffer-sharing and pause scheduling
  remain the enclosing host's responsibility.

Initial reviewed program SHA-256:
`85adfd537e0ddcaa002fc29ddac20d4ce37cc6384a6ad90c4ca7166356a6c0fe`.
Command SHA-256:
`16bd6ada2851c79eb8434b4196d2926f6e91c604de602cab3f96b567cf8385c5`.
A merely re-hashed but modified valid source guard previously slipped
through shape validation (red acceptance reproduced). It now rejects;
new source slices require an independently reviewed compiler/native pin.

## Actual native differential

Eight Q143 real native matches are the unchanged external observations.
The C# test adapter supplies only other actors' body requests and clocks,
unrelated MoveType/priority, actual native named command truth, earlier
state transfer and hitpause observations. It does **not** supply detector
birth outcomes, slot, identity, parent, counts, mark, or order to the
production implementation. It compares those quantities and the complete
queue afterward; it uses the same production Execute path under restore.
No trace reader in Core. All totals match the original Q143 oracle.

| Check | Count |
|---|---:|
| Dual-seat two palette/idle/start native scenes | 8 |
| C# frames / full boundary restore and recompute | 3,360 / 3,360 |
| Actual native action invocation order | 32,426 |
| Actual detector body visits | 3,364 |
| Source negative-pass receipts | 12,788 |
| Owner count queries | 16,096 |
| Detector births / marks | 1,668 / 1,664 |
| Same-tick transient births / marks (subset) | 1,660 |
| Other-body allocation requests / all physical prunes | 68 / 1,672 |

The independent no-trace C# two-owner fixture performs 52 actor
invocations, ten detector births/marks and four physical capacity denials.
Priority flag conflict/order, transactional error restore, duplicate
slots, stale/foreign owner, illegal detector spawns, source pin
tampering and incomplete tick reject. Fourteen scoped queue/program
refusals pass.

Separately, the Q135 actual native Go input kernel was re-executed from
the pinned official source. Four physical paths (two mirrored paths
and two extended mirrored paths) cover original A/B/C/X/Y/Z/Start,
cardinal, diagonal/conflicting levels, press/hold/release and variants.
**476/476 named command samples match the C# bridge and 476/476 state
restore/repeats**, raw private fixture SHA-256
`7c9718f6445dcf6b5b7dc279377c5c1393f2ad9552589f14e9210dba53265d58`.
A separate physical-input-driven C# queue creates the detector, physically
presses A, copies root var59 on the same tick and retires it next tick:
three detector bodies. The foreign seat and stale input clock both
reject with atomic queue restore. No detector-output trajectory is used
as runtime behavior. Q135 previous 202 native command frames and 17,776
controller visits remain identical.

## Historical compatibility

Exact parent 339 C# source files recovered by Git blob identity, built
separately without these new classes. Same default `BattleSimulation`
fixture on parent and candidate: 1,920 steps plus complete checkpoint
restore/recompute, byte-identical state/event/request digest
`C8B0758A6A47E3880E6E13DFA0BA0978EEEF577668BB1A32E05C922D9B8CE4A4`.

Q124 actual CloneZero root birth, motion and original local Terry products
regenerated privately from the exact archives. Parent and candidate each
run original BirthCheck with the Q142 actual native oracle:
668 real Core steps/restores, four hits, four AI boundary refusals,
66 rejects, four Terry palette/isolated-motion cases; native 2,104
CloneZero and 2,880 Terry idle opening samples reused from Q142. This
does not claim Terry's actual opening is in BattleSimulation.
Both Release builds report only existing CS8602 at SourceObjects.cs:152.
The full Core and Godot suites are not rerun in this sparse cloud checkout.

The existing `BattleSimulation.StepNativeOpening` still explicitly
rejects active object births; the current host's other root/controller,
Reserve/menu/command/ADV/EX bodies aren't composed into its authoritative
state yet. The next scope is composing those source actors and shared RNG,
using this executable queue and exact physical CMD/clock interface,
then authoritatively wiring the BattleSimulation native opening and real
first Ctrl. Do not bypass the current host fence or declare a complete role.

## Re-run

From the checkout, using private authorized source archives and exact
Q142/Q143 pinned engine, Go toolchain and observed directory:
```sh
python tools/Q144/products.py /private/archives/terry.zip /private/engine /private/products
python tools/Q144/native_inputs.py /private/archives/terry.zip /private/products/command.json /private/engine /path/to/go /private/detector-input.json
dotnet run --project tools/Q144/QueueCheck -c Release -- /private/products/detector.json /private/products/command.json /private/q143-native /private/detector-input.json
dotnet run --project tools/Q144/LegacyCheck -c Release
```
Run LegacyCheck unchanged on the exact parent and candidate for the byte
gate. Q124 generation/reproduction follows its own report. Raw observations,
generated products, original archives and binaries stay private.
