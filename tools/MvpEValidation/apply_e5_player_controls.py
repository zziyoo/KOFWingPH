"""E5 player-profile input contract: air normal mapping, simplified supers, MAX shortcut data,
low-air body clearance and per-command input tolerance.

Only the正式玩家配置 (`terry98-mvp-d-default` / `terry98-mvp-d-mode2`) are touched.
Historical research profiles (stage32/stage33) keep their strict contracts bit-for-bit.

Source contract (cp932-decoded original files):
  * Terry.cmd Jump Light Punch(x)=600, Jump Strong Punch(y)=610,
    Jump Light Kick(a)=630, Jump Strong Kick(b)=640.
  * AIR 610 hitbox = 0..56 x -65..-41; AIR 630 hitbox = 8..72 x -89..-65.

Usage:
  python tools/MvpEValidation/apply_e5_player_controls.py [--write]
"""

from __future__ import annotations

import argparse
import copy
import json
import re
from pathlib import Path

from apply_e1_max_mode import ACTIVATION_EFFECT_SOURCE_FRAMES, upgrade_player_schema

ROOT = Path(__file__).resolve().parents[2]
CHARACTERS = ROOT / "data" / "characters"
LOCALIZATION = ROOT / "data" / "localization"
ORIGINAL = (
    ROOT / "local-mugen" / "stage26-native-engine" / "engine" / "chars" / "terry"
    / "B1.5泰利（98版）"
)

PROFILES = (
    ("terry98-mvp-d-default", "default.fighter.json"),
    ("terry98-mvp-d-mode2", "mode2.fighter.json"),
)

AIR_OLD_LIGHT = "TerryAirLightKick610"
AIR_OLD_HEAVY = "TerryAirHeavyPunch630"
AIR_NEW_LIGHT = "TerryAirLightKick630"
AIR_NEW_HEAVY = "TerryAirHeavyPunch610"

# Commands that receive player-facing tolerance. Historical profiles never enter this table.
TOLERANCE = {
    "PowerGeyserWeak": {"maxSequenceFrames": 48, "buttonToleranceFrames": 8, "neutralGapFrames": 12, "neutralGapEntries": 2},
    "PowerGeyserStrong": {"maxSequenceFrames": 48, "buttonToleranceFrames": 8, "neutralGapFrames": 12, "neutralGapEntries": 2},
    "HighAngleGeyserB": {"maxSequenceFrames": 48, "buttonToleranceFrames": 8, "neutralGapFrames": 12, "neutralGapEntries": 2},
    "HighAngleGeyserD": {"maxSequenceFrames": 48, "buttonToleranceFrames": 8, "neutralGapFrames": 12, "neutralGapEntries": 2},
    "BusterWolfA": {"maxSequenceFrames": 48, "buttonToleranceFrames": 8, "neutralGapFrames": 12, "neutralGapEntries": 2},
    "MaxPowerGeyser": {"maxSequenceFrames": 48, "buttonToleranceFrames": 8, "neutralGapFrames": 12, "neutralGapEntries": 2},
    "MaxHighAngleGeyser": {"maxSequenceFrames": 48, "buttonToleranceFrames": 8, "neutralGapFrames": 12, "neutralGapEntries": 2},
    "MaxBusterWolf": {"maxSequenceFrames": 48, "buttonToleranceFrames": 8, "neutralGapFrames": 12, "neutralGapEntries": 2},
}

D246 = ["Down", "Back", "Forward"]
D236236 = ["Down", "DownForward", "Forward", "Down", "DownForward", "Forward"]

# R9：单键 = 普通版（非 MAX）/ MAX 版（MAX 期间）；AC/BD = 原始 MAX 组合入口。
# 所有超必杀入口都精确匹配按键集合，避免 AC/BD 与单键之间互相超集抢占。

# 新普通超必杀单键入口（不复制招式数据；MAX 版本通过 maxModeCommandIds 复用同一指令）。
SUPER_COMMANDS = (
    ("HighAngleGeyserB", D236236, ["LightKick"], 20, None),
    ("HighAngleGeyserD", D236236, ["HeavyKick"], 20, None),
    ("BusterWolfA", D236236, ["LightPunch"], 20, None),
    ("BusterWolfC", D236236, ["HeavyPunch"], 20, "BusterWolfA"),
)

ALIAS_COMMANDS = ()

# Directional AIR 42/43 and short AIR 49 share the neutral AIR 41 Clsn2.

# 超必杀取消（r8 最终合同）：正式玩家配置中只有
#   普通拳脚（5A–5D / 蹲姿变体）、特殊技（6A State300 / 3C State310）
#   以及保持既有合同的地面 CD，可以在命中/防御确认后取消成超必杀（含 MAX 版）。
# 普通必杀技（能量波、Rising Tackle）禁止取消超必杀；超必杀之间也禁止。
# 历史 Stage32/33 配置不包含这些规则。
SUPER_CANCEL_SOURCES = (
    "TerryStandLightPunch205", "TerryStandLightPunch200", "TerryCrouchLightPunch400",
    "TerryStandHeavyPunch215", "TerryStandHeavyPunch210", "TerryCrouchHeavyPunch410",
    "TerryStandLightKick235", "TerryStandLightKick230", "TerryCrouchLightKick430",
    "TerryStandHeavyKick245", "TerryStandHeavyKick240", "TerryCrouchHeavyKick440",
    "TerryBackKnuckle300", "TerryRisingUpper310",
    "TerryGroundBlowback250",
)
# 普通必杀指令：即使旧配置里残留取消关系，也必须在生成时清除超必杀目标。
SPECIAL_MOVE_COMMAND_IDS = (
    "236A", "TerryPowerWave1050", "TerryRisingTackle1200", "TerryRisingTackle1210",
)
SUPER_CANCEL_TARGETS = (
    "TerryPowerGeyserWeak3000", "TerryPowerGeyserStrong3010",
    "TerryPowerHighAngleGeyser3100", "TerryPowerHighAngleGeyser3110",
    "TerryPowerBusterWolf3200",
    "TerryMaxPowerGeyser3050", "TerryMaxHighAngleGeyser3150", "TerryMaxBusterWolf3250",
    "TerryMaxPowerGeyser3050Weak", "TerryMaxPowerGeyser3050Strong",
)
# Authored start metadata belongs to player data, never to the shared renderer.
SUPER_PRESENTATION_TIERS = {
    "TerryPowerGeyserWeak3000": "Normal", "TerryPowerGeyserStrong3010": "Normal",
    "TerryPowerHighAngleGeyser3100": "Normal", "TerryPowerHighAngleGeyser3110": "Normal",
    "TerryPowerBusterWolf3200": "Normal",
    "TerryMaxPowerGeyser3050": "Max", "TerryMaxPowerGeyser3050Weak": "Max",
    "TerryMaxPowerGeyser3050Strong": "Max", "TerryMaxHighAngleGeyser3150": "Max",
    "TerryMaxBusterWolf3250": "Max",
}

# MAX 发动本身与 3250 的追击分支不是独立超必杀入口，不进入取消目标。
SUPER_CANCEL_EXCLUDE = ("TerryMaxActivate750", "TerryMaxBusterWolf3255")

# E5 输入组合：裸按键命令精确匹配（ABC 不落成 AB/单键），组合键允许跨帧陆续按下。
CHORD_COMMANDS = {
    # MAX 爆气只在 GroundIdle 发动，空中组合没有意义；空中单键不设窗口，
    # 避免与空中保留指令（如 HeavyPunchThrow800）争用同一次按键边沿。
    "MaxActivate": 0,
    "DodgeNeutral": 4,
    "AirCD": 0,
}
# 地面 A/B/C/D 逻辑按键合同：A=轻拳、B=轻脚、C=重拳、D=重脚。
# 旧数据按 MUGEN LP/HP/LK/HK 的枚举顺序把 B 当成重拳、C 当成轻脚，导致
# 按 B 时命令 2C（轻脚·蹲姿）先匹配并消费按键边沿，站 B 无招可出。
GROUND_COMMANDS = {
    "5A": ["LightPunch"],
    "5B": ["LightKick"],
    "5C": ["HeavyPunch"],
    "5D": ["HeavyKick"],
}
GROUND_MOVE_COMMANDS = {
    "TerryStandLightPunch": "5A",
    "TerryCrouchLightPunch": "5A",
    "TerryStandLightKick": "5B",
    "TerryCrouchLightKick": "5B",
    "TerryStandHeavyPunch": "5C",
    "TerryCrouchHeavyPunch": "5C",
    "TerryStandHeavyKick": "5D",
    "TerryCrouchHeavyKick": "5D",
}
# 地面 A/B/C 键参与物理 ABC；A/B/C 与 AB 等待 4 帧，给快速点按 A→B→C 让路
# （真实键盘无法保持三键时，滚动窗口用按下边沿完成组合）。
GROUND_WINDOW_COMMANDS = {"5A", "5B", "5C"}
# 246 简化指令必须输入下方向（2→4→6），不再接受只按 46。
SIMPLIFIED_246 = {"PowerGeyserWeak", "PowerGeyserStrong"}
SUPER_INPUT = ("PowerGeyserWeak", "PowerGeyserStrong",
               "HighAngleGeyserB", "HighAngleGeyserD",
               "BusterWolfA", "BusterWolfC",
               "MaxPowerGeyser", "MaxHighAngleGeyser", "MaxBusterWolf")

# 超必杀方向序列允许跳过简短过渡方向（例如 246 中的 DownBack），按命令配置。


def read_original_cmd() -> str:
    return (ORIGINAL / "Terry.cmd").read_text(encoding="cp932", errors="replace")


def require(condition: bool, message: str) -> None:
    if not condition:
        raise SystemExit(message)


def verify_original() -> None:
    cmd = read_original_cmd()
    for button, state in (("x", 600), ("y", 610), ("a", 630), ("b", 640)):
        pattern = rf'command\s*=\s*"{button}".*?value\s*=\s*{state}'
        require(re.search(pattern, cmd, re.S) is not None,
                f"original Terry.cmd no longer maps {button} -> {state}")
    from apply_e4_max_supers import action, decode_cp932, statedef_block
    cns = decode_cp932(ORIGINAL / "Terry-H.cns")
    ordinary = statedef_block(cns, 3020)
    maximum = statedef_block(cns, 3050)
    helpers = statedef_block(cns, 3060)
    require("ifelse(root,var(6),48,37)" in ordinary, "CNS3020 damage contract changed")
    require("ifelse(root,var(6),32,21)" in helpers, "CNS3060 damage contract changed")
    require("ifelse(root,var(6),23,13)" in statedef_block(cns, 3120), "CNS3120 damage contract changed")
    require("ifelse(root,var(6),16,8)" in statedef_block(cns, 3160), "CNS3160 damage contract changed")
    require("ifelse(var(6),42,34)" in statedef_block(cns, 3250), "CNS3250 default branch damage changed")
    require(re.search(r"trigger1 = var\(10\) = 2.*?value = 3055", maximum, re.S),
            "mode2 MAX no longer uses Anim3055")
    durations, _ = action(decode_cp932(ORIGINAL / "Terry.air"), 3055)
    require((sum(durations), sum(durations[:6]), sum(durations[:14]), sum(durations[:24])) == (150, 39, 51, 94),
            "AIR3055 helper timing changed")


