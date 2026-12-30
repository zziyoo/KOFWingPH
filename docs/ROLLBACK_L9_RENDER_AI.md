# L9 终局补核验、渲染与离线录像联合验收

## 双父来源

| 对象 | SHA |
| --- | --- |
| 第一父，终局核验 | `c6b2973f4e1885d25407334219cc2b4b63a4c3a7` |
| 第二父，渲染和离线录像 | `1e166c9dc1ff600336f01c6c70f3e72f4b593d93` |
| 唯一共同祖先 | `33662470f906e2d8c119e13955ca7cf54460f60c` |
| 两侧合并后的原树 | `543912384ab8c761ac818fcf1c4f6766682a895c` |

两侧相对祖先各改 14 和 254 条路径，交集为空。Git 三方合并没有冲突。用两个独立索引将另一侧相对祖先的完整二进制补丁分别应用到各父，结果均为表中原树。逐路径核对文件模式、对象和删除，再核对运行目录导出的 5,026 个 Git blob。相对原树，本次只增加或修改测试、离线检查工具和说明，合计 5 个文件。相对第一父 258 条路径有变化，相对第二父 19 条。

[第一父的短批逻辑](ROLLBACK_L9_TERMINAL.md)与[第二父的渲染及只读评价](AI_L8_RENDER.md)同时生效。Core 与第一父一致，游戏脚本与第二父一致。第二父、祖先及 `fd3d6ca` 的 core 子树完全相同，均为 `84ceb3bd6b2ca08e82c2cd6ac413bab0e6f82f37`。未引入另一个飞行道具移除语义候选。未改发布包、角色名单、AI 策略、素材、网络入口、地址、超时或默认值。没有训练 AI、采集玩家数据或新增游戏录像入口。

- 保留 wire 3、快照协议 2、D2/W8、60 Hz、128 帧保护，以及 NKMR v1、Core 23、状态 30、PRJ1 扩展。正常缺口仍按 16 帧。只有确认终局后的短缺口才允许最多三次请求，至少间隔 100 ms。副本可推进连续核验位置。封局同时要求确认、核验和可靠原件位置相等。
- [跨程序集离线工具](../tools/RollbackTerminal/LegacyVectors.cs)从空场开始，两席各构造有无反射及不同剩余点数的单波、双波。用同一程序分别加载第一父、第二父等价 Core 和联合 Core。17 个无扩展状态哈希、34 份当前和旧写法检查点、4 个 Hello 编码逐字节一致，解码后校验。三份完整文本的 LF SHA-256 都是 `5b0ae26e659229238f9cbb8166ae8f7ac2812b4665b97d7f7f7bf3bc122c8dfd`。
- Debug 构建的联合 Core 为 `0f8062cbc67ac544394c5518905e16e3cd22b3aec21a70996ea991fee0fc41ab`，常规 NewKOF.dll 为 `fd720301ea6103dcc37089ae1c71e19cdd6e994f0e0af2608bf1654efe376232`。前后对照的 late 演示程序集同为 `eb8b3a19e4d5a44fe7811e6c8219054e511f3277e72b28571b04472ea059831e`。额外等待重试并重复本地交付的 retry 演示程序集为 `46a27863e2053015b843d3e798538097503db6bb7221140f2e2c4289aa899ad9`。只在隔离目录应用[时序](../tools/RollbackTerminal/late.diff)及[重试](../tools/RollbackTerminal/retry.diff)补丁。旧对照装载既有相同源码的 Debug Core `441e2a2630f2c3213f272d51bccf617360609f58c57301bd120dc13a6ec73bd1`。两类演示均沿用联合工程渲染代码，改动仅在测试副本内。

## Godot 双进程终局

公开 Terry 默认双席脚本，两局，P2 启用独立见证。无 manifest 时受身 28 帧、输入缓存 11 帧。两席各用独立 HOME、XDG 和证据目录。仅用现有本机 127.0.0.1 测试入口及临时回环端点。没有对外监听或修改防火墙。常规对战使用未打补丁的联合工程。临时夹具控制 R1 F1149 的生成时机，按测试开关重复本地交付或发送错误末帧值，使用原本的网络收发、核验与封局逻辑。下列序号只在本席内部排序。

