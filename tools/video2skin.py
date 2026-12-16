#!/usr/bin/env python3
"""
NekoPing Video-to-Skin Sprite Sheet Converter (tools/video2skin.py)
------------------------------------------------------------------
Convert any chroma-key (green-screen) video from Google Flow / Veo / Runway / Kling
— or a chroma-key keyframe image — into a crystal-clear transparent PNG sprite sheet
and static thumbnail ready for NekoPing desktop pet skins.

Usage:
    # Convert a green-screen video into a transparent looping sprite sheet:
    python tools/video2skin.py video --input sleep.mp4 --output skins/my-skin/sheets/sleep.sheet.png \
        --fps 12 --frames 20 --size 200 --cols 5 --pingpong

    # Convert a single chroma-key image into a transparent 256x256 PNG sprite:
    python tools/video2skin.py image --input working.jpg --output skins/my-skin/expressions/working.png --size 256

Dependencies:
    pip install opencv-python pillow numpy scipy
"""

import argparse
import json
import math
import os
import sys
import cv2
import numpy as np
from PIL import Image
from scipy import ndimage


def chroma_key_rgba(bgr: np.ndarray, key_hue_low: int = 34, key_hue_high: int = 88,
                    sat_min: int = 55, val_min: int = 45, despill_strength: float = 1.0) -> np.ndarray:
    """
    Studio-grade chroma-key green screen removal with:
    1. HSV + green-dominance soft matte calculation
    2. Border-connected flood-fill so interior character colors are never accidentally punched out
    3. Edge-aware green despill so pastel/lavender hair never carries a green halo
    4. Subtle alpha anti-aliasing along silhouette edges
    """
    b = bgr[:, :, 0].astype(np.float32)
    g = bgr[:, :, 1].astype(np.float32)
    r = bgr[:, :, 2].astype(np.float32)

    hsv = cv2.cvtColor(bgr, cv2.COLOR_BGR2HSV)
    h = hsv[:, :, 0]
    s = hsv[:, :, 1]
    v = hsv[:, :, 2]

    # Green excess metric: positive whenever G significantly dominates max(R, B)
    rb_max = np.maximum(r, b)
    rb_avg = 0.5 * (r + b)
    green_excess = g - rb_max

    # Strong definite background mask
    is_green_hue = (h >= key_hue_low) & (h <= key_hue_high) & (s >= sat_min) & (v >= val_min)
    definite_bg = is_green_hue & (green_excess > 34.0)

    # Keep only background regions connected to the image border (or large clean holes between legs/arms)
    # Using border-seeded + secondary clean chroma holes
    h_img, w_img = definite_bg.shape
    labeled, num_features = ndimage.label(definite_bg)
    border_labels = set()
    border_labels.update(np.unique(labeled[0, :]).tolist())
    border_labels.update(np.unique(labeled[-1, :]).tolist())
    border_labels.update(np.unique(labeled[:, 0]).tolist())
    border_labels.update(np.unique(labeled[:, -1]).tolist())
    border_labels.discard(0)

    # Also allow clear green holes (e.g. gaps between hair strands, arms, legs) if very green
    very_green_hole = is_green_hue & (green_excess > 62.0) & (s >= 95)
    bg_mask = np.isin(labeled, list(border_labels)) | very_green_hole

    # Build a smooth soft-alpha ramp near background boundaries
    dist_from_bg = ndimage.distance_transform_edt(~bg_mask)
    edge_band = dist_from_bg <= 3.5

    alpha = np.where(bg_mask, 0.0, 255.0).astype(np.float32)

    # Soft feather on edge pixels that still contain green spill
    soft_green = np.clip((green_excess - 8.0) / 48.0, 0.0, 1.0)
    edge_alpha = np.where(
        edge_band & (green_excess > 8.0) & (h >= 28) & (h <= 96),
        255.0 * (1.0 - soft_green),
        alpha,
    )
    alpha = np.minimum(alpha, edge_alpha)

    # Slight 1px Gaussian smooth strictly on silhouette transition to remove jagged stair-stepping
    transition = (alpha > 0) & (alpha < 255) | (dist_from_bg <= 2.0)
    alpha_blur = cv2.GaussianBlur(alpha, (3, 3), 0.75)
    alpha = np.where(transition, alpha_blur, alpha)
    alpha = np.where(alpha < 14.0, 0.0, alpha)
    alpha = np.clip(alpha, 0.0, 255.0)

    # Despill: suppress reflected green along semi-transparent and border pixels
    if despill_strength > 0:
        despill_zone = (dist_from_bg <= 6.0) | (green_excess > 12.0)
        spill = np.maximum(0.0, g - rb_max)
        g_new = np.where(despill_zone, g - spill * (0.95 * despill_strength), g)
        # Mildly warm/neutralize extreme residual green tint on edge pixels
        g_cap = np.where(dist_from_bg <= 2.5, np.minimum(g_new, rb_avg + 14.0), g_new)
        g = np.clip(g_cap, 0.0, 255.0)

    rgba = np.stack([r, g, b, alpha], axis=-1).astype(np.uint8)
    return rgba