AIR_STRUCTURE_MOVE = ("startupFrames", "activeFrames", "recoveryFrames", "hurtboxTimeline")
AIR_STRUCTURE_ATTACK = (
    "offsetForward", "offsetUp", "halfWidth", "halfHeight", "firstActiveFrame", "lastActiveFrame",
    "hitstunFrames", "blockstunFrames", "groundKnockback", "groundKnockbackFriction",
    "blockKnockback", "launchVelocityX", "launchVelocityY", "knockdownFrames", "wakeupFrames",
    "hitstopFrames", "hitstopByOutcome", "contactOnEdge", "height",
)


def swap_air_structure(light: dict, heavy: dict) -> None:
    """把 AIR 610/630 的动作结构换到正确按键：轻脚=630，重拳=610。"""
    for key in AIR_STRUCTURE_MOVE:
        light[key], heavy[key] = heavy[key], light[key]
    light_attack = light["attacks"][0]
    heavy_attack = heavy["attacks"][0]
    for key in AIR_STRUCTURE_ATTACK:
        if key in light_attack or key in heavy_attack:
            light_attack[key], heavy_attack[key] = heavy_attack.get(key), light_attack.get(key)


def fix_air_moves(fighter: dict, binding: dict) -> list[str]:
    changes: list[str] = []
    moves = {move["moveId"]: move for move in fighter["moves"]}
    if AIR_OLD_LIGHT in moves and AIR_OLD_HEAVY in moves:
        light = moves[AIR_OLD_LIGHT]
        heavy = moves[AIR_OLD_HEAVY]
        light["moveId"] = AIR_NEW_LIGHT
        light["commandId"] = "AirB"
        heavy["moveId"] = AIR_NEW_HEAVY
        heavy["commandId"] = "AirC"
        changes.append("air moves renamed: LightKick->630 (AirB), HeavyPunch->610 (AirC)")
    elif AIR_NEW_LIGHT in moves and AIR_NEW_HEAVY in moves:
        light = moves[AIR_NEW_LIGHT]
        heavy = moves[AIR_NEW_HEAVY]
    else:
        raise SystemExit(f"missing air moves in {fighter.get('fighterId', '?')}")

    # 旧数据把 AIR 610/630 的动作结构按按钮名交叉绑定；以 activeFrames 判定并纠正。
    if light["activeFrames"] != 14:
        swap_air_structure(light, heavy)
        changes.append("air structure swapped: LightKick=630 timing/hitbox, HeavyPunch=610")
    light_attack = light["attacks"][0]
    heavy_attack = heavy["attacks"][0]
    if light_attack.get("dynamicDamage") != {"normalBase": 7, "counterBase": 8, "useContactDivisor": False}:
        light_attack["dynamicDamage"] = {"normalBase": 7, "counterBase": 8, "useContactDivisor": False}
        changes.append("air light kick damage=7/8")
    if heavy_attack.get("dynamicDamage") != {"normalBase": 12, "counterBase": 14, "useContactDivisor": False}:
        heavy_attack["dynamicDamage"] = {"normalBase": 12, "counterBase": 14, "useContactDivisor": False}
        changes.append("air heavy punch damage=12/14")
    if light_attack.get("groundHitReaction") != "LightLow":
        light_attack["groundHitReaction"] = "LightLow"
        changes.append("air light kick reaction=LightLow")
    if heavy_attack.get("groundHitReaction") != "CrouchingLight":
        heavy_attack["groundHitReaction"] = "CrouchingLight"
        changes.append("air heavy punch reaction=CrouchingLight")

    clips = binding.setdefault("clips", {})
    clip_changed = False
    if "air_light_kick" in clips and clips["air_light_kick"].get("action") != 630:
        clips["air_light_kick"]["action"] = 630
        clip_changed = True
    if "air_heavy_punch" in clips and clips["air_heavy_punch"].get("action") != 610:
        clips["air_heavy_punch"]["action"] = 610
        clip_changed = True
    move_map = binding.setdefault("moves", {})
    # 旧条目的动作名与状态号交叉：610 使用 air_light_kick 图（原轻脚），
    # 630 使用 air_heavy_punch 图（原重拳）。重命名条目时保持原图，随后按
    # 正确按键语义显式校正，避免 630/610 的动作互换。
    for old, new in ((AIR_OLD_LIGHT, AIR_NEW_LIGHT), (AIR_OLD_HEAVY, AIR_NEW_HEAVY)):
        if old in move_map:
            move_map[new] = move_map.pop(old)
    punch_clip = {"Startup": "air_heavy_punch", "Active": "air_heavy_punch", "Recovery": "air_heavy_punch"}
    kick_clip = {"Startup": "air_light_kick", "Active": "air_light_kick", "Recovery": "air_light_kick"}
    if move_map.get(AIR_NEW_HEAVY) != punch_clip:
        move_map[AIR_NEW_HEAVY] = dict(punch_clip)
        changes.append("TerryAirHeavyPunch610 uses air_heavy_punch clip")
    if move_map.get(AIR_NEW_LIGHT) != kick_clip:
        move_map[AIR_NEW_LIGHT] = dict(kick_clip)
        changes.append("TerryAirLightKick630 uses air_light_kick clip")
    if clip_changed:
        changes.append("binding clips: air_light_kick=630, air_heavy_punch=610")
    return changes


def fix_ground_commands(fighter: dict) -> list[str]:
    """统一地面 A/B/C/D：命令按键、蹲姿变体归属，删除会抢占 B 键的 2C/2D 命令。"""
    changes: list[str] = []
    before = len(fighter["commands"])
    fighter["commands"] = [command for command in fighter["commands"]
                           if command["commandId"] not in ("2C", "2D")]
    if len(fighter["commands"]) != before:
        changes.append("removed shadowing 2C/2D commands")

    for command in fighter["commands"]:
        expected = GROUND_COMMANDS.get(command["commandId"])
        if expected is not None and command.get("buttons") != expected:
            command["buttons"] = list(expected)
            changes.append(f"{command['commandId']}.buttons={expected}")

    for move in fighter["moves"]:
        for prefix, command_id in GROUND_MOVE_COMMANDS.items():
            if move["moveId"].startswith(prefix) and move["commandId"] != command_id:
                move["commandId"] = command_id
                changes.append(f"{move['moveId']} -> {command_id}")
    return changes


def patch_commands(fighter: dict) -> list[str]:
    changes: list[str] = []
    # 清理 R8 及更早的简化别名：R9 改为「单键=普通版 / AC·BD=MAX 组合」，
    # 旧别名会遮蔽普通版或重复占用同一输入。
    obsolete = (
        "MaxPowerGeyserA", "MaxPowerGeyserC",
        "MaxHighAngleGeyserB", "MaxHighAngleGeyserD",
        "MaxBusterWolfA", "MaxBusterWolfC",
    )
    before = len(fighter["commands"])
    fighter["commands"] = [command for command in fighter["commands"]
                           if command["commandId"] not in obsolete]
    if len(fighter["commands"]) != before:
        changes.append("removed obsolete simplified alias commands")
    # 先创建缺失的单键超必杀指令，再统一做容错/缓冲/窗口规范化——
    # 否则首次生成时新指令会跳过后面的统一配置（P7 幂等性要求）。
    commands = {command["commandId"]: command for command in fighter["commands"]}
    for command_id, directions, buttons, priority, target in SUPER_COMMANDS:
        if command_id not in commands:
            entry = {
                "commandId": command_id,
                "directions": directions,
                "buttons": buttons,
                "maxSequenceFrames": 36,
                "buttonToleranceFrames": 4,
                "priority": priority,
                "bufferLifetimeFrames": 2,
                "chargeHoldFrames": 0,
                "chargeReleaseToleranceFrames": 0,
                "matchHeldMotion": False,
                "matchCompletedMotion": False,
                "matchInitialCardinalRelease": False,
                "matchHeldDirection": False,
                "reserveGroundInput": False,
                "reserveOnEdgeDirection": False,
                "neutralGapFrames": 12,
                "neutralGapEntries": 2,
            }
            if target is not None:
                entry["aliasOf"] = target
            fighter["commands"].append(entry)
            changes.append(f"super command {command_id}")
    commands = {command["commandId"]: command for command in fighter["commands"]}
    for command in fighter["commands"]:
        command.pop("requiresMaxMode", None)
        # 裸按键：只接受与声明完全一致的按下集合，避免 ABC 快捷键退化成 AB 闪避
        # 或单键普通技；方向指令中的 AC/BD 组合同样精确匹配，避免 A 被 AC 超集抢走。
        if command.get("directions"):
            # 超必杀单键与 AC/BD 组合都精确匹配：A = 普通版，AC = MAX 版，
            # 不会因为按下 AC 而在能量不足时歧义地回落成 A 或 C。
            if command["commandId"] in SUPER_INPUT:
                command["exactButtons"] = True
            else:
                command.pop("exactButtons", None)
            command.pop("matchHeldChord", None)
            command.pop("chordWindowFrames", None)
        else:
            command["exactButtons"] = True
            command["chordWindowFrames"] = (
                2 if command["commandId"] in GROUND_WINDOW_COMMANDS
                else CHORD_COMMANDS.get(command["commandId"], 0))
            command["matchHeldChord"] = command["commandId"] in CHORD_COMMANDS
            # 物理 ABC / ABC 快捷键：按下边沿即可成立（滚动窗口处理无法同时按住三键的键盘）。
            # 独立快捷键不再额外等待 4 帧；手动物理三键仍由滚动窗口与普通拳脚的 2 帧
            # 让路窗口保证不误出单键。
            if command["commandId"] == "MaxActivate":
                command["chordWindowFrames"] = 0
                command["rollingChordFrames"] = 4
            else:
                command.pop("rollingChordFrames", None)
        if command["commandId"] in SIMPLIFIED_246:
            command["directions"] = list(D246)
        if command["commandId"] in SIMPLIFIED_246 | {"MaxPowerGeyser"}:
            command["keyboardWing246"] = True
        if command["commandId"] in SUPER_INPUT:
            command["maxSequenceFrames"] = 48
            command["buttonToleranceFrames"] = 8
            command["transitionGapFrames"] = 8
            command["transitionGapEntries"] = 2
            # 命中停顿中输入超必杀：保留识别结果，停顿结束后仍可取消发动。
            command["bufferPolicy"] = {
                "preserveDuringHitPause": True,
                "helperTicks": 2,
                "helperHeldDecay": 1,
                "helperReleasedDecay": 1,
                "helperRunsDuringGlobalPause": True,
            }
        else:
            if not command.get("keyboardOverlapDirections"):
                command.pop("transitionGapFrames", None)
                command.pop("transitionGapEntries", None)
        # 别名与目标指令共享同一套方向/按键容错参数。
        target_tolerance = TOLERANCE.get(command.get("aliasOf", ""))
        if target_tolerance is not None:
            for key, value in target_tolerance.items():
                if command.get(key) != value:
                    command[key] = value
    for command_id, values in TOLERANCE.items():
        command = commands.get(command_id)
        if command is None:
            raise SystemExit(f"missing command {command_id}")
        for key, value in values.items():
            if command.get(key) != value:
                command[key] = value
                changes.append(f"{command_id}.{key}={value}")
    return changes


