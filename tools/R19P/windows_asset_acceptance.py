"""Windows Vulkan acceptance for the Terry asset-integrity fix.

Runs real physical-input battle scenarios against an exported Windows package
(or the previous formal package for before/after comparison), records logs and
screenshots, and verifies the runtime data path (not just files on disk).

Usage:
  python tools/R19P/windows_asset_acceptance.py --package-dir <dir> --output <new dir> [--fixed] [--only name]
"""
from __future__ import annotations

import argparse
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools" / "R17"))
from r17q_acceptance import Acceptance, key, require, tokens  # noqa: E402

WAVE_SHOTS = "72,76,78,80,82,84,90,96,104,112,120,128"
EFFECT_AUDIT = ["--move-audit", "--visual-audit", "--entity-audit", "--sprite-frame-audit",
                "--audio-audit", "--bound-effect-audit", "--projectile-box-audit"]


def mode_args(mode: str, seat: int) -> list[str]:
    if mode == "default":
        return ["--ui-p2-default"]
    if mode == "mode2":
        return ["--ui-mode2"]
    return [f"--ui-rb2-p{seat + 1}"]


def motion(seq: tuple[int, ...], button, start: int = 40) -> list[str]:
    """P1 quarter-circle/half-circle keys matching the audited R18F driver."""
    buttons = (button,) if isinstance(button, str) else tuple(button)
    directions = {2: ("S",), 3: ("S", "D"), 6: ("D",)}
    args: list[str] = []
    logical = start
    previous: set[str] = set()
    for index in seq:
        current = set(directions[index])
        for name in sorted(previous - current):
            args.append(f"--ui-logic-key={logical}:up:{name}")
        for name in sorted(current - previous):
            args.append(f"--ui-logic-key={logical}:down:{name}")
        previous = current
        logical += 2
    logical -= 1
    for name in sorted(previous):
        args.append(f"--ui-logic-key={logical + 2}:up:{name}")
    for name in buttons:
        args += key(logical, name, logical + 2, True)
    return args


def wave_move(mode: str, strong: bool) -> str:
    if mode == "default":
        return f"TerryPowerWave{1010 if strong else 1000}"
    return f"TerryPowerWave{1060 if strong else 1050}"


def wave_type(mode: str, strong: bool) -> str:
    if mode == "default":
        return f"TerryStrongPowerWave1020" if strong else "TerryPowerWave1020"
    return f"TerryStrongPowerWave1070" if strong else "TerryPowerWave1070"


