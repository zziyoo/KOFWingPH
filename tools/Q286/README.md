# Q286：来源战斗会话的已认证快照快路径

在 Q284 的隔离 BattleSimulation/BattleSession 上，避免对同一个
可信宿主刚刚生成的不可变回执每帧重复完整重演。回执认证仅使用
弱引用对象身份，不用值相等或调用者提供的哈希当作许可：

- BattleSimulation 的认证表属于单个包/可信根/席位的宿主。
  只登记此宿主创建、成功推进或完整校验恢复的 BattleState；
  每次 Step 仍在临时会话计算。未知状态（包括 with-copy）
  首先检查全部普通 carrier 投影，再从可信根完整重演。
- SourceAdmittedRouteProgram 的内部 Resume 还核对同一不可变
  根与已登记回执的精确对象身份；公共 Restore 始终从根
  执行原始输入历史。由本程序生成的确切快照才登记。
- SourceOwnedWakeProgram 仅接受由自身生成的确切借态回执
  与原有可信入口上的快路径；不同入口、反序列化或复制的
  回执走完整重演与比较，之后登记计算出的新回执。
- 认证表中的 key 是弱引用；value 不持有 key，且没有缓存
  可变运行会话。重复或并发调用同一旧状态不会消费原状态。
  普通对战/旧快照逻辑不增加任何新的认证要求。

## 同机实测（仅该已认证的固定路线）

先在 Q285 父基线内使用完全相同的 PerformanceCheck，
再在 Q286 运行。两者均先完整预热一个真实距阵场景，随后测
十个真实镜像物理场景的 BattleSimulation.Step，逐帧 checkpoint
SHA-256 在计时之外生成；独立 checkpoint 恢复也单独计时。
不包含 Godot 绘制、实体设备、真实联网或完整角色。

| Step (1,510 帧/组) | 中位 ms | p95 ms | p99 ms | 最大 ms | 超过 16.667ms |
|---|---:|---:|---:|---:|---:|
| Q285 父基线 | 3.6961 | 50.8008 | 75.5357 | 140.5407 | 488 |
| Q286 新鲜真实输入 | 0.0616 | 0.2242 | 0.5097 | 17.2992 | 1 |
| Q286 冻结物理输入 | 0.0717 | 0.2949 | 0.9957 | 30.2730 | 1 |

单独的冷 checkpoint 恢复每组 104 次：父基线 p95 62.0565ms，
Q286 新鲜 p95 6.8084ms、冻结 p95 11.2789ms；最大分别为
80.9987ms、50.2090ms、21.2730ms。冷恢复仍然完整重演，
不能将它视为普通每帧推进成本。

两个优化矩阵共 3,020 个连续 checkpoint SHA-256 与父基线
逐帧相同；2/3,020 个普通步进仍超过 60Hz 的单帧预算，
所以不能宣称严格全程 16.667ms 或正式游戏性能达标。

## 复跑

同 Q284 从授权私有 ZIP 生成 route-package 和 native 日志，新
基准可用以下命令。若需生成同机父基线，先将本目录中的
PerformanceCheck 项目复制到父基线工作树再编译运行：

```sh
dotnet run -c Release --project tools/Q286/PerformanceCheck -- \
  "$PRIVATE/route-package" "$PRIVATE/optimized.csv" "$PRIVATE"/gap-*/native.log
dotnet run -c Release --project tools/Q286/AuthenticationCheck -- \
  "$PRIVATE/route-package" "$PRIVATE"/gap-*/native.log
```

直接认证专项十组真实路线：142 次热路径/复制/冷恢复/独立宿主
比较，160 次并发重复，808 个错误或跨归属回执拒绝。旧 Q284
两组共 3,020 帧、304 次 checkpoint 重演、484 个错误拒绝、
40 次纯重复推进、20 次归还通过。Q283 原始输入 1,510 帧、
172 次恢复、104 个拒绝通过；Q278 独立借态及起身 1,016 帧、
230 个错误拒绝通过。普通默认及 120 帧中立旧快照 SHA-256
仍为原 Q284 的 6FA73C41F1973FDEFEDAC6AAC96A2EAEFDFF30E3265D51F244DD2D2E895FE231
和 948A5997728D54CB362A0017FCC67F38EA2AA789487E553D2AAF3E0E173D3B3D。

全量 Core 未再运行。真实其他角色源包当前不可访问，此阶段仅
为已证明的来源执行路径和通用认证机制，不声称整角色或正式
通用导入已完成。原始 ZIP、生成物、CSV 与原版输入仍不入库。
