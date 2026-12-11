"""E5 r7：KO 不提前起身、红色 KO 火花移除、能量槽重绘与拉后防御姿态。

用法：python tools/MvpEValidation/update_e5_evidence_r7.py [commit] [bundle_sha256]
"""

from __future__ import annotations

import io
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PATH = ROOT / "docs" / "mvp-e" / "e5" / "evidence.json"

R7 = {
    "knockout_stay_down": {
        "issue": "角色死亡倒地后仍可能起身：倒地/起身计时继续推进，长收招或残留实体让终局演出"
                 "超过倒地+起身帧数后，死者进入 Wakeup 再被强制倒地。",
        "fix": "终局演出期间 ForceKnockoutFall 每帧把 Knockdown/Wakeup/Landing 等地面状态"
               "转回 Knockdown 并重置 240 帧倒地计时；空中击飞落地后同样保持倒地。",
        "rule": "仅玩家对局（playRoundEndOutro）启用；历史配置与冻结回放不变。",
        "tests": ["KnockoutOutro_DeadFighterDoesNotGetUpBeforeRoundEnds"],
        "observed": "真实 PvP（hp=20）：KO 后同一回合内死者始终 state=Knockdown、"
                    "clip=launch_Lying，直到回合结算；r7/ko-outro-r7.log。",
        "evidence": ["r7/ui-00781-state-00080.png", "r7/ko-outro-r7.log"],
    },
    "knockout_spark_removed": {
        "issue": "倒地/结算时出现红色打击火花：Knockout 事件只在终局演出结束的结算帧发出，"
                 "红色 FeedbackKind.Knockout 火花被延迟到倒地之后，看起来像一次奇怪的受击。",
        "fix": "KO 红色火花不再生成（CueStyle 返回透明/0）；KO 音效与胜利播报保留。",
        "observed": "真实 PvP 日志不再出现 size>0 的 Knockout 视觉火花；"
                    "r7/ko-outro-r7.log。",
    },
    "power_gauge_redraw": {
        "issue": "PvP 看不到气条变化；练习模式设置好气条后需要重新进入一次设置再退出才显示。",
        "root_cause": "HUD 的 PowerBar 只更新 Value，_Process 每帧只对生命条/MAX 条 "
                      "QueueRedraw，能量槽首次绘制后不再重绘。",
        "fix": "GameHud._Process 补上 _p1Power/_p2Power.QueueRedraw()。",
        "observed": "真实 PvP：P1 重拳命中 [PowerAudit] 0→93，截图 P1 能量槽左端出现填充；"
                    "r7/ui-00795-state-00090.png、r7/power-hud-r7.log。",
    },
    "guard_stance": {
        "issue": "对方使用飞行道具时拉防，人物位置定在原地却播放行走动画。",
        "rule": "拉后且本帧走位被防御威胁冻结时：威胁来自非普通拳脚招式（特殊技/必杀/超必杀/"
                "投技/回避/MAX）或前向范围内的飞行道具 → 播放 guard；普通拳脚（5A–5D、"
                "GroundBlowback、AirA–AirD/AirCD）与仍能实际后退时保持 walk/walk_back。",
        "impl": "AnimationResolver.ResolveGuardStance（只读权威状态）；FighterVisual 在 "
                "walk 解析后优先选择 guard；BattleScene 按当前 roster 计算两名角色的姿态。",
        "tests": ["GuardStance_HoldingBackAgainstNonNormalThreat_WhenWalkIsFrozen",
                  "GuardStance_HoldingBackAgainstProjectile_AheadOnly"],
        "observed": "真实 Vulkan guard-stance：logic 54 拉后仍在行走（ui-00718-state-00054.png），"
                    "logic 68 Power Wave 威胁下切换为防御姿态（ui-00721-state-00068.png）；"
                    "r7/guard-stance-r7.log。",
    },
}


def main() -> None:
    commit = sys.argv[1] if len(sys.argv) > 1 else "pending"
    bundle_sha = sys.argv[2] if len(sys.argv) > 2 else "pending"
    data = json.load(io.open(PATH, encoding="utf-8-sig"))
    data["feedback_r7"] = R7
    data["regression"]["csharp"] = {"passed": 1870, "failed": 0, "skipped": 0}
    data["regression"]["python"] = {"passed": 141, "failed": 0, "skipped": 0}
    data["regression"]["r7_vulkan"] = {
        "scenes": ["guard-stance", "pvp-ko-outro", "power-hud", "package-training-smoke"],
        "result": "全部 exit=0",
    }
    data.setdefault("delivery", {})
    data["delivery"]["r7_evidence"] = "docs/mvp-e/e5/r7/"
    data["delivery"]["r7_windows"] = {
        "path": "build/windows-mvp-e",
        "total_bytes": 342788317,
        "exe_bytes": 109386752,
        "exe_sha256": "3536F30BD2C88886202BBC2D5B487D808D97B9F3D2C05434F357709C18EC234B",
        "pck_bytes": 152021588,
        "pck_sha256": "B66A4C0434846E0D52DA119C5403092619B563F0FE5668805B54DA0FC4019E3A",
        "assembly_dir": "data_NewKOF_windows_x86_64",
        "battlecore_sha256": "6D161A8F30A485D918B278CD497FD3DEBA504FF98E339E39D8543033E296495E",
        "smoke": "exit=0；进入训练战斗",
        "backups": [
            "build/windows-mvp-e-e5-r3-supercancel",
            "build/windows-mvp-e-e5-r4",
            "build/windows-mvp-e-e5-r5",
            "build/windows-mvp-e-e5-r6",
        ],
    }
    data["delivery"]["r7_commit"] = commit
    data["delivery"]["r7_bundle"] = {
        "path": "build/NewKOF-mvp-e-e5-r7.bundle",
        "sha256": bundle_sha,
        "verify": "complete history, okay",
    }
    io.open(PATH, "w", encoding="utf-8-sig").write(
        json.dumps(data, ensure_ascii=False, indent=2) + "\n")
    print("updated", PATH)


if __name__ == "__main__":
    main()
