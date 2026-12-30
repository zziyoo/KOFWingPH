# Q275: original Terry physical contact with shared borrowed body

Source-only verification boundary. The original authorized Terry archive is used on both independent player seats. The pinned native engine runs original palette 7 Grant selection, weak Power Charge and both physical follow-ups. No direct command, state, hit or settlement injection. The original engine resolves a real 1552 HitDef and transfers the receiver to the issuer's 5620 -> 5621 -> 5622 chain.

## Reproduce (private files only)

Use the original Terry ZIP with SHA-256 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698` and the previously pinned Q74 engine inventory. Run from the repository root:

- `PYTHONPATH=tools/importer:tools/Q272:tools/Q273 Q275_ARCHIVES=<private archive directory> Q275_ENGINE=<pinned engine> python -m unittest discover -s tools/Q275 -p 'test_*.py'`.
- Use `tools/Q275/native_terry.py --engine <pinned engine> --archive <Terry ZIP> --out <private build directory>`. Build the generated instrumented native test using the Q271 headless build setup; name its executable `Q275Native.test`.
- Use `tools/Q275/native_check.py --build <private build> --out <private evidence directory> --seat 0 --gap 50` and repeat for seat 1. Pass `--tape <private input.txt>` for frozen physical replay; compare all Q80 rows, not wall-clock log text. The originally observed contact was at frame 373 of 525 for each seat.
- Generate the mirror body with Q273/generate.py: use the same authorized archive and hash for issuer and receiver, entry 5620; use private output. Generate contact binding with Q272 corpus.load and Q275 contact_binding.contact_binding(bank, bank, 1552, 5620), serialized with corpus.canonical.
- Build `dotnet build tools/Q275/ContactCheck -c Release`. Run the resulting executable with private binding JSON, private body JSON, followed by one native log for each exploratory and frozen seat. The binding and body digests are independently authenticated; neither observed trajectory nor native output is used as gameplay.

## Observed results

Two physical input tapes, each 525 frames; both replayed in the same independently compiled native test, all normalized per-seat rows identical to the original capture. Each actual contact observes a single 74 point payment on the following tick, attacker pause 11, receiver active clock with 13 hitshake ticks, and source-derived signed hit velocity. All four logs plus two fresh gap-50 reruns pass shared body verification: 420 ticks and independent serialized restores, exact binary32 motion, receiver/issuer state and animation ownership, authored state progression and protection, final SelfState into 5120. Compiler binding tests 2/2, prior independent controlled mirror body 12 paths/648 ticks. The contact binding's SHA-256 is `5d9ea3e20d9666a416ee9d8d95613a0c9a4c605b490bf65529d83465679b7295`; body SHA-256 `55268b99c8c5bfb85154bc4bc3948e66419d6cd79c4853095b10b38972941d77`.

A wider initial gap-100 native case also completes a real hit (77 damage, 63 borrowed global frames), but the isolated body comparison rejects the first binary32 motion mismatch at global tick 375. This remains an open geometry/host dependency and is not admitted; the gap-50 result must not be generalized.

The body executor starts at the actual observed receiver contact pose and derives hit velocity and receiver pause from the independently compiled source binding. The attack input/HitDef admission, payment and recipient common wake are observed in native, not independently executed by the new Core host here. No whole-character admission, no full rollback or gameplay parity claim. This is the second independently witnessed original physical custom-state route after Zero, not a second complete character. No raw private archives, generated products, sprites, audio or logs are published. No main merge.
