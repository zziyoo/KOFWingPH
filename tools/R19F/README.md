# R19-F6 original integration fixture

The whole importer generates two root moves (181, 188), two runtime object definitions (801, 802) and literal round-start/move-entry owners. The global route state -1 and native round initializer 5901 are graph roles, not extra runnable moves or rendered object states. Both mirrors are tested, not counted as additional states.

Use `docs/R19F6_OBJECT_DEPENDENCY_LINK.md` to generate the owned neutral/combined variants. Reproduction commands (pass a fresh evidence directory; do not use the installed game):

    dotnet run --project tools/R19F/NeutralObjectReplay -- <output from objects.cns + objects.air>
    dotnet run --project tools/R19F/CombatObjectReplay -- <output from combat.cns + combat.air>
    dotnet build NewKOF.csproj
    python tools/R19F/windows_object_acceptance.py --godot <Godot 4.7.2 Mono executable> --out <fresh evidence dir>

The first run asserts 4 real root/seat cases from neutral generated files. The second asserts 12 mirrored actual MatchSession cases, 35 exact post-restore frames in each, state expiration/reset and authoritative contact/HP/hitstop. The last regenerates its fixture with the ordinary compiler CLI, runs true isolated Godot duels, writes SHA-256 for input/output assets and loaded binaries, inputs, logs, case checks, and live Windows captures. `--cloud-headless` can test actual Godot scene input and Sprite2D binding on Linux, never qualifies as the Windows/Vulkan matrix or as physical pixel measurement.

The mandatory matched roles are observed during those duels: round-start object 61/state 801 runs and updates var(2); entered root move F6OwnedState181 creates object 62/state 802; body pose source state 802/action 1804 and actual textured frames 1800,2 / 1800,3 are observed on both seats; root F6OwnedState188 enters via direct held-forward+A (15 damage) or via the independent latch (14 damage). In the combined delayed-input case the combat object contacts for a separate 18 before the root hit; the direct case isolates root damage with no combat object. Whiff, block (2 chip), hit (18), body break (15 then remaining 9, root HP unchanged) are actual contact results.

Original illustration in `art/LanternPilot.svg`: two authored courier poses, two asymmetric wing-lantern poses plus defensive, hit and walk accents; PNG is their source-owned RGBA atlas. Its positive source keys are fixed to the actual AIR group/image. No external sprite, prior fighter atlas or missing-frame substitution is used. The visual harness adds only native idle/guard/hurt/walk clips, never modifies converted source clip-action mappings or collision data. Preview texture import uses a tiny isolated Godot project, temporary non-roster visual ID and new cache entry, and removes only those created files.
