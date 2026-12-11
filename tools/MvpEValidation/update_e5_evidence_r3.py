"""E5 r3 实机反馈修正：更新 docs/mvp-e/e5/evidence.json 的 feedback_r3 与回归计数。

用法：python tools/MvpEValidation/update_e5_evidence_r3.py
"""

from __future__ import annotations

import io
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PATH = ROOT / "docs" / "mvp-e" / "e5" / "evidence.json"

R3 = {
    "ab_shortcut": {
        "root_cause": "AB 保留占位 ReservedGroundRecovery 先消费按键边沿；等待窗口结束时按键已松开，heldAttacks 检查失败。",
        "fix": "PressRecord 新增 Held（边沿发生时的按住集合）；窗口命令可复用已消费边沿并按命令去重；AB 窗口 2 帧。",
        "trace": "r3/traces/ab.txt",
        "observed": "按 L 后 logic=111 发动 TerryDodgeForward700N",
    },
    "abc_chords": {
        "fix": "地面 A/B/C 与 AB 等待 2 帧；组合使用边沿当时的按住集合；空中单键保持 0 帧。",
        "trace": "r3/traces/abc.txt",
        "observed": "同帧三键、A+B 后 +C、A→B→C 每帧一键均发动 750；elapsed=6 3000->2000 / MAX 0->1200",
    },
    "simplified_246": {
        "fix": "正式配置 246 系列只要求 Back->Forward（Down 可选）；按键容差 8 帧、序列窗口 48 帧。",
        "trace": "r3/traces/simple-c.txt",
        "observed": "246+C 发动 TerryMaxPowerGeyser3050，power 3000->0",
    },
    "push_visual": {
        "fix": "无输入的被动位移按实际方向播放 walk/walk_back；对手朝自己按住前进且贴身时保持 walk_back。",
        "trace": "r3/traces/push.txt",
        "observed": "P1 前进把 P2 从 x=158 推到墙 160；P1 clip=walk，P2 clip=walk_back",
    },
    "corner_knockback": {
        "fix": "板边 Hitstun/Blockstun 且击退速度指向墙时，节点左右交替 2px 贴墙抖动（纯表现）。",
        "note": "不改变权威坐标、碰撞框或击退规则；墙角位置仍由场地边界钳制。",
    },
    "super_cancel": {
        "sources": "地面拳脚（5A/5B/5C/5D/2C/2D 各变体）、特殊技 300/310、普通必杀 1000/1200/1210、地面 CD 250",
        "targets": "3000/3010/3050/3150/3250/3050Weak/3050Strong",
        "rule": "命中或防御确认后 Active/Recovery 可取消；window 1..总帧-1；maximumInputAge 24",
        "gate": "CanStartTarget 与普通选招共用能量/MAX 门禁；别名按目标招式表匹配",
        "hitstop": "超必杀命令 bufferPolicy.preserveDuringHitPause；停顿中输入保留到结束",
        "tests": [
            "NormalAttack_CanCancelIntoMaxSuper",
            "SpecialMove_CanCancelIntoMaxSuper",
            "NormalAttack_WithoutHit_CannotCancelIntoSuper",
            "NormalAttack_WithoutPower_CannotCancelIntoSuper",
        ],
    },
}


def main() -> None:
    data = json.load(io.open(PATH, encoding="utf-8-sig"))
    data["feedback_r3"] = R3
    data["regression"]["csharp"] = {"passed": 1850, "failed": 0, "skipped": 0}
    data["regression"]["r3_vulkan"] = {
        "scenes": ["ab", "abc-physical", "abc-chord", "simple-c", "push"],
        "result": "全部 exit=0",
    }
    data["delivery"]["r3_commit"] = "1cd7771 (code), b11e27a (record), c6d3554 (super cancel)"
    data["delivery"]["r3_push"] = "da6da64..c6d3554 main -> main"
    data["delivery"]["r3_bundle"] = {
        "path": "build/NewKOF-mvp-e-e5-r3.bundle",
        "sha256": "701D81A0473E0C2902C0DA820C4EAE5FB93A3C10EFAC5CB6A134DF7BE24BE56A",
        "verify": "complete history, okay",
    }
    data["delivery"]["windows"]["pck_bytes"] = 152021364
    data["delivery"]["windows"]["pck_sha256"] = (
        "13B84006893744A902C193792294FA576E9016FD245018BF9A4998CFD4F631A9")
    data["delivery"]["windows"]["package_smoke"] = (
        "启动、键位加载、进入训练战斗、训练菜单恢复能量成功；包内自动输入驱动未完成，"
        "输入验证以开发树真实 Vulkan 为准。")
    io.open(PATH, "w", encoding="utf-8-sig").write(
        json.dumps(data, ensure_ascii=False, indent=2) + "\n")
    print("updated", PATH)


if __name__ == "__main__":
    main()