def patch_buster_wolf(fighter: dict, binding: dict) -> list[str]:
    """原版 3250：冲撞 movecontact 后才进入 3255 爆炸；挥空不得播放爆炸姿态。"""
    changes: list[str] = []
    moves = {move["moveId"]: move for move in fighter["moves"]}
    rush = moves.get("TerryMaxBusterWolf3250")
    if rush is None:
        raise SystemExit("missing TerryMaxBusterWolf3250")
    if "TerryMaxBusterWolf3255" not in moves:
        require(len(rush["attacks"]) == 2, "3250 must carry rush + explosion attacks before split")
        explosion = dict(rush["attacks"][1])
        explosion["contactGroup"] = 0
        explosion["firstActiveFrame"] = 0
        explosion["lastActiveFrame"] = 0
        rush["attacks"] = [rush["attacks"][0]]
        rush["contactTransition"] = {
            "targetMoveId": "TerryMaxBusterWolf3255",
            "earliestTick": 35,
            "latestTick": 60,
        }
        fighter["moves"].append({
            "moveId": "TerryMaxBusterWolf3255",
            "commandId": "MaxBusterWolf",
            "startupFrames": 5,
            "activeFrames": 1,
            "recoveryFrames": 26,
            "allowedFrom": "GroundIdle",
            "faceOpponentOnStart": False,
            "isFollowUp": True,
            "attacks": [explosion],
            "cancels": [],
            "throws": [],
            "projectiles": [],
            "powerCost": 0,
        })
        changes.append("3250 contact transition -> 3255; explosion split")
    move_map = binding.setdefault("moves", {})
    rush_binding = move_map.get("TerryMaxBusterWolf3250")
    if rush_binding is not None and rush_binding.get("Recovery") != "state3250":
        rush_binding["Recovery"] = "state3250"
        changes.append("3250 recovery clip no longer plays explosion pose")
    if "TerryMaxBusterWolf3255" not in move_map:
        move_map["TerryMaxBusterWolf3255"] = {
            "Startup": "state3205", "Active": "state3205", "Recovery": "state3205",
        }
        changes.append("3255 binding uses state3205")
    return changes


def frac(numerator: int, denominator: int = 1) -> dict:
    return {"numerator": numerator, "denominator": denominator}


def exact(value: float) -> dict:
    return frac(round(value * 1_000_000), 1_000_000)


def build_super_attack(box: tuple[int, int, int, int], first: int, last: int, group: int,
                       damage: int, counter: int, hitstop: dict, velocity: tuple[float, float],
                       launch_airborne_only: bool) -> dict:
    x0, y0, x1, y1 = box
    return {
        "offsetForward": frac((x0 + x1), 2),
        "offsetUp": frac((-y0 + -y1), 2),
        "halfWidth": frac((x1 - x0), 2),
        "halfHeight": frac(abs(y1 - y0), 2),
        "firstActiveFrame": first,
        "lastActiveFrame": last,
        "height": "Mid",
        "damage": 0,
        "hitstunFrames": 17,
        "blockstunFrames": 17,
        "groundKnockback": frac(0),
        "groundKnockbackFriction": frac(0),
        "blockKnockback": frac(0),
        "launchVelocityX": exact(velocity[0]),
        "launchVelocityY": exact(velocity[1]),
        "knockdownFrames": 20,
        "wakeupFrames": 25,
        "hitstopFrames": 0,
        "hitstopByOutcome": hitstop,
        "contactOnEdge": True,
        "contactGroup": group,
        "dynamicDamage": {"normalBase": damage, "counterBase": counter, "useContactDivisor": False},
        "launchGravity": frac(1, 2),
        "launchOnAirborneOnly": launch_airborne_only,
        "getPowerHit": 0,
        "getPowerGuard": 0,
        "givePowerHit": 15,
        "givePowerGuard": 15,
        "rejectsLyingTargets": True,
    }


def build_high_angle_geyser(template: dict, spawn_tick: int, startup: int) -> dict:
    top = copy.deepcopy(template)
    top["projectileTypeId"] = "TerryPowerHighAngleGeyser3120"
    top["speedX"] = frac(0)
    top["speedY"] = frac(0)
    top["lifetimeFrames"] = 24
    top["maxAlive"] = 1
    top["spawnAtActiveFrame"] = spawn_tick - startup
    top["edgeBound"] = None
    hit = copy.deepcopy(template["hit"])
    for key in ("hitstopByOutcome", "contactOnEdge", "counterDamage", "contactGroup", "dynamicDamage"):
        hit.pop(key, None)
    hit.update({
        "offsetForward": frac(16),
        "offsetUp": frac(0),
        "halfWidth": frac(40),
        "halfHeight": frac(68),
        "firstActiveFrame": 0,
        "lastActiveFrame": 0,
        "height": "Mid",
        "damage": 0,
        "hitstunFrames": 17,
        "blockstunFrames": 17,
        "groundKnockback": frac(0),
        "groundKnockbackFriction": frac(1),
        "blockKnockback": frac(21, 2),
        "guardDamage": 9,
        "launchVelocityX": frac(9, 2),
        "launchVelocityY": frac(13, 2),
        "launchOnAirborneOnly": False,
        "knockdownFrames": 20,
        "wakeupFrames": 25,
        "hitstopFrames": 5,
        "getPowerHit": 0,
        "getPowerGuard": 0,
        "givePowerHit": 15,
        "givePowerGuard": 15,
        "rejectsLyingTargets": True,
    })
    top["hit"] = hit
    span = copy.deepcopy(hit)
    span["offsetForward"] = frac(16)
    span["hitstopByOutcome"] = {
        "hit": {"attackerFrames": 0, "defenderFrames": 5},
        "block": {"attackerFrames": 0, "defenderFrames": 3},
    }
    top["timeline"] = {
        "movementFrames": 24,
        "hitSpans": [
            {
                "firstFrame": 2, "lastFrame": 2,
                "localHitbox": {"minX": frac(28), "minY": frac(1), "maxX": frac(107), "maxY": frac(40)},
                "hit": copy.deepcopy(span), "guardDamage": 9,
                "dynamicDamage": {"normalBase": 16, "counterBase": 16, "useContactDivisor": False},
                "contactOnEdge": True, "launchGravity": frac(1, 2),
            },
            {
                "firstFrame": 3, "lastFrame": 3,
                "localHitbox": {"minX": frac(28), "minY": frac(1), "maxX": frac(99), "maxY": frac(96)},
                "hit": copy.deepcopy(span), "guardDamage": 9,
                "dynamicDamage": {"normalBase": 16, "counterBase": 16, "useContactDivisor": False},
                "contactOnEdge": True, "launchGravity": frac(1, 2),
            },
            {
                "firstFrame": 4, "lastFrame": 10,
                "localHitbox": {"minX": frac(28), "minY": frac(1), "maxX": frac(99), "maxY": frac(136)},
                "hit": copy.deepcopy(span), "guardDamage": 9,
                "dynamicDamage": {"normalBase": 16, "counterBase": 16, "useContactDivisor": False},
                "contactOnEdge": True, "launchGravity": frac(1, 2),
            },
        ],
        "requestPauseOnHit": False,
        "guardThreatFrames": 5,
        "contactOnSpawnFrame": False,
        "removeAfterFirstContact": False,
        "projectileClash": False,
        "latchesDynamicDamageAtSpawn": False,
        "respectsAirFollowupRestriction": False,
    }
    return top


def high_angle_dash_steps(start: int, end: int) -> list[dict]:
    steps = []
    value = 12.5
    for tick in range(start + 1, end):
        value *= 0.86
        steps.append({"frame": tick, "x": exact(value)})
    return steps


def build_high_angle_move(strong: bool, projectile: dict) -> dict:
    startup = 38 if strong else 33
    takeoff = 51 if strong else 43
    landing = takeoff + 30
    total = landing + 44
    first = startup
    rise1 = takeoff
    rise2 = takeoff + 3
    rise3 = takeoff + 7
    hitstop_dash = {"hit": {"attackerFrames": 44, "defenderFrames": 46},
                    "block": {"attackerFrames": 32, "defenderFrames": 32}}
    hitstop_rise = {"hit": {"attackerFrames": 11, "defenderFrames": 13},
                    "block": {"attackerFrames": 32, "defenderFrames": 32}}
    hitstop_repeat = {"hit": {"attackerFrames": 3, "defenderFrames": 5},
                      "block": {"attackerFrames": 3, "defenderFrames": 3}}
    attacks = [
        build_super_attack((36, -68, 64, -20), 0, 0, 1, 11, 16, hitstop_dash, (4.5, 6.5), True),
        build_super_attack((12, -84, 56, -30), rise1 - first, rise1 - first, 2, 11, 11,
                           hitstop_rise, (2.0, 8.0), False),
        build_super_attack((8, -36, 44, -124), rise2 - first, rise2 - first, 3, 11, 11,
                           hitstop_repeat, (4.5, 6.5), False),
        build_super_attack((8, -36, 44, -124), rise3 - first, rise3 - first, 4, 11, 11,
                           hitstop_repeat, (4.5, 6.5), False),
    ]
    move_id = "TerryPowerHighAngleGeyser3110" if strong else "TerryPowerHighAngleGeyser3100"
    return {
        "moveId": move_id,
        "commandId": "HighAngleGeyserD" if strong else "HighAngleGeyserB",
        "startupFrames": startup,
        "activeFrames": total - startup - 1,
        "recoveryFrames": 1,
        "allowedFrom": "GroundIdle",
        "minimumStartDistance": None,
        "maximumStartBodyDistance": None,
        "guardThreatFrames": None,
        "hurtboxTimeline": None,
        "positionSteps": high_angle_dash_steps(startup - 3, takeoff - 1),
        "returnsToCrouch": False,
        "walkOnCrouchRecovery": False,
        "faceOpponentOnStart": True,
        "deferCrouchOnNaturalExit": False,
        "airMotion": {
            "takeoffFrame": takeoff,
            "landingFrame": landing,
            "forwardVelocity": frac(3),
            "upwardVelocity": frac(6),
            "gravity": frac(2, 5),
            "horizontalRetention": frac(1),
        },
        "invulnerableFrames": 0,
        "playerPushOffFromFrame": -1,
        "reversals": None,
        "contactResetTicks": None,
        "attacks": attacks,
        "cancels": [],
        "reservedCancels": None,
        "throws": [],
        "projectiles": [build_high_angle_geyser(projectile, landing, startup)],
        "compressProjectileFormation": True,
        "requiresNoActiveProjectiles": False,
        "guardCancel": None,
        "powerCost": 1000,
        "powerCostFrame": 0,
        "requiresNoMaxMode": True,
        "superPause": {"time": 28, "movetime": 28},
        "invulnerabilityWindows": [
            {"firstFrame": 0, "lastFrame": startup - 1, "immunity": "All"},
        ],
    }


def buster_rush_steps() -> list[dict]:
    # Terry.air 3200/3250 elem11 tick35, elem17 tick47. CNS VelSet 15,
    # followed by VelMul .892 each effective tick; contact changes move early.
    from fractions import Fraction
    velocity = Fraction(15)
    result = []
    for tick in range(35, 47):
        result.append({"frame": tick, "x": frac(round(velocity * 1_000_000), 1_000_000)})
        velocity *= Fraction(223, 250)
    return result


def patch_buster_guard_attack(attack: dict) -> bool:
    # CNS3200/3205/3250/3255 guard.velocity10.5; chip has no var(21).
    # The player profile already supplies .85/.82 multiplicative guard friction.
    # Positive legacy friction is required by the common zero-speed invariant.
    desired = {"blockKnockback": frac(21, 2), "groundKnockbackFriction": frac(1),
               "dynamicGuardDamage": {"normalBase": 1, "counterBase": 1,
                                      "useContactDivisor": False, "useVariance": False}}
    changed = any(attack.get(key) != value for key, value in desired.items())
    attack.update(copy.deepcopy(desired))
    return changed


