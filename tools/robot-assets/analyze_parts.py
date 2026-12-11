# -*- coding: utf-8 -*-
"""分析各 STEP 分件的圆柱面轴线，用于确定关节轴与装配变换。

对每个分件列出面积最大的若干圆柱面：轴线方向、圆心（包围盒中心）、包围盒。
关节孔通常是贯穿的完整圆柱孔（面积大、贯穿件体）。
"""
import math
import os
import sys

import gmsh

HERE = os.path.dirname(os.path.abspath(__file__))
STEP_DIR = os.path.join(HERE, "IRB1200_7-90_rev01_step_j")

PARTS = [
    "base_bottom.STEP",
    "base_stan.STEP",
    "swing.STEP",
    "lower arm_900.STEP",
    "tubular_(900).STEP",
    "disk_(900).STEP",
    "tilt_(900)_Non-foundry option.STEP",
    "housing_900.STEP",
]


def cylinder_axis(tag: int):
    """由两个采样点的法向叉积求圆柱轴线方向。"""
    bounds = gmsh.model.getParametrizationBounds(2, tag)
    umin, umax = bounds[0][0], bounds[1][0]
    vmin, vmax = bounds[0][1], bounds[1][1]
    u1 = umin + (umax - umin) * 0.25
    u2 = umin + (umax - umin) * 0.75
    v = vmin + (vmax - vmin) * 0.5
    normals = gmsh.model.getNormal(tag, [u1, v, u2, v])
    n1 = normals[0:3]
    n2 = normals[3:6]
    ax = (n1[1] * n2[2] - n1[2] * n2[1],
          n1[2] * n2[0] - n1[0] * n2[2],
          n1[0] * n2[1] - n1[1] * n2[0])
    length = math.sqrt(ax[0] ** 2 + ax[1] ** 2 + ax[2] ** 2)
    if length < 1e-9:
        return None
    return (ax[0] / length, ax[1] / length, ax[2] / length)


def fmt_dir(d):
    if d is None:
        return "?"
    # 对齐到坐标轴显示
    comps = [abs(d[0]), abs(d[1]), abs(d[2])]
    if max(comps) > 0.95:
        axis = "XYZ"[comps.index(max(comps))]
        sign = "+" if d[comps.index(max(comps))] > 0 else "-"
        return f"{sign}{axis}"
    return f"({d[0]:.2f},{d[1]:.2f},{d[2]:.2f})"


def main() -> int:
    for name in PARTS:
        path = os.path.join(STEP_DIR, name)
        if not os.path.exists(path):
            print(f"[跳过] {name}")
            continue
        print(f"\n===== {name} =====")
        gmsh.initialize()
        try:
            gmsh.option.setNumber("General.Terminal", 0)
            gmsh.merge(path)
            xmin, ymin, zmin, xmax, ymax, zmax = gmsh.model.getBoundingBox(-1, -1)
            print(f"整体 bbox: X[{xmin:.1f},{xmax:.1f}] Y[{ymin:.1f},{ymax:.1f}] Z[{zmin:.1f},{zmax:.1f}]")
            rows = []
            for dim, tag in gmsh.model.getEntities(2):
                stype = gmsh.model.getType(dim, tag)
                if stype != "Cylinder":
                    continue
                try:
                    area = gmsh.model.occ.getMass(dim, tag)
                except Exception:
                    continue
                bxmin, bymin, bzmin, bxmax, bymax, bzmax = gmsh.model.getBoundingBox(dim, tag)
                ax = cylinder_axis(tag)
                rows.append((area, tag, ax, (bxmin, bymin, bzmin, bxmax, bymax, bzmax)))
            rows.sort(reverse=True)
            for area, tag, ax, bb in rows[:12]:
                cx, cy, cz = (bb[0] + bb[3]) / 2, (bb[1] + bb[4]) / 2, (bb[2] + bb[5]) / 2
                print(f"  面{tag:>4} 面积={area:9.0f} 轴向={fmt_dir(ax):>10} "
                      f"中心=({cx:7.1f},{cy:7.1f},{cz:7.1f}) "
                      f"bbox=({bb[3]-bb[0]:.0f}x{bb[4]-bb[1]:.0f}x{bb[5]-bb[2]:.0f})")
        finally:
            gmsh.finalize()
    return 0


if __name__ == "__main__":
    sys.exit(main())