def keep_main_subject(rgba: np.ndarray, min_area_ratio: float = 0.0015) -> np.ndarray:
    """Remove tiny stray floating specks outside the character silhouette."""
    mask = rgba[:, :, 3] > 20
    labeled, num = ndimage.label(mask)
    if num <= 1:
        return rgba
    sizes = ndimage.sum(mask, labeled, range(1, num + 1))
    total = float(np.sum(sizes))
    if total <= 0:
        return rgba
    max_size = float(np.max(sizes))
    keep_ids = []
    for idx, sz in enumerate(sizes, start=1):
        if sz >= max_size * 0.015 or sz >= total * min_area_ratio:
            keep_ids.append(idx)
    if not keep_ids:
        return rgba
    keep_mask = np.isin(labeled, keep_ids)
    out = rgba.copy()
    out[~keep_mask, 3] = 0
    return out


def compute_tight_bbox(rgba_list):
    """Compute a unified bounding box across all frames so the character never jitters."""
    x_min, y_min = 10**9, 10**9
    x_max, y_max = -1, -1
    for rgba in rgba_list:
        ys, xs = np.where(rgba[:, :, 3] > 28)
        if len(xs) == 0:
            continue
        x_min = min(x_min, int(xs.min()))
        x_max = max(x_max, int(xs.max()))
        y_min = min(y_min, int(ys.min()))
        y_max = max(y_max, int(ys.max()))
    if x_max < x_min or y_max < y_min:
        h, w = rgba_list[0].shape[:2]
        return 0, 0, w, h
    return x_min, y_min, x_max + 1, y_max + 1


def fit_rgba_to_square(rgba: np.ndarray, bbox, target_size: int, pad_ratio: float = 0.06,
                       bottom_align: bool = True) -> Image.Image:
    """Crop using unified bbox and fit cleanly into target_size x target_size transparent square."""
    x0, y0, x1, y1 = bbox
    crop = rgba[y0:y1, x0:x1]
    im = Image.fromarray(crop, mode="RGBA")
    inner = int(round(target_size * (1.0 - 2.0 * pad_ratio)))
    scale = min(inner / float(im.width), inner / float(im.height))
    nw = max(1, int(round(im.width * scale)))
    nh = max(1, int(round(im.height * scale)))
    resized = im.resize((nw, nh), Image.LANCZOS)

    canvas = Image.new("RGBA", (target_size, target_size), (0, 0, 0, 0))
    ox = (target_size - nw) // 2
    if bottom_align:
        oy = target_size - nh - int(round(target_size * pad_ratio * 0.65))
    else:
        oy = (target_size - nh) // 2
    canvas.alpha_composite(resized, (ox, max(0, oy)))
    return canvas


def process_image(args):
    bgr = cv2.imread(args.input, cv2.IMREAD_COLOR)
    if bgr is None:
        raise RuntimeError("Failed to read image: " + args.input)
    rgba = keep_main_subject(chroma_key_rgba(bgr))
    bbox = compute_tight_bbox([rgba])
    out_im = fit_rgba_to_square(rgba, bbox, args.size, pad_ratio=args.pad, bottom_align=not args.center_align)
    os.makedirs(os.path.dirname(os.path.abspath(args.output)), exist_ok=True)
    out_im.save(args.output, "PNG", optimize=True)
    print(f"[image] Saved {args.output} ({args.size}x{args.size})")


