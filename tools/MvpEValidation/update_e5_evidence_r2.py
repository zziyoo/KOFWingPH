"""E5 实机反馈修正 r2：更新 docs/mvp-e/e5/evidence.json。

同时修复历史证据文件中误写的字面 "\\n"（导致 JSON 无效）。
用法：python tools/MvpEValidation/update_e5_evidence_r2.py
"""

from __future__ import annotations

import io
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PATH = ROOT / "docs" / "mvp-e" / "e5" / "evidence.json"

R2 = {
    "air_clip_binding": {
        "root_cause": "E5 重命名 610/630 条目时 binding.moves 图集交叉：630 指 air_heavy_punch，610 指 air_light_kick。",
        "fix": "生成器 fix_air_moves 按按键语义显式校正 AirB(630)->air_light_kick、AirC(610)->air_heavy_punch。",
        "trace": "r2/traces/matrix-air.txt",
        "observed": "空中 U/I/J/K = 600/630/610/640",
    },
    "jump_push": {
        "root_cause": "airCrossoverClearance 直接把空中角色钳在对手身位外，推挤重叠被提前消掉。",
        "fix": "clearance 触发改为原版等权推挤分离；墙角剩余由空中角色承担，仍不允许越身。",
        "trace": "r2/traces/lowhop-push.txt",
        "observed": "HyperHop 正面：P1 未越身，P2 x 35.20 -> 75.50",
    },
    "simplified_246_transition": {
        "root_cause": "真实 246 含 DownBack 过渡方向，严格相邻序列无法匹配。",
        "fix": "按命令 transitionGapFrames/transitionGapEntries（正式超必杀 8 帧/2 条，历史 0）。",
        "trace": "r2/traces/simple-c.txt",
        "observed": "246+C = TerryMaxPowerGeyser3050, power 3000->0",
    },
    "abc_chord": {
        "root_cause": "裸键允许超集匹配；MAX 条件不足时回退 AB；三键跨帧被 A+B 抢占。",
        "fix": "exactButtons + matchHeldChord + chordWindowFrames + 组合独占过滤。",
        "trace": "r2/traces/abc-chord.txt",
        "observed": "O 快捷键、U+I+J 同帧、A+B 后 +C 均发动 750；elapsed=6 3000->2000 / MAX 0->1200",
        "no_fallback": "0 气或已 MAX 时不再出 AB 闪避或普通技",
    },
    "kp_enter": {
        "fix": "菜单 Confirm 默认 Enter/KpEnter；旧配置仅在 Confirm 含 Enter 时补 KpEnter。",
        "trace": "r2/traces/keyconfig.txt",
        "observed": "键位界面显示 ENTER / KPENTER；键位自检 14/14",
    },
    "settings_buttons": {
        "fix": "恢复默认 x=24、返回 x=834（面板 1088、按钮 230），相对中心对称。",
        "screenshot": "r2/screenshots/07-button-back.png",
        "observed": "keyconfig 导航 final=24 pass=True",
    },
}


def main() -> None:
    text = io.open(PATH, encoding="utf-8-sig").read()
    if "},\\n" in text:
        text = text.replace("},\\n", "},\n")
    data = json.loads(text)
    data["feedback_r2"] = R2
    data["regression"]["bindings_selftest"] = {"passed": 14, "failed": 0}
    data["regression"]["csharp"] = {"passed": 1836, "failed": 0, "skipped": 0}
    data["regression"]["r2_vulkan"] = {
        "scenes": ["abc", "abc-physical", "abc-chord", "simple-c", "matrix", "lowhop", "keyconfig"],
        "result": "全部 exit=0",
    }
    data["delivery"]["r2_commit"] = "4173df7 (code), 528a657 (delivery record)"
    data["delivery"]["r2_push"] = "6478be7..528a657 main -> main"
    data["delivery"]["r2_bundle"] = {
        "path": "build/NewKOF-mvp-e-e5-r2.bundle",
        "sha256": "8FF0C329CEBE90C360DE6A27BA5006B52FF0DF9010371983E0D34BCD811A115F",
        "verify": "complete history, okay",
    }
    data["delivery"]["windows"]["pck_bytes"] = 151940724
    data["delivery"]["windows"]["pck_sha256"] = (
        "6839AD099272DAE4B865C14266E41B6429AAF1BF9A2DAE0FCD57DC5B4125716B")
    io.open(PATH, "w", encoding="utf-8-sig").write(
        json.dumps(data, ensure_ascii=False, indent=2) + "\n")
    print("updated", PATH)


if __name__ == "__main__":
    main()
