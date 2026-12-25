# Clone Zero native probe (R19T) provenance

This directory pins the **text-only** observation instrumentation used to collect
`docs/clone-zero-import/native-probe.json` so another machine can reproduce it
without receiving the original MUGEN package, the Ikemen-GO engine binary, or any
private asset.

## Pinned upstream source

- Repository: `https://github.com/ikemen-engine/Ikemen-GO.git`
- Commit: `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` (2026-10-14, `style: fix code style issues with gofmt`)
- The unmodified SHA-256 of the seven relevant upstream files is recorded in
  `pinned-source.json` under `pinnedSourceSha256`.
- The instrumentation is `r19t_probe.patch` (unified diff, `-p1`, applies to `src/`).
  It touches only `src/bytecode.go`, `src/char.go`, `src/input.go`, `src/system.go`
  and adds the original `src/r19t_probe.go`.

## Reproduce

1. Obtain a clean checkout of upstream commit `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`
   and verify the seven files against `pinnedSourceSha256`.
2. From the repository root:
   ```sh
   patch -p1 < /path/to/r19t_probe.patch
   ```
   (or `git apply -p1 /path/to/r19t_probe.patch`).
3. Verify the patched source hashes against `patchedSourceSha256` in
   `pinned-source.json` (`r19t_probe.go` must be
   `967f79319a4b5b6190b8149f6915e255440d07eb636dcdc500e7b0c940eacda9`).
4. Build the Ikemen-GO Win64 target with the upstream build toolchain
   (Go + CGO with SDL2 and the pinned FFmpeg libraries). The recorded scratch
   build used the existing local runtime dependencies, produced
   `Ikemen_GO.exe` SHA-256
   `64c5f0e578b9eb6bbec4d9396773c5c0111122c37b73baa9fa443f3a31929ae3`
   and was executed with the original package placed under the isolated runtime's
   `chars/clonezero/` directory (not distributed here).
5. The probe is read-only observation: it injects the scenario button schedule at
   the shared input sampling point and writes NDJSON lifecycle/frame snapshots.
   The Clone Zero evidence gate (`tools/CloneZero/native_compare.py`) checks the
   engine hash, probe source hash, original source hash, stage hash, scenario
   payload, trace digest and per-case event/var(9) timelines. `v9` is the
   instrumented `c.varGet(9).ToI()` field in `r19tBrief`; no engine decision is
   changed by this field.

No original package files, engine binaries or private assets are stored in this
repository; only the patch and hashes above.