def build_normal_buster_wolf() -> tuple[dict, dict]:
    hitstop_rush = {"hit": {"attackerFrames": 32, "defenderFrames": 34},
                    "block": {"attackerFrames": 32, "defenderFrames": 32}}
    hitstop_explosion = {"hit": {"attackerFrames": 11, "defenderFrames": 32},
                         "block": {"attackerFrames": 11, "defenderFrames": 11}}
    rush_attack = build_super_attack((10, -94, 53, -23), 0, 11, 1, 20, 28,
                                     hitstop_rush, (4.5, 6.5), False)
    explosion = build_super_attack((-10, -145, 128, 0), 0, 0, 1, 20, 20,
                                   hitstop_explosion, (4.5, 6.5), False)
    explosion["retainsGroundGuardOnFollowup"] = True
    patch_buster_guard_attack(rush_attack)
    patch_buster_guard_attack(explosion)
    move = {
        "moveId": "TerryPowerBusterWolf3200",
        "commandId": "BusterWolfA",
        "startupFrames": 35,
        "activeFrames": 12,
        "recoveryFrames": 31,
        "allowedFrom": "GroundIdle",
        "minimumStartDistance": None,
        "maximumStartBodyDistance": None,
        "guardThreatFrames": None,
        "hurtboxTimeline": None,
        "positionSteps": buster_rush_steps(),
        "returnsToCrouch": False,
        "walkOnCrouchRecovery": False,
        "faceOpponentOnStart": True,
        "deferCrouchOnNaturalExit": False,
        "airMotion": None,
        "invulnerableFrames": 0,
        "playerPushOffFromFrame": -1,
        "reversals": None,
        "contactResetTicks": None,
        "attacks": [rush_attack],
        "cancels": [],
        "reservedCancels": None,
        "throws": [],
        "projectiles": [],
        "requiresNoActiveProjectiles": False,
        "guardCancel": None,
        "powerCost": 1000,
        "powerCostFrame": 0,
        "requiresNoMaxMode": True,
        "superPause": {"time": 28, "movetime": 28},
        "invulnerabilityWindows": [
            {"firstFrame": 0, "lastFrame": 31, "immunity": "All"},
        ],
        "contactTransition": {
            "targetMoveId": "TerryPowerBusterWolf3205",
            "earliestTick": 35,
            "latestTick": 46,
        },
    }
    followup = {
        "moveId": "TerryPowerBusterWolf3205",
        "commandId": "BusterWolfA",
        "startupFrames": 6,
        "activeFrames": 1,
        "recoveryFrames": 58,
        "allowedFrom": "GroundIdle",
        "faceOpponentOnStart": False,
        "isFollowUp": True,
        "attacks": [explosion],
        "cancels": [],
        "throws": [],
        "projectiles": [],
        "powerCost": 0,
    }
    return move, followup


def install_move(fighter: dict, desired: dict, changes: list[str]) -> None:
    moves = fighter["moves"]
    index = next((i for i, move in enumerate(moves) if move.get("moveId") == desired["moveId"]), None)
    if index is None:
        moves.append(desired)
        changes.append(f"move {desired['moveId']}")
    elif moves[index] != desired:
        moves[index] = desired
        changes.append(f"refresh move {desired['moveId']}")


def patch_normal_supers(fighter: dict, binding: dict) -> list[str]:
    """R9：补齐普通 High Angle Geyser（3100/3110）与普通 Buster Wolf（3200/3205）。

    原版依据（Terry-H.cns / Terry.air / Terry.cmd）：
    * 3100/3110 普通 High Angle：poweradd -1000、SuperPause 28/28、NotHitBy SCA
      到 elem5、elem4 起步 x=12.5×.86^k、elem6 首击，3101 上升击中，3102 落地后
      由 Helper 3120 喷出单道喷泉。
    * 3200 普通 Buster Wolf：26 帧起手、elem11 冲撞（damage 20/28）、movecontact
      进入 3205 爆炸（damage 20），挥空自然结束。
    * 普通版与 MAX 版差异来自原版：High Angle 普通版仅 1 道喷泉（MAX 5 道），
      Buster Wolf 普通版为单次冲撞+爆炸（MAX 伤害更高）。
    """
    changes: list[str] = []
    moves = {move["moveId"]: move for move in fighter["moves"]}
    template_move = next((move for move in fighter["moves"] if move.get("projectiles")), None)
    require(template_move is not None, "PowerWave projectile template missing")
    projectile_template = template_move["projectiles"][0]
    install_move(fighter, build_high_angle_move(False, projectile_template), changes)
    install_move(fighter, build_high_angle_move(True, projectile_template), changes)
    rush, followup = build_normal_buster_wolf()
    install_move(fighter, rush, changes)
    install_move(fighter, followup, changes)

    # MAX 版本在 MAX 期间复用普通单键入口（原版 State -1 的 var(40)>0 分支）。
    for move_id, command_ids in (
        ("TerryMaxHighAngleGeyser3150", ["HighAngleGeyserB", "HighAngleGeyserD"]),
        ("TerryMaxBusterWolf3250", ["BusterWolfA", "BusterWolfC"]),
    ):
        move = moves.get(move_id)
        if move is None:
            raise SystemExit(f"missing {move_id}")
        if move.get("maxModeCommandIds") != command_ids:
            move["maxModeCommandIds"] = list(command_ids)
            changes.append(f"{move_id}.maxModeCommandIds={command_ids}")

    clips = binding.setdefault("clips", {})
    for state in (3100, 3110, 3101, 3102, 3200, 3205):
        clip = f"state{state}"
        if clip not in clips:
            clips[clip] = {"action": state, "loop": False}
            changes.append(f"clip {clip} -> action {state}")
    if "projectile_TerryPowerHighAngleGeyser3120" not in clips:
        clips["projectile_TerryPowerHighAngleGeyser3120"] = {"action": 3020, "loop": False}
        changes.append("clip projectile_TerryPowerHighAngleGeyser3120 -> action 3020")

    timelines = binding.setdefault("moveTimelines", {})
    desired_timelines = {
        "TerryPowerHighAngleGeyser3100": [
            {"startTick": 0, "clip": "state3100"},
            {"startTick": 43, "clip": "state3101"},
            {"startTick": 73, "clip": "state3102"},
        ],
        "TerryPowerHighAngleGeyser3110": [
            {"startTick": 0, "clip": "state3110"},
            {"startTick": 51, "clip": "state3101"},
            {"startTick": 81, "clip": "state3102"},
        ],
        "TerryPowerBusterWolf3205": [
            {"startTick": 0, "clip": "state3205"},
        ],
    }
    for move_id, timeline in desired_timelines.items():
        if timelines.get(move_id) != timeline:
            timelines[move_id] = timeline
            changes.append(f"moveTimeline {move_id}")

    move_bindings = binding.setdefault("moves", {})
    desired_moves = {
        "TerryPowerHighAngleGeyser3100": {
            "Startup": "state3100", "Active": "state3100", "Recovery": "state3102"},
        "TerryPowerHighAngleGeyser3110": {
            "Startup": "state3110", "Active": "state3110", "Recovery": "state3102"},
        "TerryPowerBusterWolf3200": {
            "Startup": "state3200", "Active": "state3200", "Recovery": "state3200"},
        "TerryPowerBusterWolf3205": {
            "Startup": "state3205", "Active": "state3205", "Recovery": "state3205"},
    }
    for move_id, entry in desired_moves.items():
        if move_bindings.get(move_id) != entry:
            move_bindings[move_id] = entry
            changes.append(f"binding move {move_id}")
    return changes


EFFECT_CLIPS = {
    "sdm_flash_a": 7000,
    "sdm_flash_b": 7001,
    "buster_burst": 3201,
    "buster_burst_b": 3202,
    "buster_explosion": 3206,
    "buster_shock": 3207,
}

EFFECTS = {
    "TerryMaxActivate750": [
        {"tick": 0, "clip": "sdm_flash_a", "offsetX": 0, "offsetY": -60, "layer": 40,
         "duration": ACTIVATION_EFFECT_SOURCE_FRAMES},
    ],
    # 普通 Power Geyser（236236+A/C）：起手与 MAX 版一致的白/橙闪光。
    "TerryPowerGeyserWeak3000": [
        {"tick": 0, "clip": "sdm_flash_a", "offsetX": 0, "offsetY": -85, "layer": 40, "duration": 12,
         "additive": True},
        {"tick": 12, "clip": "sdm_flash_b", "offsetX": 0, "offsetY": -85, "layer": 40, "duration": 16,
         "additive": True},
    ],
    "TerryPowerGeyserStrong3010": [
        {"tick": 0, "clip": "sdm_flash_a", "offsetX": 0, "offsetY": -85, "layer": 40, "duration": 12,
         "additive": True},
        {"tick": 12, "clip": "sdm_flash_b", "offsetX": 0, "offsetY": -85, "layer": 40, "duration": 16,
         "additive": True},
    ],
    "TerryMaxPowerGeyser3050": [
        {"tick": 0, "clip": "sdm_flash_a", "offsetX": 0, "offsetY": -85, "layer": 40, "duration": 12,
         "additive": True},
        {"tick": 12, "clip": "sdm_flash_b", "offsetX": 0, "offsetY": -85, "layer": 40, "duration": 16,
         "additive": True},
    ],
    "TerryMaxHighAngleGeyser3150": [
        {"tick": 0, "clip": "sdm_flash_a", "offsetX": 0, "offsetY": -85, "layer": 40, "duration": 12,
         "additive": True},
        {"tick": 12, "clip": "sdm_flash_b", "offsetX": 0, "offsetY": -85, "layer": 40, "duration": 16,
         "additive": True},
    ],
    "TerryMaxBusterWolf3250": [
        {"tick": 0, "clip": "sdm_flash_a", "offsetX": 0, "offsetY": -85, "layer": 40, "duration": 12,
         "additive": True},
        {"tick": 12, "clip": "sdm_flash_b", "offsetX": 0, "offsetY": -85, "layer": 40, "duration": 16,
         "additive": True},
    ],
    "TerryMaxBusterWolf3255": [
        {"tick": 2, "clip": "buster_explosion", "offsetX": -28, "offsetY": -10, "layer": 46,
         "duration": 24},
        {"tick": 2, "clip": "buster_shock", "offsetX": -28, "offsetY": -10, "layer": 44, "duration": 24,
         "additive": True},
    ],
    "TerryPowerHighAngleGeyser3100": [
        {"tick": 0, "clip": "sdm_flash_a", "offsetX": 0, "offsetY": -85, "layer": 40, "duration": 12,
         "additive": True},
        {"tick": 12, "clip": "sdm_flash_b", "offsetX": 0, "offsetY": -85, "layer": 40, "duration": 16,
         "additive": True},
    ],
    "TerryPowerHighAngleGeyser3110": [
        {"tick": 0, "clip": "sdm_flash_a", "offsetX": 0, "offsetY": -85, "layer": 40, "duration": 12,
         "additive": True},
        {"tick": 12, "clip": "sdm_flash_b", "offsetX": 0, "offsetY": -85, "layer": 40, "duration": 16,
         "additive": True},
    ],
    "TerryPowerBusterWolf3200": [
        {"tick": 0, "clip": "sdm_flash_a", "offsetX": 0, "offsetY": -85, "layer": 40, "duration": 12,
         "additive": True},
        {"tick": 12, "clip": "sdm_flash_b", "offsetX": 0, "offsetY": -85, "layer": 40, "duration": 16,
         "additive": True},
    ],
    "TerryPowerBusterWolf3205": [
        {"tick": 2, "clip": "buster_explosion", "offsetX": -28, "offsetY": -10, "layer": 46,
         "duration": 24},
        {"tick": 2, "clip": "buster_shock", "offsetX": -28, "offsetY": -10, "layer": 44, "duration": 24,
         "additive": True},
    ],
}


