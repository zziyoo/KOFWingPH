# R18-A：模式 2 强能量波近身及板边空判修复

用户报告模式 2 的 26C（236+C，State 1060）在板边完全打不到对方。初版 `aa4a297` 确认有此问题，旧候选已由本修正版替代。

## 根因和修复范围

模式 2 道具从角色前方 64 单位生成。右板边复现时，攻击者在 x=205，对手在 x=235；速度 7 的强波出生后位于 x=276。初版只留下原始 `[-12,11]` 局部框，其世界范围为 `[264,287]`，已越过对手。随后道具又越过板边外 40 单位的既有退出界限而消失，整次动作没有接触。左板边为镜像情况。

R18-A 导入器在建立 1060 时，错误地合并了 1050 已有的两段玩家时间线，并移除了出生阶段的近身补偿。修复删除这段特殊处理，让两种强度继续共享既有的出生阶段兼容策略：

- 出生阶段使用后缘 -76、仅允许攻击者前方目标的接触框，覆盖从角色到前方出生点之间的空隙。现有时钟在出生 age 0 和道具 age 1 使用这一段；age 2 起恢复原来的 `[-12,11]` 框。
- 相杀仍使用单独的原始 `[-12,11]` 框，补偿不扩大相杀距离。
- 1060 的速度 7、伤害基数 13/15、发射 t17、动作总长 57、回气、音效、数量门和取消条件保持原值。默认模式、模式 2 弱波、其余招式和 BattleCore 结算代码未改。

初版报告中“1060 不复制弱波近身补偿”的判断错误；这是遗漏玩家兼容处理，并非应该保留的强弱差异。本次改的是配置生成源，重新生成配置后仍保留修复。

## 复现与验证

新增 16 个真实 BattleSimulation 输入样本：两席 × 强/弱 × 命中/防御 × 近身/板边。修前弱波 **8 通过**，强波 **8 失败**，均无接触事件；修后全部通过。导入器另有一个先失败后通过的时间线回归，检查补偿阶段、前方目标限制、原始相杀框和后续原框。

Windows Vulkan 旧包通过正常移动把对手压到 ±235，再用实际按键发波。修前强波命中/防御 **4 失败**，弱波 **4 通过**。修正版执行相同两侧板边样本，并复跑两席中距离命中、防御及弱波回归。详细实际结果、日志 SHA、包指纹见 [验证清单](r18a-cornerfix/validation-summary.json)。

最终验收包括全量 BattleCore、相关专项、导入器及新包 Vulkan。测试使用隔离用户目录，未修改玩家设置、角色可见性或正式 `build/windows`；旧包及失败记录保留在 `build/r18a-corner/`。

| 修后实际执行 | 通过 | 失败 | 跳过 |
| --- | ---: | ---: | ---: |
| BattleCore Release 全量 | 3794 | 0 | 0 |
| 强弱波、公共道具及 Stage33 专项 | 87 | 0 | 0 |
| R18-A 导入器 | 7 | 0 | 0 |
| 同指纹 Vulkan 双席板边 | 8 | 0 | 0 |
| 同指纹 Vulkan 双席中距离 | 6 | 0 | 0 |

## 修正版

直接运行 `build/windows-r18a-cornerfix/NewKOF.exe`，或解压 `build/NewKOF-R18-A-cornerfix-20261217.zip` 后启动。不要继续使用初版 `build/windows-r18a-candidate` 或旧的 `NewKOF-R18-A-candidate-20261217.zip`。

修正版 ZIP 为 226300990 字节，SHA-256 `2e2212532464c57b66000ae614818c91eaf25050e369068ac4327f3d15df84e8`。CRC 全量通过，四个主文件与实测包一致，见 [归档校验](r18a-cornerfix/candidate-archive.json)。

现有素材和基线配置下重新生成并复测：

```powershell
python tools/MvpEValidation/apply_e5_player_controls.py --r18-a-only --write
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release
python -m unittest discover -s tools/R18A -v
python tools/R18A/native_acceptance.py --package-dir build/windows-r18a-cornerfix --output build/r18a-corner-new/native --corner-only
```