def wave_case(suite: Acceptance, fixed: bool, mode: str, seat: int, strong: bool, outcome: str):
    name = f"wave-{mode}-p{seat + 1}-{'strong' if strong else 'weak'}-{outcome}"
    down, forward = ("S", "D") if seat == 0 else ("Down", "Left")
    button = ("K" if strong else "J") if seat == 0 else ("Period" if strong else "Comma")
    args = ["--ui-auto-start=pvp", "--ui-quit-frame=620", *EFFECT_AUDIT,
            f"--ui-shot-logic={WAVE_SHOTS}"]
    args += mode_args(mode, seat)
    if mode == "mode1":
        args.append("--power=3000")
    cast = 54
    if outcome == "whiff" and mode == "default":
        back = "A" if seat == 0 else "Right"
        args += key(1, back, 48, True)
    elif outcome == "whiff":
        # The mode 2/1 weak wave reaches the screen edge; the defender jumps over it.
        jump = "W" if seat == 1 else "Up"
        args += key(64, jump, 68, True)
    args += key(cast - 4, down, cast, True) + key(cast - 2, forward, cast + 2, True) + \
            key(cast, button, cast + 2, True)
    if outcome == "guard":
        guard_at = 76 if mode == "default" and not strong else 40
        args += key(guard_at, "Right" if seat == 0 else "A", 240, True)

    def verify(text, folder):
        move_id = wave_move(mode, strong)
        type_id = wave_type(mode, strong)
        moves = tokens(text, "MoveAudit")
        actor = [row for row in moves if row.get("fighter") == str(seat) and row.get("move") == move_id]
        require(actor, f"{move_id}: physical command did not start")
        anchors = [row for row in tokens(text, "ProjectileAnchorAudit") if row.get("type") == type_id]
        require(anchors, f"{type_id}: projectile was never rendered")
        require(all(row.get("fallback") == "False" for row in anchors), "projectile used geometric fallback")
        expected_left = "True" if seat == 1 else "False"
        require(all(row.get("left") == expected_left for row in anchors), "projectile facing mismatch")
        ages = [int(row["age"]) for row in anchors]
        require(min(ages) == 0, "projectile age 0 not observed")
        require(all(b >= a for a, b in zip(ages, ages[1:])), "projectile ages not monotonic")
        render = [row for row in tokens(text, "ProjectileRenderAudit")
                  if row.get("clip") == f"projectile_{type_id}"]
        expected_action = "1020" if mode == "default" else "1070"
        require(render, "missing ProjectileRenderAudit rows")
        require(any(f"action={expected_action}" in line for line in text.splitlines()
                    if line.startswith("[ProjectileRenderAudit] ") and f"clip=projectile_{type_id}" in line),
                "wrong projectile action")
        target = [row for row in moves if row.get("fighter") == str(1 - seat)]
        health = min(int(row["health"]) for row in target)
        hit = f"Type = ProjectileHit" in text
        blocked = f"Type = ProjectileBlocked" in text
        if outcome == "hit":
            require(hit and health < 1000, f"expected hit, health={health}")
        elif outcome == "guard":
            require(blocked and health < 1000, f"expected chip block, health={health}")
        else:
            require(not hit and not blocked and health == 1000, f"unexpected contact at whiff: health={health}")
            require(max(ages) >= 15, f"whiff projectile did not travel to expiry, maxAge={max(ages)}")
        end = [line for line in text.splitlines() if line.startswith("[ProjectileEndAudit] ")]
        end_for_type = f"clip=projectileEnd_{type_id} " in text
        if mode != "default" and outcome != "whiff" and fixed:
            require(end_for_type, f"{type_id}: missing 1075 projectile end animation")
        if mode != "default" and strong and outcome != "whiff":
            require(end_for_type, "strong wave end clip regressed")
        require(list((folder / "shots").glob("*.png")), "no screenshots")
        return {"mode": mode, "seat": seat, "strong": strong, "outcome": outcome,
                "move": move_id, "type": type_id, "projectileAges": [min(ages), max(ages)],
                "projectileSamples": len(anchors), "endAudit": end_for_type,
                "minimumTargetHealth": health}

    suite.run(name, args, verify)


def crossover_case(suite: Acceptance, fixed: bool, mode: str, strong: bool):
    seat = 0
    down, back, forward = "S", "A", "D"
    kick, punch = "I", ("K" if strong else "J")
    args = ["--ui-auto-start=pvp", "--ui-quit-frame=680", *EFFECT_AUDIT,
            "--ui-shot-logic=140,142,144,145,146,148,150,152,156,160,166,172,180,190,200"]
    args += mode_args(mode, seat)
    if mode == "mode1":
        args.append("--power=3000")
    # Reuse the audited crossover entry: 214+D passes the crouching target, then
    # the attacker is on the right facing left and fires 26A/C leftwards.
    args += key(1, forward, 35, True) + key(1, "Down", 280, True)
    args += key(50, down, 54, True) + key(52, back, 56, True) + key(54, kick, 56, True)
    args += key(120, down, 124, True) + key(122, "A", 126, True) + key(124, punch, 126, True)

    def verify(text, folder):
        move_id = wave_move(mode, strong)
        type_id = wave_type(mode, strong)
        moves = tokens(text, "MoveAudit")
        actor = [row for row in moves if row.get("fighter") == str(seat) and row.get("move") == move_id]
        require(actor, f"crossed-side {move_id} did not start")
        anchors = [row for row in tokens(text, "ProjectileAnchorAudit") if row.get("type") == type_id]
        require(anchors, "crossed-side projectile missing")
        require(all(row.get("left") == "True" and row.get("fallback") == "False" for row in anchors),
                "crossed-side projectile not left-facing or used fallback")
        require("Type = ProjectileHit" in text or "Type = ProjectileBlocked" in text,
                "crossed-side projectile did not contact the opponent")
        require(list((folder / "shots").glob("*.png")), "no screenshots")
        return {"mode": mode, "strong": strong, "move": move_id, "type": type_id,
                "leftFacingSamples": len(anchors), "crossed": True}

    suite.run(f"cross-{mode}-{'strong' if strong else 'weak'}", args, verify)