MOVE_SOUNDS = {
    # MAX 爆气：原版 State 750 AnimElem=1 语音 + AnimElem=3 爆气声（s10,13 / s8,1）。
    "TerryMaxActivate750": [
        {"tick": 0, "sound": "res://data/audio/voice/terry-max-voice.wav", "original": "10,13"},
        {"tick": 8, "sound": "res://data/audio/voice/terry-max-burst.wav", "original": "8,1"},
    ],
    # 地面 CD / 空中 CD：原版 State 250/255/650 AnimElem=1 的挥击语音（s10,11）。
    "TerryGroundBlowback250": [
        {"tick": 0, "sound": "res://data/audio/voice/terry-blowback.wav", "original": "10,11"},
    ],
    "TerryAirBlowback650": [
        {"tick": 0, "sound": "res://data/audio/voice/terry-blowback.wav", "original": "10,11"},
    ],
    # 超必杀起手闪光：原版 Helper 7000/7010 time=4 的 s9,0。
    "TerryPowerGeyserWeak3000": [
        {"tick": 4, "sound": "res://data/audio/voice/terry-attack.wav", "original": "9,0"},
        {"tick": 10, "sound": "res://data/audio/voice/terry-geyser.wav", "original": "10,30"},
        {"tick": 39, "sound": "res://data/audio/voice/terry-geyser-finish.wav", "original": "10,31"},
        {"tick": 40, "sound": "res://data/audio/voice/terry-geyser-hit.wav", "original": "6,1"},
    ],
    "TerryPowerGeyserStrong3010": [
        {"tick": 4, "sound": "res://data/audio/voice/terry-attack.wav", "original": "9,0"},
        {"tick": 10, "sound": "res://data/audio/voice/terry-geyser.wav", "original": "10,30"},
        {"tick": 40, "sound": "res://data/audio/voice/terry-geyser-finish.wav", "original": "10,31"},
        {"tick": 41, "sound": "res://data/audio/voice/terry-geyser-hit.wav", "original": "6,1"},
    ],
    "TerryMaxPowerGeyser3050": [
        {"tick": 4, "sound": "res://data/audio/voice/terry-attack.wav", "original": "9,0"},
        {"tick": 10, "sound": "res://data/audio/voice/terry-geyser.wav", "original": "10,30"},
        {"tick": 43, "sound": "res://data/audio/voice/terry-geyser-finish.wav", "original": "10,31"},
        {"tick": 44, "sound": "res://data/audio/voice/terry-geyser-hit.wav", "original": "6,1"},
    ],
    "TerryMaxPowerGeyser3050Weak": [
        {"tick": 4, "sound": "res://data/audio/voice/terry-attack.wav", "original": "9,0"},
        {"tick": 10, "sound": "res://data/audio/voice/terry-geyser.wav", "original": "10,30"},
        {"tick": 43, "sound": "res://data/audio/voice/terry-geyser-finish.wav", "original": "10,31"},
        {"tick": 44, "sound": "res://data/audio/voice/terry-geyser-hit.wav", "original": "6,1"},
    ],
    "TerryMaxPowerGeyser3050Strong": [
        {"tick": 4, "sound": "res://data/audio/voice/terry-attack.wav", "original": "9,0"},
        {"tick": 10, "sound": "res://data/audio/voice/terry-geyser.wav", "original": "10,30"},
        {"tick": 43, "sound": "res://data/audio/voice/terry-geyser-finish.wav", "original": "10,31"},
        {"tick": 44, "sound": "res://data/audio/voice/terry-geyser-hit.wav", "original": "6,1"},
    ],
    # High Angle Geyser：原版 State 3100/3110/3150 起手 s10,32；3101/3151 上升 s3,1；
    # 3102/3152 落地 s4,0 + 最终喷发 s10,31 + s6,1。
    "TerryPowerHighAngleGeyser3100": [
        {"tick": 4, "sound": "res://data/audio/voice/terry-attack.wav", "original": "9,0"},
        {"tick": 8, "sound": "res://data/audio/voice/terry-highangle.wav", "original": "10,32"},
        {"tick": 48, "sound": "res://data/audio/voice/terry-rise.wav", "original": "3,1"},
        {"tick": 81, "sound": "res://data/audio/voice/terry-land.wav", "original": "4,0"},
        {"tick": 82, "sound": "res://data/audio/voice/terry-geyser-finish.wav", "original": "10,31"},
        {"tick": 83, "sound": "res://data/audio/voice/terry-geyser-hit.wav", "original": "6,1"},
    ],
    "TerryPowerHighAngleGeyser3110": [
        {"tick": 4, "sound": "res://data/audio/voice/terry-attack.wav", "original": "9,0"},
        {"tick": 8, "sound": "res://data/audio/voice/terry-highangle.wav", "original": "10,32"},
        {"tick": 48, "sound": "res://data/audio/voice/terry-rise.wav", "original": "3,1"},
        {"tick": 81, "sound": "res://data/audio/voice/terry-land.wav", "original": "4,0"},
        {"tick": 82, "sound": "res://data/audio/voice/terry-geyser-finish.wav", "original": "10,31"},
        {"tick": 83, "sound": "res://data/audio/voice/terry-geyser-hit.wav", "original": "6,1"},
    ],
    "TerryMaxHighAngleGeyser3150": [
        {"tick": 4, "sound": "res://data/audio/voice/terry-attack.wav", "original": "9,0"},
        {"tick": 8, "sound": "res://data/audio/voice/terry-highangle.wav", "original": "10,32"},
        {"tick": 48, "sound": "res://data/audio/voice/terry-rise.wav", "original": "3,1"},
        {"tick": 81, "sound": "res://data/audio/voice/terry-land.wav", "original": "4,0"},
        {"tick": 82, "sound": "res://data/audio/voice/terry-geyser-finish.wav", "original": "10,31"},
        {"tick": 83, "sound": "res://data/audio/voice/terry-geyser-hit.wav", "original": "6,1"},
    ],
    # Buster Wolf：原版 State 3200/3250 起手 s10,49 + 冲撞 s12,9；
    # 3205/3255 爆炸 s10,50 + s12,10。
    # 冲撞段只保留起手语音；命中/爆炸语音属于 movecontact 后的 3205。
    "TerryPowerBusterWolf3200": [
        {"tick": 4, "sound": "res://data/audio/voice/terry-attack.wav", "original": "9,0"},
        {"tick": 8, "sound": "res://data/audio/voice/terry-buster.wav", "original": "10,49"},
    ],
    "TerryPowerBusterWolf3205": [
        {"tick": 0, "sound": "res://data/audio/voice/terry-buster-finish.wav", "original": "10,50"},
        {"tick": 2, "sound": "res://data/audio/voice/terry-buster-explosion.wav", "original": "12,10", "volumeDb": -6},
    ],
    "TerryMaxBusterWolf3250": [
        {"tick": 4, "sound": "res://data/audio/voice/terry-attack.wav", "original": "9,0"},
        {"tick": 8, "sound": "res://data/audio/voice/terry-buster.wav", "original": "10,49"},
    ],
    "TerryMaxBusterWolf3255": [
        {"tick": 0, "sound": "res://data/audio/voice/terry-buster-finish.wav", "original": "10,50"},
        {"tick": 2, "sound": "res://data/audio/voice/terry-buster-explosion.wav", "original": "12,10", "volumeDb": -6},
    ],
}


def patch_power_geyser_launch(fighter: dict) -> list[str]:
    """Terry-H.cns 3020/3060: ground.velocity has Y and fall=1.

    Mode2 inherited 1070's airborne-only flag through the projectile template.
    Timeline payloads override the fallback hit, so repair both explicitly.
    This patch is restricted to the player Power Geyser family.
    """
    changes: list[str] = []
    for move in fighter["moves"]:
        if not move["moveId"].startswith(("TerryPowerGeyser", "TerryMaxPowerGeyser",
                                               "TerryPowerHighAngleGeyser", "TerryMaxHighAngleGeyser")):
            continue
        for projectile in move.get("projectiles", []):
            for span in projectile["timeline"]["hitSpans"]:
                if span.get("guardDamage") != 9:
                    span["guardDamage"] = 9
                    changes.append(f"{move['moveId']}: original helper guard chip")
                for wave_only in ("clashHitbox", "requiresTargetAheadOfOwner"):
                    if wave_only in span:
                        del span[wave_only]
                        changes.append(f"{move['moveId']}: remove wave-only {wave_only}")
            hits = [projectile["hit"]] + [s["hit"] for s in projectile["timeline"]["hitSpans"]]
            for hit in hits:
                for key, value in (("guardDamage", 9), ("blockKnockback", frac(21, 2)),
                                   ("groundKnockbackFriction", frac(1)), ("retainsGroundGuardOnFollowup", True)):
                    if hit.get(key) != value:
                        hit[key] = copy.deepcopy(value)
                        changes.append(f"{move['moveId']}: original helper {key}")
                if hit.get("launchOnAirborneOnly") is not False:
                    hit["launchOnAirborneOnly"] = False
                    changes.append(f"{move['moveId']}/{projectile['projectileTypeId']}: ground launch")
    return changes


