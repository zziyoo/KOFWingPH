# Q94 — original Rugal normal AIR geometry, including point rectangles

Parent Q93 establishes original twelve normal entry/body routes but fences the point geometry in 215.
This independent candidate proves the geometry subset only. It does not enable 215 settlement or a new character.

- Private generator reads exact Q93 body and Q77 quiet standing Krizalid peer products, source AIR, and the pinned native common math. Five original point declarations in 215 are admitted only within this product; the generic positive-area importer is unchanged.
- Actual Go oracle extracts and runs the pinned native Min, Max, Abs, NormalizeRect and RectIntersectAABB functions. It covers inclusive edges, interior point penetration, disjoint points, both relative facings, and all twelve normal action attack rectangles.
- Core consumes exact digest-bound geometry, retaining binary32 overlap depth, inclusive zero-area intersection, and fail-closed inputs. No approximation of point boxes to a larger rectangle.
- Red: GeometryCheck failed to compile before the new Core class. Green: 1,864 native AABB comparisons (442 contacts), 130 point samples (60 contacts), five invalid probes rejected. An interior source point has nonzero overlap depth on both axes.
- No complete Ikemen match was rerun here. No HitDef latch, display-clock, contact payment, guard, hurt-state or broader peer geometry admission is implied. Historical Q93 geometry fence remains for its independent body API.
- Original archives, generated geometry, native result arrays and binaries stay outside Git.

Reproduce locally with authorized Q93/Q77 source products and pinned engine source:

```sh
python3 tools/Q94/geometry.py --normal /private/q93-normal-set.json --peer /private/q77-contact.json --engine /private/engine --out /private/q94-geometry.json
python3 tools/Q94/native_aabb.py --geometry /private/q94-geometry.json --engine /private/engine --go /path/to/go --out /private/q94-native.json
dotnet run -c Release --project tools/Q94/GeometryCheck -- /private/q94-geometry.json /private/q94-native.json
```