- 旧对照均在 R1 F1134 起双向暂扣 950 ms，附加延迟 0。P1 延后时，P1 序号 5865 收满批请求、5881 发 F1148 副本、5885 才发 F1149 原件，P2 的 5875 收 F1148 副本、5959 收 F1149 原件、5960 发 Seal。反方向 P2 为 5842、5857、5860，P1 为 5863、5934、5935。等待端均只收到 15 份提前副本，对端有 16 份。旧行为断言通过，新行为断言都拒绝。两次原件封局本就成功。
- 联合版并发 P2 延后时，P2 序号 5571 收满批请求、5587 发 F1148 副本、5590 产生末帧原件。P1 收 F1148 副本后在 5612 单独请求 F1149，5615 收副本、5674 收原件、5675 发 Seal。两端均提前核验 16 帧。并发普通 0 和另加 40 ms 对照也均达到 16 帧。40 ms 组两端各收两份 F1149 副本，不用作单一请求的证明。
- 单向暂扣 F1149 时，已发 Seal 的一席继续响应。P2 依次在 6002、6009、6014、6026 发 Seal、收请求、发副本、收对方 Seal。镜像 P1 为 5530、5536、5537、5561。等待方均按副本、可靠原件、Seal 的顺序完成。双向拦截 F1149 副本时各发 3 次请求、拦截 3 份、收到 0 份，间隔分别为 114.206、105.254 和 101.020、112.960 ms，均等原件才封局。另一次来宾开启原 duplicate 选项，主机实际两次收到同一末帧输入。
- 保留并发失败。编译及多组回环重叠时，两次单向组启动报 Peer disconnected。主机收到 Hello 至发出 Manifest 分别相隔 63.100 s、32.102 s，未进入对局，无 Seal。上列单向证据来自参数不变、两对分开运行的重测，未放宽超时。观测不足以将断开单独归因给某个任务。
- 停止编译、历史演算和图形任务后逐场运行。P2 延后时，P1 序号 4853 收 F1148 副本、4879 请求 F1149、4881 收副本、4943 收原件、4944 发 Seal。反方向 P1 直到首次收到 F1149 请求才生成原件，顺序为 5064 收请求、5065 发原件、5091 收重试、5093 发副本。P2 序号 5088 收副本、5147 收原件、5148 发 Seal。双方各将同一 F1149 副本本地交付两遍，双方仍各提前核验 16 帧。
- 错误对照在 F48 遇到 `6D9614BAB5FBB2AA` 和 `6D9614BAB5FBB2AB`。停编后的 F1149 组 P1 序号 4760 单独请求、4761 收到通道 1 的错副本，核对 `2480D3AF64D7B6C7` 和 `2480D3AF64D7B6C6` 后中止。两组均先于可靠原件报错，无 Seal 或成功报告。两进程自然退出码均为 2，中继因没有目标 ACK 返回失败，符合故障门禁预期。
- 未打时序补丁的隔离零附加延迟场，P1、P2 分别在 Seal 前 717.856、714.573 ms 收到末帧副本，在 Seal 前 0.874、0.870 ms 收到可靠原件。包括该场在内，共 7 场联合版双向 F1134 暂扣用原 `check_terminal` 逐端通过。原 [L9 门禁](../tools/rollback_l9_terminal.py)通过，其中旧 40 ms 和旧 F48 对照复用第一父留存的 `old-terminal40` 和 `badHash`。其余 11 份证据本次生成。
- 直连对照两席两局的 HashRequest、HashCopy 收发均为 0。单向暂扣 R1 F2 原件 2,265 ms，P2 在发送后 217.9373 ms 请求、231.8781 ms 收副本、2,269.174 ms 收原件。提前核验 128 帧，未进保护停步。对照拦截 255 份副本，首次进入更新时已确认 F128，轮询后确认 F129、仍只验到 F1，下一帧停在 F130。18 条保护更新，轮询结束时间跨度 285.0937 ms，可靠原件送达后恢复。对比保留的 L7 wire 2 同条件记录，原 L8 三方恢复门禁通过。
- 本轮完整回环 16 场，旧 Core 对照 2 场和联合 Core 14 场。联合组双席合计 64,400 次确认、3,192 个事件、566 批回滚、2,164 步重演。没有出现真实回环预测 KO 撤销，撤销由双场景探针覆盖。每场每席 2,300 帧、114 个事件，R1/R2 均在 F1149 各一次 KO 和结算，末帧摘要 `2480D3AF64D7B6C7`、`94CEDB0CF3978D16`。32 份确认 CSV 完全相同，LF SHA-256 为 `568d9816fd3171aa55f3bebc9b0e69cd51d9968c1b74502a3a91050821806d26`。音效探针逐席逐项对齐 28 命中、6 防御、2 KO。只检查创建顺序。含失败对照在内的 40 个本次隔离回环用户目录中无 NKMR 或 JSONL。未将回环信息送入 AI 工具。
- 另取保留的 L7 basecontrol、L8 repeathold、上轮 old-terminal40、late0-terminalRetry 和 late1-terminal0，共 21 份完整证据。L7 Linux 证据路径版、原 L8、第二父等价 Core、第一父、联合 Core 的 RollbackHistory 分别独立重演 21 场。预先逐一 cmp 回环与读档工具的 Core DLL。105 次共 241,500 帧、11,970 个事件，全部一致。每次先对比双席文件，再按同一输入重演一份。只说明这些公开无段输入的离线兼容，未尝试跨版本在线互联。

