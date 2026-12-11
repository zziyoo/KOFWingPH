"""E5 r4 实机反馈修正：更新 docs/mvp-e/e5/evidence.json 的 feedback_r4、回归与交付。

用法：python tools/MvpEValidation/update_e5_evidence_r4.py
"""

from __future__ import annotations

import io
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PATH = ROOT / "docs" / "mvp-e" / "e5" / "evidence.json"

R4 = {
    "stand_b": {
        "root_cause": (
            "旧地面命令表按 MUGEN LP/HP/LK/HK 枚举顺序生成：5B 绑定重拳、5C 与 2C 都绑定轻脚。"
            "按 B 时 2C（蹲轻脚）先匹配并删除按键边沿，站立姿态又拒绝蹲姿招式，最终识别到命令但没有招式。"
        ),
        "fix": (
            "正式配置统一 5A=LP、5B=LK、5C=HP、5D=HK；蹲姿变体 400/430/410/440 并入 5A–5D，"
            "删除会抢占 B 键的 2C/2D 命令；binding.moves 仍按 MoveId 绑定，不受影响。"
        ),
        "trace": "r4/traces/stand-b.txt",
        "observed": "真实 Vulkan 按 I：logic=123 发动 TerryStandLightKick230",
        "matrix": {
            "stand": ["TerryStandLightPunch200", "TerryStandLightKick230",
                      "TerryStandHeavyPunch210", "TerryStandHeavyKick240"],
            "crouch": ["TerryCrouchLightPunch400", "TerryCrouchLightKick430",
                       "TerryCrouchHeavyPunch410", "TerryCrouchHeavyKick440"],
            "air": ["TerryAirLightPunch600", "TerryAirLightKick630",
                    "TerryAirHeavyPunch610", "TerryAirHeavyKick640"],
        },
    },
    "abc_hold_suppression": {
        "root_cause": (
            "按住 ABC 时，AB 仍可从更早的 A+B 子集边沿成立；MAX 条件不足时状态机回退到 AB 闪避。"
        ),
        "fix": (
            "FindChordEdge 增加当前按住集合检查：仍按住更长组合（ABC）时，子集组合（AB）"
            "不得再由旧子集边沿成立；松开后的点按仍由边沿快照容忍。"
        ),
        "traces": ["r4/traces/abc-physical.txt", "r4/traces/abc-chord.txt",
                   "r4/traces/abc-shortcut.txt", "r4/traces/ab.txt"],
        "observed": (
            "物理三键、A+B 后 +C、O 快捷键均发动 TerryMaxActivate750；0 气按住 ABC 6 帧不再出 AB。"
        ),
    },
    "simplified_246": {
        "rule": "按要求恢复必须输入下方向：Down → Back → Forward；保留 Neutral 间隔与过渡方向容错。",
        "trace": "r4/traces/simple-c.txt",
        "observed": "真实 Vulkan simple-c 发动 TerryMaxPowerGeyser3050。",
    },
    "push_visual": {
        "root_cause": "r3 的被动位移 walk_back 与贴墙推断会把被推方、互相推挤双方都判成后退。",
        "fix": "步行动画只由 MovementInputState.ForwardHeld/BackHeld 驱动；删除被动位移与贴墙推断。",
        "trace": "r4/traces/push-visual.txt",
        "observed": (
            "P1 顶住 P2 时 clip=walk、P2 无输入被推时 clip=idle；贴墙后 P1 仍 walk、P2 仍 idle。"
        ),
    },
    "corner_knockback": {
        "root_cause": "击退速度指向墙但权威位置被场地边界钳制，位置不变；r3 的贴墙抖动只是表现补偿。",
        "fix": (
            "删除贴墙抖动；新增 originalPush.wallKnockbackTransfer（历史缺省 false）：地面普通拳脚"
            "命中/防御时，把受击者被墙钳制掉的击退位移转给攻击方，攻击方真实后退；"
            "只作用于 5A–5D，必杀/超必杀保持原行为。"
        ),
        "trace": "r4/traces/wall-knockback.txt",
        "observed": (
            "P2 钉在 x=160 被重拳命中，P1 从 x≈130 后退到 x≈66；P2 保持在墙边。"
        ),
    },
}


def main() -> None:
    data = json.load(io.open(PATH, encoding="utf-8-sig"))
    data["feedback_r4"] = R4
    data["regression"]["csharp"] = {"passed": 1860, "failed": 0, "skipped": 0}
    data["regression"]["python"] = {"passed": 141, "failed": 0, "skipped": 0}
    data["regression"]["r4_vulkan"] = {
        "scenes": ["stand-b", "abc-physical", "abc-chord", "abc", "ab",
                   "simple-c", "matrix", "push", "wall-knockback"],
        "result": "全部 exit=0",
    }
    data.setdefault("delivery", {})
    data["delivery"]["r4_traces"] = "docs/mvp-e/e5/r4/traces/"
    data["delivery"]["r4_windows"] = {
        "path": "build/windows-mvp-e",
        "total_bytes": 342779057,
        "exe_bytes": 109386752,
        "exe_sha256": "3536F30BD2C88886202BBC2D5B487D808D97B9F3D2C05434F357709C18EC234B",
        "pck_bytes": 152019492,
        "pck_sha256": "FC1EB90472515B0D1FDC457B9E0B8D760B0072CC7FC5DF60EB013FFD71B4B06A",
        "assembly_dir": "data_NewKOF_windows_x86_64",
        "battlecore_sha256": "177F3804F6F10D5B99C4E4B03E5842D297238429F246AF5934A0896ADD76C86F",
        "smoke": "exit=0；进入 Title/MainMenu/CharacterSelect/StageSelect/Versus/Battle（training）",
        "backups": [
            "build/windows-mvp-e-e5-r2",
            "build/windows-mvp-e-e5-r3",
            "build/windows-mvp-e-e5-r3-supercancel",
        ],
    }
    data["delivery"]["r4_commit"] = "8679a7d"
    data["delivery"]["r4_push"] = "9c3415c..8679a7d main -> main"
    data["delivery"]["r4_bundle"] = {
        "path": "build/NewKOF-mvp-e-e5-r4.bundle",
        "sha256": "8A446911CEC401498F19A8DE7178488F0003225ECB4D87F9D931C2160349E3A0",
        "verify": "complete history, okay",
    }
    io.open(PATH, "w", encoding="utf-8-sig").write(
        json.dumps(data, ensure_ascii=False, indent=2) + "\n")
    print("updated", PATH)


if __name__ == "__main__":
    main()
