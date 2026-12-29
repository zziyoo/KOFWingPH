# 只读的 Ikemen GO 公开参考探针

产品父提交为 `88e395d915fc84cfb3b6c8b3f3631add59525878`。新工具只接受固定的[官方引擎提交](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0)和自带的空白角色。**Q74 的历史摘要完全可复现，无需换 PIN。** 本工具没有原包参数，不导入或调用历史采集器，不改动引擎工作树和产品代码。

## 98 个文件为何出现两种摘要

[Q74](../Q74/native/check.py)将每个相对路径按字符串排序，每行写入原始文件的 SHA-256、两个空格、正斜杠路径及 LF，再对完整 UTF-8 清单取 SHA-256。共 2 个 Go 模块文件、55 个 Go 文件、3 个 INI、13 个 GLSL、12 个 SPV 和 13 个公共数据文件。

| 输入 | 清单 SHA-256 |
|---|---|
| 原始 Git blob，符合历史 PIN | `a4ed2ebff78a307f5a332e70e27aa45a73494499920ec4007f97838eedcc05bb` |
| 本次 Linux 干净工作树 | `6c8a3a28a73f1b2fc3c936e6c830cb4540df8ba1716b71b4de92da38a8753ffa` |

逐个比较后仅 `data/common.cmd` 有差异。上游 [.gitattributes 第 5 行](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/.gitattributes#L5)指定 `*.cmd text eol=crlf`。即使 `core.autocrlf=false`，检出时仍将全部 151 个 LF 转为 CRLF。该文件的 Git blob ID 为 `935d16a7c14b505a1832f9ed7f7daa4bf1cae45f`。

| common.cmd | 字节 | SHA-256 |
|---|---:|---|
| Git 对象 | 2,359 | `69ff9e05bdcca58a625d5438b11e7c51ba57a7bc57b62272337d554a4020d6f1` |
| 工作树，本次 `git archive` 也输出此版本 | 2,510 | `8a8f7700016d2ab50cfe1eba424f197ac961f068db1a16e424f767e9beed1a96` |

[manifest.py](manifest.py) 用 `git --no-replace-objects cat-file blob` 读取固定版本。只有原始字节与历史 PIN 完全相符才允许导出。工具另行比较工作树，仅识别上述特定的换行差异，其他字节差异、增删匹配文件、路径链接、错误版本均拒绝。不要批量统一换行，`data/action.zss` 的原始对象自带 105 个 CRLF。新建的独立导出目录含 98 个只读文件，可以交给原来的清单验证步骤。该证据能解释摘要差异，不能据此断定最初采集者使用了哪条导出命令。

## 历史调用关系

核对版本为 [Q182 冻结提交 340e5110](https://github.com/zziyoo/KOFWingPH/tree/340e51105c0a0c65396bcab8b451329d85f6421f)。前三个文件与本分支父提交逐个 Git 对象相同，第四个文件仅从冻结提交读取。

| 文件 | 冻结 Git blob | 做法 |
|---|---|---|
| [Q74 check.py](../Q74/native/check.py) | `6b048493775fe1224dcb9276baa902735a59d612` | `copy_engine` 在复制前核验唯一的 PIN |
| [Q74 q74_test.go](../Q74/native/q74_test.go) | `6ee2eb48124e66bc26b2f04bfce43692fee74227` | 手动驱动输入、角色、碰撞和 tick，普通范围 ±160，长局 ±600 |
| [Q124 native.py](../Q124/native.py) | `61bd0d540c53114608b6c8c82b7f7477eed53cd9` | 复用 Q74 校验，另校验 Go 测试文本 SHA-256，固定间距 80、范围 ±600 |
| [Q182 collect.py](https://github.com/zziyoo/KOFWingPH/blob/340e51105c0a0c65396bcab8b451329d85f6421f/tools/Q182/collect.py#L186-L195) | `01527f217124d199c69677f9e2d10c53f4cac1ca` | 经 Q124 取得 `copy_engine`，从 Q74 读取 PIN。先校验，再对副本插入观察点，等双席可操作后开始输入 |

Q124 所需的 Q74 测试文本 SHA-256 也核对为 `26c228dab5cea360dc732488c326b7d7df86c209cfb23b6ee606d9859dccfff3`。历史脚本、输出摘要和发行名单均未修改。这里没有重放私有角色或复核历史轨迹。

## 云端复现

从产品仓库根目录执行。条件为 Debian 13 amd64，已有 Python 3、Git、curl、CA 证书、sqv、Debian archive keyring、dpkg-deb、pkg-config、GCC 及 libc 开发文件。该云镜像已有 SDL2、GL、X11、GTK 3、Vulkan 和 FFmpeg 7 运行库及其依赖。缺少桌面运行库的极简镜像需另外准备相应 ABI。只用本机临时目录，不要求管理员权限。选择简单且不含空格的临时路径。

```bash
set -eu
umask 077
work=$(mktemp -d /tmp/ikemen-public.XXXXXXXX)
engine="$work/ikemen"
rev=5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0
git init -q "$engine"
git -C "$engine" fetch --depth=1 --no-tags https://github.com/ikemen-engine/Ikemen-GO.git "$rev"
git -C "$engine" -c core.autocrlf=false checkout --detach "$rev"

python3 -B tools/PublicNative/manifest.py --engine "$engine" --export "$work/raw98"
PUBLIC_NATIVE_ENGINE="$engine" python3 -B -m unittest discover -s tools/PublicNative -v
```

已有正确的 Go 启动工具时可直接设置 `GO`。本次用官方 Go 1.26.12 启动，由 Go 工具链机制获取并校验 1.27.0。初次编译需要访问 Debian、Go 模块镜像及校验服务。

```bash
curl -fsSL https://go.dev/dl/go1.26.12.linux-amd64.tar.gz -o "$work/go.tar.gz"
echo "625e6b3f7170876645a980a9c5813c1bba8b3182ba2d06f002b8dcbb599b9f1f  $work/go.tar.gz" | sha256sum -c -
tar -xzf "$work/go.tar.gz" -C "$work"
GO="$work/go/bin/go"
python3 -B tools/PublicNative/linux_deps.py "$work/deps"
python3 -B tools/PublicNative/run.py --engine "$engine" --go "$GO" \
  --sysroot "$work/deps" --work "$work/check" --cache "$work/cache"
git -C "$engine" status --short
```

- [linux_deps.py](linux_deps.py) 核对 Debian 快照的 InRelease 签名、固定索引摘要、76 项版本及包摘要，逐件校验后用 `dpkg-deb -x` 解包。没有执行安装脚本。仅在临时目录将开发库链接指向主机已有的同名版本文件。快照下载失败时只接受主站同路径且校验值相同的包。生成的 `packages.json` SHA-256 为 `a2b652975b2ac28dea3e3e41a926c31a704a27c7366f56a56b1dcd8f1c330709`。
- [run.py](run.py) 要求新的 `--work` 路径。可以复用自行创建并信任的依赖目录和 Go 缓存。Go 模块验证通过后关闭代理下载，先编译原始 98 项，再单独添加一个 `_test.go`，以 `go test -c` 编译。两次均指定 `-mod=readonly -buildvcs=false`。只执行专用测试程序。引擎输入在编译前后及测试结束重新校验。每次运行独立进程、新目录、SDL 空驱动，不启动游戏前端。
- 运行后仅有临时构建物和标准输出的汇总。`--export` 只需 Git 与 Python，适用于独立核验。若不设置 `PUBLIC_NATIVE_ENGINE`，单元测试会明确跳过依赖 Git 检出的用例。

## 时钟、坐标与边界实测

[探针](probe_test.go.in)现场生成两份手写 DEF、CMD、CNS 和单个空帧 AIR，使用引擎原生加载、编译、回合初始化、输入缓冲和状态机。关闭默认公共动作、命令、AIR 及特效，保留公共常量。没有加载角色素材、舞台包或旧采集器插桩。

在 Debian 13.7、Python 3.12.14、Git 2.56.1、GCC 14.2.0、pkg-config 1.8.1 和 Go 1.27.0 上，6 项清单测试通过。对 6 种边界设置各交换输入席位和 640 坐标席位，再从全新进程重复一轮，共 **48 次原生运行通过**。每次先自然推进 5 拍，再检查 6 拍的双方状态。探针 SHA-256 为 `0a9a10fe8876b97faefefc30de74f90fd6b5ff0e0dbc11fa72e7eba74fc9feda`。

- 输入取自 `ReplayFile.ibit`。第一个可操作拍送空输入，然后按住前方向和 X 两拍，再释放。X 缓冲依次为 −6、1、2、−1、−2、−3，命令只在首次按下成立。[原生更新](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L14003-L14027)先更新命令，再执行状态。首次按下当拍即进入测试动作，CNS 读到 Time 0，拍末状态时间为 1。后退由自写 PosAdd 触发，未声称这是原角色的移动规则。
- 双方在世界坐标 ±40 相向。320 坐标角色读到幅值 40，640 坐标角色读到 80。固定屏幕范围 ±160 时，正面与背面的边界距离分别为 200 和 120。`Width.edge` 取 9 和 5 后，身体距离为 191 和 115。默认舞台边距 15，舞台正背距离为 185 和 105。`P2BodyDist X` 使用双方的体积宽度和 `Width.player`，为 80 − 2 × (11 + 2) = 54。640 坐标席位以上读数均翻倍。
- 角色在后退的两拍中各尝试移动 64 世界单位，每拍都在 PosAdd 前以真实 CNS 触发器采样，拍末再读取原生方法。下表是第二次移动后的世界单位值。`fixed` 手动驱动 Q74 顺序。`action` 使用完整 [System.action](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L2829-L2958) 和空白 HUD，静止相机根据左右各 15 的舞台边距重算屏幕限制。

| 时钟 | 初始屏幕半宽 | 舞台硬边界幅值 | 有效屏幕半宽 | 位置幅值 | 背面身体距离 | 背面舞台距离 |
|---|---:|---:|---:|---:|---:|---:|
| fixed | 160 | 1000 | 160 | 155 | 0 | −10 |
| fixed | 160 | 120 | 160 | 120 | 35 | 0 |
| fixed | 145 | 1000 | 145 | 140 | 0 | 5 |
| fixed | 600 | 1000 | 600 | 168 | 427 | −23 |
| action | 600 | 1000 | 145 | 140 | 0 | 5 |
| action | 600 | 120 | 145 | 120 | 20 | 0 |

负数由固定的屏幕范围超出舞台触发器参考点造成。参考 [stageFrontEdgeDist 与 stageBackEdgeDist](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L6408-L6436) 和 [xScreenBound](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L10328-L10348)。读取历史样本时必须保留其实际宿主时钟和边界设定。这些结果仅覆盖此提交、静止相机、站立空白角色和指定输入。未测滚动镜头、完整游戏主循环、私有原包、玩家操作、图形或音频输出、联网及 NewKOF 导入等价性。
