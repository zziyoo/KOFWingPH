# L9 终局与飞行道具确认录像

**结论**　同一局可以验证出生抵消、优先权消耗、反射改主、重发、有限消散和 KO。L9 能在可靠原件暂扣时核验最后两帧，封局仍须等可靠原件。20 份历史 NKMR 摘要不变。联合提交在自动合并树之外只改测试、工具和本文。没有增加支付策略、游戏开关、AI 权重或线上协议。

## 来源与交集

| 用途 | Git 对象 | 树内文件数 |
| --- | --- | ---: |
| 唯一共同祖先 | `33662470f906e2d8c119e13955ca7cf54460f60c` | 4,785 |
| 第一父，飞行道具与支付鉴证 | `7339ca99b0a69030741a6788a016e69ddfed0b0e` | 4,820 |
| 第二父，L9、渲染、AI | `e7a2b939b72db90baf17db30b48c0e8e1b460a46` | 5,030 |
| Git 三方合并原树 | `8e7b05d1c539a57a899b08a3340decd883533bab` | 5,065 |

相对共同祖先分别改变 63、272 条路径。仅下列两处重叠，均由 Git 自动合并，索引无未合并条目。

- [MugenSpriteVisual](../scripts/MugenSpriteVisual.cs) 保留消散动画完整性、时长及非循环检查，同时保留第二父的图集页复用与剪影标记。合并 blob 为 `47ca23361485011547d9d9c88c53887a3effad5e`。
- [BattleScene.Network](../scripts/Netplay/BattleScene.Network.cs) 保留独立见证对消散数据的逐项比较，也保留切到预测姿态前清除运动模糊的处理。合并 blob 为 `ccd52699b4f7af7d257b86b8d69e63c76f6752bc`。

从两父分别在独立索引应用另一侧相对共同祖先的完整补丁，两个方向的结果、`git merge-tree --write-tree` 与初次 `git write-tree` 完全相同。逐条校验非重叠路径的文件模式和对象。用索引导出隔离项目，Debug 构建前后按 Git blob 校验 5,065 个文件。`core` 子树 `02689022c7ae1e33b89e3b7c40c1bd57f1cc231b` 相对第一父仅继承 `DuelChannels.cs` 与 `DuelVerification.cs` 的 L9 改动。状态、导入器、录像时间线沿用第一父，数据、工程配置、AiPolicies 和 AiExchange 与第二父一致。

## 一局内的两种波

[混合测试](../tests/BattleCore.Tests/RollbackContactTests.ProjectileJoint.cs) 从公开 P1 合成源经真实通用 CLI 生成单击波，保留显式 301、302、303 及零防御距离。只在临时角色数据里拼入已有的作者侧强弱波及反射动作。有限消散波继续不可反射。作者侧波按现有 SameId 规则观察改主。单独的 `ikemenP1Active` 测试仍限定为已审核的单动作源，未把混合招式数据当成该导入分支的有效输入。

每个方向两局，左右起点 −30、30，生命 35。wire 3、snapshot 2、D2/W8、60 Hz，NKMR v1。每局逻辑帧 F0 至 F127。

| 逻辑帧 | 核验 |
| --- | --- |
| F2、F7 | 双方输入发射指令，F7 两枚波同时生成，出生即抵消，权威场上无实体，两份消散提示。迟到输入先让强波一侧预测 F9 命中，时钟到 10 时回滚 8 帧撤销。 |
| F26 | 第二种波以 3 对 1 相撞，胜者剩 2 点。 |
| F29、F30 | 另一席输入反射指令，F30 改主。时钟到 37 时再回滚 8 帧，保留实体编号、原始定义和剩余点数，改归属，倍率为 1.5。 |
| F37 | 双方再次尝试发射，只有原发射方成功。新实体 5 抵消返回波，余 2 点，没有继承反射倍率。 |
| F117、F118 | 有限波只命中一次，扣 35，KO 一次。下一拍实体 6 的命中消散进入表现时钟。 |