def patch_geyser_reactions(fighter: dict, binding: dict, mode2: bool) -> list[str]:
    """Player-only CNS3020/3060 reaction contracts, including the actual mode2 Anim3055 branch."""
    before = json.dumps((fighter, binding), sort_keys=True)
    for variant in (0, 1, 2):
        for phase, action in {"flight": 5050+variant, "descend": 5060+variant,
                              "Impact": 5100+variant, "Bounce": 5160+variant,
                              "LyingImpact": 5170+variant, "Lying": 5110+variant,
                              "Wakeup": 5120+variant}.items():
            binding["clips"][f"launch_authored_{phase}_{variant}"] = {
                "action": action, "clock": "phase", "loop": False}

    def profile(kind: str, bounce: dict) -> dict:
        # Pinned Terry common states5100/5101/5110/5120 + AIR variants.
        return {"impactFrames": 4, "bounceHorizontalRetention": frac(3, 4),
                "bounceVerticalVelocity": bounce, "bounceGravity": frac(1, 2),
                "lieDownFrames": 13, "wakeupFrames": 27 if kind in ("Up", "DiagonalUp") else 25,
                "riseFrames": 8, "lieImpactFrames": 3, "transitionGravitySteps": 2,
                "animationType": kind, "liftFrames": {"Up": 13, "DiagonalUp": 12, "Back": 9}.get(kind, 1)}

    for move in fighter["moves"]:
        mid = move["moveId"]
        if "Geyser" not in mid:
            continue
        maximum = mid.startswith("TerryMaxPowerGeyser")
        if "HighAngle" in mid:
            for attack in move.get("attacks", []):
                attack["dynamicGuardDamage"] = {"normalBase": 1, "counterBase": 1,
                    "useContactDivisor": False, "useVariance": False}
                # CNS3100/3110/3150 initial grounded contact has zero guard velocity.
                # The following3101 contacts use10.5 and the first of them pauses11/11.
                later = attack["contactGroup"] != 1
                attack["blockKnockback"] = frac(21, 2) if later else frac(0)
                attack["groundKnockbackFriction"] = frac(1) if later else frac(0)
                if attack["contactGroup"] == 2:
                    attack["hitstopByOutcome"]["block"] = {"attackerFrames": 11, "defenderFrames": 11}
        if maximum and mode2:
            # CNS3050 changes Anim to3055 for var10=2. Helpers are3000/3002/3001,
            # not the default3050 branch's3000/3000/3001.
            move.update(startupFrames=39, activeFrames=110, recoveryFrames=1,
                        invulnerabilityWindows=[{"firstFrame": 0, "lastFrame": 38, "immunity": "All"}])
            binding["clips"]["state3055"] = {"action": 3055, "loop": False}
            binding["moves"][mid] = {phase: "state3055" for phase in ("Startup", "Active", "Recovery")}
            binding.setdefault("moveTimelines", {})[mid] = [{"startTick": 0, "clip": "state3055"}]
            for projectile, tick, offset, vx, vy, gravity in zip(move["projectiles"],
                    (0, 12, 55), (16, 16, 80), (frac(9, 2), frac(2), frac(6)),
                    (frac(13, 2), frac(10), frac(9)), (frac(9, 20), frac(1, 2), frac(1, 2))):
                projectile["spawnAtActiveFrame"] = tick
                if tick == 12:
                    projectile["projectileTypeId"] = "TerryMaxGeyser3002"
                    binding["clips"]["projectile_TerryMaxGeyser3002"] = {"action": 3020, "loop": False}
                for hit in [projectile["hit"]]+[s["hit"] for s in projectile["timeline"]["hitSpans"]]:
                    hit.update(offsetForward=frac(offset), launchVelocityX=vx, launchVelocityY=vy)
                for span in projectile["timeline"]["hitSpans"]:
                    span["launchGravity"] = gravity
        for projectile in move.get("projectiles", []):
            pid = projectile["projectileTypeId"]
            kind = ("Up" if not maximum and mid.startswith("TerryPowerGeyser") or pid.endswith("3002")
                    else "DiagonalUp" if pid.endswith("3001") else "Standard")
            bounce = frac(3) if kind == "DiagonalUp" else frac(7, 2) if kind == "Up" else frac(9, 2)
            if "HighAngle" in mid:
                bounce = frac(7, 2)  # CNS3120/3160 explicitly set fall.yvelocity=-3.5.
            for span in projectile["timeline"]["hitSpans"]:
                span["launchReaction"] = profile(kind, bounce)
                if kind == "Standard":
                    span["airLaunchReaction"] = profile("Back", bounce)
                else:
                    span.pop("airLaunchReaction", None)
                if mid.startswith("TerryPowerGeyser"):
                    span["dynamicDamage"].update(normalBase=37, counterBase=48)
                elif maximum:
                    span["dynamicDamage"].update(normalBase=21, counterBase=32)
                elif mid.startswith("TerryPowerHighAngleGeyser"):
                    span["dynamicDamage"].update(normalBase=13, counterBase=23)
                elif mid.startswith("TerryMaxHighAngleGeyser"):
                    span["dynamicDamage"].update(normalBase=8, counterBase=16)
    return ["source-authored Geyser reaction/formation contracts"] if json.dumps((fighter, binding), sort_keys=True) != before else []


def patch_damage_variance(fighter: dict) -> list[str]:
    """玩家反馈：删除伤害浮动，每个招式的伤害固定。

    原版 Terry 的 damageRules.varianceMaximum=2；正式玩家配置统一设为 0，
    使同一招式在相同条件下始终造成相同伤害。counter/combo 倍率属于独立机制，不在此列。
    """
    rules = fighter.get("damageRules")
    if rules is None:
        return []
    if rules.get("varianceMaximum") == 0:
        return []
    rules["varianceMaximum"] = 0
    return ["damageRules.varianceMaximum=0"]


def patch_wave_reach(fighter: dict) -> list[str]:
    """模式 2 能量波从手前 64 单位生成，近身/板边会越过对手导致无判定。

    保持原版生成位置与飞行速度，只把 timeline 判定的后缘延伸到角色身前，
    使贴身的对手也能被波穿过并命中。
    """
    changes: list[str] = []
    for move in fighter["moves"]:
        if move.get("moveId") != "TerryPowerWave1050":
            continue
        for projectile in move.get("projectiles", []):
            if projectile.get("projectileTypeId") != "TerryPowerWave1070":
                continue
            spans = projectile["timeline"]["hitSpans"]
            desired = []
            for span in spans:
                normal = copy.deepcopy(span)
                normal["localHitbox"]["minX"] = frac(-12)
                normal.pop("requiresTargetAheadOfOwner", None)
                normal.pop("clashHitbox", None)
                if span["firstFrame"] == 1:
                    initial = copy.deepcopy(normal)
                    initial["lastFrame"] = 1
                    initial["clashHitbox"] = copy.deepcopy(normal["localHitbox"])
                    initial["requiresTargetAheadOfOwner"] = True
                    initial["localHitbox"]["minX"] = frac(-76)
                    desired.append(initial)
                    normal["firstFrame"] = 2
                if normal["firstFrame"] <= normal["lastFrame"]:
                    desired.append(normal)
            if spans != desired:
                projectile["timeline"]["hitSpans"] = desired
                changes.append("TerryPowerWave1070: spawn-only close contact compensation")
    return changes


def patch_sounds(binding: dict) -> list[str]:
    """R9: per-move authentic SND samples replace the old MoveId substring heuristic."""
    changes: list[str] = []
    sounds = binding.setdefault("moveSounds", {})
    for move_id, entries in MOVE_SOUNDS.items():
        if sounds.get(move_id) != entries:
            sounds[move_id] = entries
            changes.append(f"moveSounds for {move_id}")
    return changes


def patch_effects(binding: dict) -> list[str]:
    changes: list[str] = []
    clips = binding.setdefault("clips", {})
    for name, action in EFFECT_CLIPS.items():
        if name not in clips:
            clips[name] = {"action": action, "loop": False}
            changes.append(f"effect clip {name}={action}")
    effects = binding.setdefault("effects", {})
    for move_id, entries in EFFECTS.items():
        if effects.get(move_id) != entries:
            effects[move_id] = entries
            changes.append(f"effects for {move_id}")
    return changes


# 固定CNS的94个显式hitflag均不含D（倒地）；M是H/L站蹲合并，不能把L解释为倒地。
# native common_kof的5101反弹仍为StateType L，Ikemen要求HF_D才能命中。
# 空中/下落（F）与倒地资格分开。正式玩家配置统一写入数据驱动的
# `rejectsLyingTargets`，由公共命中资格过滤（HitDetection.CanHitTarget）执行，
# 不为 5C 单独硬编码。若未来确有原版证据支持追地，在此登记例外即可。
ALLOWS_LYING_TARGETS: set[str] = set()


def patch_lying_rejection(fighter: dict) -> list[str]:
    changes: list[str] = []
    for move in fighter["moves"]:
        move_id = move["moveId"]
        if move_id in ALLOWS_LYING_TARGETS:
            continue
        targets = list(move.get("attacks") or [])
        for projectile in move.get("projectiles") or []:
            if projectile.get("hit"):
                targets.append(projectile["hit"])
            for span in (projectile.get("timeline") or {}).get("hitSpans") or []:
                if span.get("hit"):
                    targets.append(span["hit"])
        for attack in targets:
            if attack.get("rejectsLyingTargets") is not True:
                attack["rejectsLyingTargets"] = True
                changes.append(f"{move_id}: rejectsLyingTargets=true")
    return changes


def patch_clearance(fighter: dict) -> list[str]:
    push = fighter.setdefault("originalPush", {"height": {"numerator": 60, "denominator": 1}})
    changes: list[str] = []
    if "airCrossoverClearance" in push:
        del push["airCrossoverClearance"]
        changes.append("remove legacy fixed airCrossoverClearance")
    if push.get("sweepAirCrossover") is not True:
        push["sweepAirCrossover"] = True
        changes.append("originalPush.sweepAirCrossover=true")
    neutral = fighter.get("neutralAirHurtboxes")
    # The original Terry actions 41/42/43/49 have the same Clsn2.
    # This generator touches only the formal Terry profiles.
    if neutral and fighter.get("directionalAirHurtboxes") != neutral:
        fighter["directionalAirHurtboxes"] = copy.deepcopy(neutral)
        changes.append("directionalAirHurtboxes from audited AIR 42/43/49")
    if push.get("wallKnockbackTransfer") is not True:
        push["wallKnockbackTransfer"] = True
        changes.append("originalPush.wallKnockbackTransfer=true")
    return changes


def is_super_move(move: dict) -> bool:
    """超必杀（含 MAX 变体）判定：消费能量或 MAX 门禁。"""
    return bool(
        move.get("powerCost", 0) > 0
        or move.get("powerCostInMaxMode") is not None
        or move.get("maxMode") is not None
        or move.get("requiresMaxMode") is True
    )


def patch_super_cancels(fighter: dict) -> list[str]:
    """只允许普通拳脚/特殊技取消超必杀，并清理旧配置中的非法关系。

    仅改正式玩家配置；历史 Stage32/33 配置不包含这些取消规则。取消目标仍由
    FighterStateMachine 的能量/MAX 门禁检查（不能免费发动）。生成器同时承担
    “纠正旧配置”的职责：普通必杀/超必杀来源上的超必杀目标会被删除，允许来源上的
    超必杀规则会被规范化为唯一一条（幂等）。
    """
    moves = {move["moveId"]: move for move in fighter["moves"]}
    before = {move_id: copy.deepcopy(move.get("cancels")) for move_id, move in moves.items()}
    super_targets = [target for target in SUPER_CANCEL_TARGETS if target in moves]
    missing = [target for target, move in moves.items()
               if is_super_move(move) and target not in super_targets
               and target not in SUPER_CANCEL_EXCLUDE]
    if missing:
        raise SystemExit(f"super moves missing from cancel targets: {sorted(missing)}")
    super_target_set = set(super_targets)
    allowed_sources = set(SUPER_CANCEL_SOURCES)

    for move_id, move in moves.items():
        command_id = move.get("commandId")
        cancels = move.get("cancels")
        if command_id in SPECIAL_MOVE_COMMAND_IDS and move_id in allowed_sources:
            raise SystemExit(f"special move cannot be an allowed super-cancel source: {move_id}")
        if not cancels:
            continue
        is_allowed_source = move_id in allowed_sources
        kept = [rule for rule in cancels if rule.get("targetMoveId") not in super_target_set]
        if len(kept) != len(cancels):
            move["cancels"] = kept

    for source_id in SUPER_CANCEL_SOURCES:
        source = moves.get(source_id)
        if source is None:
            continue
        total = source["startupFrames"] + source["activeFrames"] + source["recoveryFrames"]
        desired = []
        for target_id in super_targets:
            if target_id == source_id:
                continue
            desired.append({
                "targetMoveId": target_id,
                "windowFirstFrame": 1,
                "windowLastFrame": max(1, total - 1),
                "phases": "Active,Recovery",
                "requiresHitConfirm": True,
                "requiresBlockConfirm": True,
                "allowWhiff": False,
                "maximumInputAge": 24,
            })
        existing = source.get("cancels") or []
        kept = [rule for rule in existing if rule.get("targetMoveId") not in super_target_set]
        source["cancels"] = kept + desired

    changes: list[str] = []
    for move_id, move in moves.items():
        if before.get(move_id) != move.get("cancels"):
            changes.append(f"super cancel rules updated for {move_id}")
    return changes