## 三场录像的确认链

[PriorityRollbackTests](../tests/ReflectionCredit/PriorityRollbackTests.cs) 仅在 `WithCreditAudit=true` 下运行。保留原三场和固定的配置、文件摘要。新增同三场的双向末帧重试版。测试内使用可控时钟和实际 RollbackSession、DuelChannels、录像及离线索引，独立于下面的 Godot 双进程对照。

- 每局 F24 输入丢 14 包，F80 起暂扣可靠通道，丢首份副本，双席共重演 16 步。三场两局共 96 个重演步。原版每局 80 份副本丢 1 份。重试版每局 82 份丢 2 份。
- 第一局暂扣 P1 的 F548 原件和后续控制消息，第二局暂扣 P2。发送方已取得对方可靠原件并发出 Seal 后，继续响应两次末帧请求。第一份答复丢失，第二份交付两遍。释放原件前断言等待端确认、连续核验、连续可靠位置依次为 548、548、547，双方均已写入每局 538 帧，此时还没有交付 Seal。释放后均为 548，最终每端各收到一次 Seal。这里测试消息顺序，真实结算摘要由回环核对。
- 每场三路录像来自直接提交和两席确认回调。只写 F11 至 F548，每场 1,076 帧，无预测帧和重复提交。文件 43,406 字节，索引 2,152 席位步。带重试和不带重试的文件、事件和单场索引逐项相同。独立菜单重录再核对同一文件。NKMR 不携带网络确认历史。

| 公开配置 | 事件 | NKMR SHA-256 | 单场索引 SHA-256 |
| --- | ---: | --- | --- |
| 3/1 | 304 | `B0CCAB1E1462A69AFC38A654C0FA8E2EF36C9825288D65F77EAEBD1B4247C722` | `F7221FCACB3D38E6EE311103FF3C38E08C15A5C25695BF87B5CA11092546FBB9` |
| 1/3 | 304 | `7037358DC52474A06C4C5D9EBDD9B680413B9E9498BE28CFF17FA9B006727340` | `863A4D3BBA756968E1EC36B6C2E6F633DDF3246018D1AA20426CEA3FE8850E1A` |
| 1/1 | 294 | `4D0D9F1966819C187B275DF1BBE81F2B146596C214B22B3735D307DC64D9E13D` | `1A4B9C6DCBE1B0B1CFDE4B10BFC4057416782F973BCFE488288678FDB0DFBCEB` |

