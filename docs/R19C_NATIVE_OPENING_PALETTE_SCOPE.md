# R19-C independent native opening Explod palette proof

Base: db6a347209ba97efd4b120a4f9818212fff2c74b. This phase removes an
extraneous dependency at a specific source creator; it does **not** implement or
discard the underlying source PalFX controllers.

Pinned public native reference
5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0, char.go commitExplod
(around 7449–7472): an independent owned Explod gets a new PalFX, its own
creation controller definition, and a separate copy of only the parent's
remap; it refreshes without decrementing. It does not inherit the local
actor's current color definition. The separately reviewed D probe and ownership
anchors distinguish actual native function evidence from source-anchor model
evidence. This is a source-ownership proof, not an unperformed full-engine
visual test.

The actual native screen entry effect path invokes a new explicitly scoped
palette proof for literal ownpal=1 only. Local actor PalFX elsewhere in the
corpus is not a color input to this creator; the local effect proof therefore
does not wait on an unrelated actor tint. The original general Helper/shared
Explod gate is unchanged. Global AllPalFX, RemapPal, palette/sprite provenance,
other dynamic controls and all early/global owner restrictions remain strict.
The relevant source-site receipt is recorded separately. Local root PalFX
controllers are still individually analyzed and can block the final source
link, so this is not a path to a residual formal configuration.

## Verification
- An actual original archive with a local actor PalFX on an authored root
  action previously blocked native entry at "ownpal requires dynamic palette
  semantics". Candidate proves both native opening Explod creators and their
  independent color birth; its separately unsupported source action still
  blocks the final whole-character link. No fighter moves or usable sidecar
  are emitted in that incomplete case.
- Four new tests pass: the local proof/whole link distinction, separate
  Helper ownership still rejected, Global/Remap/shared/early source cases
  remain rejected, and a valid prior plain opening effect still emits
  both creators.
- Same cloud Python, six existing affected native/screen effect and
  helper-palette source modules: **20/20 to 24/24**, no failures or skips.
- Actual preexisting BattleCore opening screen/Explod and newly integrated
  native-entry-identity source runtime cases: **33/33** after the change.
- No external asset or original private source input was accessed. No
  PalFX runtime/renderer, complete character, Windows/Godot installation,
  formal package or roster promotion is claimed.
