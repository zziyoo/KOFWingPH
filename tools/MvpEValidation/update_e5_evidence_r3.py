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
}


def main() -> None:
    data = json.load(io.open(PATH, encoding="utf-8-sig"))
    data["feedback_r3"] = R3
    data["regression"]["csharp"] = {"passed": 1843, "failed": 0, "skipped": 0}
    data["regression"]["r3_vulkan"] = {
        "scenes": ["ab", "abc-physical", "abc-chord", "simple-c", "push"],
        "result": "全部 exit=0",
    }
    data["delivery"]["r3_commit"] = "1cd7771"
    data["delivery"]["r3_push"] = "da6da64..1cd7771 main -> main"
    data["delivery"]["windows"]["pck_bytes"] = 151940628
    data["delivery"]["windows"]["pck_sha256"] = (
        "5FCF3B307B797E920763C86982DDE5FC0264D661C6CEC8FDE1347142062B5EFC")
    data["delivery"]["windows"]["package_smoke"] = (
        "启动、键位加载、进入训练战斗、训练菜单恢复能量成功；包内自动输入驱动未完成，"
        "输入验证以开发树真实 Vulkan 为准。")
    io.open(PATH, "w", encoding="utf-8-sig").write(
        json.dumps(data, ensure_ascii=False, indent=2) + "\n")
    print("updated", PATH)


if __name__ == "__main__":
    main()
