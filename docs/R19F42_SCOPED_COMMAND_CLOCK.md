# R19-F42：源 CMD 暂停缓冲，独立于普通出招预输入

仅用于同一席、同一 DEF 指定的 CMD 单按钮按下沿和 -2 写入。未配置这种读者的席位不采集 F42 倒数；F40 的按住、F41 的定宽边沿、普通招式识别与 11 帧游戏预输入仍使用各自原路径。

## 已证明的边界

以固定 Ikemen GO 版本 [5dac5ca](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0) 为参考。根角色的物理按键仍在停顿中采样，新按沿只来自本次采样和上一次本席电平，查询不消费。没有按新边沿就不会在解冻时重发。

- [命令列表默认](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/input.go#L2725-L2738)、[编译次序](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L8655-L8711)：两个开关内置 true → 同 CMD 成员的 Defaults → 具体 Command 属性。严格拒绝重复、含混、非 0/1 和不支持的操作。原始 IR 保留来源；其他动作适配器只消去与原生默认一致的显式 true，不能证明全局非中性设置对其他出招无害时，整个角色仍拒绝链接。
- [角色常量](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L4332-L4371) 可能被外部 common.const 覆盖。本阶段只接纳 DEF 的唯一 CNS 在 [Constants] 显式给出 input.pauseonhitpause=0/1 的 1.0/1.1 角色；CMD、ST 内同名文本不生效。WinMugen 额外一拍只用于参考边界验证，不开放导入。
- [根时钟选择](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L13884-L13944)、[倒数](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/input.go#L2543-L2559)、[完成时取较大者](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/input.go#L2694-L2708)：本席命中停顿须角色常量和命令 hitpause 均启用；Pause/SuperPause 末段须本席不可动、剩余拍数落入真正的 endcmdbuftime，且 pauseend 启用。SuperPause 遮蔽普通 Pause；独立的命中停顿仍可同时成立。任一适用门开启，旧倒数不扣。**新按下时只在两个命令开关同时开启、至少一种参考缓冲条件成立时多给一拍**，不按停顿来源重复累加。在本阶段接受的 1.x 中，最后一帧不是无条件多一拍。
- 通过 SuperPause 配置的可选 endCommandBufferFrames 将动作的已知末段传入权威时钟；未填为零。旧的一拍 ScriptedPause 不假设有末段。专项单独驱动它已标记的末帧来验证优先级，并不代表任意 CNS Pause/SuperPause 控制器已能自动降级或导入。MAX 不捏造原版暂停末段。原本不执行 -2 的世界暂停仍不执行，不赋予新的动作执行资格。AI 冒认、外部状态所有者、未知外部常量及自定义输入引擎不在范围。
- 保留 1..7 拍、裸 x/y/a/b、time=1 的参加范围。按宽度 7 计算的四位饱和倒数，可通过与 7 − 实际宽度比较得出每一较短窗口；刷新取旧值与新值较大者。普通席位字节不变，F42 配置的席位在原格式另加 1000×F42席位掩码。快照有界、缺域/错席/不合规计数直接拒绝；不能把恢复时的缺字段理解为零。

## 实战及可复跑证据

原创 4 根动作、10 对象状态、7 对象图；完整主入口生成。固定引擎抽取实际 commandUpdate、Step 和查询，控制输入采样/暂停调度，不宣称运行了参考引擎整场比赛。816/816 项，覆盖四种命令开关、两个版本边界、双席角色常量、普通/超停叠加、可动席和独立受击。核心 22/22 专项；新 [Defaults]/CNS 用例包含同名错误成员及其他路由受到非中性默认影响时必须拒绝。

- 原创真实对战两席：对方对象命中第 13 拍、扣 22 点；受击方在第 14 拍按、下一拍松，第 19 拍解冻后其 -2 确实读取到该命令，没把它加进普通预输入。
- 控制冻结时间表，其他操作全靠真实按键和原始生成配置：第 7 拍按、第 8 拍松，第 12 拍解冻，第 14 拍独立对象命中。两席都在有末段时扣 23、无末段时扣 22。4 组恢复后各 91 帧字节一致。其余 36 组真实战斗含防御/空挥，8 组跨回合 KO；Linux Godot 4.7.2 Mono headless 12/12。无 Windows/Vulkan 成绩。本轮未接触私有原包；上次真实特瑞的 258 解析、1 局部程序、0/23 闭合不作为本轮成绩。
- 累计核心和导入器结果见下表；失败身份、标准化错误与私有夹具跳过必须在同一环境与 F41 精确父提交比较，不宣称全绿。

| 同一云端环境 | F41 | F42 |
|---|---:|---:|
| BattleCore | 4580/4680 | 4602/4702 |
| Python 导入器 | 335/383 | 339/387 |
| 未变的历史核心失败 | 100 | 100 |
| 私有夹具跳过／Linux URI 失败 | 47／1 | 47／1 |

```sh
export PYTHONPATH=tools/MugenImporter
python tools/R19F/reference_f42_command_clock.py tools/R19F/reference_winner_branch_lifetime.py "$REF" --go "$GO"
python -m unittest discover -s tools/MugenImporter/tests -p 'test_r19f42*.py'
dotnet test tests/BattleCore.Tests -c Release --filter FullyQualifiedName~R19F42
python tools/R19F/runtime_acceptance.py --phase-exit --full-combat --object-hitdef --root-clock --out "$OUT/owned"
dotnet run --project tools/R19F/RuntimeReplay -c Release -- "$OUT/owned/generated" --full-combat
dotnet build NewKOF.csproj
python tools/R19F/cloud_runtime_presentation.py --object-hitdef --root-clock --godot "$GODOT_MONO" --out "$OUT/scene"
python tools/R19F/acceptance_suite.py --baseline "$F41" --out "$OUT/compare"
```

下一步优先转向已知同源对象图 2/9 的 NotHitBy 与接触目标所有权：用原创夹具验证目标取得、失去、销毁、双席同 ID 和检查点。不把对方当成现有目标。若有新的单次原包静态授权，再核对具体 CMD 形状；本轮不推断真实角色闭合数增加。
