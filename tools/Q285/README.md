# Q285：全角色静态导入与已认证来源路线的统一入口

在现有普通 combat 全角色导入入口增加显式
`--admitted-routes diagnose|compile`。没有此选项的历史路径、
fighter.json、binding.json 和普通覆盖口径保持不变。

## 一步生成静态缺口报告与已认证的独立运行包

```sh
PYTHONPATH=tools/MugenImporter python -m mugen_importer.combat \
  --archive "$AUTHORIZED_ZIP" --policy "$POLICY" --source-domain "$DOMAIN" \
  --fighter-id SourceProbe --visual-id source-probe \
  --output "$PRIVATE/new-import-output" \
  --admitted-routes compile --route-engine "$PINNED_ENGINE"
```

- diagnose 只识别原始 ZIP 精确身份及已实测的有限运行范围。
  对分开的 CNS/CMD、AIR 文件也能诊断静态覆盖，但不从状态
  编号或同名角色推断运行许可。
- compile 在同一次全角色静态导入中，将匹配的认证路线编译
  到独立 admitted-routes/profile 目录。使用临时组目录，
  所有匹配路线编译并核对通过之后才整体公布私有输出。
  如果没有认证路线、原始包变化、引擎不匹配或编译失败，
  返回非零退出码，保留普通静态报告，不产生假运行包。
- 该选项需要使用仓库之外的新输出目录；不更改正式角色清单。
  也可使用 Q283 的私有独立路由入口，此阶段增加自动选择：

```sh
PYTHONPATH=tools/MugenImporter python -m mugen_importer "$AUTHORIZED_ZIP" \
  "$PRIVATE/new-route-package" --admitted-route auto --engine "$PINNED_ENGINE"
```

只有精确匹配且唯一的已认证 profile 才自动选中；不根据文件名
或动作编号启用未验证角色。

import-report.json 新增 sourceRouteAudit，明确区分：

- staticCoverage：**本次提供的 policy/domain** 下的解析、
  生成、引用闭合与未闭合计数，原有 coreVerified、windowsVerified
  和具体 gaps 完全保留。
- runtime：独立真实运行证据、已认证 profile 数量、范围、
  编译状态、相对目录及已核对包身份。局部路线证明不会加到
  静态 state 计数，不会修改 wholeRoleCertified、formalRosterReady
  或生成未经验证的角色数据。

## 实测

授权 Terry ZIP 使用最小共享静态 policy/domain：258 个解析
状态、0 本配置下静态引用闭合、765 项显式诊断；**不代表此前
其他专用实测没有进展**。原有静态报告和 fighter/binding 与
没有新增选项时一致。独立 power-charge-chain 路线被自动识别、
编译，manifest SHA-256 为
`e69a8b010b3679de2fa34b95329ffb558fa060c7ddca3dced47c528320a48e38`，
并由 Q283 原始输入 Core 会话复用通过 10 组原版 1,510 帧、
172 次完整恢复、104 个拒绝、10 次完整归还。该包与 Q284 的
真实调度入口使用同一个固定证明。未声称全角色可玩。

仓库自带的公开合成来源（不是其他原版角色）：4 个解析、生成
与依赖闭合的 state，0 静态 gap，仍为 0 认证运行 profile。
将 synthetic state 改成和真实路线相同的 1550 也不会取得运行
许可。不提供原 ZIP 身份时同样不授予。假引擎失败时保留静态
诊断且不公布路由组；auto 独立编译与统一导入生成的八个包成员
逐字节相同。新增综合测试 4/4、旧路由编译测试 3/3、
whole_registry 17/17。未经验证的其他原始角色未获认证。

所有原始素材、生成包及原版观察日志只存放私有目录，不入库。

同一 Linux 稀疏检出范围的 Python 全量回归与 Q284 父基线按
失败标签对照：父基线 691 项，当前 695 项，两边均为
1 failure / 742 errors / 54 skipped，失败标签多重集合完全相同。
历史 Windows 路径断言与大量未检出仓库资源/配置缺项仍存在；
未声称全量绿色。此次四个新增综合测试全部通过。
