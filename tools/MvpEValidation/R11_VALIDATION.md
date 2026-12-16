# MVP-E5-r11验证入口

运行目录为仓库根。保留已有固定Terry资源、研究配置和冻结归档；Wing目录只读。
主程序需要Godot4.7.2 Mono、.NET8，导入工具使用仓库既有Python依赖；独立轨迹图额外使用matplotlib。
正式玩家生成层按既有E4流程之后执行`apply_e5_player_controls.py --write`，不要将忽略的JSON当作修改来源。

## 配置与编译

```powershell
python tools/MvpEValidation/apply_e5_player_controls.py --write
python tools/MvpEValidation/apply_e5_player_controls.py
python tools/MvpEValidation/audit_r11_final_data_change.py
dotnet build NewKOF.csproj --no-restore
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj --no-restore
```

幂等复跑应为0 changes。`audit_r11_final_data_change.py`针对已记录的ceea9a8配置逐字节重建，只允许HighAngle3100/3110/3150和MAX Buster3250的已审查后续修正。
普通/Counter修正保留、随机浮动关闭；研究配置不启用玩家输入、阵型、近身补偿许可。

用已有Windows Desktop preset导出到`build/windows-mvp-e/NewKOF.exe`。记录EXE、PCK、外置Main/Core DLL四个散列；PCK单独不能识别.NET程序。Debug与ExportRelease DLL各自锁定，不能混用。

## 历史权威与研究画面

```powershell
python tools/MvpEValidation/run_r11_locked_gates.py --run-id <唯一名称> --workers 8 --godot <Godot控制台EXE>
python tools/MvpEValidation/run_r11_research_visuals.py --run-id <唯一名称> --godot <Godot控制台EXE>
```

锁定后不要重新编译或改数据。第一条逐项验证13C323+69与Stage14–26的542对/65069tick/538586行，记录DLL指纹和关闭重试；只有原已确认的CommandAudit dirs诊断兼容，不增加忽略字段。
第二条执行Stage32强13/弱8、Stage33八场和GPU像素夹具。Stage29/31固定镜像来源缺失，明确未执行；来源审计不等于镜像门禁。

## 最终导出包

```powershell
python tools/MvpEValidation/run_r11_final_package.py --run-id <唯一名称> --bindings "$env:APPDATA/Godot/app_userdata/NewKOF/input_bindings.json"
python tools/MvpEValidation/run_r11_practice_shortcuts.py --run-id <唯一名称> --bindings "$env:APPDATA/Godot/app_userdata/NewKOF/input_bindings.json"
```

主入口执行模式2喷泉16场、Buster40场、HighAngle12场、五场原生窗口/resize、现存22图双墙、三种完整对局、8场取消、P2关键输入。所有场景保留真实对象、保存键位、Vulkan截图/日志及联合指纹。主入口支持`--step`，每次必须使用新run-id，不覆盖失败。
补充使用`--step geyser --geyser-stance air`覆盖8场空中目标；`--step high-angle --high-angle-near-guard`另覆盖4场实际近身第一段防御。
完整对局截图须目视复核胜负/比分，不能只检查Results日志。自动Godot键盘事件不等于OS硬件时序矩阵。

HighAngle按实际elapsed-startupFrames识别接触段，不能假设首次观察到的命中就是第一段：中距离第一段可挥空，第二段应10.5防御击退；近身第一段才是0。旧四条脚本误判保留，由`review_r11_high_angle_guard.py`独立复核原录像，不通过重跑刷绿。
MAX Buster第二击使用既有97/100 hitstun防御修正，正确261/253；旧脚本98/100的四条误判保留，另有独立数值复核。

## 实时性能与证据打包

```powershell
python tools/MvpEValidation/run_r11_realtime_package.py --run-id <唯一名称> --bindings "$env:APPDATA/Godot/app_userdata/NewKOF/input_bindings.json" --extra-user-arg=--sprite-load-audit
python tools/MvpEValidation/plot_r11_delivery_trajectories.py
python tools/MvpEValidation/collect_r11_delivery_evidence.py --collect-logs
```

实时检查只能在本项目其他构建/渲染/回放作业结束后运行，不能以fixed-fps矩阵替代。检查整个进程的积压告警；保留每个FPS采样和失败，不降低阈值、不反复执行直到通过。
最终7435构建曾有一次60FPS Buster末段51FPS，零逻辑积压，严格项仍失败；此前预加载版本4/4通过不能覆盖它。
轨迹CSV保留原版触地前穿地原始采样，图中地板显示钳制不能用于声称完整原版状态逐tick一致。16.16重力量化误差单列。
`collect_r11_delivery_evidence.py`只整理结果和压缩原始日志，不改判定；先确认所有被收集的作业已结束，再使用`--collect-logs`。

最终仅保留必要正式包、r10回退包和最新有效bundle。原版及冻结DLL/资源、不可替代原始证据必须保留；不得删除用户原有的patch1-jcd12张图片。
