# Q283：来源路由包编译与 Core 原始输入会话

本阶段把 Q280–Q282 的分散编译产物和 Q278 的借态归还，
接到同一个可复用的私有路由包入口和 Core 无界面会话。
普通图片/战斗导入器原入口不变。该路由包不是整角色安装包，
也不会在正式选人界面启用人物。

## 使用

```sh
cd tools/MugenImporter
python -m mugen_importer "$AUTHORIZED_ZIP" "$PRIVATE/new-route-package" \
  --admitted-route power-charge-chain --engine "$PINNED_ENGINE"
```

新目录必须在仓库外，拒绝覆盖旧文件。源 ZIP、引擎和七个
生成产品逐个进行认证；从原版编译，不能传入手填动作 JSON。
源包注册表目前只有已实测的一个来源路由，其他角色/改版档
不能凭相同 state ID 获得运行许可。普通导入的资源/控制器
审计仍可用，不可把这些缺项说成已支持。

Core 无界面调用入口：

- SourceAdmittedRouteProgram.Load(packageDirectory)：验证固定清单
  和所有成员，一次加载已认证的碰撞、输入、动作和起身程序。
- Start(trustedEntry)：接受宿主可信的根入口坐标/朝向/站立时钟、
  根物理输入前缀、控制/活体/资格及模式事实。
- Session.Step(attackerRaw, receiverRaw)：只接受真实的原始输入位，
  前缀建立后不再接收调用方指定的命中事件、状态、动画、坐标、
  速度或借态入口。内部完成检测、推挤、地空受击、借态和归还。
- Session.Snapshot / Restore(trustedEntry, snapshot)：绑定包和根
  的身份，从根按完整物理输入历史重演再比较快照；不信任调用方
  填写的中间状态。归还结束后不再接收额外步进。
  固定受限路径：攻击者 mode2、接收者 mode0、接收者无主动输入，
  非 MAX、无额外 Helper 暂停、普通变量以及借态后双方中立。
  这不是正式 Godot/对战主机接入，也不是全角色、AI、任意场地、
  连机、伤害/气量支付、完整特效的完成证明。

## 核验

生成清单 SHA-256：
`e69a8b010b3679de2fa34b95329ffb558fa060c7ddca3dced47c528320a48e38`。
重复编译所有成员逐字节一致。

```sh
# 在仓库根目录执行
dotnet run -c Release --project tools/Q283/SessionCheck -- \
  "$PRIVATE/new-route-package" "$PRIVATE"/gap-*/native.log
# 使用冻结原始输入复跑日志和第二次编译生成的包，再重复一次。
```

每组十条原版完整路径：1,510 帧（494 前缀 + 1,016 借态至
保护结束），172 次确定性快照完整重演，104 个包加载/输入/
回执错误拒绝，10 次中立归还。新鲜与冻结双矩阵共 3,020 帧、
344 次完整快照重演、208 次拒绝、20 次中立归还；5,206 个
原版 Q80 行逐一相同。Q282 历史专项同样通过。CLI 的未知
ZIP/路由、错误引擎、已存在目录及仓库内输出拒绝。
所有授权原始素材、生成路由包和原生记录仍只留在私有目录。

现有 Python 导入器全量测试也在相同的 Linux 稀疏检出（已经
补齐 tests/fixtures）上与 Q282 基线比对：基线 688 项、当前
691 项，3 项新测试通过；两边都为 1 failure / 742 errors /
54 skipped，失败测试项逐一一致。旧 Windows 路径断言和
未检出的其它仓库素材、配置等缺项仍在，不能宣称全量测试
为绿。BattleCore 全量测试没有在本阶段运行。