实际 Godot 无头菜单分别从模糊关到开、开到关，6 次录制共 6,456 步、复播 12,912 步。三场每局一次 KO、一次结算。前两场各 4 次抵消、2 次反射，等点场共 2 次抵消、无反射。两方向 summary.json 相同。运动配置另各录 330 步、播 660 步，文件都为 `5f352c386b42d00ca17c837402a1f666c1a2a8f106ac571f04633b0afd33a5db`。开启时两席同时模糊每局 35 次，复播首遍 34、9 次，Home 后 35、9 次，关闭、暂停和单步均为零。火花、影跳和跑动中重启，四段前缀 18、105、145、44 步一致。

离线 CLI 的[优先点摘要](ai-l8-priority/summary.json)与[跨渲染摘要](ai-l8-priority/render.json)分别逐字节匹配。前者 3 场、2 组、9 次拒绝。后者 6 份副本按白名单去重为 3 场，显式关联到 test 同一组，6,456 个席位步。权重全部为零，身份 unknown，玩家动作标签和网络确认历史 unavailable。2 次运动配置直读、2 次混入合法索引、2 次跨分区都被拒绝。

同一测试 DLL 换成第二父等价 Core，原 3 场通过，新增 3 场均按预期失败。末帧请求、答复和交付应为 (2,2,2)，旧实现实际为 (0,0,0)。换回联合版 6/6 通过。[联合检查脚本](../tools/rollback_l9_recordings.py)比对测试输出、菜单汇总、实际加载的程序集与三份 CLI 摘要，另验证传入旧失败 TRX 和直接传入库内旧索引都会失败。

菜单还拒绝 4 次改点数。另用分段档正席、换席和镜像各录 1,322 步、探针复播 2,644 步，正席另用普通场景复播 2,644 步。未开启或未保存都没有生成录像，旧项目拒绝分段档。[分段读档](ai-recording-evaluation/contact.json)拒绝 17 种损坏、5 个错误请求。`b988f8d606ec9f049c5f0d5e04c85890f148fbd0` 项目独立录放两局 120 帧，实扣 116，复现[旧版结果](ai-recording-evaluation/legacy.json)。[四场索引](ai-dataset-index/summary.json)的 4,086 个战斗提交、8,172 个席位步、2 组和 22 次拒绝均对齐，索引摘要 `9C7C9B3606461E9E246B6BF354371CF7BC3DAC2053031178018749C5BF96974E`。连同上面两项，共 5 份新生成的 CLI 汇总逐字节匹配。没有读取合成目录以外的录像。

## 渲染与状态

使用已有公开合成图集和测试资产，普通项目与图形测试目录分离。首次未导入合成纹理的探针出现缺图，首次导入报 file_access_memory。重新导入后再做完整验证。初次失败不计入通过组。

- 无头、GL Compatibility 分别跑缺省、跑动和影跳全开、缺省且关闭预热。每组 200 次提交、3 次暂停重绘。203 行状态序列摘要都为 `979d3ec10ba3df6f580e110fa34c143b82e165155e7154441ba64fc94b34a29e`。全开时 10 跑、11 跳可见。无头与 GL 的差别只在该 21 行的屏幕采样矩形，开关时机一致。
- Xvfb，Mesa llvmpipe GL 4.5，1280×720，三组各 99 张 PNG。缺省与冷启动 99/99 逐字节一致。缺省与全开 78/99 相同，21 张累计变化 48,796 个像素，和第二父报告计数相同。采样范围外、上下 HUD、波色及侧栏亮字无变化。合成攻击映射缺项走几何后备，虚拟 GL 不支持设置垂直同步。
- 双场景回滚探针在开关两档各训练重置 5 次，双席换向和防御共 4 对，每对 32 帧、8 步重演。F12–19 的迟到输入修正预测 KO，HUD 从确认的 35 HP 到防御 30，再实际命中到 13。4 对检查点摘要两档完全一致。这是同进程双席的独立对照。
- 另过 4 个接触组、11 个飞行道具场景和 88 个训练帧表观察点。359 个跟踪数据文件对齐基线，导入后执行前后的 667 项文件清单一致，清单 SHA-256 为 `369a769f2e46a07709d82fd16ccb441bae991d5cd8b229f4c06f5888dba88ceb`。
- **Vulkan 未完成。** 环境可用的 SwiftShader 缺 `VK_KHR_xlib_surface`，Godot 自动回退到 GL。确认回退后终止该场，出现终止清理错误，未产生 Vulkan 图片。没有把回退计为 Vulkan 或第二套 GL 证据。

