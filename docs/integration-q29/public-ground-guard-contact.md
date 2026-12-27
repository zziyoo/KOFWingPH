# Q29: Literal ground guard contact and separated guard clocks

Base Q28 `1d9af1150293a526770bde6e4c22d9469918ba7d`. This is an isolated
source receipt and local controller-clock product, not a live collision,
payment, native full match or roster integration.

## Pinned native evidence

Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`,
`src/char.go` SHA-256
`57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed`.
Existing archive resolver pins common1, compiler, char and Q28 bytecode.
The source receipt is derived only from a unique positive ground root
HitDef, exact archive-bound file/line/controller index and receiver's
CNS Movement section. No original private package was available.

* char.go 740–785: constructor leaves ground slide at zero; guard
  timers are unset and guard Y velocity is zero.
* 925–949: Mugen legacy guard hit time inherits ground **slide** time,
  not ground hit time; guard slide inherits guard hit time and control
  inherits guard slide. Guard pause inherits ordinary pause; guard X
  inherits ground X. Explicit fields retain independent values.
* 977–1000: legacy ground cornerpush can inherit 1.3 * guard velocity;
  guard cornerpush inherits ground unless explicit. Only zero guard
  offset admitted; nonzero effective offset rejected.
* 11584–11669: guarded non-projectile root contact uses attacker
  facing, native raw X = guard velocity * scale * -attacker facing;
  restricted to opposed facing, unit scale. Defender's local
  HitVelSet uses its own facing. 11900–11901 and 9972–9983:
  HitDef friction override wins during MT_H; otherwise receiver
  Movement value. Both source owners recorded separately.
* 5848–5853: HitShakeOver <= 0, HitOver < 0. 12509–12637: active
  actionRun executes body before counter update, only when not paused
  or hit-paused; shake decrements then hit time decrements on the same
  phase that shake reaches zero. Collision initialization precedes
  the next reaction update. 14226,14320: Mugen 1.0 attacker's pause
  max(1, guard pause[0]+1), distinct from defender's shake.
  No claim that the attacker's whole scheduler is implemented.

The receipt compiler accepts explicit or default guard parameters,
finite bounded literals, Mugen 1.0 unit-scale root scope only; no
multiple sites, dynamic guard fields, missing friction, unknown
controller fields, air/throw/redirect or nonzero guard cornerpush.
The C# local model drives Q28 controller body with observed clock
flags, including shake expiry and HitOver, freezes the cursor on
external pause observations, restores by immutable contact, receipt
fingerprint, and exact active phase / counter relation. Return
130/131 remains a terminal request, not an executed state.
This is not proof that Q27's existing HitResolver and symmetric pause
are correct. That contact refusal remains unchanged.

## Reproduction / verified gates

```sh
export Q8_IKEMEN=/path/to/pinned/ikemen
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -q
python3 -B tools/Q8/common_guard_contact_archive.py --out /tmp/q29-contact
dotnet run --project tools/Q8/CommonGuardContactCheck/CommonGuardContactCheck.csproj -c Release -- /tmp/q29-contact
python3 -B tools/Q8/common_guard_hit_archive.py --out /tmp/q29-old
dotnet run --project tools/Q8/CommonGuardHitCheck/CommonGuardHitCheck.csproj -c Release -- /tmp/q29-old
```

- 65/65 Python tests; 8 source receipt products (two distinct source
  owners x default, explicit, zero, omitted). Reject dynamic and
  duplicate timers, 600 hit-clock bound, nonzero inherited cornerpush,
  air-only guard, target override, bad friction, unknown state.
- 96 local reaction sequences, 768 steps and serialized restores,
  264 paused observations, 96 first knockback entries and 96 terminal
  requests, 97 clock/cross-owner snapshot rejection checks.
- Q28 previous guard hit program: 144 sequences, 1616 local steps /
  restores, 416 pauses, 144 terminal requests, 2 signed-zero examples,
  11 invalid-product/clock checks, all passed.
- One existing CS8602 warning preserved; no native engine execution,
  Godot, full Core suite or original five-package matrix rerun here.

Next: source-owned contact binding in actual BattleSimulation,
guard payment/phase order and actual defender entry vs attacker's
separate pause, with conservative explicit near-wall and repeated/
simultaneous contact exclusions. Full character closure remains 0/5;
main unchanged.