def burn_case(suite: Acceptance, mode: str):
    seat = 0
    down, back, button = "S", "A", "J"
    shots = "64,68,70,72,74,76,78,80,84,88,92,96"
    args = ["--ui-auto-start=pvp", "--ui-quit-frame=620", *EFFECT_AUDIT, f"--ui-shot-logic={shots}"]
    args += mode_args(mode, seat)
    cast = 54
    args += key(cast - 4, down, cast, True) + key(cast - 2, back, cast + 2, True) + key(cast, button, cast + 2, True)

    def verify(text, folder):
        moves = tokens(text, "MoveAudit")
        actor = [row for row in moves if row.get("fighter") == "0" and row.get("move") == "TerryBurnKnuckle1100"]
        require(actor, "Burn Knuckle did not start")
        effects = [row for row in tokens(text, "EffectAudit") if row.get("move") == "TerryBurnKnuckle1100"]
        require(any(row.get("clip") == "r18bBurnFlame" for row in effects), "Burn Knuckle flame effect absent")
        require(list((folder / "shots").glob("*.png")), "no screenshots")
        return {"mode": mode, "effectClip": "r18bBurnFlame", "effectSamples": len(effects)}

    suite.run(f"effect-burn-{mode}", args, verify)


def dunk_case(suite: Acceptance, mode: str):
    state = 1400 if mode == "default" else 1450
    move_id = f"TerryPowerDunk{state}"
    args = ["--ui-auto-start=pvp", "--ui-auto-stage=wing-twin-dragon-tower", "--ui-quit-frame=640",
            *EFFECT_AUDIT, "--ui-shot-logic=84,88,92,96,100,104,108,112,116,120,128,136,144,152"]
    args += mode_args(mode, 0)
    cast = 60
    args += key(10, "A", 48, True) + key(10, "Right", 48, True)
    args += key(cast - 4, "D", cast - 3, True) + key(cast - 2, "S", cast + 1, True) + \
            key(cast, "D", None, True) + key(cast, "U", None, True)

    def verify(text, folder):
        moves = tokens(text, "MoveAudit")
        actor = [row for row in moves if row.get("fighter") == "0" and row.get("move") == move_id]
        require(actor, f"{move_id} did not start")
        effects = [row for row in tokens(text, "EffectAudit")
                   if row.get("move") == move_id and row.get("clip") == "dunk_impact_effect"]
        require(effects, "Power Dunk impact effect absent")
        require(list((folder / "shots").glob("*.png")), "no screenshots")
        return {"mode": mode, "move": move_id, "effectClip": "dunk_impact_effect", "effectSamples": len(effects)}

    suite.run(f"effect-dunk-{mode}", args, verify)


