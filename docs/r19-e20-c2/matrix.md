# E20 与 A + C2 五包矩阵

同机使用 Python 3.11.9，分别从精确基线 `4e3d684e58e17c00830f6599ea54c7892ab9f1e8` 和集成工作树运行各自的编译器。每版实测 14 行，缺输入 0 行，编译错误 0 行，编译状态 `incomplete` 14 行。完整自动链接、整角运行时验证、发布验收均为 0。这里仅执行编译与覆盖率统计。

两次准备均核对了 5 份 ZIP 和 DEF 的 SHA-256。Terry98 的 41 个文件通过 CRC 检查，其余四包的 R17 清单逐文件核对名称、字节数和 SHA-256。按下表首次出现的顺序，四包分别有 45、43、61、41 个文件。KyoOrochiType 源状态 0 的定义数为 0，按原有登记规则只测标准与有序两行。

## 每行缺口

后三列依次为 `explicitlyUnsupported`、`globalControllers`、`objectDependencies`，两版逐项相等。

| 模式 | 角色 | 基线 | 集成 | 显式不支持 | 全局控制器 | 对象依赖 |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| standard | Terry98 | 1084 | 1084 | 612 | 440 | 32 |
| standard | CloneZero2000 | 451 | 451 | 184 | 248 | 19 |
| standard | KyoOrochiType | 379 | 379 | 219 | 157 | 3 |
| standard | Rugal2002 | 861 | 861 | 303 | 502 | 56 |
| standard | Krizalid | 334 | 334 | 248 | 77 | 9 |
| ordered | Terry98 | 1455 | 1455 | 941 | 476 | 38 |
| ordered | CloneZero2000 | 671 | 671 | 295 | 357 | 19 |
| ordered | KyoOrochiType | 535 | 535 | 323 | 209 | 3 |
| ordered | Rugal2002 | 1238 | 1238 | 506 | 676 | 56 |
| ordered | Krizalid | 594 | 594 | 411 | 174 | 9 |
| neutral | Terry98 | 1082 | 1082 | 612 | 438 | 32 |
| neutral | CloneZero2000 | 451 | 451 | 184 | 248 | 19 |
| neutral | Rugal2002 | 861 | 861 | 303 | 502 | 56 |
| neutral | Krizalid | 334 | 334 | 248 | 77 | 9 |

| 模式 | 行数 | 缺口 | 显式不支持 | 全局控制器 | 对象依赖 |
| --- | ---: | ---: | ---: | ---: | ---: |
| standard | 5 | 3109 | 1566 | 1424 | 119 |
| ordered | 5 | 4493 | 2476 | 1892 | 125 |
| neutral | 4 | 2728 | 1347 | 1265 | 116 |

## 可比摘要

本次两版相同模式的私有清单指纹一致，只有 `compilerSha256` 不同。与仓内 `docs/r19-e20-five-case` 和 `docs/r19-explicit-animation-restart` 的已发布收据对照时，去掉仅有的两个环境相关顶层字段 `manifestSha256`、`compilerSha256`。其余内容逐项相等，含全部案例字段、逐层统计、各阶段状态数和汇总。按 `json.dumps(receipt, sort_keys=True, separators=(",", ":")).encode("utf8")` 计算 SHA-256。

| 模式 | 两版与已发布收据共用的 SHA-256 |
| --- | --- |
| standard | `6fcfac8cfc9f13eca4b4ec7d4dc088b5ea2e260af6becf8ec693aa7c3857acf9` |
| ordered | `6fd3e5a6b85e455542c7fd11d2a1068d40a5a97d04fac8d713a2c52b4ac9a0cd` |
| neutral | `a2349e0dd1ab4a2079eaa60f0782d4cbbf70224d106e2fdec39c81ba458a9bd2` |

Windows 工作树的编译器指纹为基线 `12094c249ff0046b83b180ef801f847b7545969f5c2f0994ba65c44d8a7a5100`、集成 `5bd2a1599a10684a10639461532e45665e79ebf697ad761bed17ddd4ec74e7fc`。

## 复跑

在两份 D 盘独立工作树分别执行下列等价命令。`$ZipDir` 指向仅含已授权五包的本地目录。保留准备器的默认策略布局，生成的私有清单和原始输出只留在本地。此次运行从本地下载目录按文件大小预选这五个 ZIP，再由固定准备器逐一按哈希确认。准备器和输入配置副本放在各自独立的临时目录中，编译器从对应工作树加载。

```powershell
New-Item -ItemType Directory build/matrix/prep | Out-Null
python -B -c "from pathlib import Path; import subprocess; Path('build/matrix/prep/prepare.py').write_bytes(subprocess.check_output(['git','show','2c7fe75091d15c65c2b991f2fad07c35586ed7b7:tools/R19E/five_case/prepare.py']))"
python -B build/matrix/prep/prepare.py --archives $ZipDir --work build/matrix/private
foreach ($mode in 'standard', 'ordered', 'neutral') {
    python -B tools/R19E/batch_import_audit.py --manifest "build/matrix/private/$mode.json" --output "build/matrix/$mode-receipt.json"
}
```
