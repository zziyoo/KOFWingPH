# 暗巷的离线制作

「暗巷」从 [Poly Haven Hidden Alley](https://polyhaven.com/collections/hidden_alley) 选用 13 组模型，另取 [Asphalt 03](https://polyhaven.com/a/asphalt_03)、[Cracked Concrete Wall](https://polyhaven.com/a/cracked_concrete_wall)、[Trashbag](https://polyhaven.com/a/trashbag)、[Plastic Crate 03](https://polyhaven.com/a/plastic_crate_03) 补充路面、路沿和近处杂物。[Poly Haven 的许可说明](https://polyhaven.com/license) 确认这些模型和纹理可按 CC0 1.0 修改及再分发。完整 Blender 场景 ZIP 有 1,505,326,815 字节。这里用单件模型重新布置街口，整包和展示渲染图均未进入项目。

[manifest.json](manifest.json) 按资产列出作者、来源页、许可、87 个输入文件的下载地址和 SHA-256。选用 1K glTF 模型和贴图，卷帘门单独取 2K 涂鸦、法线和 ARM。部分共享几何的下载路径含 8k。输出有完整的 scene.glb 和局部湿地效果使用的 road_mask.png。清单还记录按材质合并后的几何及嵌入纹理 SHA-256。几何摘要依序取各自的 POSITION、NORMAL、COLOR_0、TEXCOORD_0（若有）和索引缓冲区的有效字节。多个部件共享材质时采用同一批次。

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

首次加 --fetch 按清单补齐缺少的源文件。缓存完备后去掉此参数，离线构建会核验全部输入，并将结果保存在缓存的 baked.glb 和 road_mask.png，与仓库清单逐项比对。校验失败时请检查源文件、CPU 浮点差异、依赖版本和改动内容，构建不会自动覆盖已交付场景。脚本不参与游戏启动或运行。

## 布局与光照

1. 在 [alley.py](alley.py) 修改布局。单位为米，Y 向上，正 X 向右，镜头自正 Z 看向负 Z。Y=Z=0 是战斗线。保持路面平坦，路缘、路灯、隔离墩和杂物都需退至角色后方。立面部件锚点通常是右下角。街口左右分别为旧厂房和公寓，后巷由带纵深的楼梯、窗框、雨水管和错落的墙体围合。调整车位时同步修改 [lighting.py](lighting.py) 的 CAR_ORIGIN 和 CAR_YAW，四轮接地与车身投影共用变换。
2. [geometry.py](geometry.py) 读取 glTF 的独立访问器，按部件选择减面目标，沿边折叠记录转移 UV 和法线，合并同材质部件。玻璃、灯罩、招牌、路沿和散落的小物件使用单独的纹理或顶点颜色。转换器只处理清单锁定的输入布局。新增来源时先核实许可并补齐输入清单。未使用或未锁定的源文件会导致核验失败。
3. [materials.py](materials.py) 读取漫反射、切线空间法线、环境遮挡及粗糙度。两个 6×6 m 商铺立面分别映射到 1024² 图集，在 224² 采样网格上用 Embree 投射环境遮挡射线和局部光源的软阴影射线，合成法线细节、雨渍和反光。道具保留原始 UV，先在切线空间烘焙细节，再由顶点叠加光源衰减、投影和远处雾色。卷帘门横向加宽过，给旋转的 UV 岛分配 768×2048 的纹理，降低涂鸦模糊。GLB 使用 KHR_materials_unlit，无需运行时重算整条街的照明。
4. [lighting.py](lighting.py) 的 street 生成 2048×1024 街面和 1024×512 线性数据遮罩。沥青颗粒、环境遮挡、粗糙度和地表低洼决定积水、高光宽度和反射强度。基础反光固定在街面。配套的 [wet.gdshader](../../../data/stage3d/alley/wet.gdshader) 在本地附加网格上叠加随视角变化的灯光高光，在积水区生成细微雨滴涟漪。它无需全屏反射或实时阴影。单独加载 GLB 时仍有完整的静态湿路效果。

## 遮罩与重新导入

street 材质的 U 将 X 从 -10 到 +10 线性映射为 0 到 1。V 沿 Z 分段，Z 取 -32、-20、-11、-5、+5 时依次映射到纹理第 0、48、144、320、1024 行的边界。近处雨地效果只覆盖最后一段。road_mask.png 使用同一套 UV，R、G 为沿世界 +X、+Z 的表面坡度，128 代表平面，每单位坡度 160 级，B 为湿润程度。读取遮罩时应按数据采样，勿作 sRGB 解码。调灯位后需同时核对 shader、LIGHTS 和街面静态反光的位置。

检查缓存的两个输出后，显式执行以下命令更新项目和输出摘要。随后由 Godot 重新导入，核对商铺脚线、车辆接地、井盖、边缘缩放、实战与选图缩略图。GLB 只含可视网格，不含相机、碰撞体、脚本或播放任务。

~~~powershell
python tools/Stage3D/alley/build.py --cache "$work\source" --update
python -B tools/Stage3D/alley/build.py --verify
~~~