## 历史输入与旧档

- 历史 O2 v29 覆盖 324,755 个不同帧。N 1,466 帧、40 个事件、9 个初态。N2 7,202 帧、356 个事件、6 次暂停和 6 次 KO，开启姿势采样时 120 份。两种设置的四份轨迹、姿势和检查点共六份与前次保留的 Linux 输出逐字节相同。逐帧核查 N2 的原始输入、执行输入和哈希，终局演出中仍有 16 帧非零输入按规则置空。对仓库中的 Windows 检查点摘要仅在内存转换换行。N 与 N2 的轨迹 SHA-256 分别为 `90848509c9ad025e86f1398b612bf0a824d637009c6dac5239bf3ef3862625b5`、`4af9fe3433b6e8bb8bae7dd8f0dbe6a5ea56820c4e1ed519a475e6cb2333c538`。
- K 公开 9 人、两套规则共 162 局，316,087 帧、12,138 个事件。129 次 KO、1 次双 KO、32 次超时平局、162 次结算和 8 次波抵消。由固定种子 7、42 产生的输出是 11,386,899 字节，完整 SHA-256 为 `982f706d9bf3b9d25af237c2d30e73ae016d6ee6b2dd1c41e4dcf0b99a6eced0`，与[Q2](integration-q2/exact.json)及[O](feature-integration-o/results/replay.json)的历史值相同。
- 没有独立的完整旧 K 二进制。另起的 `eefc11b` 旧版生成对照因并发开销停止，保留 17 个完整局及其后部分，共 688,128 字节的前缀与本次一致。第三参数读取测试使用上述完整摘要已对齐的重生文件。读取端校验了两席输入和每步摘要，全部消费，输出文件及逐局日志均与首次一致。重复读取未计入 324,755 帧。
- MechanicsRollback 16 项通过，768 个确认帧、232 个重演帧，当前和历史两种快照均恢复并推进。以上四个工具加载的候选 Release Core 逐字节一致。

## 耗时

**16.67 ms 硬门槛失败。** 以两端 `ticks.csv` 的完整 `updateMs` 合并排序，分位数取向上取整的秩。超限条件为大于 1000/60 ms。分母是更新次数，非确认帧数。并发三场为普通零附加延迟、另加 40 ms 和 burst。另列同一 P2 延后夹具的并发与隔离对照。隔离六场是该夹具、反向重试、普通零附加延迟、F2 保留及阻断副本、直连。未计启动失败及故意中止场。

