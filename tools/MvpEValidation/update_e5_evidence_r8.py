"""E5 r8：超必杀取消最终合同、HitStop 输入年龄、识别消费分离与终局权威状态。

用法：python tools/MvpEValidation/update_e5_evidence_r8.py [commit] [bundle_sha256] [frozen_status]
"""

from __future__ import annotations

import io
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PATH = ROOT / "docs" / "mvp-e" / "e5" / "evidence.json"

R8 = {
    "super_cancel_contract": {
        "rule": "只有普通拳脚（5A–5D/蹲姿变体）、特殊技（6A State300 / 3C State310）"
                "与保持既有合同的地面 CD 可在命中/防御确认后取消超必杀；"
                "普通必杀（能量波 1000/1050、Rising Tackle 1200/1210）与超必杀来源禁止。",
        "removed_sources": ["TerryPowerWave1000", "TerryPowerWave1050",
                            "TerryRisingTackle1200", "TerryRisingTackle1210"],
        "generator": "apply_e5_player_controls.py：patch_super_cancels 删除旧配置中的非法"
                     "超必杀目标并重建允许来源的唯一规范化规则；默认/模式2 同步。",
        "tests": [
            "FormalProfiles_OnlyNormalsAndSpecialsCancelSupers",
            "FormalProfiles_OrdinarySpecialsHaveNoSuperCancels",
            "FormalProfiles_AllowedSourcesUseCanonicalConfirmedRules",
            "FormalProfile_NormalCancelsSuperButOrdinarySpecialCannot",
        ],
        "observed": "真实 Vulkan：5A 命中后 logic 43 取消成 TerryPowerGeyserWeak3000，"
                    "power 3000→2000；能量波 Recovery 中输入超必杀不取消、不扣气。",
        "evidence": ["r8/normal-cancel.log", "r8/special-no-cancel.log"],
    },
    "hitstop_input_age": {
        "fix": "BufferedResult 新增 HitStop 感知的 InputAge；preserveDuringHitPause 命令在"
               "停顿期间年龄冻结、解冻后按非冻结帧增长；CancelDefinition.maximumInputAge "
               "使用该年龄。无缓冲策略的历史命令仍用全局帧差。",
        "tests": ["LongHitstop_DoesNotExpirePreservedCancelInput",
                  "StaleInputOutsideHitstop_IsRejected",
                  "ScopedInputAge_FreezesOnlyForPreservePolicy"],
    },
    "recognition_consumption": {
        "fix": "候选识别期间不删除、不提前标记按键记录；滚动组合与窗口裸键的消费索引先收集，"
               "仲裁后统一提交，消除索引偏移与候选顺序依赖；组合独占仍生效。",
        "tests": ["CandidateOrderDoesNotChangeChordSelection",
                  "AbSubsetWaitsForTheAbcRollingWindow"],
    },
    "authoritative_round_outro": {
        "fix": "新增 BattleState.RoundOutro（StateVersion 24）：记录 KO 成立帧、结果、原因与"
               "最大演出帧数；年龄由权威帧号推导。同快照 + 同输入在新 BattleSimulation "
               "实例上同一帧结束。投技 KO 保留 ThrowLock 直到绑定/释放收尾完成，"
               "再进入倒地与结算，不再瞬间中断投技动画。",
        "tests": ["KnockoutOutro_AuthoritativeReplayAcrossSimulatorInstances",
                  "KnockoutOutro_ResidualProjectileDoesNotDamageWinner",
                  "KnockoutOutro_DeadFighterDoesNotGetUpBeforeRoundEnds"],
        "observed": "真实 PvP：KO 帧 P2 health=0/state=Knockdown，回合在 frame 104 结算，"
                    "P2 全程保持倒地；残留实体不再结算伤害。",
        "evidence": ["r8/ko-outro.log"],
    },
    "input_latency": {
        "before": "ABC 快捷键 chordWindowFrames=4 → 按键后约 4 帧才进入 MoveStarted。",
        "after": "MaxActivate chordWindowFrames=0（保留 rollingChordFrames=4）：真实 Vulkan "
                 "logic 20 按 H，logic 21 进入 TerryMaxActivate750。",
        "normal_punch": "5A/5B/5C 仍保留 2 帧让路窗口（给 A→B→C 滚动 ABC 第三键），"
                        "真实识别在第 2 帧；AB 仍保留 4 帧组合等待。",
        "evidence": ["r8/abc-shortcut.log"],
    },
    "generator_idempotency": {
        "check": "默认/模式2 的 fighter + binding 连续执行生成器两次，四个文件 SHA-256 不变；"
                 "别名在首次生成时即进入统一容错/缓冲流程。",
    },
}


def main() -> None:
    commit = sys.argv[1] if len(sys.argv) > 1 else "pending"
    bundle_sha = sys.argv[2] if len(sys.argv) > 2 else "pending"
    frozen = sys.argv[3] if len(sys.argv) > 3 else "pending"
    data = json.load(io.open(PATH, encoding="utf-8-sig"))
    data["feedback_r8"] = R8
    data["regression"]["csharp"] = {"passed": 1883, "failed": 0, "skipped": 0}
    data["regression"]["python"] = {"passed": 141, "failed": 0, "skipped": 0}
    data["regression"]["bindings_selftest"] = {"passed": 14, "failed": 0}
    data["regression"]["r8_vulkan"] = {
        "scenes": ["normal-cancel", "special-no-cancel", "abc-shortcut", "pvp-ko-outro"],
        "result": "全部 exit=0",
    }
    data["regression"]["r8_frozen_replay"] = frozen
    data.setdefault("delivery", {})
    data["delivery"]["r8_evidence"] = "docs/mvp-e/e5/r8/"
    data["delivery"]["r8_windows"] = {
        "path": "build/windows-mvp-e",
        "total_bytes": 342787405,
        "exe_bytes": 109386752,
        "exe_sha256": "3536F30BD2C88886202BBC2D5B487D808D97B9F3D2C05434F357709C18EC234B",
        "pck_bytes": 152014740,
        "pck_sha256": "9BC0B6B9C48811852B42C4FD45FD2D4A4B33796AEC65732AC5EB884562D02254",
        "assembly_dir": "data_NewKOF_windows_x86_64",
        "battlecore_sha256": "B0188E9B471AE547FF3E89B3191DCDB0F92EC70276BAF8548D5B4A08CD18E348",
        "smoke": "exit=0；进入训练战斗",
        "backups": ["build/windows-mvp-e-e5-r7"],
    }
    data["delivery"]["r8_commit"] = commit
    data["delivery"]["r8_bundle"] = {
        "path": "build/NewKOF-mvp-e-e5-r8.bundle",
        "sha256": bundle_sha,
        "verify": "complete history, okay",
    }
    data["delivery"]["r8_disk_cleanup"] = {
        "freed_bytes_approx": 3700000000,
        "deleted": "旧 E4/E5-r3..r6 导出包、MVP-D patch1/patch2 包、r2..r6 及 E0/MVP-D bundle；"
                   "docs 生成 .import 取消入库",
        "kept": "build/windows-mvp-e（r8）、build/windows-mvp-e-e5-r7（上一版回退）、"
                "最新 r8 bundle、Git 历史、local-mugen 冻结归档/素材、docs 证据",
    }
    io.open(PATH, "w", encoding="utf-8-sig").write(
        json.dumps(data, ensure_ascii=False, indent=2) + "\n")
    print("updated", PATH)


if __name__ == "__main__":
    main()
