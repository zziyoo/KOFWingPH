# Q341E：暂停期间助手新建普通 Explod

允许已有且本帧确实消耗暂停移动预算的助手执行源正状态 Explod。新分配的每个实例必须具有本帧出生、真实执行的控制器来源、仍然存活的同一助手与对应源归属；未知 fightfx、同帧出生又移除、屏幕特效、新生助手及未消费攻击保持拒绝，不提交半帧状态。新效果的独立 pausemovetime 阈值仍按效果年龄而非助手预算处理。

固定原生源码编译的合成角色，两次全局暂停中第一个允许移动的助手帧生成两个世界空间效果，验证 0/3 预算、锚点、分配顺序、有效寿命及逐帧快照回滚；另有同帧出生/删除拒绝测试。未完成特瑞实际原包实测。

```
PYTHONPATH=tools/MugenImporter python tools/Q341E/make_fixture.py <fixture> <pinned-engine> 2 trigger
dotnet run --project tools/Q341E/Check -- <fixture>
PYTHONPATH=tools/MugenImporter python tools/Q341E/make_fixture.py <retire-fixture> <pinned-engine> 2 trigger retire
dotnet run --project tools/Q341E/Check -- <retire-fixture> --refuse
```
