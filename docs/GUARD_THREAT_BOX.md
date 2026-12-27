# 格挡触发框

沿用 `ProximityGuardTests` 的拉后停步契约。地面站立且拉后时，移动与防御姿态共用 `GuardThreat`，都采样本步开始的快照。惯性、防御硬直结束、蹲防和空防仍按原规则处理。触发框不会主动格挡，不参与命中、受击、伤害、定格、推挤或攻击相杀。

## 配置

在单个 `moves[]` 或 `moves[].projectiles[].timeline` 对象内填写以下字段。坐标为定点分数，范围为 ±8192，宽高必须为正。

```json
{
  "guardThreatFrames": 4,
  "guardThreatBox": {
    "minX": { "numerator": 0, "denominator": 1 },
    "maxX": { "numerator": 185, "denominator": 1 },
    "minY": { "numerator": 5, "denominator": 1 },
    "maxY": { "numerator": 110, "denominator": 1 }
  }
}
```

- `guardThreatFrames` 沿用原时间窗，起始帧为 0，结束帧不包含在内。上例的有效时钟是 0、1、2、3。招式用 `MoveElapsedFrames`，道具用寿命差。HitPause 时跟随所属时钟，无额外计时器和快照字段。
- 配有框时，X 沿局部朝向，Y 向上。招式跟随人物原点和朝向，道具跟随实体位置与 `SpawnFacing`。与防守方任一当前受击框有正面积交集才触发。仅接触边界不触发。该框独立取代水平距离条件，无需 `forwardGuardDistance`，未重叠时不会回退到距离。
- 未配框时仍须 `forwardGuardDistance` 和 `guardThreatFrames` 同时存在。只认原点之间朝前的距离，严格大于 0 且小于上限。原包 `attack.dist` 继续由既有导入器提供水平距离，未推导任何纵向边界。

## 训练显示

训练设置中的「格挡触发框」默认关闭，与「碰撞框显示」及 F2 分开。青色矩形显示当前快照的二维触发框，虚线和两个空心端点标出老数据的水平距离，虚线高度仅定位来源。画面显示的当前快照将用于下一步的拉后判断。