def rb2_kong_case(suite: Acceptance):
    shots = "44,46,48,50,52,56,60,64,68,72,76,80"
    args = ["--ui-auto-start=pvp", "--ui-rb2-p1", "--power=3000", "--ui-quit-frame=560",
            *EFFECT_AUDIT, f"--ui-shot-logic={shots}"]
    args += motion((6, 2, 3), "J")

    def verify(text, folder):
        moves = tokens(text, "MoveAudit")
        actor = [row for row in moves if row.get("fighter") == "0" and row.get("move") == "TerryDoubleKong1700"]
        require(actor, "Double Kong did not start")
        effects = [row for row in tokens(text, "EffectAudit")
                   if row.get("move") == "TerryDoubleKong1700" and row.get("clip") == "rb2-effect-1701"]
        require(effects, "Double Kong effect absent")
        require(list((folder / "shots").glob("*.png")), "no screenshots")
        return {"mode": "mode1", "move": "TerryDoubleKong1700", "effectClip": "rb2-effect-1701",
                "effectSamples": len(effects)}

    suite.run("effect-rb2-kong", args, verify)


def rb2_dunk_case(suite: Acceptance):
    shots = "50,70,90,100,105,110,115,120,125,130,135,140,145,150"
    args = ["--ui-auto-start=pvp", "--ui-auto-stage=wing-twin-dragon-tower", "--ui-rb2-p1", "--power=3000",
            "--ui-quit-frame=660", *EFFECT_AUDIT, "--projectile-contact-audit", f"--ui-shot-logic={shots}"]
    args += key(16, "A", 36, True) + key(16, "Right", 36, True)
    args += motion((2, 3, 6, 2, 3, 6), "U")

    def verify(text, folder):
        moves = tokens(text, "MoveAudit")
        actor = [row for row in moves if row.get("fighter") == "0" and row.get("move") == "TerryDunkGeyser3300"]
        require(actor, "RB2 Dunk Geyser did not start")
        effects = [row for row in tokens(text, "EffectAudit")
                   if row.get("move") == "TerryDunkGeyser3300" and row.get("clip") == "rb2-effect-1402"]
        waves = [row for row in tokens(text, "ProjectileRenderAudit")
                 if row.get("clip", "").startswith("projectile_TerryDunkGeyser")
                 and row.get("action") == "3021"]
        require(effects, "RB2 Dunk Geyser impact effect absent")
        require(waves, "RB2 Dunk Geyser projectile visuals absent")
        require(list((folder / "shots").glob("*.png")), "no screenshots")
        return {"mode": "mode1", "move": "TerryDunkGeyser3300", "effectClip": "rb2-effect-1402",
                "effectSamples": len(effects), "waveSamples": len(waves)}

    suite.run("effect-rb2-dunk", args, verify)


def buster_case(suite: Acceptance, fixed: bool, mode: str):
    shots = "50,60,70,78,82,84,86,88,90,92,94,96,100,104,108,112,120"
    args = ["--ui-auto-start=pvp", "--ui-quit-frame=640", *EFFECT_AUDIT, f"--ui-shot-logic={shots}"]
    args += mode_args(mode, 0)
    args += ["--power=3000"]
    args += motion((2, 3, 6, 2, 3, 6), "J")

    def verify(text, folder):
        moves = tokens(text, "MoveAudit")
        actor = [row for row in moves if row.get("fighter") == "0" and row.get("move") == "TerryPowerBusterWolf3200"]
        require(actor, "Buster Wolf rush did not start")
        effects = [row for row in tokens(text, "EffectAudit")]
        clips = {row.get("clip") for row in effects if row.get("move") in
                 ("TerryPowerBusterWolf3200", "TerryPowerBusterWolf3205")}
        require("buster_explosion" in clips, "Buster Wolf explosion effect absent")
        burst = {"buster_burst", "buster_burst_b"} <= clips
        if fixed:
            require(burst, f"Buster Wolf burst clips still unbound: {sorted(clips)}")
        require(list((folder / "shots").glob("*.png")), "no screenshots")
        return {"mode": mode, "move": "TerryPowerBusterWolf3200", "clips": sorted(clips), "burstBound": burst}

    suite.run(f"effect-buster-{mode}", args, verify)