两席每局合计 3 次回滚、24 步重演。逐确认帧对照直接执行的输入、事件、碰撞、快照、计分、哈希及消散，再将两个端点的 NKMR 各自落盘、读取、重播、相互逐字节比较。重复观察同一帧不会推进消散时钟。任何显示中的消散编号都不在该帧有效实体内。F7 仅移除消散数据，录像见证摘要就不同。`PRM1` 只写入带消散的本地见证，未加入战斗哈希或网络包。

| 强波席位 | 两局各自末帧哈希 | 10,430 字节 NKMR 的 SHA-256 |
| --- | --- | --- |
| P1 | `076E2AD1027CE859` | `DFF7C2D1EC84BD5E092E0B948731AAA02BC309722CA3E719C9CE38C9A15CD854` |
| P2 | `5B9DA778C1032BAE` | `752BE595DB68F9F30C0FE3795CCFFB1B77766F4430A371C73C937CCB09021D45` |

每份 256 个确认帧、30 个事件、6 次消散、18 个姿态样本。预测命中撤销和整窗回滚由可控输入时钟证明。录像自身不携带网络历史。

## 两层终局故障

首次联合筛选 1,091 通过、2 失败。强波 `points` 的 20 帧 KO 局两席都在核验进度的旧断言失败，预期 F17，实际 F19。定位到两父之间的语义差异后，只改[旧场景断言](../tests/BattleCore.Tests/RollbackContactTests.Removal.cs)及[共用测试判断](../tests/BattleCore.Tests/RollbackContactTests.cs)。在控制时钟 25 的 Repair 前严格要求核验到 F17、可靠到 F1。26 已发出双向短批请求，27 补齐 F18、F19，40 仍只有 F1 可靠。每局两端请求数 2 → 4，副本数 32 → 36。每端仍只入账 20 帧，到齐原件才能封局。非终局整批断言保留。

[故障测试](../tests/BattleCore.Tests/RollbackContactTests.ProjectileTerminal.cs) 另取两种强波方向各第一局输入，分别用新会话执行成功、错副本、错原件三组。实际编码和解码，使用可控时钟。未结束时 14 帧缺口不请求。确认结束后等待 100 ms 才请求 15 帧，前 14 份倒序并重复交付，末帧副本丢两次，第 3 次仍需等可靠原件。正常组也覆盖已发送 Seal 的一方继续只读答复。错误组阻止双方发送成功 Seal。此层的封局摘要仅供测试。

[双进程启动器](../tools/GodotUiAcceptance/projectile_peers.py) 在临时工程编译[测试节点](../tools/GodotUiAcceptance/ProjectilePeers.cs)。使用真实 FriendLink、ENet、DuelChannels、MatchSession 和 RoomManifest.Barrier。每端只从合成录像取得本地输入，远端输入经 127.0.0.1 交付。另一路用原录像核验确认流。测试节点按正式的封局条件工作，使用合成配置摘要，未通过正式选人、房间 UI 或产品名单注册。

最终脚本从新工程完整执行 5 场。两种方向各直连一场、双向暂扣 R1 F127 可靠原件一场，另对 P1 强波暂扣并丢两向全部末帧副本一场。6 次实际释放在 950.12 至 955.78 ms，均观察到释放后的 ACK。保留副本时四端依次请求、收到副本、完成提前核验、收到原件、发 Seal、收 Seal。丢副本场每向丢 3 份，均未提前核验。五场共 10 个进程、2,560 次确认、300 个事件、60 次消散、180 个姿态样本。本轮合计 67 步重演，实际调度会影响步数。每份录像与对应基准逐字节相同。各方向确认序列的 SHA-256 如下。

| 强波席位 | 连续检查点 | 事件数组 |
| --- | --- | --- |
| P1 | `368B4EB113D775332C3DE0EC38413B2F245C0EDB9BD2B8E1BA6DB4D0E1746D9C` | `E57BC642B9212628F6B7B0477AB1DA85BCFC4A1D3D7B06DA243FA28E94F2AF96` |
| P2 | `7985E4F7373AB6D6816454324D669265673512F89575BBCF13FDBFC6383392CD` | `A4FCD0B810097146EFFA5CD7C78068307D2A4DBF54C1E9A4E7273DADBE350F6D` |

