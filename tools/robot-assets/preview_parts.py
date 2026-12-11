# -*- coding: utf-8 -*-
"""将 out/ 下的 STL 渲染为三视图（正交投影，painter 排序软光栅），用于目视确认分件形状。

用法：python preview_parts.py [stl目录] [输出目录]
"""
import os
import struct
import sys

import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
STL_DIR = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, "out")
OUT_DIR = sys.argv[2] if len(sys.argv) > 2 else os.path.join(HERE, "preview")
VIEW = 520          # 每视图像素
PAD = 24
BG = (255, 255, 255)
FACE = (150, 160, 175)
EDGE = (90, 100, 115)


def load_stl_binary(path: str) -> np.ndarray:
    with open(path, "rb") as f:
        header = f.read(80)
        data = f.read(4)
        if len(data) < 4:
            return load_stl_ascii(path)
        (n,) = struct.unpack("<I", data)
        body = f.read(n * 50)
        if len(body) < n * 50:
            return load_stl_ascii(path)
        arr = np.frombuffer(body, dtype=np.uint8).reshape(n, 50)
        tris = arr[:, 12:48].copy().view("<f4").reshape(n, 3, 3).astype(np.float64)
        return tris


def load_stl_ascii(path: str) -> np.ndarray:
    vals = []
    with open(path, "r", errors="ignore") as f:
        for line in f:
            t = line.split()
            if t and t[0] == "vertex":
                vals.append([float(x) for x in t[1:4]])
    tris = np.array(vals, dtype=np.float64).reshape(-1, 3, 3)
    return tris


def load_stl(path: str) -> np.ndarray:
    with open(path, "rb") as f:
        head = f.read(512)
    if head.lstrip()[:5].lower() == b"solid" and b"facet" in head:
        return load_stl_ascii(path)
    return load_stl_binary(path)


def render_view(ax_img: ImageDraw.ImageDraw, tris: np.ndarray, ix: int, iy: int, iz: int,
                depth_sign: float, origin_x: float) -> None:
    """正交投影：屏幕 x=ix, y=iy，深度=iz（depth_sign 控制远近排序方向）。"""
    v = tris[:, :, [ix, iy]]
    depth = tris[:, :, iz].mean(axis=1) * depth_sign
    order = np.argsort(depth)
    lo = v.reshape(-1, 2).min(axis=0)
    hi = v.reshape(-1, 2).max(axis=0)
    span = (hi - lo).max()
    scale = (VIEW - 2 * PAD) / span
    center = (lo + hi) / 2
    offset = np.array([origin_x + VIEW / 2.0, VIEW / 2.0 + PAD])
    # 屏幕坐标 y 翻转
    pts = (v - center) * scale
    pts[:, :, 1] *= -1
    pts += offset
    for idx in order:
        tri = pts[idx]
        ax_img.polygon([tuple(p) for p in tri], fill=FACE)


def main() -> int:
    os.makedirs(OUT_DIR, exist_ok=True)
    for name in sorted(os.listdir(STL_DIR)):
        if not name.lower().endswith(".stl"):
            continue
        tris = load_stl(os.path.join(STL_DIR, name))
        if len(tris) == 0:
            continue
        # 网格过密时抽样，光栅预览不需要全部三角形
        if len(tris) > 40000:
            step = len(tris) // 40000
            tris = tris[::step]
        img = Image.new("RGB", (VIEW * 3 + PAD * 4, VIEW + 2 * PAD), BG)
        draw = ImageDraw.Draw(img)
        # 三视图：XY / XZ / YZ
        render_view(draw, tris, 0, 1, 2, 1.0, PAD)
        render_view(draw, tris, 0, 2, 1, 1.0, PAD * 2 + VIEW)
        render_view(draw, tris, 1, 2, 0, 1.0, PAD * 3 + VIEW * 2)
        out = os.path.join(OUT_DIR, name[:-4] + "_views.png")
        img.save(out)
        print("[预览]", out, f"tris={len(tris)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
