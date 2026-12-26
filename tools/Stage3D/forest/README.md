# 翠径石坪的制作和校验

场景制作源是 [build.py](build.py)。脚本将扫描资源和手工定义的几何轮廓、照明与布局写入 [scene.glb](../../../data/stage3d/forest/scene.glb)。运行游戏无需联网、Python 或 Blender。

## 来源与处理

四项基础资源取自 [Poly Haven 的 A Verdant Trail](https://polyhaven.com/collections/verdant_trail)，另从 Poly Haven 选取五项植物与表面材质。按[集合 API](https://api.polyhaven.com/assets?type=all&collection=verdant_trail)、[模型 API](https://api.polyhaven.com/assets?type=models) 和[纹理 API](https://api.polyhaven.com/assets?type=textures) 核对作者。根据[许可页](https://polyhaven.com/license)，这些模型与纹理均采用 [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/)，允许修改和再分发。场景未使用网站示例图、预览渲染或完整场景压缩包。

| 资源 | 作者 | 实际用途 |
| --- | --- | --- |
| [Island Tree 01](https://polyhaven.com/a/island_tree_01) | Rob Tuytel、Rico Cilliers | 从树叶的颜色和透明度贴图提取多种叶形，沿分枝合成1K 近景叶簇和 256 像素远景叶簇。 |
| [Boulder 01](https://polyhaven.com/a/boulder_01) | Rico Cilliers | 读取 glTF 扫描网格，合并相近顶点并投影苔岩材质，摆放于台阶侧壁和植被下。 |
| [Lichen Rock](https://polyhaven.com/a/lichen_rock) | Rico Cilliers | 台阶、石灯笼和石材构件，合并漫反射、环境遮蔽和法线贴图。 |
| [Forest Ground 04](https://polyhaven.com/a/forest_ground_04) | Rob Tuytel、Rico Cilliers | 台阶两侧和树下裸露地表。 |
| [Fern 02](https://polyhaven.com/a/fern_02) | Rob Tuytel、Rico Cilliers | 三种蕨叶的漫反射和透明度。每枚叶片用四段弧形网格，裁切边缘。 |
| [Japanese Cedar Bark](https://polyhaven.com/a/japanese_cedar_bark) | Charlotte Baglioni | 杉木主干、枝条与支根。 |
| [Wood Peeling Paint Weathered](https://polyhaven.com/a/wood_peeling_paint_weathered) | Rob Tuytel、Dimitrios Savva | 鸟居木构件的剥漆和磨损纹理。 |
| [Grey Stone Path](https://polyhaven.com/a/grey_stone_path) | Amal Kumar | 平坦的对局地面。用 2K 不规则石缝纹理配合连续的树影。 |
| [Mossy Rock](https://polyhaven.com/a/mossy_rock) | Rob Tuytel | 岩块、阶石边缘、石灯笼笠及底座。 |

[assets.json](assets.json) 记录 26 个原始文件的直链和 SHA-256。按每项资源的 `materials` 查找 `converted.batches` 对应材质。每批都有几何数据 SHA-256，带贴图的批次另有内嵌图像 SHA-256。几何数据为写入 GLB 的该批顶点属性与索引字节，包含属性间对齐填充。整份文件的 SHA-256 在 `converted.sha256`。10 个材质，134,972 个源三角面。实际绘制量取决于导入结果、LOD 和视角。

## 复现

从候选分支根目录运行以下 PowerShell。制作机使用 Windows x64、CPython 3.11.9、NumPy 2.4.6、Pillow 12.3.0。其他平台的浮点运算和图像编码库版本可能影响逐字节对比。

```powershell
$cache = 'D:\KOF3D\sources\forest'
New-Item -ItemType Directory -Force "$cache\tmp" | Out-Null
$env:TEMP = "$cache\tmp"
$env:TMP = $env:TEMP
$env:PYTHONPYCACHEPREFIX = "$cache\pycache"
$env:PYTHONPATH = "$cache\packages"
python -m pip install --no-cache-dir --target $env:PYTHONPATH numpy==2.4.6 Pillow==12.3.0
python tools/Stage3D/forest/build.py $cache --download --verify
python tools/Stage3D/forest/build.py $cache --verify
```

只有 `--download` 会下载缺少的文件。脚本始终校验原始文件摘要，遇到不符会中止。`--verify` 在内存中重建，逐项核对清单和现有 GLB，不写入仓库。只修改几何和配色时，可先用 `--output "$cache\preview.glb"` 生成预览。确认后用 `--record` 写入默认路径并更新转换摘要，再用 Godot 导入，重拍缩略图、对局证据并更新基准。

## 调整场景

- X 向右，Y 向上，正 Z 朝相机，场景长度单位为米。按每米 50 个世界单位、俯角 5 度、距离 10 米的原有透视相机构图。场景中无相机、灯光、物理碰撞或动画节点。活动范围仍由游戏决定。
- `ground()` 的石坪在 Y=0，Z=0 为战斗线。石缝和明暗来自材质与顶点色。改铺石纹理时保留地面平整度与整幅覆盖范围。
- `grove()` 控制物件的位置和尺寸。`torii()` 包含曲顶、朱柱、金属包脚、门额、注连绳及纸垂。`inner_shrine()` 在门后接入参道、石阶和带曲面屋顶的远处神社。`lantern()` 以旋转轮廓生成石灯笼，用六面窗棂和渐变光色表现灯芯。`steps()` 对石阶轮廓做倒角、错缝和不规则磨损。改动后检查近景灯笼是否藏入蕨叶，石阶与灌木交界有无穿插，远景鸟居是否压到血条。
- `cedar()` 构造有沟槽与根张的杉木，`limb()` 沿弯曲中心线扫出枝条。`bush()` 与 `fern()` 在树干、岩石和石阶周围生成多朝向叶簇。只裁切叶片边缘，不做整层透明混合。
- `bake()` 将漫反射、切线空间法线、环境遮蔽与粗糙度转换成固定光照下的贴图。粗糙度控制高光强度和展宽。`haze()`、`sunlight()` 把景深雾色、树冠阴影、暖光反射写入顶点色。这种近似烘焙适合固定时间的舞台，修改光向要重新运行脚本。GLB 采用 `KHR_materials_unlit`，不依赖实时光照、法线采样或阴影。
- 地图声明中保留 `stage3d.vertexColors = true`。Godot 4.7.2 首次导入后发现首个表面缺少 `VertexColorUseAsAlbedo`，导致石材过亮。管线会为带颜色的材质补上该标记，详见 [Godot 导入问题 #120625](https://github.com/godotengine/godot/issues/120625)。