## 兼容与反例

- 联合 Release 筛选 1,093/1,093。第一父的 1,078 项保留，增加 13 个 L9 终局用例和 2 个混合用例。8 个旧消散回滚用例单独复跑全过。[联合门禁](../tools/rollback_projectile_l9_gate.py) 固定第一父 30 条测试输出，严格比对 20 份 NKMR 摘要。仅允许上述两个 `points` 用例的四行传输计数精确变化。保持原 L8 门禁原样，单独用本门禁比较跨 L9 的结果。改新场帧数、少报副本、恢复旧批次、篡改旧或新录像摘要的 5 个本地反测都拒绝。旧矩阵 104,824 次检查、5,184 个事件、3,762 批、11,968 步重演一致。
- 四份 `NumProj` / `NumProjID` 双席录像各 106 帧、36 个事件。每局 F7 至 F18 连续出生抵消共 12 次。F40 命中，F41 旧 25 消散且新 26 存活。消散不占有效计数、不重复支付。移动、上限、一般 Helper 和动态参数仍受原审核边界限制。
- 三份独立编译的两父与联合 Core 使用同一 [LegacyVectors](../tools/RollbackTerminal/LegacyVectors.cs)。17 个无扩展状态哈希、34 份检查点、4 个 Hello 逐字节相同，完整输出 SHA-256 `5b0ae26e659229238f9cbb8166ae8f7ac2812b4665b97d7f7f7bf3bc122c8dfd`。`PRJ1` 只在已有非默认反射元数据下写入。
- 历史 N、N2 两路和 N2 附件与此前 `d067826` 留存逐字节一致。N 两路同为 `90848509c9ad025e86f1398b612bf0a824d637009c6dac5239bf3ef3862625b5`，N2 两路同为 `4af9fe3433b6e8bb8bae7dd8f0dbe6a5ea56820c4e1ed519a475e6cb2333c538`，检查点 `17e4c04b52091bd3233826325c014b36a6973e0f9d6af329003d327e74d9ae6e`，姿态 `7706fabd811b8ec5c5bedda54deb7ae019efb4dc5b81b9544a3934ffa5a22e06`。
- [支付鉴证](r17/PROJECTILE_PAYMENT_CLOCK.md) 在固定 98 文件清单、Go 1.27.0 和公开合成角色上重跑 69 组、138 次。输出与第一父逐字节一致，SHA-256 `ce8358dd884e1c7cc2b1230109bc330ac5414448b6c5e6508b22e56085a050b9`。发射源与 F0 至 F9 观测相同，仅改变受方公共状态 5000 退出时机，F10 生命分别为 1,000 和 960，双方能量同为 50 和 12。Core 保留接触当拍结算，严拒未知延付策略。计数原生矩阵沿用第一父证据，本轮另跑 Core、导入和 Godot 对照。

## 表现和离线读取

Godot 4.7.2 Mono、.NET SDK 8.0.428、Linux x64。所有新夹具为仓库公开合成材料。下列场景分开运行。

