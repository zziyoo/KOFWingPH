# Q232-T: computed precontact input to real first contact and receiver settlement

Parent: `e099a698e7f010967b568bad1d25805cbcf18710` (Q230).

This opt-in integration gate links the previously verified chronological root and authored positive normal inputs to the existing owned approach, source collision geometries, HitDef ledger, next-update payment, and receiver sequence. It changes no live roster, assets, or production combat defaults. It is not whole-role closure.

## Ownership

- Q230's tested runner is factored into a reusable in-process `PrecontactAuthority`. Its exact existing observations, source-bank calculation, chronological global seed, physical command, selection and body checks are retained. It returns only per-route/tick computed positive inputs, computed body results/cursors and known-slot masks.
- Q232 uses those inputs directly for every actual exchange attack body before the first computed collision or real source whiff return. It refuses a missing or duplicate authority input. No native future result is an input to the exchange's positive body or collision decision. The first frame's explicitly unresolved slots 36/37 retain the earlier admitted exterior values; later unresolved slots 1/36/37 remain masked placeholders. Q230 proves that they are not consumed by the body. Comparison with the native observations remains an oracle, not a replacement for calculated inputs.
- Source HitDefs are computed by the existing positive body program; the real owned approach/exchange host calculates overlap and eligible first contact, preserving the attack's active definition latch across ticks. An independent ledger comparison follows arms/clears from the computed body result. The next update consumes the pending geometry-derived receipt exactly once, applies the already authenticated economy and passes the receiver's initial state to the owned receiver sequence.
- The exterior precontact projection still provides admission of the native root's domain, the initial banks and seed, guarded motion/economy inputs and the observed boundary solely as a verification limit. The real exchange host independently decides whether and when to produce a pending collision or whiff. It must use all and only the computed precontact positive inputs. After an admitted collision, negative root bank and RNG are still explicitly exterior; positive attack and receiver clocks, pause, contact-age, settlement and recovery remain owned by the established host. No active hurt-root scheduler, arbitrary guard movement, private helper scheduler, additional contact, or full production session is claimed.

## Reproduce

Using the authorized local private products described in the Q230 and Q226 reports:

1. Rebuild the Q191 crouch body product from the authorized original archive and verify its existing pinned SHA-256.
2. Run the unchanged Q230 projection and Q226 exchange fixtures. The underlying raw observations and all private products are excluded from this public branch.
3. Run `dotnet run --project tools/Q232/LinkedCheck --` with the Q226 ExchangeCheck's 35 arguments in their original order, followed by the Q230 ContactClock's 16 arguments in their original order, as documented in those reports. The in-process authority is evaluated first; the actual exchange then consumes each authorized positive input once.
4. Repeat Q230 ContactClock and Q226 ExchangeCheck independently as historical regression gates.

## Recorded acceptance

- 346 independently computed attack input/body pairs used by the real exchange, 24 first contacts, 8 genuine whiff returns, 66 source HitDef arms, 338 active ledger comparisons, 28 authored empty-attribute clears after contact (postcontact negative banks remain exterior).
- 32 actual exchanges; 1,290 joint chronological ticks and restores, 1,048 attacker and 908 receiver ticks, 666 concurrent; 24 next-update payments, 84,981 exchange checks, 240 admission/clock refusals. Remaining 702 attacker inputs are explicitly exterior postcontact facts.
- Underlying computed authority: 1,908 chronological root steps/restores, 5,724 source RNG draws, 110,396 known integer and 76,320 float observations, 624,633 comparisons. Old physical detector, prefix, root bank, approach and receiver gates pass.
- Actual supplied input seed increment mutation failed at route `0-x-near.log.gz`, F366 (expected RNG 1901564466, got 1901581273). Strip the source body HitDefs before the real geometry mutation failed F369 (actual expected contact absent). Both exit 134. Both the test program and the temporarily mutated core exchange host were restored byte-exact before the final green.
- Historical Q230 and Q226 runners are independently replayed on the restored source. Existing compiler CS8602 warning unchanged; wider full production suite remains outside scope.