def patch_roll_immunity(fighter: dict) -> list[str]:
    # Protect from the first executed AB frame, not the input recognition delay.
    # Recovery, throw eligibility and original PlayerPush timing are unchanged.
    changes = []
    for move in fighter["moves"]:
        if move["moveId"] not in {"TerryDodgeForward700", "TerryDodgeForward700N", "TerryDodgeBack710",
                                  "TerryGuardCancelForward700", "TerryGuardCancelBack710"}:
            continue
        last = move["startupFrames"] + move["activeFrames"] - 1
        window = [{"firstFrame": 0, "lastFrame": last,
                   "immunity": "Strike,Projectile"}]
        if move.get("invulnerabilityWindows") != window:
            move["invulnerabilityWindows"] = window
            changes.append(f"{move['moveId']}: strike/projectile immunity from AB entry through active")
    return changes


# Explicit seed for these two *generated player profiles*. No runtime category/command inference:
# omission in a loaded character file always means zero. Keep this independent of cancel permissions.
BUFFERED_PLAYER_MOVES = {
    "TerryStandLightPunch205", "TerryStandLightPunch200", "TerryCrouchLightPunch400",
    "TerryStandHeavyPunch215", "TerryStandHeavyPunch210", "TerryCrouchHeavyPunch410",
    "TerryStandLightKick235", "TerryStandLightKick230", "TerryCrouchLightKick430",
    "TerryStandHeavyKick245", "TerryStandHeavyKick240", "TerryCrouchHeavyKick440",
    "TerryBackKnuckle300", "TerryRisingUpper310",
    "TerryAirLightPunch600", AIR_NEW_LIGHT, AIR_NEW_HEAVY, "TerryAirHeavyKick640",
}


# These legacy player specials are generated before R18A/B add their moves.
BUFFERED_LEGACY_PLAYER_SPECIALS = {
    "TerryPowerWave1000", "TerryPowerWave1050",
    "TerryRisingTackle1200", "TerryRisingTackle1210",
}

def seed_move_buffers(fighter: dict) -> list[str]:
    """Only seed missing fields; retain explicit editor values including zero and blacklists."""
    require(fighter.get("schemaVersion") == 2, "Expected the schema v2 player profile")
    changes = []
    for move in fighter["moves"]:
        move_id = move["moveId"]
        frames = 11 if move_id in BUFFERED_PLAYER_MOVES else 5 if move_id in BUFFERED_LEGACY_PLAYER_SPECIALS else None
        if frames is not None and "actionBufferFrames" not in move:
            move["actionBufferFrames"] = frames
            changes.append(f"{move_id}: actionBufferFrames={frames}")
    return changes


def migrate_move_buffers(write: bool) -> list[str]:
    """Update generated player inputs without requiring research ROMs or rewriting unrelated settings."""
    pending = []
    changes = []
    for folder, name in PROFILES:
        path = CHARACTERS / folder / name
        fighter = json.loads(path.read_text(encoding="utf-8-sig"))
        missing = BUFFERED_PLAYER_MOVES - {move["moveId"] for move in fighter["moves"]}
        require(not missing, f"{folder}: incomplete player profile: {sorted(missing)}")
        added = seed_move_buffers(fighter)
        if added:
            pending.append((path, fighter))
            changes += [f"{folder}: {change}" for change in added]
    if write:
        for path, fighter in pending:
            path.write_text(json.dumps(fighter, ensure_ascii=False, indent=2) + "\n", encoding="utf-8-sig")
    return changes


PLAYER_SPECIAL_IDS = {
    "default": BUFFERED_LEGACY_PLAYER_SPECIALS - {"TerryPowerWave1050"} | {"TerryPowerWave1010"},
    "mode2": {"TerryPowerWave1050", "TerryPowerWave1060"},
}
for _mode_ids in PLAYER_SPECIAL_IDS.values():
    _mode_ids.update(("TerryBurnKnuckle1100", "TerryBurnKnuckle1110", "TerryCrackShoot1300", "TerryCrackShoot1310"))


def migrate_special_buffers(write: bool) -> list[str]:
    """Explicit five-frame migration for both current R18-B player profiles."""
    pending = []
    changes = []
    for folder, filename in PROFILES:
        path = CHARACTERS / folder / filename
        fighter = json.loads(path.read_text(encoding="utf-8-sig"))
        require(fighter.get("schemaVersion") == 2, f"{folder}: expected player schema v2")
        wanted = PLAYER_SPECIAL_IDS[filename.split(".")[0]]
        by_id = {move["moveId"]: move for move in fighter["moves"]}
        require(wanted <= by_id.keys(), f"{folder}: incomplete R18-B special slots: {sorted(wanted - by_id.keys())}")
        updates = []
        for move_id in sorted(wanted):
            move = by_id[move_id]
            if move.get("actionBufferFrames") != 5:
                move["actionBufferFrames"] = 5
                updates.append(f"{folder}: {move_id}: actionBufferFrames=5")
        if updates:
            pending.append((path, fighter))
            changes.extend(updates)
    if write:
        for path, fighter in pending:
            path.write_text(json.dumps(fighter, ensure_ascii=False, indent=2) + "\n", encoding="utf-8-sig")
    return changes


def patch_air_recovery_clip(binding: dict) -> list[str]:
    # Wing hurt6 enters the back-jump tuck/inversion. Use our own AIR 43 from the
    # first group-43 frame, skipping its upright jump startup and AIR 5210's hit reaction.
    desired = {"action": 43, "clock": "phase", "firstFrame": 3, "loop": False}
    if binding["clips"].get("launch_AirTech") == desired:
        return []
    binding["clips"]["launch_AirTech"] = desired
    return ["air recovery: own AIR 43 flip from element 3, no upright startup/ground recovery"]


def migrate_air_recovery(write: bool) -> list[str]:
    changes = []
    for folder, name in PROFILES:
        path = CHARACTERS / folder / "binding.json"
        binding = json.loads(path.read_text(encoding="utf-8-sig"))
        manifest = json.loads(path.with_name("manifest.json").read_text(encoding="utf-8-sig"))
        action = next((action for action in manifest["actions"] if action["action"] == 43), None)
        require(action is not None and len(action["frames"]) > 3 and
                (action["frames"][3]["group"], action["frames"][3]["image"]) == (43, 0),
                "Missing own AIR 43 aerial tuck")
        changed = patch_air_recovery_clip(binding)
        changes += [folder + ": " + item for item in changed]
        if changed and write:
            path.write_text(json.dumps(binding, ensure_ascii=False, indent=2)+"\n", encoding="utf-8-sig")
    return changes


def patch_profile(folder: str, name: str, write: bool) -> list[str]:
    fighter_path = CHARACTERS / folder / name
    binding_path = CHARACTERS / folder / "binding.json"
    fighter = json.loads(fighter_path.read_text(encoding="utf-8-sig"))
    binding = json.loads(binding_path.read_text(encoding="utf-8-sig"))
    before_fighter = json.dumps(fighter, sort_keys=True)
    before_binding = json.dumps(binding, sort_keys=True)

    changes = fix_air_moves(fighter, binding)
    changes += patch_air_recovery_clip(binding)
    changes += fix_ground_commands(fighter)
    changes += patch_commands(fighter)
    if upgrade_player_schema(fighter):
        changes.append("player schema v2 standard MAX cut-in")
    changes += patch_roll_immunity(fighter)
    if fighter.get("continueGroundGuardWhileHeld") is not True:
        fighter["continueGroundGuardWhileHeld"] = True
        changes.append("hold valid standing/crouching guard through grounded blockstun")
    changes += patch_normal_supers(fighter, binding)
    changes += patch_buster_wolf(fighter, binding)
    changes += patch_effects(binding)
    changes += patch_sounds(binding)
    changes += patch_lying_rejection(fighter)
    changes += patch_clearance(fighter)
    changes += patch_super_cancels(fighter)
    for command in fighter["commands"]:
        motion = (len(command.get("directions", [])) > 1
                  and command.get("maxSequenceFrames", 1) > 1
                  and "Neutral" not in command["directions"]
                  and not command.get("chargeHoldFrames", 0))
        if motion:
            # Wing aggregates attacks for20ms. The player's existing normal-button
            # arbitration waits2ticks; accept an edge within that same bounded window.
            if command.get("matchHeldMotion") and command.get("buttonToleranceFrames", 0) != 2:
                command["buttonToleranceFrames"] = 2
                changes.append(f"{command['commandId']}: 2-tick keyboard attack edge")
            if not command.get("transitionGapFrames", 0):
                command["transitionGapFrames"] = 4
                command["transitionGapEntries"] = 4
                changes.append(f"{command['commandId']}: bounded diagonal transitions")
            if command.get("keyboardOverlapDirections") is not True:
                command["keyboardOverlapDirections"] = True
                changes.append(f"{command['commandId']}: keyboard overlap history")
            # Existing held-motion normals already skip neutral entries under their
            # source release timer. Only replace a declared cumulative gap budget.
            if command.get("neutralGapFrames", 0) > 0 and command.get("keyboardNeutralGapFrames") != 12:
                command["keyboardNeutralGapFrames"] = 12
                changes.append(f"{command['commandId']}: per-step keyboard neutral gap")
            elif not command.get("neutralGapFrames", 0) and "keyboardNeutralGapFrames" in command:
                del command["keyboardNeutralGapFrames"]
                changes.append(f"{command['commandId']}: preserve held-motion release timer")
        elif "keyboardOverlapDirections" in command:
            del command["keyboardOverlapDirections"]
            changes.append(f"{command['commandId']}: retain SOCD reservation direction")
        if not motion and "keyboardNeutralGapFrames" in command:
            del command["keyboardNeutralGapFrames"]
            changes.append(f"{command['commandId']}: retain strict non-motion gap policy")
    changes += patch_damage_variance(fighter)
    if fighter.get("damageRules") and not fighter["damageRules"].get("counterAirAttacks"):
        fighter["damageRules"]["counterAirAttacks"] = True
        changes.append("opt in to active air-normal Counter detection")
    changes += patch_power_geyser_launch(fighter)
    changes += patch_geyser_reactions(fighter, binding, folder.endswith("mode2"))
    for move in fighter["moves"]:
        if move.get("projectiles") and "Geyser" in move["moveId"]:
            if move.get("compressProjectileFormation") is not True:
                move["compressProjectileFormation"] = True
                changes.append(f"{move['moveId']}: opt-in formation compression")
    for move in fighter["moves"]:
        if move["moveId"] in ("TerryMaxBusterWolf3250", "TerryMaxBusterWolf3255"):
            for attack in move["attacks"]:
                if patch_buster_guard_attack(attack):
                    changes.append(f"{move['moveId']}: restore guard chip and pushback")
        if move["moveId"] == "TerryMaxBusterWolf3250":
            for attack in move["attacks"]:
                if (attack["dynamicDamage"]["normalBase"], attack["dynamicDamage"]["counterBase"]) != (34, 42):
                    attack["dynamicDamage"].update(normalBase=34, counterBase=42)
                    changes.append("3250: original two-stage branch34/42 normal/Counter")
        if move["moveId"] in ("TerryPowerBusterWolf3205", "TerryMaxBusterWolf3255"):
            for attack in move["attacks"]:
                if attack.get("retainsGroundGuardOnFollowup") is not True:
                    attack["retainsGroundGuardOnFollowup"] = True
                    changes.append(f"{move['moveId']}: preserve blocked rush guard")
        if move["moveId"] in ("TerryPowerBusterWolf3200", "TerryMaxBusterWolf3250"):
            move["activeFrames"] = 12
            move["recoveryFrames"] = 31
            desired = buster_rush_steps()
            if move.get("positionSteps") != desired:
                move["positionSteps"] = desired
                changes.append(f"{move['moveId']}: original decaying rush")
    changes += patch_buster_finisher(fighter, binding, fighter_path.with_name("manifest.json"))
    changes += patch_wave_reach(fighter)
    changes += seed_move_buffers(fighter)
    for move in fighter["moves"]:
        tier = SUPER_PRESENTATION_TIERS.get(move["moveId"])
        if tier is not None and move.get("superTier") != tier:
            move["superTier"] = tier
            changes.append(f'Metadata: {move["moveId"]} superTier={tier}')

    if write and json.dumps(fighter, sort_keys=True) != before_fighter:
        fighter_path.write_text(json.dumps(fighter, ensure_ascii=False, indent=2) + "\n", encoding="utf-8-sig")
    if write and json.dumps(binding, sort_keys=True) != before_binding:
        binding_path.write_text(json.dumps(binding, ensure_ascii=False, indent=2) + "\n", encoding="utf-8-sig")
    if json.dumps(fighter, sort_keys=True) == before_fighter and json.dumps(binding, sort_keys=True) == before_binding:
        return []
    return changes