- 无头 Boot 经 `import_duel.py` 33 场、`owner_count_duel.py` 22 场和 `removal_duel.py` 12 场通过。后两项分别覆盖 1,584 份槽快照及 104 次消散首拍、35 次消散表现采样及 3 个缺失或不合法绑定。输出 SHA-256 依次为 `d7340ea80ba79cdcef7cf691b27d9bcf4fe8516a5a0943b1fcc520bea9de070b`、`ed40eb2275790276f47620990c9f0fd502d3f7fb5be360f7c22f3ce485a7ca11`、`8b2fc26d96217be40795c83f5c6d2e296624f8c287b97c5ce8c3d7903cb60c00`。
- 进程内 `BattleScene.CommitNetworkFrame` 双方向共 176 次确认、48 步重演、36 次姿态采样。覆盖战斗哈希相同但缺少消散见证的拒绝。真实本地菜单用临时角色各录 240 帧、各播 480 帧，覆盖暂停、单步、重播、换局和时长改变拒绝。文件摘要 `3fe9b0da3d53fc8073f5587c2f9d153e45afba554393b055f47bd383176decbb`、`0c8d8516aa93e545d6c57316a77f5c0b4d52ca55302792e0fcff46cbabb237bf`。
- [软件光栅](../tests/ProjectileInteractions/removal_pixels.py) 用隔离 X11、Mesa 25.0.7 llvmpipe、OpenGL Compatibility、Pillow 13.0 跑 6 场、66 张 1280×720 截图。重复命中图像相同。仅去掉临时 301 绑定，11 帧中仅状态 30 至 32 各差 4 像素，192 行战斗及提交记录逐字相同。脚本输出 SHA-256 `4e984899bb6bf77daf41912c2c557832d6166de72593dad3a37dcf1ca87a0398`。另在临时双席重发实验中对照 4 场、68 帧，旧消散与新实体同屏时每席的 214 行记录仍相同。附加实验未纳入六场脚本。
- AiPolicies 111/111，AiExchange 5/5。还原原测试源码并加入联合用例后，`WithCreditAudit=true` 通过 8/8，含历史三档各自的正常与末帧重试版本及两份混合场。历史同一配置对应的录像、索引与事件数不随重试改变，混合摘要与普通构建一致。独立临时副本在原 `PriorityRollbackTests` 已核对 SHA-256 的位置另存三份公开录像，`check_priority.py` 读出 6,456 个席位步、2 组、9 次拒绝，汇总与库内历史记录逐字节一致，SHA-256 `47c606bbb3351c9ee14bbb81198b311882d12ba132de666d0b3d09096feec290`。
- [白名单门禁](../tests/ProjectileInteractions/check_l9_recordings.py) 先用公开 3/1 正例核对 2,152 个测试席位步，14 项默认权重为零。新混合录像与其使用相同角色名、场景和局数，但配置摘要不同。直接读取 2 次、与正例两种顺序混排 4 次均拒绝，未输出部分索引。拒绝前后正例读取和索引逐字节一致。没有扩大严格白名单，没有训练或生成模型。

## 复跑

在具备完整 Git 历史的联合提交目录执行。使用两个干净源码目录和新的临时输出，不指向个人录像。`GAME` 为同源已完成 Godot 导入及 Debug 构建的隔离项目，`GODOT` 为 4.7.2 Mono 可执行文件。需要本地 NuGet 缓存中有对应 SDK。下列命令不改当前索引。普通构建和带审计构建分开运行。

