# Q360 — 双次原生投技伤害与共享 FightFX 请求
在 Q359 的真实投技租约上复用草薙京前+B：830/840、五处逐帧绑定窗口、转身及位移、两次独立 TargetLifeAdd（先 kill=0、再 kill=1）、840→845 实际负竖直速度释放、原生倒地弹地及起身。仅接受默认目标选择、非绝对伤害及默认 dizzy/redlife 标志，非致死扣血的下限为 1 HP；实际两次 50 点从 1200→1100，不生成普通 HitDef 收据。原生公式专项覆盖防御后四舍五入、非致死上限及最低正数伤害。
允许受投者显式 ScreenBound value=1（等同默认），并在真实配对投技状态中编译共享 F 银行的受限 Explod 形式。共享素材未导入，持久保存源 Cue、原生动画号、所有已解析参数、发起者和位置，不假造帧长、不借用角色自有同号动画、不冒充可渲染对象；未知共享素材数量/生命周期仍由现有主机拒绝推测。F3 原包请求位移 40,-10、优先级 5、独立色板，配合两处实际震屏。
测试双方交换位置共 328 帧，实际输入、绑定几何、支付时序、共享请求、借用动画归还、每帧恢复、完整独立实例恢复、伪造历史支付拒绝。仍为受限通用原包候选；未支持草薙京前+Y 后续普通 HitDef 或古利查力度初始受投命中暂停，专项探针检验这些真实阻塞原子拒绝。未实现空防、计量投技、KO、真实 F 资源生命周期或新原生二进制/Godot 视觉对照。
```
PYTHONPATH=tools/MugenImporter python tools/Q360/compile.py <private-data-root>
dotnet run --project tools/Q360/Check -- <private-data-root> multi-throw-banks
dotnet run --project tools/Q360/Probe -- <private-data-root> multi-throw-banks
dotnet run --project tools/Q359/Check -- <private-data-root> multi-throw-banks
dotnet run --project tools/Q358/Check -- <private-data-root> bind-banks
dotnet run --project tools/Q357/Check -- <private-data-root> throw-banks
dotnet run --project tools/Q356/Check -- <private-data-root>/banks
SOURCE_ACTION_ENGINE=<pinned-root> PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p test_action_bank.py
```
