# 古力查力度 E3 编译中断复现

基线 `codex/r19-c-real-action` 的 [4b58c8f](https://github.com/zziyoo/KOFWingPH/commit/4b58c8fc3105006289fe743c54b32a7008195f52)。仅用授权 ZIP 和真实 DEF。这里提交原始批量回执与只读诊断，未改转换器。

## 复现

在仓库根目录使用 Python 3.11 以上版本，实测 Windows Python 3.14.10。将五包置于同一个本地目录，命令中的 `.` 可换为该目录。脚本只扫描这一层，按 SHA-256 选包，校验唯一 DEF。每次使用新的 `build/` 子目录，保留私有 manifest 和配置在本机。

```sh
python -B tools/R19E/five_case/prepare.py --archives . --work build/r19-five-case --reference-layout
python -B tools/R19E/batch_import_audit.py --manifest build/r19-five-case/standard.json --output build/r19-five-case/standard-receipt.json
python -B tools/R19E/batch_import_audit.py --manifest build/r19-five-case/ordered.json --output build/r19-five-case/ordered-receipt.json
python -B tools/R19E/five_case/reproduce.py --work build/r19-five-case
```

两个 manifest 均调用注册表整人入口。按各自绑定配合共享测试策略，只用于覆盖调查，排除手工招式、招式音效及特效映射。诊断域允许检查 S/C/A，循环观测上限 60，空原生终点表，`sourceObjects.schemaVersion=2`。唯一的域变量是第二次指定 `routeModel=E3`。E3 自身仍受接地姿态限制。没有提供角色 JSON、源外常量或控制器替身。

`--reference-layout` 用于复现本页两份回执，沿用 [单包脚本 L151–157](../../tools/R19E/compare_whole_coverage.py#L151-L157) 的嵌套策略层级。[主审计](README.md) 改按实际消费方的顶层字段组织共享策略，重新测得同一异常。

| 同一 Krizalid | 普通 [回执](standard-receipt.json) | E3 [回执](ordered-receipt.json) |
| --- | --- | --- |
| ZIP、DEF、policy SHA-256 | 完整值见回执 | 三项逐一相同 |
| 编译阶段 | compiled / incomplete | compile-error / compilation |
| 根状态、对象状态、对象图 | 142、8、6 | null、null、null |
| 五包 compiled / unmeasured | 5 / 0 | 4 / 1 |

两个输入都缺 DEF 的 `stcommon` 成员。E3 在执行 `apply_archive_gaps` **之前**中断。编译异常不计为零覆盖，也不能把普通回执数值填入 E3。批量入口按设计隐藏异常文本并保留空计数，见 [batch_import_audit.py](../../tools/R19E/batch_import_audit.py#L128-L149)。

## 异常链与测量

[reproduce.py](../../tools/R19E/five_case/reproduce.py) 对照批量回执验证指纹，直接调用同一个编译函数，仅在异常栈读取计数。实测该帧 `rootStates=142`、`generated=0`、`unknownGlobals=83`、`neutralRouteErrors={"literal-cmd":1}`、`unclosedContainsNone=true`、`blockedElementTypes={"NoneType":1,"int":142}`。这些是中断现场数据，不作为成功编译的计数。

1. [ordered_routes.py L177–213](../../tools/MugenImporter/mugen_importer/ordered_routes.py#L177-L213) 对中立入口使用空前驱。字面 CMD 无法编译时，`bad.update((n,s))` 同时收集目标和前驱。这次逐位点匹配到 1 条，未匹配到竞争类中立错误。另一路 [L235–239](../../tools/MugenImporter/mugen_importer/ordered_routes.py#L235-L239) 也会收集前驱，仅属静态观察。
2. [whole_registry.py L398–408](../../tools/MugenImporter/mugen_importer/whole_registry.py#L398-L408) 接收 `unclosed`。[L655–660](../../tools/MugenImporter/mugen_importer/whole_registry.py#L655-L660) 在有对象域时合并集合，在有全局缺口时执行 `sorted(blocked)`，第 657 行混排触发 `TypeError`。这会丢失该角色整行测量。
3. 建议维护者分开保存“中立入口无前驱”和可索引的源状态集合，继续保留真实 CMD 诊断、全局阻断与缺文件门禁。验收应检查五行均能返回回执、Krizalid 仍显示缺依赖、未凭空增加链接。此处没有应用修复。

两份回执均为原工具输出，包含本机 manifest 的摘要，未提交 manifest 本身。目录不同会改变该摘要。编译器指纹取工作树原始字节，换行格式或平台排序会影响该值。
