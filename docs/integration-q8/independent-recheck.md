# Q8 冻结点独立复验

代码冻结于 `dfd1a6f7d49e440120caa81be546eac35a3da520`（父链自 Q7 `2899adfc`）。Codex 额度用尽时已推送两个实现提交，随后在独立云端目录直接复验；未使用用户 Windows。这里记录复跑结果，不把前一次未完整交付的运行记录当成本轮证据。

## 可执行范围

`commonRootHost=controlled-standing-v1` 通过真实 DEF、CMD、CNS、AIR、SFF 及固定摘要的公开 Ikemen 公共状态文件，使两套原创异角色程序从源生成并链接各自根状态 0、一个受控地面攻击及可选的 authored 52 落地。普通宿主帧和共享 `BattleSimulation.Step` 推进；角色动作返回原属的根状态 0。52 是宿主落地入口，不算作 CMD 招式，外部 50、5050 与其他未证明的外部路径不链接。没有偽造原包、拷贝预录状态或打开正式角色。

| 独立复验 | 结果 |
|---|---|
| `tools/Q8/test_common_root.py` | 8/8 通过，含多个篡改和拒绝子例 |
| `tools/Q8/archive.py` | 四组原创 ZIP 真实导入及图集资源生成 |
| `tools/Q8/RootCheck` Release | 464 次真实 Step、464 次存档恢复逐步一致，16 次进入及返回，16 次停顿，8 次命中；10 个破坏性输入拒绝；4 次宿主真实跳跃落地、16 拍落地时钟、4 次回到 0、4 次下一条指令全部通过 |
| 构建 | 成功，既有 `BattleSimulation.SourceObjects.cs:152` CS8602 警告 |

复跑使用 `.NET SDK 8.0.419`、三份源文件以 `mugen_importer.common_states.PIN` 的 SHA-256 固定。源码文件为公开 Ikemen 源，未修改。先从合法源目录物化三份文件到同一真实目录（不能使用指向范围外的符号链接）。

```bash
export Q8_IKEMEN=/path/to/pinned-ikemen-source
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -v
python3 -B tools/Q8/archive.py --out ./q8-fixtures --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/RootCheck/RootCheck.csproj -c Release -- ./q8-fixtures
```

```json
{"steps":464,"restores":464,"entries":16,"returns":16,"frozen":16,"hits":8,"rejected":10,"landings":4,"landingTicks":16,"landingReturns":4,"nextInputs":4}
```

## 不夸大边界

前一 Codex 线程报告公共 Core 前后 7,058 条、18 个原创默认输入比较无差异；由于额度中断未留下完整终验收收据，本次只独立确认以上实际命令。真实授权五包、Ikemen 原生运行、Windows/Godot 表现、历史完整回放未在本独立复验重新执行，不宣称五包最终导入已完成。Q8 仍留独立分支。下一最小缺口是只在已证明的 authored 40/50/52→0 接触链内接入外部 50 的权威宿主时钟、物理和着地，并保留其他未验证路径拒绝。
