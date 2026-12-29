# Q169-T — link the common original-source normal body to the live host

Parent Q167 `7a89386a29db4950003b5d8fc8ebd687dc99e3a7`. Q166's
continuous second-action authoritative BattleSimulation/BattleSession host
now has a distinct opt-in source-body binding. State 200 executes the
Q167 original-source AST instead of the old specialized normal body in
this lane. The eight Q167 body states remain recognized by the isolated
interpreter; this milestone does **not** claim all eight have an
integrated live host.

* The host's actual state/time/animation, facing, source negative-one
  register bank, shared RNG, hit pause, and contact state feed the typed
  interpreter. Actual ordered RNG draws are retained for the scheduler;
  the old isolated wire result remains unchanged. The typed HitDef, sound,
  returned state and bank are used in the source-owned graph.
* Persist the per-action once cursor through snapshots and payment; clear
  it on entry/return. Pin the private compiled body product by fingerprint.
  Foreign pins, inconsistent once cursors and a legacy/linked schema mix
  are rejected. No source trace is a runtime input.
* The default host and checkpoint wire remain unchanged; the linked
  checkpoint uses an explicit Q169 discriminator. Collision, receiver,
  damage and return obligations remain the original validated Q166 host
  boundary. Selection is still state 200 only.

## Validation

The red test on the original baseline failed for a missing integrated body
marker; the new live route then passed. The same twelve original native
Q166 routes (414 frames each, six reverse contacts and six whiffs) exercise
the linked real BattleSimulation, including continuous second actions.

See [receipt.json](receipt.json). The full Core comparison uses the same
test identities and outcomes as Q166; historical missing-input failures
are explicitly retained, not counted as passes. The Q167 isolated
original-source matrix is rerun independently.

Rerun with the same private Q166 products and native logs per
[Q166](../importer-q166/README.md), adding the Q167 compiled normal-body
product (private) via `Q169_GROUND_BODY=/path/q167-compiled.json`. Remove
that variable for the legacy receipt. Run the Q167 normal-body verifier
separately on its original 18 native scenes. Private compiled products,
native logs, archives, and game assets are not published here.

No new full package closure, formal role visibility, move-selection
widening, other receiver paths, actual Windows play test or main merge.
Next: use the real original negative-one selection to extend the
integrated host to further standing normal states, including original
geometry, receiver timing, repeated contact and source returns.

The 7,076 Core test identities/outcomes match Q166 exactly: 6,935 passed,
115 historical failures, 26 skipped. The 15 historic Git-fixture
failures were retried with the sparse Git objects attached: 8 other
cases passed, 1 skipped and the same 15 failed on missing original
Git fixture blobs (different sparse lookup diagnostic). The other 100
failure messages are equal after workspace-path normalization.
The final legacy Q166 native receipt is byte-identical to its frozen
receipt, including every route checkpoint.
