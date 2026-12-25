# R19-C static root PalFX sprite projection

Base: f8c1f0fee43915e27aa839976f994371da1ae90b, the explicit root palette
ownership gate.

Pinned public reference 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0:
image.go toShader normal blend maps integer add/255 and mul/256;
src/shaders/sprite.frag.glsl (blob d07e26f552d54a8316fb1f5ec7e73f3578354284)
applies the additive color before multiplication. The projected static
normal-alpha root sprite uses the same order and retains its alpha. Existing
NewKOF white-flash and silhouette priority stay unchanged; the ordinary MAX
overlay follows the base source color. When there is no sample, the old shader
behavior is unchanged. A linked source palette sample is not allowed to use
geometric fallback. Per-sprite uniforms update on actual RGB replacement or
clear, not on rendering frequency or remaining-time-only changes.

This is only the static local normal-blend root sprite projection. Shared
object ownership, independent object/Explod effect clocks, global effects,
other color parameters/blend modes and native opening domain remain blocked.

## Actual evidence

- Real Chromium WebGL2 / SwiftShader Vulkan pixel arithmetic probe extracts
  the actual production fragment body and changes only Godot wrapper syntax.
  Before: 5 palette cases red, 4 existing-color controls passed. After: **9/9**
  including add-before-multiply, negative/positive clamping, alpha 0/128/255,
  white and silhouette priority, old MAX/ordinary output. Example actual
  RGBA [80,100,120,255] with add [20,-30,40] and mul [128,256,64] becomes
  [50,70,40,255]. This is **not** a Godot pixel or Windows GPU capture.
- Actual official Godot.NET.Sdk 4.7.2 presentation project builds. The
  headless probe uses the actual official 4.7.2.stable.mono.official.ed1daf0bf
  Linux engine (release asset SHA256
  129f82db7bafd54ae14bb5bb284041c73860e8c7a009a3a026ca5e946cbff247).
  It boots a tiny isolated scene with the exact project assembly,
  actual FighterVisual, linked original generated SFF/AIR sprites and
  independent per-sprite ShaderMaterial. The original helper AIR is truly blank;
  no visible helper or shared color semantics are implied. Only the newly
  validated palette runtime wire is injected into this test fixture; source
  PalFX lowering is a distinct phase.
- Actual headless receipt: active=3, cleared=5, repeated=3, restored=4,
  companionIndependent=true. The same real core committed samples, including
  the last visible remaining-zero tick, are bound to the expected shader uniforms;
  repeat drawing does not change them, and opposing/companion material is
  independent. No geometry fallback. Headless dummy renderer does not capture
  screen pixels, so screenPixelsVerified=false, windowsVerified=false.
- The existing candidate CI's pinned Godot SDK build condition now includes
  this test-only probe; its actual headless presentation step runs the probe
  and retains the receipt/logs. The existing historical/presentation tests,
  thresholds, access permissions, time budgets and release gates remain.
  No complete-candidate or formal install directory is created/updated.

Manual WebGL reproduction: run tools/R19F/root_palette_shader_probe.py with
Playwright and a Chromium binary; it never opens an external page. Actual
headless source sprite reproduction: build Debug with property
NewKofPaletteAcceptance=true, then run tools/R19F/cloud_root_palette_projection.py
with official Godot Mono and a fresh evidence path outside the source checkout.