def process_video(args):
    cap = cv2.VideoCapture(args.input)
    if not cap.isOpened():
        raise RuntimeError("Failed to open video: " + args.input)

    src_fps = cap.get(cv2.CAP_PROP_FPS) or 24.0
    total_frames = int(cap.get(cv2.CAP_PROP_FRAME_COUNT) or 0)
    duration_sec = total_frames / src_fps if src_fps > 0 else 0.0

    start_sec = max(0.0, args.start)
    end_sec = args.end if args.end > 0 else min(duration_sec, start_sec + args.duration)
    if end_sec <= start_sec:
        end_sec = duration_sec

    # Pick exact timestamps to sample
    n_frames = max(2, args.frames)
    if args.pingpong:
        # Half-cycle forward; WPF plays forward then reverse for 100% seamless loop
        timestamps = np.linspace(start_sec, end_sec, n_frames, endpoint=True)
    else:
        timestamps = np.linspace(start_sec, end_sec, n_frames, endpoint=False)

    sampled_rgba = []
    for ts in timestamps:
        frame_idx = int(round(ts * src_fps))
        frame_idx = max(0, min(max(0, total_frames - 1), frame_idx))
        cap.set(cv2.CAP_PROP_POS_FRAMES, frame_idx)
        ok, bgr = cap.read()
        if not ok or bgr is None:
            continue
        rgba = keep_main_subject(chroma_key_rgba(bgr))
        sampled_rgba.append(rgba)
    cap.release()

    if not sampled_rgba:
        raise RuntimeError("No frames decoded from video: " + args.input)

    bbox = compute_tight_bbox(sampled_rgba)
    frames_pil = [
        fit_rgba_to_square(fr, bbox, args.size, pad_ratio=args.pad, bottom_align=not args.center_align)
        for fr in sampled_rgba
    ]

    count = len(frames_pil)
    cols = max(1, min(args.cols, count))
    rows = int(math.ceil(count / float(cols)))

    sheet = Image.new("RGBA", (cols * args.size, rows * args.size), (0, 0, 0, 0))
    for i, fr in enumerate(frames_pil):
        c = i % cols
        r = i // cols
        sheet.alpha_composite(fr, (c * args.size, r * args.size))

    os.makedirs(os.path.dirname(os.path.abspath(args.output)), exist_ok=True)
    sheet.save(args.output, "PNG", optimize=True)

    # Optionally save first frame as crisp static fallback thumbnail
    if args.thumb:
        os.makedirs(os.path.dirname(os.path.abspath(args.thumb)), exist_ok=True)
        frames_pil[0].save(args.thumb, "PNG", optimize=True)

    meta = {
        "sheet": os.path.basename(args.output),
        "frameWidth": args.size,
        "frameHeight": args.size,
        "frameCount": count,
        "columns": cols,
        "rows": rows,
        "fps": args.fps,
        "loopMode": "pingpong" if args.pingpong else "loop",
        "sourceDurationSec": round(duration_sec, 2),
    }
    if args.meta:
        with open(args.meta, "w", encoding="utf-8") as f:
            json.dump(meta, f, indent=2)

    file_kb = os.path.getsize(args.output) / 1024.0
    print(f"[video] Saved {args.output} ({cols}x{rows} grid, {count} frames @ {args.fps}fps, {args.size}px, {file_kb:.1f} KB)")
    return meta


def main():
    parser = argparse.ArgumentParser(description="Convert chroma-key video/image into NekoPing transparent sprite sheets.")
    sub = parser.add_subparsers(dest="mode", required=True)

    p_img = sub.add_parser("image", help="Extract single transparent PNG sprite from a chroma-key image")
    p_img.add_argument("--input", "-i", required=True)
    p_img.add_argument("--output", "-o", required=True)
    p_img.add_argument("--size", type=int, default=256)
    p_img.add_argument("--pad", type=float, default=0.05)
    p_img.add_argument("--center-align", action="store_true")

    p_vid = sub.add_parser("video", help="Extract transparent PNG sprite sheet from a chroma-key video")
    p_vid.add_argument("--input", "-i", required=True)
    p_vid.add_argument("--output", "-o", required=True)
    p_vid.add_argument("--thumb", default="", help="Optional static PNG thumbnail output path")
    p_vid.add_argument("--meta", default="", help="Optional JSON metadata sidecar path")
    p_vid.add_argument("--size", type=int, default=192, help="Per-frame square pixel size")
    p_vid.add_argument("--frames", type=int, default=16, help="Total frames to extract")
    p_vid.add_argument("--fps", type=int, default=10, help="Target playback FPS for skin.json")
    p_vid.add_argument("--cols", type=int, default=4, help="Columns in sprite sheet grid")
    p_vid.add_argument("--start", type=float, default=0.25, help="Start offset in seconds")
    p_vid.add_argument("--end", type=float, default=0.0, help="End timestamp in seconds (0 = start + duration)")
    p_vid.add_argument("--duration", type=float, default=2.2, help="Clip duration in seconds when --end is 0")
    p_vid.add_argument("--pad", type=float, default=0.05)
    p_vid.add_argument("--pingpong", action="store_true", help="Mark animation as ping-pong for seamless looping")
    p_vid.add_argument("--center-align", action="store_true")

    args = parser.parse_args()
    if args.mode == "image":
        process_image(args)
    else:
        process_video(args)


if __name__ == "__main__":
    main()
