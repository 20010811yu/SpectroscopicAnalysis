# -*- coding: utf-8 -*-
"""IRB1200 关节分件 STEP → 二进制 STL 转换脚本。

用法：python convert_robot_meshes.py
- 读取 step/ 下的分件 STEP，按 rig 映射输出到 out/（随后复制到 Host 项目 Assets/Robot/）
- 同时打印各分件包围盒，用于确定关节轴点（mm 单位）
"""
import os
import sys

import gmsh

HERE = os.path.dirname(os.path.abspath(__file__))
STEP_DIR = os.path.join(HERE, "IRB1200_7-90_rev01_step_j")
OUT_DIR = os.path.join(HERE, "out")

# 分件 → 输出名映射（tilt 采用 Non-foundry 选项；Foundry 为防腐罩壳变体，暂不采用）
PARTS = [
    ("base_bottom.STEP", "base.stl"),
    ("base_stan.STEP", "base_column.stl"),
    ("swing.STEP", "upper_arm.stl"),
    ("lower arm_900.STEP", "lower_arm.stl"),
    ("tubular_(900).STEP", "wrist_tubular.stl"),
    ("disk_(900).STEP", "wrist_disk.stl"),
    ("tilt_(900)_Non-foundry option.STEP", "wrist_tilt.stl"),
    ("housing_900.STEP", "housing.stl"),
]

# 网格目标尺寸（mm）：可见面精度与三角数量的折中
MESH_SIZE_MAX = 5.0
MESH_SIZE_MIN = 2.0


def convert_one(src: str, dst: str) -> None:
    gmsh.initialize()
    try:
        gmsh.option.setNumber("General.Terminal", 1)
        gmsh.option.setNumber("General.Verbosity", 2)
        gmsh.merge(src)
        xmin, ymin, zmin, xmax, ymax, zmax = gmsh.model.getBoundingBox(-1, -1)
        gmsh.option.setNumber("Mesh.MeshSizeMax", MESH_SIZE_MAX)
        gmsh.option.setNumber("Mesh.MeshSizeMin", MESH_SIZE_MIN)
        gmsh.option.setNumber("Mesh.MeshSizeFromCurvature", 12)
        gmsh.model.mesh.generate(2)
        # STL 二进制写出
        gmsh.option.setNumber("Mesh.Binary", 1)
        gmsh.write(dst)
        # 统计三角数量（getElements 第三列为节点索引数组）
        data = gmsh.model.mesh.getElements(2)
        tri_count = sum(len(n) // 3 for n in data[2])
        size_mb = os.path.getsize(dst) / 1024.0 / 1024.0
        print(f"[OK] {os.path.basename(src)} -> {os.path.basename(dst)}  "
              f"tri={tri_count}  size={size_mb:.1f}MB")
        print(f"     bbox mm: X[{xmin:.1f},{xmax:.1f}] Y[{ymin:.1f},{ymax:.1f}] "
              f"Z[{zmin:.1f},{zmax:.1f}]  尺寸({xmax-xmin:.1f} x {ymax-ymin:.1f} x {zmax-zmin:.1f})")
    finally:
        gmsh.finalize()


def main() -> int:
    os.makedirs(OUT_DIR, exist_ok=True)
    total_tris = 0
    for src_name, dst_name in PARTS:
        src = os.path.join(STEP_DIR, src_name)
        dst = os.path.join(OUT_DIR, dst_name)
        if not os.path.exists(src):
            print(f"[跳过] 缺少文件：{src_name}")
            continue
        convert_one(src, dst)
    print("全部转换完成 ->", OUT_DIR)
    return 0


if __name__ == "__main__":
    sys.exit(main())
