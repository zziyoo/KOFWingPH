"""E5 r5 实机反馈修正：手动 ABC 滚动组合与真实键盘按键回退。

用法：python tools/MvpEValidation/update_e5_evidence_r5.py
"""

from __future__ import annotations

import io
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PATH = ROOT / "docs" / "mvp-e" / "e5" / "evidence.json"

R5 = {
    "manual_abc_rolling": {
        "root_cause": (
            "真实键盘无法同时保持三键（按键冲突/ghosting）时，第三键的按下边沿不满足"
            "“三键同时按住”的 Held 快照；训练输入只显示实际收到的两键，ABC 无法成立。"
        ),
        "fix": (
            "CommandDefinition 新增 rollingChordFrames：窗口内出现全部所需按键的按下边沿即可"
            "完成组合，不要求同时按住。MaxActivate 使用 4 帧滚动窗口；地面 A/B/C 与 AB 也等待"
            "4 帧，给第三键让路。KeyboardInputMap 在 Keycode 为空时回退到 PhysicalKeycode。"
        ),
        "traces": [
            "r5/traces/abc-rolling.txt",
            "r5/traces/abc-physical.txt",
            "r5/traces/ab.txt",
        ],
        "observed": (
            "真实 Vulkan：A→B→松开 A→C 发动 TerryMaxActivate750；同帧三键与 A+B→+C 仍发动 750；"
            "AB 在无第三键时仍发动 TerryDodgeForward700N。"
        ),
        "note": (
            "若键盘在硬件层完全不发送第三键（操作系统收不到任何 keydown），软件无法凭该键识别；"
            "此时可用 A+B→C、A→B→C 快速点按或 ABC 快捷键（默认 P1 O / P2 小键盘3）。"
        ),
    },
    "ab_window": "DodgeNeutral 等待 4 帧（约 67ms），把窗口让给 ABC 第三键；无第三键时仍出闪避。",
}


def main() -> None:
    data = json.load(io.open(PATH, encoding="utf-8-sig"))
    data["feedback_r5"] = R5
    data["regression"]["csharp"] = {"passed": 1864, "failed": 0, "skipped": 0}
    data["regression"]["r5_vulkan"] = {
        "scenes": ["abc-rolling", "abc-physical", "ab"],
        "result": "全部 exit=0",
    }
    data.setdefault("delivery", {})
    data["delivery"]["r5_traces"] = "docs/mvp-e/e5/r5/traces/"
    data["delivery"]["r5_windows"] = {
        "path": "build/windows-mvp-e",
        "total_bytes": 342781345,
        "exe_bytes": 109386752,
        "exe_sha256": "3536F30BD2C88886202BBC2D5B487D808D97B9F3D2C05434F357709C18EC234B",
        "pck_bytes": 152019556,
        "pck_sha256": "EAD70AAF98343E5D25A7CC2E006434C54F34C302143731E5626643D58A9A5BDF",
        "assembly_dir": "data_NewKOF_windows_x86_64",
        "battlecore_sha256": "78D7571CAD548E4A08C5B69F0D6E0E0B3BC0A7221815BF8A30874312EB36B6A8",
        "smoke": "exit=0；进入 Title/MainMenu/CharacterSelect/StageSelect/Versus/Battle（training）",
        "backups": [
            "build/windows-mvp-e-e5-r3",
            "build/windows-mvp-e-e5-r3-supercancel",
            "build/windows-mvp-e-e5-r4",
        ],
    }
    data["delivery"]["r5_commit"] = "d8a28ad"
    data["delivery"]["r5_push"] = "72cf99c..d8a28ad main -> main"
    data["delivery"]["r5_bundle"] = {
        "path": "build/NewKOF-mvp-e-e5-r5.bundle",
        "sha256": "4082004E006928F06D494B1B74B7DF76D88177713068564FB25F1801007767A5",
        "verify": "complete history, okay",
    }
    io.open(PATH, "w", encoding="utf-8-sig").write(
        json.dumps(data, ensure_ascii=False, indent=2) + "\n")
    print("updated", PATH)


if __name__ == "__main__":
    main()