| 场景 | p50 ms | p95 ms | p99 ms | 最大 ms | 超限 / 总数 |
| --- | ---: | ---: | ---: | ---: | ---: |
| 并发普通零附加延迟 | 2.0188 | 118.6388 | 296.5106 | 1005.3810 | 868 / 3083 |
| 并发另加 40 ms | 2.2701 | 74.1396 | 194.6478 | 1183.5025 | 785 / 3585 |
| 并发 burst | 1.4287 | 149.8155 | 565.9483 | 1883.2706 | 1015 / 3363 |
| 并发上述三场合计 | 1.8853 | 109.6809 | 321.3626 | 1883.2706 | 2668 / 10031 |
| 并发 P2 延后 | 3.7362 | 55.3795 | 157.1907 | 933.3716 | 692 / 3564 |
| 隔离 P2 延后 | 2.1757 | 8.7522 | 24.2798 | 181.4960 | 78 / 4623 |
| 隔离 P1 延后并重试 | 2.1811 | 8.5818 | 18.8215 | 183.5803 | 58 / 4619 |
| 隔离普通零附加延迟 | 2.3394 | 10.5128 | 30.8368 | 776.1086 | 110 / 4589 |
| 隔离 F2 | 2.1471 | 8.5595 | 21.6421 | 159.7262 | 65 / 4520 |
| 隔离 F2 阻断副本 | 1.9250 | 6.9286 | 17.6783 | 132.9624 | 52 / 4571 |
| 隔离直连 | 1.7134 | 6.7798 | 14.7525 | 162.9088 | 34 / 4548 |
| 隔离六场合计 | 2.0705 | 8.3431 | 21.2290 | 776.1086 | 397 / 27470 |

四核配额。并发三场与构建和其他验收重叠，平均使用 3.9925–3.9950 核，合计 3,272 次 cgroup 节流。隔离时停止其他 .NET 与 Godot 负载，逐对启动，平均 0.7784–1.0514 核，六场合计仍有 5 次节流。P2 延后、反向重试、直连三场各为零次节流，也都超限。没有独占物理主机，没有通过严格空闲筛选，未从这些样本推断单一根因。性能未调参。

## 回归与覆盖范围

- 默认相关集 1,039/1,039，逐个测试名和出现次数与第一父相同。14 个命中组及飞行道具案例的输出相同。逐帧矩阵 104,824 次检查、5,184 个事件、3,762 批、11,968 个重演步对齐。
- `WithCreditAudit` 相关集 381/381，含原 378 和新增 3 个重试案例。与默认集重合 353，合并去重后 1,067。AiPolicies 只读相关筛选 111/111、AiExchange 5/5，Python 旧尾部测试 8/8。
- 沿用原筛选，缺生成配置的 Stage33Mode2WaveTests 未纳入。未跑全 Core、全部 AI 策略或模型训练。构建有既有 CS8600、CS8602、VSTest 临时目录提示。
- 仅 Linux 云端合成夹具和本机回环。未验证 Windows 导出、专用 GPU、实体显示器、音响、跨机局域网或公网、首招延迟及显存峰值。只提交测试、工具及报告，未提交原始录像、日志、图片或二进制。

## 复跑命令

Linux、Python 3.12.14、.NET SDK 8.0.428、Godot 4.7.2 Mono。在已备好离线依赖、公开合成夹具和导入缓存的隔离目录使用 Bash。不要把任何输出路径指向用户的录像或配置目录。本文中 `GD` 为 Godot 绝对路径，`A`、`B`、`NEW` 为表中两父与候选的独立项目，`OUT` 是新建空目录，`base` 为第一父的独立默认 TRX。下列参数名 `BASE` 则指第二父的旧行为对照项目。

