# Q341D：源 PauseTime 读取与普通 Explod 暂停时钟

源 PauseTime 与 HitPauseTime 是不同读数。当前原包通用入口仅给真正执行的根/助手提供有依据的值0；助手领取最后一个允许执行的暂停帧时，读数仍由本帧入口的预算决定，不会因预算扣成0而错误跳过条件。未提供该实时观察的其他正状态入口继续拒绝，而不是默认为0。

允许已经出生、可核对源位置与所属角色/助手的普通 Explod 在全局 Pause 下按 native 独立时钟推进。原生 Explod 的 pausemovetime 是相对本效果自身已运行时长的阈值，不同于助手扣减预算；未到阈值的效果继续，达到阈值的冻结，生命周期不消耗冻结帧。允许活动助手绑定的已有特效在其移动帧更新实际坐标。当前仍拒绝暂停中新增效果、存在独立 hitstop 的活动特效、未知共通 fightfx 和活动道具，不直接宣布完整特瑞原包慢处理。

合成源角色与固定原生引擎源码，验证两次暂停中根效果0/3的年龄、助手效果3的锚点、条件 PauseTime=0 的真实父变量累加、恢复后一致的生命周期与逐帧回滚。

```
PYTHONPATH=tools/MugenImporter python tools/Q341D/make_fixture.py <fixture> <pinned-engine> 2 trigger
dotnet run --project tools/Q341D/Check -- <fixture>
```

本阶段无空防。实际特瑞仍需重新附原包、真实重编译与实测。
