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
import json
import re
from pathlib import Path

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
    "MaxPowerGeyser": {"maxSequenceFrames": 48, "buttonToleranceFrames": 8, "neutralGapFrames": 12, "neutralGapEntries": 2},
    "MaxHighAngleGeyser": {"maxSequenceFrames": 48, "buttonToleranceFrames": 8, "neutralGapFrames": 12, "neutralGapEntries": 2},
    "MaxBusterWolf": {"maxSequenceFrames": 48, "buttonToleranceFrames": 8, "neutralGapFrames": 12, "neutralGapEntries": 2},
}

D246 = ["Down", "Back", "Forward"]
D236236 = ["Down", "DownForward", "Forward", "Down", "DownForward", "Forward"]

ALIAS_COMMANDS = (
    # 简化指令（正式玩家）：同一招式接受单键终结，不复制招式数据。
    ("MaxPowerGeyserA", D246, ["LightPunch"], 26, "MaxPowerGeyser"),
    ("MaxPowerGeyserC", D246, ["HeavyPunch"], 26, "MaxPowerGeyser"),
    ("MaxHighAngleGeyserB", D236236, ["LightKick"], 26, "MaxHighAngleGeyser"),
    ("MaxHighAngleGeyserD", D236236, ["HeavyKick"], 26, "MaxHighAngleGeyser"),
    # MAX Buster Wolf 保留 236236+AC：单键 A/C 已被 MAX Power Geyser 占用，
    # 强行加入会永久遮蔽 Power Geyser 的 MAX 入口（E5 最终报告第 8 条说明）。
)

AIR_CROSSOVER_CLEARANCE = {"numerator": 64, "denominator": 1}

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
    "TerryMaxPowerGeyser3050", "TerryMaxHighAngleGeyser3150", "TerryMaxBusterWolf3250",
    "TerryMaxPowerGeyser3050Weak", "TerryMaxPowerGeyser3050Strong",
)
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
SIMPLIFIED_246 = {"MaxPowerGeyser", "MaxPowerGeyserA", "MaxPowerGeyserC"}
SUPER_INPUT = ("PowerGeyserWeak", "PowerGeyserStrong",
               "MaxPowerGeyser", "MaxPowerGeyserA", "MaxPowerGeyserC",
               "MaxHighAngleGeyser", "MaxHighAngleGeyserB", "MaxHighAngleGeyserD",
               "MaxBusterWolf")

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
    # 清理早期试运行留下的 Buster Wolf 单键别名（会遮蔽 MAX Power Geyser）。
    before = len(fighter["commands"])
    fighter["commands"] = [command for command in fighter["commands"]
                           if command["commandId"] not in ("MaxBusterWolfA", "MaxBusterWolfC")]
    if len(fighter["commands"]) != before:
        changes.append("removed obsolete MaxBusterWolfA/C aliases")
    # 先创建缺失的简化指令别名，再统一做容错/缓冲/窗口规范化——
    # 否则首次生成时别名会跳过后面的统一配置（P7 幂等性要求）。
    commands = {command["commandId"]: command for command in fighter["commands"]}
    for command_id, directions, buttons, priority, target in ALIAS_COMMANDS:
        if command_id in commands:
            continue
        fighter["commands"].append({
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
            "aliasOf": target,
        })
        changes.append(f"alias {command_id} -> {target}")
    commands = {command["commandId"]: command for command in fighter["commands"]}
    for command in fighter["commands"]:
        command.pop("requiresMaxMode", None)
        # 裸按键：只接受与声明完全一致的按下集合，避免 ABC 快捷键退化成 AB 闪避
        # 或单键普通技；单键等待 1 帧，让物理 ABC 跨帧组合有机会完成。
        if command.get("directions"):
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
        {"tick": 0, "clip": "sdm_flash_a", "offsetX": 0, "offsetY": -60, "layer": 40, "duration": 12},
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
        {"tick": 34, "clip": "buster_burst", "offsetX": 0, "offsetY": -40, "layer": 45, "duration": 10},
        {"tick": 34, "clip": "buster_burst_b", "offsetX": 0, "offsetY": -40, "layer": 46, "duration": 10},
    ],
    "TerryMaxBusterWolf3255": [
        {"tick": 2, "clip": "buster_explosion", "offsetX": -28, "offsetY": -10, "layer": 46,
         "duration": 24, "sound": "res://data/audio/battle/explosion.wav"},
        {"tick": 2, "clip": "buster_shock", "offsetX": -28, "offsetY": -10, "layer": 44, "duration": 24,
         "additive": True},
    ],
}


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