def max_buster_case(suite: Acceptance, fixed: bool, mode: str):
    shots = "50,60,70,78,82,84,86,88,90,92,94,96,100,104,108,112,120"
    args = ["--ui-auto-start=pvp", "--ui-quit-frame=640", *EFFECT_AUDIT,
            f"--ui-shot-logic={shots}"]
    args += mode_args(mode, 0)
    args += ["--power=3000"]
    args += motion((2, 3, 6, 2, 3, 6), ("J", "K"))

    def verify(text, folder):
        moves = tokens(text, "MoveAudit")
        actor = [row for row in moves if row.get("fighter") == "0"
                 and row.get("move") == "TerryMaxBusterWolf3250"]
        require(actor, "MAX Buster Wolf 3250 did not start")
        follow = [row for row in moves if row.get("fighter") == "0"
                  and row.get("move") == "TerryMaxBusterWolf3255"]
        require(follow, "MAX Buster Wolf follow-up 3255 did not start")
        effects = tokens(text, "EffectAudit")
        clips = {row.get("clip") for row in effects
                 if row.get("move") in ("TerryMaxBusterWolf3250", "TerryMaxBusterWolf3255")}
        require("buster_explosion" in clips, "MAX Buster Wolf explosion effect absent")
        burst = {"buster_burst", "buster_burst_b"} <= clips
        if fixed:
            require(burst, f"MAX Buster Wolf burst clips still unbound: {sorted(clips)}")
        target = [row for row in moves if row.get("fighter") == "1"]
        health = min(int(row["health"]) for row in target)
        require(health < 1000, f"MAX Buster Wolf did not hit: health={health}")
        require(list((folder / "shots").glob("*.png")), "no screenshots")
        return {"mode": mode, "move": "TerryMaxBusterWolf3250", "clips": sorted(clips),
                "burstBound": burst, "minimumTargetHealth": health}

    suite.run(f"effect-max-buster-{mode}", args, verify)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--package-dir", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--fixed", action="store_true", help="require the restored bindings/end clips")
    parser.add_argument("--only", help="run one scenario name")
    args = parser.parse_args()
    suite = Acceptance(args.package_dir, args.output)
    selected = lambda name: args.only is None or args.only == name
    for mode in ("default", "mode2"):
        for seat in (0, 1):
            for strong in (False, True):
                for outcome in ("hit", "guard", "whiff"):
                    name = f"wave-{mode}-p{seat + 1}-{'strong' if strong else 'weak'}-{outcome}"
                    if selected(name):
                        wave_case(suite, args.fixed, mode, seat, strong, outcome)
        for strong in (False, True):
            name = f"cross-{mode}-{'strong' if strong else 'weak'}"
            if selected(name):
                crossover_case(suite, args.fixed, mode, strong)
    for strong in (False, True):
        for outcome in ("hit", "whiff"):
            name = f"wave-mode1-p1-{'strong' if strong else 'weak'}-{outcome}"
            if selected(name):
                wave_case(suite, args.fixed, "mode1", 0, strong, outcome)
    name = "wave-mode1-p2-strong-guard"
    if selected(name):
        wave_case(suite, args.fixed, "mode1", 1, True, "guard")
    for mode in ("default", "mode2"):
        if selected(f"effect-burn-{mode}"):
            burn_case(suite, mode)
        if selected(f"effect-dunk-{mode}"):
            dunk_case(suite, mode)
        if selected(f"effect-buster-{mode}"):
            buster_case(suite, args.fixed, mode)
        if selected(f"effect-max-buster-{mode}"):
            max_buster_case(suite, args.fixed, mode)
    if selected("effect-rb2-kong"):
        rb2_kong_case(suite)
    if selected("effect-rb2-dunk"):
        rb2_dunk_case(suite)
    raise SystemExit(0 if all(row["status"] == "verified" for row in suite.results) else 1)


if __name__ == "__main__":
    main()