1. 在三个项目分别执行 `dotnet build NewKOF.csproj -c Debug -p:NuGetAudit=false`。渲染工程与普通回环分开，后者不装合成图集或角色 manifest。按[原专项](ROLLBACK_L8_RENDER.md#复跑)在单独的渲染目录运行 ContactRender 的 `network.py` 及各后端 `off on cold compare`。终局按[第一父复测](ROLLBACK_L9_TERMINAL.md#复测)使用其中的 late 和 retry 临时补丁、受限启动器和命令。父版时序对照从联合项目的 late 副本复制，只替换为第二父等价 Core。双席分别使用空 HOME、XDG_DATA_HOME 等，每场另开临时目录。仅指定一席写入临时 `godot/app_userdata/NewKOF/settings.json`，内容为 `{"schemaVersion":1,"runBlurPercent":100,"hyperJumpBlurPercent":100}`。普通场、P2 延后场由主机开，P1 延后、重试、重复和 burst 场由来宾开，直连场均不写。对照运行用未改动的启动超时。与第一父命令相比另加 `pair burst "$NEW" --profile burst --sound-probe`，clean、hold、negative 也带 `--sound-probe`。
2. 执行 `PYTHONPATH=tools python3 -B -m unittest test_rollback_l8_tail` 校验时间统计。默认回归按 [L8 原筛选](ROLLBACK_L8_PROJECTILE.md#复测方法)生成独立 TRX。以下从候选根目录执行，`runs` 是其余完成的 wire 3 双席目录组成的 Bash 数组，`L7_CONTROL` 为保留的同条件 F2 控制目录。分别在对应历史项目中运行各自 [RollbackHistory](ROLLBACK_L8_RUN.md) 的 `--no-manifest`，先 cmp 工具目录和该版 Godot 实际使用的 Core DLL。

```bash
set -euo pipefail
export NEWKOF_ROLLBACK_TRACE=1
python3 -B tools/rollback_l9_terminal.py \
  --before "$OUT/oldP1" "$OUT/oldP2" --after "$OUT/retryP1" "$OUT/newP2" \
  --one "$OUT/to1" "$OUT/to2" --delayed "$OUT/old40" "$OUT/new40" \
  --drop "$OUT/drop" --duplicate "$OUT/dup" --bad "$OUT/bad48" "$OUT/new48" "$OUT/badEnd"
python3 -B tools/rollback_l8_audit.py "$OUT/hold" --baseline "$L7_CONTROL" --without-copies "$OUT/negative"
python3 -B tools/rollback_contact_gate.py --projectiles --baseline "$base" --candidate "$OUT/release.trx" \
  --terminal "$OUT/newP2" "${runs[@]}"

build=.godot/mono/temp/bin/Debug
mkdir "$OUT/vectors"
cp tools/RollbackTerminal/LegacyVectors.cs* "$OUT/vectors/"
v="$OUT/vectors/bin/Release/net8.0"
dotnet build "$OUT/vectors/LegacyVectors.csproj" -c Release -p:NuGetAudit=false \
  -p:RollbackCore="$NEW/$build/NewKOF.BattleCore.dll"
for name in A B NEW; do
  cp "${!name}/$build/NewKOF.BattleCore.dll" "$v/"
  dotnet "$v/BattleCore.Tests.dll" > "$OUT/$name.txt"
  cmp "$OUT/A.txt" "$OUT/$name.txt"
done
```

3. 图像确认在单独的渲染副本根目录执行。若准备了 Vulkan 环境，将图形命令中的 gl_compatibility 换成 forward_plus 并核对实际后端。

```bash
python3 -B tools/ContactRender/network.py "$GD" "$OUT/peers"
python3 -B tools/ContactRender/run.py "$GD" "$OUT/images" headless off on cold compare
xvfb-run -a -s '-screen 0 1280x720x24 -nolisten tcp' \
  python3 -B tools/ContactRender/run.py "$GD" "$OUT/images" gl_compatibility off on cold compare
for name in ContactGroupProbe ProjectileContactProbe TrainingContactProbe; do
  XDG_DATA_HOME="$OUT/$name" "$GD" --headless --path . --audio-driver Dummy \
    --quit-after 180 "res://tools/ContactGroup/$name.tscn"
done
```

4. 回到普通项目，按[菜单、运动和 AI 相关测试](AI_L8_RENDER.md#最小复跑)执行，将 `out` 设为全新合成目录。按[旧索引复验](AI_DATASET_INDEX.md#复验)准备 `first`、`swapped`、`mirror` 和旧版项目 `old`。保留 CLI 的新输出，不直接传库内参考文件。下面的 `credit` 取[原审计筛选](AI_L8_PRIORITY.md#复验方法)。要复现旧版失败，复制审计测试输出目录，仅替换 Core 为第二父等价 DLL，再用 `dotnet vstest BattleCore.Tests.dll --TestCaseFilter:FullyQualifiedName~PriorityRollbackTests`。

```bash
credit=$(sed -n "s/.*--filter '\\(FullyQualifiedName~ProjectileReflectClashTests.*\\)'/\\1/p" docs/AI_L8_PRIORITY.md | head -1)
test -n "$credit"
dotnet test tests/BattleCore.Tests -c Release -p:WithCreditAudit=true --filter "$credit" \
  --logger 'trx;LogFileName=credit.trx' --results-directory "$OUT"
p=tools/AiPolicies/bin/Release/net8.0/AiPolicies.dll
file=play/XDG_DATA_HOME/godot/app_userdata/NewKOF/match_replays/test.nkmr
checks=tools/AiPolicies/Recordings
python3 -B "$checks/check_priority.py" "$p" "$out"/off-to-on/{first,swapped,equal}/"$file" > "$OUT/priority.json"
python3 -B "$checks/check_render.py" "$p" "$out" > "$OUT/render.json"
python3 -B "$checks/check_recording.py" "$p" "$first" "$swapped" "$mirror" | diff -u docs/ai-recording-evaluation/contact.json -
python3 -B "$checks/check_dataset.py" "$p" "$first" "$swapped" "$mirror" --from-old "$GD" "$old" > "$OUT/dataset.json"
python3 -B tools/rollback_l9_recordings.py --credit "$OUT/credit.trx" --ui "$out" --build "$build" \
  --priority "$OUT/priority.json" --render "$OUT/render.json" --old-index "$OUT/dataset.json"
```

5. 历史轨迹使用独立的 L2 夹具和公开工程副本。最后一条 `cmp` 前需另核对生成文件的完整摘要与历史基准。

```bash
mkdir "$OUT/l2"
git archive 338caaad3128935817ea2b2597fe750ad1aa7d56 \
  core/BattleCore/Netplay/TerryDemo.cs core/BattleCore/State/BattleCheckpoint.cs | tar -xf - -C "$OUT/l2"
for project in tests/CombatReplay tests/CombatReplayN2 tests/MechanicsRollback tools/RosterReplay; do
  dotnet build "$project" -c Release -p:L2Root="$OUT/l2" -p:NuGetAudit=false
done
bin=bin/Release/net8.0
dotnet "tests/MechanicsRollback/$bin/BattleCore.Tests.dll"
for lane in off on; do
  dotnet "tests/CombatReplay/$bin/CombatReplay.dll" "$PWD" "$OUT/n-$lane.jsonl" "$lane"
  dotnet "tests/CombatReplayN2/$bin/CombatReplayN2.dll" "$PWD" "$PWD" "$OUT/n2-$lane.jsonl" "n2-$lane" "$OUT/n2-off.checkpoints"
done
cmp "$OUT/n-off.jsonl" "$OUT/n-on.jsonl"
cmp "$OUT/n2-off.jsonl" "$OUT/n2-on.jsonl"
dotnet "tools/RosterReplay/$bin/RosterReplay.dll" "$PWD" "$OUT/roster.bin"
echo "982f706d9bf3b9d25af237c2d30e73ae016d6ee6b2dd1c41e4dcf0b99a6eced0  $OUT/roster.bin" | sha256sum -c -
dotnet "tools/RosterReplay/$bin/RosterReplay.dll" "$PWD" "$OUT/roster-readback.bin" "$OUT/roster.bin"
cmp "$OUT/roster.bin" "$OUT/roster-readback.bin"
```

复算耗时时将 `samples` 设为表中对应场景的证据目录数组，明确区分并发与隔离批次。

```bash
python3 -B - "${samples[@]}" <<'PY'
import csv, math, sys
from pathlib import Path
values = []
for folder in map(Path, sys.argv[1:]):
    for seat in ("p1", "p2"):
        with (folder / seat / "ticks.csv").open() as f:
            values.extend(float(r["updateMs"]) for r in csv.DictReader(f))
values.sort()
print([values[math.ceil(len(values) * q / 100) - 1] for q in (50, 95, 99, 100)])
print(sum(x > 1000 / 60 for x in values), len(values))
PY
```
