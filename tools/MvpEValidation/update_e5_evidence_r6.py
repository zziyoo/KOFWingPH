"""E5 r6：输入测试布局、回合终局演出、KO 倒地、集气审计与 Power Geyser 闪光。

用法：python tools/MvpEValidation/update_e5_evidence_r6.py
"""

from __future__ import annotations

import io
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PATH = ROOT / "docs" / "mvp-e" / "e5" / "evidence.json"

R6 = {
    "input_test_layout": {
        "issue": "输入测试页 P1/P2 键位列表最后几行（CD/ABC）超出圆角外框。",
        "fix": "面板高度 520→560，底部返回提示 y=674→688；键位列表全部收进框内。",
        "evidence": "r6/inputtest.png",
    },
    "round_end_outro": {
        "issue": "KO 帧立即冻结画面并播报，当前招式/击飞/倒地没有播完；下一场开始过早。",
        "fix": (
            "BattleSimulation 新增可选 playRoundEndOutro（MatchSession/TeamMatchSession 由玩家对局启用，"
            "历史配置默认 false）：KO 后回合保持 InProgress，锁输入并禁用新命中/投技/相杀，"
            "当前招式、击飞、倒地、投掷物继续推进；双方无招式/硬直/速度且落地后才结算 KO。"
            "胜利播报时长未改（Duel 2.7s、Team 同原逻辑）。"
        ),
        "tests": [
            "KnockoutOutro_WaitsForLaunchToLandBeforeFinishing",
            "KnockoutOutro_Disabled_FinishesOnTheHitFrame",
        ],
        "trace": "r6/round-outro.txt",
    },
    "knockout_fall": {
        "rule": "体力归零且仍在地面的受击/防御角色强制转入 Knockdown（240 帧），不再站立；"
                "空中击飞保持原轨迹，落地后自然倒地。仅玩家对局启用，历史配置不变。",
        "test": "KnockoutOutro_GroundDeathFallsDown",
        "observed": "真实 PvP：P2 health=0 当帧 state=Knockdown stun=240；P1 继续 Active/Recovery。",
    },
    "geyser_flash": {
        "issue": "236236+A/C 普通 Power Geyser（3000/3010）没有起手闪光。",
        "fix": "binding.effects 为 3000/3010 增加 sdm_flash_a(tick 0)/sdm_flash_b(tick 12)，"
               "并给所有 SDM 闪光加 additive，消除黑色底圈。",
        "evidence": ["r6/geyser-flash-a.png", "r6/geyser-flash-b.png"],
        "audit": "EffectAudit: move=TerryPowerGeyserWeak3000 tick=0 clip=sdm_flash_a；tick=12 clip=sdm_flash_b",
    },
    "power_gauge": {
        "status": "集气（getpower/givepower）已在战斗内生效，无需新增逻辑。",
        "audit": "真实 PvP：P1 重拳命中 before=0→93（两个接触组各 93）；P2 被击 0→15。",
        "evidence": "r6/power-audit.txt",
        "note": "当前为原版命中/防御集气，没有随时间/空挥自动增长；如需自动集气可另行调整。",
    },
}


def main() -> None:
    data = json.load(io.open(PATH, encoding="utf-8-sig"))
    data["feedback_r6"] = R6
    data["regression"]["csharp"] = {"passed": 1867, "failed": 0, "skipped": 0}
    data["regression"]["python"] = {"passed": 141, "failed": 0, "skipped": 0}
    data["regression"]["r6_vulkan"] = {
        "scenes": ["inputtest", "geyser-a", "pvp-ko-outro", "power-audit"],
        "result": "全部 exit=0",
    }
    data.setdefault("delivery", {})
    data["delivery"]["r6_evidence"] = "docs/mvp-e/e5/r6/"
    data["delivery"]["r6_windows"] = {
        "path": "build/windows-mvp-e",
        "total_bytes": 342786321,
        "exe_bytes": 109386752,
        "exe_sha256": "3536F30BD2C88886202BBC2D5B487D808D97B9F3D2C05434F357709C18EC234B",
        "pck_bytes": 152021588,
        "pck_sha256": "466A463E42104BE1D8128E65DDE914C401892A68975AC62708147A6141A7CAD1",
        "assembly_dir": "data_NewKOF_windows_x86_64",
        "battlecore_sha256": "80471EDEDDC8D4E39EC52FD8E010C7BAD68DD47CBB692BBBE7B177A3D0257939",
        "smoke": "exit=0；进入训练战斗",
        "backups": [
            "build/windows-mvp-e-e5-r3-supercancel",
            "build/windows-mvp-e-e5-r4",
            "build/windows-mvp-e-e5-r5",
        ],
    }
    data["delivery"]["r6_commit"] = "53732aa"
    data["delivery"]["r6_push"] = "99db26f..53732aa main -> main"
    data["delivery"]["r6_bundle"] = {
        "path": "build/NewKOF-mvp-e-e5-r6.bundle",
        "sha256": "3951F14BAD000A9F9A2B4778448DCB7B27CFA32361F41BEFDF1F9675FB4DAAD1",
        "verify": "complete history, okay",
    }
    io.open(PATH, "w", encoding="utf-8-sig").write(
        json.dumps(data, ensure_ascii=False, indent=2) + "\n")
    print("updated", PATH)


if __name__ == "__main__":
    main()
