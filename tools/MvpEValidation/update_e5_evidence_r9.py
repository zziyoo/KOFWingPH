"""R9 evidence writer: sound root cause, lying targets, HUD, normal/MAX supers."""

from __future__ import annotations

import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
EVIDENCE = ROOT / "docs" / "mvp-e" / "e5" / "evidence.json"
PACKAGE = ROOT / "build" / "windows-mvp-e"
BACKUP = ROOT / "build" / "windows-mvp-e-e5-r8"
BUNDLE = ROOT / "build" / "NewKOF-mvp-e-e5-r9.bundle"


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest().upper()


def package_fingerprint(folder: Path) -> dict | None:
    exe = folder / "NewKOF.exe"
    pck = folder / "NewKOF.pck"
    dll = folder / "data_NewKOF_windows_x86_64" / "NewKOF.BattleCore.dll"
    if not all(path.is_file() for path in (exe, pck, dll)):
        return None
    total = sum(path.stat().st_size for path in folder.rglob("*") if path.is_file())
    return {
        "path": str(folder.relative_to(ROOT)).replace("\\", "/"),
        "exe_bytes": exe.stat().st_size,
        "exe_sha256": sha256(exe),
        "pck_bytes": pck.stat().st_size,
        "pck_sha256": sha256(pck),
        "battlecore_dll_bytes": dll.stat().st_size,
        "battlecore_dll_sha256": sha256(dll),
        "total_bytes": total,
    }


