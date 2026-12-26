# 暗巷的离线制作

「暗巷」从 [Poly Haven Hidden Alley](https://polyhaven.com/collections/hidden_alley) 中选出九个模型组，另取 [Asphalt 03](https://polyhaven.com/a/asphalt_03) 制作路面。[Poly Haven 的许可说明](https://polyhaven.com/license) 确认这些模型和纹理可按 CC0 1.0 修改及再分发。完整 Blender 场景 ZIP 仅压缩包就有 1,505,326,815 字节。这里以单件模型重新布置街口，不携带整包或展示渲染图。

[manifest.json](manifest.json) 按资产列出作者、来源页、许可、每个实际输入文件的精确下载地址和 SHA-256。模型选用 glTF 的 1K 版本，其中部分共享几何的下载路径含 8k，贴图仍是 1K。输出为单个 GLB。清单中另有整包、按材质合并后的几何及嵌入纹理 SHA-256。几何摘要依序取各自的 POSITION、NORMAL、COLOR_0、TEXCOORD_0（若有）和索引缓冲区的有效字节。多个部件共享材质时采用同一批次。玻璃、灯芯和自建小件归入 trim，street 和 road 使用同一沥青原图，glow 为计算生成的径向光晕。

## 复核与重建

只核对仓库里的成品时，在项目根目录运行以下命令即可。只用 Python 标准库，无须网络。

~~~powershell
python -B tools/Stage3D/alley/build.py --verify
~~~

以下为 Windows、Python 3.11 x64 的独立转换环境。路径可换为其他 D 盘目录，原始文件和依赖保留在仓库外。

~~~powershell
$work = 'D:\KOF3D\alley-rebuild'
New-Item -ItemType Directory -Force "$work\tmp" | Out-Null
$env:TEMP = "$work\tmp"
$env:TMP = $env:TEMP
$env:PIP_CACHE_DIR = "$work\pip-cache"
$env:PYTHONPYCACHEPREFIX = "$work\pycache"
$env:PYTHONPATH = "$work\deps"
python -m pip install --target "$work\deps" numpy==2.4.6 Pillow==12.3.0 fast-simplification==0.2.0 embreex==4.4.0.post1
python tools/Stage3D/alley/build.py --cache "$work\source" --fetch
python tools/Stage3D/alley/build.py --cache "$work\source"
~~~

首次加 --fetch 按清单补齐缺少的源文件。缓存完备后去掉此参数，离线构建会核验全部输入，并将结果保存在缓存的 baked.glb，与仓库清单逐项比对。校验失败时请检查源文件、CPU 浮点差异、依赖版本和改动内容，构建不会自动覆盖已交付场景。脚本不参与游戏启动或运行。

## 修改布局

1. 在 [alley.py](alley.py) 修改布局。单位为米，Y 向上，正 X 向右，镜头自正 Z 看向负 Z。Y=Z=0 是战斗线。保持路面平坦，路缘、路灯、隔离墩和杂物需退至角色后方。立面部件锚点通常是右下角，无需照搬素材展示场景里的平铺位置。当前街口左右各一栋主要建筑，后巷纵深约 38 m。
2. 在 [lighting.py](lighting.py) 同步灯位、路灯脚阴影和积水高光。Embree 在转换时向场景几何投射遮挡及局部灯光射线，生成静态顶点光照。街面使用 2048×1024 沥青纹理，按距离分段分配 UV 密度。反射条纹固定在路面，镜头移动时没有实时镜面反射。其余材料纹理为 512 或 1024，光晕为 128。所有材质使用 KHR_materials_unlit，地图内无需额外动态光源。
3. [geometry.py](geometry.py) 读取清单内模型的独立访问器，按部件选择减面目标并保留 UV，按材质合并几何。转换器仅针对这些已锁定的输入布局。新增来源时先核实许可并补齐对应输入清单，未使用或未锁定的源文件会导致核验失败。
4. 检查缓存中的 baked.glb 后，显式执行下列命令替换项目中的场景和清单输出摘要。随后由 Godot 重新导入 GLB，核对选图缩略图、双墙、跳跃、镜头缩放及性能。主场景只含可视网格，不含相机、碰撞体、脚本或播放任务。

~~~powershell
python tools/Stage3D/alley/build.py --cache "$work\source" --update
python -B tools/Stage3D/alley/build.py --verify
~~~
