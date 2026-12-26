"""Plot the same receiver across three camera/control probes from two sets of real rows."""
import json
from pathlib import Path
import sys
from xml.etree import ElementTree as ET

DOCS = Path(__file__).resolve().parents[2] / "docs/r19-root-throw-contracts"
SERIES = [("wide0", "宽镜头", "#0A7464"), ("follow0", "标准镜头 · 施方前行", "#B14B1B"),
          ("away0", "标准镜头 · 施方静止", "#305DAB")]


def plot(checkpoints, target):
    root = ET.Element("svg", xmlns="http://www.w3.org/2000/svg", width="1020", height="524",
                      viewBox="0 0 1020 524", role="img")
    ET.SubElement(root, "title").text = "同一次投技在三种对局中的受方水平位移"
    layer = ET.SubElement(root, "g", {"font-family": "Segoe UI, Microsoft YaHei, Noto Sans CJK SC, sans-serif"})

    def label(x, y, value, size=14, ink="#415065", bold="400", align="start"):
        ET.SubElement(layer, "text", {"x": str(x), "y": str(y), "font-size": str(size),
                                      "font-weight": bold, "fill": ink, "text-anchor": align}).text = str(value)

    def line(x1, y1, x2, y2, ink, dash="none"):
        ET.SubElement(layer, "line", x1=str(x1), y1=str(y1), x2=str(x2), y2=str(y2),
                      stroke=ink, **{"stroke-dasharray": dash})

    def x(t):
        return 85 + 5.5*(t-306)

    def y(world):
        return 334 - .54*world

    ET.SubElement(layer, "rect", width="1020", height="524", fill="#ffffff")
    label(32, 40, "受方离墙后的水平位移", 25, "#172D42", "700")
    label(32, 68, "席 0 施投，席 1 受投。实线为候选逐帧坐标，圆点为固定 Ikemen 每六拍的原生坐标。", 16)
    for world in range(-200, 401, 100):
        line(85, y(world), x(432), y(world), "#B5C7D5" if world == 0 else "#E3EAF0")
        label(69, y(world)+5, world, 13, align="end")
    label(9, 100, "世界 X", 12)
    for t, text in [(306, "转 1406"), (352, "归还 5100"), (375, "倒地 5110"),
                    (405, "释放 5120"), (432, "站立")]:
        line(x(t), 110, x(t), 450, "#B5C7D5", "4 5")
        label(x(t), 100, text, 14, align="middle")
        label(x(t), 468, t, 14, align="middle")
    for key, title, ink in SERIES:
        native = [r[11] for r in map(json.loads, (DOCS / "native" / (key+".jsonl")).read_bytes().splitlines())
                  if r[1] == "end" and r[2] == 1]
        live = [r["State"]["Fighters"][1]["State"]["PositionX"]/65536
                for r in map(json.loads, (checkpoints / (key+".jsonl")).read_bytes().splitlines())]
        if len(live) != len(native) or max(abs(a-b) for a, b in zip(native, live)) > .0001:
            raise ValueError(key)
        pts = " ".join(f"{x(t):.1f},{y(live[t]):.3f}" for t in range(306, 433))
        ET.SubElement(layer, "polyline", points=pts, fill="none", stroke=ink, **{"stroke-width": "2.7"})
        for t in range(306, 433, 6):
            ET.SubElement(layer, "circle", cx=str(x(t)), cy=str(y(native[t])), r="3.2", fill="white",
                          stroke=ink, **{"stroke-width": "1.8"})
        label(803, y(live[432])-2, title, 15, ink, "600")
        label(803, y(live[432])+20, f"X = {live[432]:.4f}", 16, ink)
    label(85, 503, "横轴为对局帧。归还时保留速度，第 357 拍才开始尝试横移。", 14)
    ET.indent(root)
    ET.ElementTree(root).write(target, encoding="utf-8", xml_declaration=True)


if __name__ == "__main__":
    plot(Path(sys.argv[1]), DOCS / "motion.svg")