def main() -> None:
    data = json.loads(EVIDENCE.read_text(encoding="utf-8-sig"))
    data["feedback_r9"] = {
        "normal_attack_sound": {
            "root_cause": "GameRoot.Screens.HandleEvent 的 MoveStarted 分支按 MoveId 子串"
                          "（Heavy/Blowback/Rising/PowerWave）统一播放 terry-attack.wav；"
                          "该文件真实身份是 Terry.snd (9,0)，原版只在 Helper 7000/7010 "
                          "time=4 作为超必杀起手闪光。",
            "fix": "删除 MoveId 子串回落；SpriteBinding 新增 moveSounds(tick/sound/original)，"
                   "EffectVisualLayer 按招式 tick 播放；AudioAudit 打印路径与原版 group,index。",
            "samples": "tools/MvpEValidation/extract_terry_voice_r9.py",
            "cd_jcd": "snd(10,11) -> data/audio/voice/terry-blowback.wav",
            "max_burst": "snd(10,13) voice + snd(8,1) burst",
            "normal_5c": "真实 Vulkan 5C 无 AudioAudit；CD 播放 snd(10,11)",
        },
        "lying_targets": {
            "root_cause": "正式配置攻击数据未声明 rejectsLyingTargets，公共过滤默认放行，"
                          "5C 可命中 Knockdown/Wakeup 的完全倒地目标。",
            "fix": "apply_e5_player_controls.patch_lying_rejection 为全部 attacks 与 projectile "
                   "hit/timeline span 写入 rejectsLyingTargets=true；过滤仍在 "
                   "HitDetection.CanHitTarget 统一执行。",
            "kept": "空中受击、下落、击飞途中仍可命中；倒地受击框未删除；未增加任何追地权限。",
            "tests": "E5R9RecoveryTests 8 项（含 5C 对 Knockdown 无 Hit/Block、无扣血/连击/hitstop）。",
        },
        "hud": {
            "root_cause": "P2 PowerBar 仍按左到右分段，仅填充方向镜像；MaxBar 未激活仍绘制黑色底槽。",
            "fix": "PowerBar 按 RightToLeft 反转分段序号并从每格右缘填充；MaxBar 由 frames>0 控制 Visible。",
            "measurement": "power=1943: P1 cell0/1/2=100%/94.3%/0%，P2=0%/94.3%/100%"
                           "（docs/mvp-e/e5/r9/hud-1943/ui-00500-state-00186.png）。",
            "max": "abc 场景显示 MAX 19.x 与橙色剩余条；P2 未激活时无黑色空槽"
                   "（docs/mvp-e/e5/r9/hud-max/e5-abc-040.png）。",
        },
        "supers": {
            "new": ["TerryPowerHighAngleGeyser3100", "TerryPowerHighAngleGeyser3110",
                    "TerryPowerBusterWolf3200", "TerryPowerBusterWolf3205"],
            "commands": {
                "PowerGeyser": "246+A/C（普通 1000；MAX 中自动 3050Weak/Strong 1000 并结束 MAX）",
                "PowerGeyserMaxChord": "246+AC（非 MAX 3000；MAX 1000）",
                "HighAngle": "236236+B/D（普通 3100/3110 1000；MAX 中自动 3150）",
                "HighAngleMaxChord": "236236+BD（非 MAX 3000；MAX 1000）",
                "BusterWolf": "236236+A/C（普通 3200 1000；MAX 中自动 3250）",
                "BusterWolfMaxChord": "236236+AC（非 MAX 3000；MAX 1000）",
            },
            "selection": "所有超必杀入口 ExactButtons=true；单键与 AC/BD 精确区分；"
                         "MoveDefinition.maxModeCommandIds 仅在 MAX 内追加单键 MAX 候选，"
                         "非 MAX 完全不参与，满气时普通版仍可选。",
            "differences": "普通 High Angle 1 发 3120 Geyser；MAX 3150 5 发 3160 系列。"
                           "普通 Buster Wolf 3200 冲撞 20/28 + 3205 爆炸 20；MAX 3250/3255 伤害更高。",
            "cancel_contract": "新普通超必杀加入 SUPER_CANCEL_TARGETS；允许来源仍仅普通拳脚/特殊技；"
                               "普通必杀与超必杀来源继续禁止。",
        },
        "generator": {
            "script": "tools/MvpEValidation/apply_e5_player_controls.py",
            "idempotent": "连续两次 --write 后 dry-run 0 changes；四份配置 SHA-256 不变。",
            "localization": "新增全部超必杀/投技/MAX 爆气的中英文 move.* 条目。",
        },
    }
    regression = data.setdefault("regression", {})
    regression.update({
        "r9_csharp": {"passed": 1909, "failed": 0, "skipped": 0},
        "r9_python": {"passed": 141, "failed": 0},
        "r9_bindings_selftest": {"passed": 14, "failures": 0},
        "r9_generator_idempotent": True,
    })
    data["r9_vulkan"] = {
        "scenarios": {
            "simple-a": "TerryPowerGeyserWeak3000；AudioAudit snd(9,0)/10,30/10,31/6,1",
            "high-b": "TerryPowerHighAngleGeyser3100；snd(9,0)/10,32/3,1/4,0/10,31/6,1",
            "high-d": "TerryPowerHighAngleGeyser3110；同上",
            "buster-a": "TerryPowerBusterWolf3200；snd(9,0)/10,49/12,9",
            "max-geyser": "TerryMaxPowerGeyser3050；246+AC；snd(9,0)/10,30/10,31/6,1",
            "max-high": "TerryMaxHighAngleGeyser3150；236236+BD",
            "max-buster": "TerryMaxBusterWolf3250；236236+AC",
            "abc": "TerryMaxActivate750；snd(10,13) voice + snd(8,1) burst",
            "normal-5c": "无 AudioAudit；CD 使用 snd(10,11) terry-blowback.wav",
            "hud-1943": "P1 100/94.3/0%，P2 0/94.3/100% 像素测量",
        }
    }
    data["r9_frozen_replay"] = {
        "stage13c": "Matched 323 role/entity frames and 69 cancel frames",
        "stage14": "Matched 8 pairs, 640 logic frames, 2560 authority rows",
        "stage15": "Matched 28 pairs, 2710 logic frames, 10840 authority rows；"
                   "headless _ExitTree finalizer drain 缓解关闭竞态，重试 2 次后 Matched",
        "stage16_26_total": "Stage14–26 共 542 对 / 65069 逻辑帧 / 528586 权威行 Matched；"
                            "Stage24–26 用 --strip-command-audit-dirs 兼容 E4a 前的 "
                            "[CommandAudit] dirs= 归档格式，归档未修改",
    }
    delivery = data.setdefault("delivery", {})
    package = package_fingerprint(PACKAGE)
    if package:
        delivery["r9_windows"] = package
    backup = package_fingerprint(BACKUP)
    if backup:
        delivery["r8_backup"] = backup
    if BUNDLE.is_file():
        delivery["r9_bundle"] = {
            "path": str(BUNDLE.relative_to(ROOT)).replace("\\", "/"),
            "bytes": BUNDLE.stat().st_size,
            "sha256": sha256(BUNDLE),
        }
    EVIDENCE.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print("updated", EVIDENCE)


if __name__ == "__main__":
    main()