```bash
set -euo pipefail
out=$(mktemp -d)
p=7339ca99b0a69030741a6788a016e69ddfed0b0e
l=e7a2b939b72db90baf17db30b48c0e8e1b460a46
m=$(git merge-base --all "$p" "$l")
test "$m" = 33662470f906e2d8c119e13955ca7cf54460f60c
test "$(git log -1 --format=%P)" = "$p $l"
u=$(git merge-tree --write-tree "$p" "$l")
test "$u" = 8e7b05d1c539a57a899b08a3340decd883533bab
comm -12 <(git diff --name-only "$m" "$p" | sort) <(git diff --name-only "$m" "$l" | sort)
for pair in "$p $l" "$l $p"
do
  (
    set -- $pair
    export GIT_INDEX_FILE="$out/$1.index"
    git read-tree "$1"
    git diff --binary --full-index --no-renames "$m" "$2" |
      git apply --cached --3way --whitespace=nowarn
    test "$(git write-tree)" = "$u"
  )
done
git diff --stat "$u" HEAD
git diff --exit-code "$u" HEAD -- core scripts data assets project.godot NewKOF.csproj tools/MugenImporter tools/AiPolicies tools/AiExchange

mkdir "$out/base" "$out/exports"
git archive "$p" | tar xf - -C "$out/base"
cases=$(sed -n "s/^cases='\\(.*\\)'/\\1/p" docs/r17/PROJECTILE_OWNER_ACTIVE.md)
test -n "$cases"
export NEWKOF_ROLLBACK_TRACE=1
dotnet test "$out/base/tests/BattleCore.Tests" -c Release --filter "$cases" \
  --logger 'trx;LogFileName=base.trx' --results-directory "$out"
NEWKOF_PROJECTILE_L9_EXPORT="$out/exports" \
  dotnet test tests/BattleCore.Tests -c Release --filter "$cases" \
  --logger 'trx;LogFileName=joint.trx' --results-directory "$out"
python3 -B tools/rollback_projectile_l9_gate.py "$out/base.trx" "$out/joint.trx"
python3 -B tools/GodotUiAcceptance/projectile_peers.py "$GODOT" "$out/exports" "$out/peers"
python3 -B tools/GodotUiAcceptance/removal_loopback.py --binary "$GODOT" --project "$GAME"
python3 -B tools/GodotUiAcceptance/removal_match_ui.py --godot "$GODOT" --project "$GAME" --out "$out/menu"
for name in import_duel owner_count_duel removal_duel
do
  python3 -B "tests/ProjectileInteractions/$name.py" --binary "$GODOT" --project "$GAME"
done
# 在隔离的 Linux X11 本地显示上运行，X Server 禁用 TCP
python3 -B tests/ProjectileInteractions/removal_pixels.py --binary "$GODOT" --project "$GAME"
```

按[公开优先权菜单](AI_L8_RENDER.md#最小复跑)得到 `off-to-on/first` 下 SHA-256 为 `B0CCAB1E1462A69AFC38A654C0FA8E2EF36C9825288D65F77EAEBD1B4247C722` 的 `test.nkmr`。将 `FIRST` 指向这一份公开正例。只需该单档即可重跑混合拒绝。

```bash
dotnet test tests/BattleCore.Tests -c Release -p:WithCreditAudit=true \
  --filter 'FullyQualifiedName~.PriorityRollbackTests|FullyQualifiedName~ConfirmedEndingAndReturn'
python3 -B tests/ProjectileInteractions/check_l9_recordings.py \
  tools/AiPolicies/bin/Release/net8.0/AiPolicies.dll \
  --first "$FIRST" --mixed "$out/exports" --sha256 \
  DFF7C2D1EC84BD5E092E0B948731AAA02BC309722CA3E719C9CE38C9A15CD854 \
  752BE595DB68F9F30C0FE3795CCFFB1B77766F4430A371C73C937CCB09021D45
```

跨程序集按[第二父的 LegacyVectors 步骤](ROLLBACK_L9_RENDER_AI.md)分别用两父及当前版 Core。历史回放按[N、N2 命令](r17/PROJECTILE_REFLECT_CLASH.md)，`L2ROOT` 需同时有 `338caaad3128935817ea2b2597fe750ad1aa7d56` 的 `core/BattleCore/Netplay/TerryDemo.cs` 与 `core/BattleCore/State/BattleCheckpoint.cs`。原生复跑按[支付鉴证命令](r17/PROJECTILE_PAYMENT_CLOCK.md)，公共构建工具取 `3b48549f6352baf0e5c296e24c96aa5cc42cbd2c`，只在隔离环境使用。

## 未验证范围

**16.67 ms 帧时门槛未通过。** [第二父的隔离普通零附加延迟场](ROLLBACK_L9_RENDER_AI.md)已有 110/4,589 次更新超限。本轮未重新测量整机帧时，固定 60 Hz 逻辑不能证明每次更新在预算内完成。未做实际硬件、跨机或广域网、正式房间 UI、全名单、完整 Core 或全渲染后端验收。未访问私有角色包、放开原生槽饱和、多击、动态参数或未证实的受方语义。未更改正式人物、名单、发行包或网络默认设置。
