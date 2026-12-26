# 林间石坪的制作和校验

场景源文件是 [build.py](build.py)。程序直接创建 glTF 2.0 网格、材质、顶点色和内嵌纹理，产物为 [scene.glb](../../../data/stage3d/forest/scene.glb)。游戏内无需联网、Python 或 Blender。

## 来源与处理

从 [Poly Haven 的 A Verdant Trail](https://polyhaven.com/collections/verdant_trail) 选取四项素材。[集合 API](https://api.polyhaven.com/assets?type=all&collection=verdant_trail) 提供作者信息。[许可页](https://polyhaven.com/license) 明确这些模型和纹理采用 [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/)，可修改和再分发。场景中未使用网站示例图、预览渲染或完整场景压缩包。

| 资源 | 作者 | 用途 |
| --- | --- | --- |
| [Island Tree 01](https://polyhaven.com/a/island_tree_01) | Rob Tuytel、Rico Cilliers | 树皮、树叶颜色和透明度。用实体枝干配合多朝向树叶簇，近景和远景分别使用 512 和 128 像素的裁切透明纹理。 |
| [Boulder 01](https://polyhaven.com/a/boulder_01) | Rico Cilliers | 从 glTF 和共享二进制文件读取扫描网格，在局部空间合并顶点，再投影岩石纹理。 |
| [Lichen Rock](https://polyhaven.com/a/lichen_rock) | Rico Cilliers | 合并漫反射、环境遮蔽和法线图，烘焙苔藓及凹凸明暗，复用同一份 1K 纹理。 |
| [Forest Ground 04](https://polyhaven.com/a/forest_ground_04) | Rob Tuytel、Rico Cilliers | 台阶外侧和树下地表，缩小到 512 像素。 |

[assets.json](assets.json) 记录了九个原始文件的直链和 SHA-256。每项资源的 `materials` 对应 `converted.batches` 中的材质。每批都有几何数据 SHA-256，带贴图的批次另有内嵌图像 SHA-256。几何数据为写入 GLB 的该批顶点属性与索引字节，包含属性间对齐填充。整份文件的 SHA-256 在 `converted.sha256`。鸟居、石灯笼、树干分枝、台阶、地面、草丛与山脊由脚本建模。六批共享材质，共 78,300 个源三角面，导入后实际绘制量受 LOD 影响。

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

- 坐标为米，X 向右，Y 向上，正 Z 朝相机。战斗线位于 Y=Z=0，场景本身不包含相机、光源、物理碰撞或动画。可走范围由游戏决定。
- `ground()` 创建平坦石坪。地面纹理和顶点色模拟砌缝与斑驳光照。保持战斗线平坦，近景物件放在战斗线后方。
- `grove()` 以米为单位布置石灯笼、树阵、石阶、岩块和鸟居。调整 `tree()` 与 `bush()` 时，保留中央的远景通道。前景叶簇采用透明裁切，避免多层半透明混合。
- `haze()` 把远景色雾烘焙进顶点。GLB 使用 `KHR_materials_unlit` 和 `COLOR_0`。在 Godot 保留顶点色及透明裁切，避免叠加额外的全屏雾。按每米 50 个世界单位、俯角 5 度、距战斗线约 10 米的透视相机构图，建议天空色 `#def1dd`。
- 地图声明中保留 `stage3d.vertexColors = true`。Godot 4.7.2 首次导入后发现 Stone 表面缺少 `VertexColorUseAsAlbedo`，导致灯笼、石阶、地坪过亮。管线会为带颜色的材质补上该标记，详见 [Godot 导入问题 #120625](https://github.com/godotengine/godot/issues/120625)。
