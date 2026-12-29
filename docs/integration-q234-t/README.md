# Q234-T: first due dual-root bank and settlement continuity

Parent: `c4bbb335eede79e539180251e600bcdfafa5b543` (Q232).

This opt-in proof connects the first due update after a real source crouching-normal contact, rather than substituting a fresh bank and seed from the observation. It does not change production battle defaults, character visibility, or assets, and does not establish whole-character import.

## Domain and provenance

The Q230 authority returns the final computed banks, known-slot masks, and globally ordered RNG seed at each actual source contact. Q232's linked approach/exchange supplies the exact first due tick, genuine geometry-derived pending contact, target identity, active attack cursor, prior economy, and receiver admission receipt. The receiver admission is independently calculated from the source HitDef and pending payment; the actual exchange must produce the same receipt and settle once. Attacker-first scheduling is checked for both seat orientations in two independent native captures.

- Source negative `-3` and `-2` execute in authored order, respecting `ignorehitpause` for the frozen attacker. The receiver runs its normal negative controllers and three source RNG draws. Actual target count, contact/guard/hit age, hit pause, pending damage, and own/peer hit X velocity derive from the linked contact, not a future observed bank.
- Late `-1` bank writes are evaluated with the same source. The detector no-copy condition, physical command names on the due tick, previous state, receiver's previous animation time and admitted neutral velocity remain explicit exterior facts. Helper 99999 recovery queries are not owned; the source `-2` sites 36/37 leave receiver `var(4)` uncertain and the bounded literal late `var(3)` writes at sites 47/50/54 may remain uncertain on guard, with those slots masked rather than replaced by a future observation. Other unknown mutable late guards are rejected.
- Native tracing does not emit a separate controller event for every unconditional source row (e.g. a folded `varrandom` site can have its actual RNG event without a controller event). All reported controller sites must be computed definite or possible sites, and all definite conditional sites must be present. Independent exact known bank and RNG comparisons include the folded rows. Prior unresolved slots remain explicitly masked.
- The actual first due attack body receives the derived bank and seed. The first receiver shake body receives the derived bank fields and seed; its previously exterior adapter used a dummy `seed=1` while the shake body did not consume RNG. The real derived first due seed is verified against the native positive entry; the shake selector actually uses `var(1)`, now computed at the first receiver due root. The positive receiver admission/payment and full later receiver timeline are verified by the existing Q232 gate. Subsequent negative roots, RNG, helper bodies, and unproved slot dependencies remain exterior. There is no claim of arbitrary active hurt-root scheduler, second collision, or whole BattleSimulation closure.

## Reproduce

Use the same authorized private archives, pinned products and Q232's 51 arguments, in the documented original order. The two raw native capture sets are in the Q198 contact proof directory; the exact input exchange projection is Q232's sixth argument (Q198/Q200 combined entry product, SHA-256 `c517ae8f342ae1136c8e80fa6a16bc05dfc5c62884802411ae8fa91c69daad2f`). Generate the first due oracle:

```sh
python tools/Q234/native_due_cases.py /path/to/Q198-native-contact /path/to/exchange-projection.json /path/to/new-due.json
```

Expected due projection SHA-256 `a10a63b72021cddd375b84a687fe298b0fd5f531f11d841d274389c1d8ef0e23`. The product is only an oracle plus the declared exterior fields, not a source bank or RNG after the first contact. It and the private original archives are not part of this public branch.

Run `dotnet run --project tools/Q232/LinkedCheck --` with the original 51 arguments followed by the generated due projection as argument 52. Run the original 51-argument command independently as the Q232 regression.

## Recorded acceptance

- Authentic red: the old grounded precontact admission rejected the first frozen attacker root, before any Q234 implementation. During development the full native gate also caught the distinction between folded/observable controller sites, the old adapter's dummy receiver seed, and the helper-dependent masks; all were corrected with source-based checks, not a replacement native bank.
- Final due gate: 48 actual root evaluations/restores across 24 true settlements, 72 ordered source RNG draws, 16,505 checks, 240 malformed admissions refused, 48 changed-seed mutations and 24 altered peer-hit-velocity mutations distinguished. Twelve guard receiver roots have an explicit helper-dependent late bank mask. All computed known root integers, float bits, seed transitions, source controller receipts, positive-entry banks and actual host admissions agree with the pinned native observations. Actual first due attacker banks now enter the real exchange in 24 additional ticks; 678 subsequent attacker inputs remain exterior.
- Complete integrated host: 1,290 joint ticks/restores, 1,048 attacker ticks, 908 receiver ticks, 666 concurrent; 24 genuine collision/payment pairs, 32 attack returns and 8 whiff returns; 86,331 exchange comparisons and 240 legacy refusals. Source input/ledger proof retains 346 precontact body inputs, 66 HitDef arms, 338 ledger comparisons and 28 authored empty-attribute clears.
- Q230 unchanged numeric authority gate: 1,908 root steps/restores, 5,724 RNG draws, 110,396 integer and 76,320 float derived findings, 624,633 checks. Detector 1,856 dual ticks/restores and 76,207 checks; earlier Q226 bank/prefix, Q220 opening, Q218 approach and Q216 receiver comparisons pass within the combined run.
- Build uses the existing .NET 8 SDK and retains the historical CS8602 warning in `BattleSimulation.SourceObjects.cs`. Broader full production test suite and native full-character runtime are not claimed.
- Independent restored 51-argument Q232 gate ran to exit 0: 84,981 exchange comparisons, 240 refusals, 1,290 joint restores, 346 owned precontact inputs and 702 exterior postcontact inputs, with every previous numerical gate unchanged.