MOVE_NAMES = {
    "zh_CN.json": {
        "move.TerryMaxActivate750": "MAX 爆气",
        "move.TerryHeavyPunchThrow800": "重拳投",
        "move.TerryHeavyKickThrow805": "重脚投",
        "move.TerryGuardCancelBlowback255": "防御取消吹飞",
        "move.TerryPowerGeyserWeak3000": "能量喷泉·弱",
        "move.TerryPowerGeyserStrong3010": "能量喷泉·强",
        "move.TerryPowerHighAngleGeyser3100": "高角喷泉·弱",
        "move.TerryPowerHighAngleGeyser3110": "高角喷泉·强",
        "move.TerryPowerBusterWolf3200": "狼獾冲击",
        "move.TerryPowerBusterWolf3205": "狼獾冲击·爆炸",
        "move.TerryMaxPowerGeyser3050": "MAX 能量喷泉",
        "move.TerryMaxPowerGeyser3050Weak": "MAX 能量喷泉·弱",
        "move.TerryMaxPowerGeyser3050Strong": "MAX 能量喷泉·强",
        "move.TerryMaxHighAngleGeyser3150": "MAX 高角喷泉",
        "move.TerryMaxBusterWolf3250": "MAX 狼獾冲击",
        "move.TerryMaxBusterWolf3255": "MAX 狼獾冲击·爆炸",
    },
    "en.json": {
        "move.TerryMaxActivate750": "MAX Activation",
        "move.TerryHeavyPunchThrow800": "Heavy Punch Throw",
        "move.TerryHeavyKickThrow805": "Heavy Kick Throw",
        "move.TerryGuardCancelBlowback255": "Guard Cancel Blowback",
        "move.TerryPowerGeyserWeak3000": "Power Geyser (Weak)",
        "move.TerryPowerGeyserStrong3010": "Power Geyser (Strong)",
        "move.TerryPowerHighAngleGeyser3100": "High Angle Geyser (Weak)",
        "move.TerryPowerHighAngleGeyser3110": "High Angle Geyser (Strong)",
        "move.TerryPowerBusterWolf3200": "Buster Wolf",
        "move.TerryPowerBusterWolf3205": "Buster Wolf (Explosion)",
        "move.TerryMaxPowerGeyser3050": "MAX Power Geyser",
        "move.TerryMaxPowerGeyser3050Weak": "MAX Power Geyser (Weak)",
        "move.TerryMaxPowerGeyser3050Strong": "MAX Power Geyser (Strong)",
        "move.TerryMaxHighAngleGeyser3150": "MAX High Angle Geyser",
        "move.TerryMaxBusterWolf3250": "MAX Buster Wolf",
        "move.TerryMaxBusterWolf3255": "MAX Buster Wolf (Explosion)",
    },
}


def patch_localization(write: bool) -> list[str]:
    changes: list[str] = []
    for name in ("zh_CN.json", "en.json"):
        path = LOCALIZATION / name
        data = json.loads(path.read_text(encoding="utf-8"))
        renamed = False
        for old, new in (("move." + AIR_OLD_LIGHT, "move." + AIR_NEW_LIGHT),
                         ("move." + AIR_OLD_HEAVY, "move." + AIR_NEW_HEAVY)):
            if old in data:
                data[new] = data.pop(old)
                renamed = True
        added = False
        for key, value in MOVE_NAMES[name].items():
            if data.get(key) != value:
                data[key] = value
                added = True
        if renamed or added:
            changes.append(f"{name}: move localization refreshed")
            if write:
                path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    return changes



def patch_buster_finisher(fighter: dict, binding: dict, manifest_path: Path) -> list[str]:
    """At the end of a missed rush, perform the same real 3205/3255 attack."""
    changes = []
    ids = {"TerryPowerBusterWolf3200": "state3200", "TerryMaxBusterWolf3250": "state3250"}
    by_id = {move["moveId"]: move for move in fighter["moves"]}
    timelines = binding.setdefault("moveTimelines", {})
    for move_id, opening in ids.items():
        rush = by_id[move_id]
        transition = rush["contactTransition"]
        finish = rush["startupFrames"] + rush["activeFrames"]
        desired = dict(transition, whiffTick=finish, latestTick=max(transition["latestTick"], finish))
        if transition != desired:
            rush["contactTransition"] = desired
            changes.append(f"{move_id}: whiff may continue into the original finisher at tick {finish}")
        normal_appearance = [{"startTick": 0, "clip": opening}]
        if timelines.get(move_id) != normal_appearance:
            timelines[move_id] = normal_appearance
            changes.append(f"{move_id}: stay in rush pose until actual phase change")

    # Standard's 65-tick finisher already matches AIR 3205. MAX's established
    # 32-tick finisher keeps its startup/impact (ticks 0..5) but now shows its
    # full authored body recovery too. No animation timing changes the hitbox.
    manifest = json.loads(manifest_path.read_text(encoding="utf-8-sig"))
    poses = next(action["frames"] for action in manifest["actions"] if action["action"] == 3205)
    durations = [pose["time"] for pose in poses]
    require(len(durations) >= 5 and all(d > 0 for d in durations), "expected a finite 3205 AIR timeline")
    keep = 4
    require(sum(durations[:keep]) == 6, "unexpected 3205 startup pose duration")
    max_finish = by_id["TerryMaxBusterWolf3255"]
    budget = sum(max_finish[name] for name in ("startupFrames", "activeFrames", "recoveryFrames"))
    extra = budget - sum(durations[:keep]) - len(durations[keep:])
    require(extra >= 0, "MAX Buster logical recovery cannot display the complete AIR")
    weights = [d - 1 for d in durations[keep:]]
    total = sum(weights)
    require(total > 0, "missing AIR recovery pose weights")
    schedule = [index for index, hold in enumerate(durations[:keep]) for _ in range(hold)]
    weight_so_far = awarded = 0
    for index, weight in enumerate(weights, keep):
        weight_so_far += weight
        up_to = (extra * weight_so_far + total // 2) // total
        schedule.extend([index] * (1 + up_to - awarded))
        awarded = up_to

    clips = binding["clips"]
    if clips.pop("buster_whiff_finish", None) is not None:
        changes.append("remove superseded cosmetic-only whiff clip")
    clip = "buster_max_finish"
    wanted = {"action": 3205, "loop": False, "frameSchedule": schedule}
    if clips.get(clip) != wanted:
        clips[clip] = wanted
        changes.append(f"clip {clip}: all {len(poses)} poses over {budget} ticks")
    desired = [{"startTick": 0, "clip": clip}]
    if timelines.get("TerryMaxBusterWolf3255") != desired:
        timelines["TerryMaxBusterWolf3255"] = desired
        changes.append("MAX finisher: keep the full authored body sequence")
    return changes


def patch_visible_bounds(folder: str, write: bool) -> list[str]:
    """Fit the camera to actual alpha, excluding SFF canvas padding (notably mode2)."""
    from PIL import Image

    directory = CHARACTERS / folder
    path = directory / "manifest.json"
    manifest = json.loads(path.read_text(encoding="utf-8-sig"))
    by_page: dict[int, list[dict]] = {}
    for sprite in manifest["sprites"]:
        by_page.setdefault(sprite["region"]["page"], []).append(sprite)
    changed = 0
    for page, sprites in by_page.items():
        with Image.open(directory / f"atlas-{page:03}.png") as image:
            alpha = image.convert("RGBA").getchannel("A")
            for sprite in sprites:
                region = sprite["region"]
                x, y, w, h = (region[key] for key in ("x", "y", "w", "h"))
                box = alpha.crop((x, y, x+w, y+h)).getbbox()
                bounds = None if box is None else {"x": box[0], "y": box[1],
                                                   "w": box[2]-box[0], "h": box[3]-box[1]}
                if "opaqueBounds" not in sprite or sprite["opaqueBounds"] != bounds:
                    sprite["opaqueBounds"] = bounds
                    changed += 1
    if changed and write:
        path.write_text(json.dumps(manifest, ensure_ascii=False, indent=2)+"\n", encoding="utf-8-sig")
    return [f"manifest opaque bounds: {changed} sprites"] if changed else []


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true")
    parser.add_argument("--buffers-only", action="store_true",
                        help="Seed only per-move buffers in the two existing player profiles")
    parser.add_argument("--special-buffers-only", action="store_true",
                        help="Set five-frame buffers for existing R18-B Terry specials in both profiles")
    parser.add_argument("--air-recovery-only", action="store_true")
    parser.add_argument("--r18-a-only", action="store_true",
                        help="Import only source-checked strong waves into the verified player profiles")
    args = parser.parse_args()
    if args.r18_a_only:
        import sys
        sys.path.insert(0, str(ROOT / "tools/R18A"))
        from build_strong_waves import migrate
        report = migrate(ROOT, args.write)
        print(json.dumps(report['profiles'], indent=2))
        return
    if args.air_recovery_only:
        for change in migrate_air_recovery(args.write):
            print(change)
        return
    if args.buffers_only or args.special_buffers_only:
        changes = (migrate_special_buffers if args.special_buffers_only else migrate_move_buffers)(args.write)
        for change in changes:
            print(change)
        print(f"{len(changes)} changes" + ("" if args.write else " (dry run)"))
        return
    verify_original()
    changes: list[str] = []
    for folder, name in PROFILES:
        changes += [f"{folder}: {change}" for change in patch_profile(folder, name, args.write)]
        changes += [f"{folder}: {change}" for change in patch_visible_bounds(folder, args.write)]
    changes += patch_localization(args.write)
    for change in changes:
        print(change)
    print(f"{len(changes)} changes" + ("" if args.write else " (dry run)"))


if __name__ == "__main__":
    main()