def patch_clearance(fighter: dict) -> list[str]:
    push = fighter.setdefault("originalPush", {"height": {"numerator": 60, "denominator": 1}})
    changes: list[str] = []
    if push.get("airCrossoverClearance") != AIR_CROSSOVER_CLEARANCE:
        push["airCrossoverClearance"] = dict(AIR_CROSSOVER_CLEARANCE)
        changes.append("originalPush.airCrossoverClearance=64")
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
    changes: list[str] = []
    moves = {move["moveId"]: move for move in fighter["moves"]}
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
        if not cancels:
            continue
        is_allowed_source = move_id in allowed_sources
        is_special_source = command_id in SPECIAL_MOVE_COMMAND_IDS
        kept = []
        for rule in cancels:
            target = rule.get("targetMoveId")
            if target in super_target_set:
                # 允许来源上的旧规则随后统一重建；其他来源一律删除。
                if not is_allowed_source:
                    changes.append(f"remove forbidden super cancel {move_id} -> {target}")
                continue
            kept.append(rule)
        if is_special_source and is_allowed_source:
            raise SystemExit(f"special move cannot be an allowed super-cancel source: {move_id}")
        if len(kept) != len(cancels):
            move["cancels"] = kept

    for source_id in SUPER_CANCEL_SOURCES:
        source = moves.get(source_id)
        if source is None:
            continue
        cancels = source.setdefault("cancels", [])
        total = source["startupFrames"] + source["activeFrames"] + source["recoveryFrames"]
        for target_id in super_targets:
            if target_id == source_id:
                continue
            rule = {
                "targetMoveId": target_id,
                "windowFirstFrame": 1,
                "windowLastFrame": max(1, total - 1),
                "phases": "Active,Recovery",
                "requiresHitConfirm": True,
                "requiresBlockConfirm": True,
                "allowWhiff": False,
                "maximumInputAge": 24,
            }
            cancels.append(rule)
            changes.append(f"super cancel {source_id} -> {target_id}")
    return changes


def patch_profile(folder: str, name: str, write: bool) -> list[str]:
    fighter_path = CHARACTERS / folder / name
    binding_path = CHARACTERS / folder / "binding.json"
    fighter = json.loads(fighter_path.read_text(encoding="utf-8-sig"))
    binding = json.loads(binding_path.read_text(encoding="utf-8-sig"))
    before_fighter = json.dumps(fighter, sort_keys=True)
    before_binding = json.dumps(binding, sort_keys=True)

    changes = fix_air_moves(fighter, binding)
    changes += fix_ground_commands(fighter)
    changes += patch_commands(fighter)
    changes += patch_buster_wolf(fighter, binding)
    changes += patch_effects(binding)
    changes += patch_clearance(fighter)
    changes += patch_super_cancels(fighter)

    if write and json.dumps(fighter, sort_keys=True) != before_fighter:
        fighter_path.write_text(json.dumps(fighter, ensure_ascii=False, indent=2) + "\n", encoding="utf-8-sig")
    if write and json.dumps(binding, sort_keys=True) != before_binding:
        binding_path.write_text(json.dumps(binding, ensure_ascii=False, indent=2) + "\n", encoding="utf-8-sig")
    return changes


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
        if renamed:
            changes.append(f"{name}: air move localization keys renamed")
            if write:
                path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    return changes


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()
    verify_original()
    changes: list[str] = []
    for folder, name in PROFILES:
        changes += [f"{folder}: {change}" for change in patch_profile(folder, name, args.write)]
    changes += patch_localization(args.write)
    for change in changes:
        print(change)
    print(f"{len(changes)} changes" + ("" if args.write else " (dry run)"))


if __name__ == "__main__":
    main()
