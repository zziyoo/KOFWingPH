# R19-C enforce the bounded root palette ownership scope

Base: 8af1e4239f4a0e66066c1b9b487d915a24e47866.

During presentation integration review, an ordinary root local PalFX
sidecar was found to admit a reachable **visible** own source Helper.
Its material does not yet implement shared actor palette ownership,
so simply tinting the root would incorrectly omit color on that object.
This was a real admitted-wire gap, not merely an unimplemented source
controller.

The plan now walks reachable descendants for the actual owner's seat,
refusing visible or combat object definitions and object Explod creation
for that palette root until the source relationship is proven and
implemented. Actual bound root moves that create projectiles or Explods
are refused too. Other separately owned seats do not inherit this root
tint; an opponent's separately owned visible helper is not rejected by
this root's gate. The initial runtime's nonmovable own SuperPause domain
is unchanged. Logical invisible objects with no effects still run.

The new actual C# regression first failed because the old loader admitted
a visible own helper without throwing. It now rejects that same plan with
an explicit palette ownership diagnostic, while a visible opposing helper
and actual palette root step correctly. Existing runtime five palette tests,
ordinary/native identity and entry effects all pass (**29/29** targeted).
The exact same wide same-cloud filter used for the immediate published
322/322 baseline now passes **323/323**, no skips/failures; only the new
ownership test was added. No previous test was weakened.

This does not claim support for either shared or independently colored
visible actor descendants. No source PalFX admission, formal installation,
private source input, roster or setting change.
