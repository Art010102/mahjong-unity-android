#!/usr/bin/env python3
"""Generate all art and audio for Unity Mahjong Solitaire.

PNG and WAV payloads are stored as base64 text because the repository is
pushed as text. Run: python3 tools/generate_assets.py
Previews (not for the repository) go to /tmp/mahjong-preview/.
"""
import base64
import io
import math
import wave
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[1]
ART_DIR = ROOT / "Assets/_Project/Resources/ArtB64"
AUDIO_DIR = ROOT / "Assets/_Project/Resources/AudioB64"
PREVIEW_DIR = Path("/tmp/mahjong-preview")
SERIF = "/usr/share/fonts/opentype/noto/NotoSerifCJK-Bold.ttc"
SANS = "/usr/share/fonts/opentype/noto/NotoSansCJK-Bold.ttc"
SR = 22050

# ---------------------------------------------------------------- helpers

def lerp(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(3))


def vgradient(w, h, stops):
    """stops: list of (pos0to1, rgb). Returns RGB image."""
    arr = np.zeros((h, w, 3), dtype=np.uint8)
    for y in range(h):
        t = y / max(1, h - 1)
        for i in range(len(stops) - 1):
            p0, c0 = stops[i]
            p1, c1 = stops[i + 1]
            if p0 <= t <= p1:
                arr[y, :, :] = lerp(c0, c1, (t - p0) / max(1e-6, p1 - p0))
                break
        else:
            arr[y, :, :] = stops[-1][1]
    return Image.fromarray(arr, "RGB")


def font(path, size):
    return ImageFont.truetype(path, int(size), index=0)


def draw_text_center(d, cx, cy, text, fnt, fill, stroke=0, stroke_fill=None):
    box = d.textbbox((0, 0), text, font=fnt, stroke_width=stroke)
    x = cx - (box[0] + box[2]) / 2
    y = cy - (box[1] + box[3]) / 2
    d.text((x, y), text, font=fnt, fill=fill, stroke_width=stroke,
           stroke_fill=stroke_fill or fill)
    return box


def write_b64(folder, name, payload: bytes):
    folder.mkdir(parents=True, exist_ok=True)
    path = folder / f"{name}.txt"
    path.write_text(base64.b64encode(payload).decode("ascii"))
    return path


def png_bytes(img, quantize=False):
    buf = io.BytesIO()
    if quantize:
        if img.mode == "RGBA":
            img = img.quantize(colors=256, method=Image.FASTOCTREE,
                               dither=Image.NONE)
        else:
            img = img.convert("RGB").quantize(colors=256,
                                               method=Image.MEDIANCUT,
                                               dither=Image.NONE)
    img.save(buf, "PNG", optimize=True, compress_level=9)
    return buf.getvalue()


def save_art(name, img, quantize=False):
    return write_b64(ART_DIR, name, png_bytes(img, quantize))


# ---------------------------------------------------------------- tiles

S = 2  # supersample factor for tiles
TW, TH = 288, 384
CREAM_TOP = (255, 250, 235)
CREAM_BOT = (243, 222, 183)
INK = (38, 42, 54)
TEAL = (28, 105, 96)
GREEN = (34, 139, 74)
GREEN_D = (18, 92, 52)
GREEN_L = (126, 199, 120)
BLUE = (30, 84, 168)
BLUE_L = (96, 155, 224)
RED = (198, 40, 44)
RED_D = (150, 24, 32)
GOLD = (184, 145, 72)


def tile_base():
    w, h = TW * S, TH * S
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    grad = vgradient(w, h, [(0, CREAM_TOP), (0.55, (252, 240, 211)),
                             (1, CREAM_BOT)]).convert("RGBA")
    mask = Image.new("L", (w, h), 0)
    md = ImageDraw.Draw(mask)
    md.rounded_rectangle([5 * S, 5 * S, w - 5 * S, h - 5 * S],
                         radius=30 * S, fill=255)
    img.paste(grad, (0, 0), mask)
    # soft top gloss, clipped to the tile
    gloss = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    gd = ImageDraw.Draw(gloss)
    gd.ellipse([-w * 0.25, -h * 0.34, w * 1.25, h * 0.30],
               fill=(255, 255, 255, 96))
    gloss = gloss.filter(ImageFilter.GaussianBlur(18 * S))
    gloss.putalpha(Image.composite(gloss.split()[3],
                                   Image.new("L", (w, h), 0), mask))
    img.alpha_composite(gloss)
    # warm shading along the bottom edge
    shade = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    sd = ImageDraw.Draw(shade)
    sd.rounded_rectangle([5 * S, h - 34 * S, w - 5 * S, h - 5 * S],
                         radius=28 * S, fill=(160, 116, 56, 70))
    shade = shade.filter(ImageFilter.GaussianBlur(10 * S))
    shade.putalpha(Image.composite(shade.split()[3],
                                   Image.new("L", (w, h), 0), mask))
    img.alpha_composite(shade)

    d = ImageDraw.Draw(img)
    d.rounded_rectangle([5 * S, 5 * S, w - 5 * S, h - 5 * S], radius=30 * S,
                        outline=(168, 132, 78, 255), width=3 * S)
    d.rounded_rectangle([17 * S, 17 * S, w - 17 * S, h - 17 * S],
                        radius=22 * S, outline=(47, 111, 106, 205), width=2 * S)
    d.rounded_rectangle([23 * S, 23 * S, w - 23 * S, h - 23 * S],
                        radius=18 * S, outline=(198, 164, 102, 160), width=1 * S)
    return img


def index_digit(img, n, color):
    d = ImageDraw.Draw(img)
    f = font(SANS, 27 * S)
    d.ellipse([29 * S, 27 * S, 61 * S, 59 * S], fill=color + (255,))
    draw_text_center(d, 45 * S, 44 * S, str(n), f, (255, 250, 238, 255))


def layout(n):
    """Positions in a 0..1 box for n pips."""
    if n == 1:
        return [(0.5, 0.5)]
    if n == 2:
        return [(0.5, 0.24), (0.5, 0.76)]
    if n == 3:
        return [(0.5, 0.18), (0.28, 0.62), (0.72, 0.62)]
    if n == 4:
        return [(x, y) for y in (0.26, 0.74) for x in (0.28, 0.72)]
    if n == 5:
        return [(x, y) for y in (0.22, 0.78) for x in (0.26, 0.74)] + [(0.5, 0.5)]
    if n == 6:
        return [(x, y) for y in (0.18, 0.5, 0.82) for x in (0.3, 0.7)]
    if n == 7:
        return [(0.5, 0.13)] + [(x, y) for y in (0.42, 0.68, 0.92)
                                for x in (0.3, 0.7)]
    if n == 8:
        return [(x, y) for y in (0.14, 0.38, 0.62, 0.86) for x in (0.3, 0.7)]
    return [(x, y) for y in (0.17, 0.5, 0.83) for x in (0.2, 0.5, 0.8)]


CONTENT = (44, 52, 244, 338)  # x0, y0, x1, y1 in tile units


def pip_points(n):
    x0, y0, x1, y1 = CONTENT
    return [(x0 + px * (x1 - x0), y0 + py * (y1 - y0)) for px, py in layout(n)]


def bamboo_stick(d, cx, cy, w, h, main=GREEN, dark=GREEN_D, light=GREEN_L):
    cx, cy, w, h = cx * S, cy * S, w * S, h * S
    d.rounded_rectangle([cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2],
                        radius=w * 0.42, fill=main + (255,),
                        outline=dark + (255,), width=2 * S)
    # inner light column
    d.rounded_rectangle([cx - w * 0.30, cy - h / 2 + 3 * S,
                         cx + w * 0.30, cy + h / 2 - 3 * S],
                        radius=w * 0.3, fill=light + (255,))
    # node bands
    for t in (-0.22, 0.22):
        y = cy + t * h
        d.line([cx - w / 2 + 2 * S, y, cx + w / 2 - 2 * S, y],
               fill=dark + (255,), width=3 * S)
        d.line([cx - w / 2 + 2 * S, y + 3 * S, cx + w / 2 - 2 * S, y + 3 * S],
               fill=(240, 255, 230, 200), width=1 * S)
    # centre vein and highlight
    d.line([cx, cy - h / 2 + 4 * S, cx, cy + h / 2 - 4 * S],
           fill=dark + (160,), width=1 * S)
    d.line([cx - w * 0.22, cy - h / 2 + 5 * S, cx - w * 0.22, cy + h / 2 - 5 * S],
           fill=(255, 255, 255, 150), width=2 * S)


def leaf(d, cx, cy, length, angle_deg, color):
    a = math.radians(angle_deg)
    pts = []
    for t in np.linspace(0, 1, 14):
        width = math.sin(math.pi * t) * length * 0.16
        px = cx + math.cos(a) * length * t
        py = cy + math.sin(a) * length * t
        pts.append((px - math.sin(a) * width, py + math.cos(a) * width))
    for t in np.linspace(1, 0, 14):
        width = math.sin(math.pi * t) * length * 0.16
        px = cx + math.cos(a) * length * t
        py = cy + math.sin(a) * length * t
        pts.append((px + math.sin(a) * width, py - math.cos(a) * width))
    d.polygon([(x * S, y * S) for x, y in pts], fill=color + (255,))


def draw_bird(img):
    d = ImageDraw.Draw(img)
    # tail feathers sweeping down-left, behind the body
    for dx, col in [(0, BLUE), (18, TEAL), (36, GREEN)]:
        d.polygon([(112 * S, 238 * S), ((52 + dx) * S, 336 * S),
                   ((80 + dx) * S, 344 * S), (136 * S, 254 * S)],
                  fill=col + (255,))
    # neck joining body to head
    d.polygon([(162 * S, 196 * S), (186 * S, 104 * S), (222 * S, 116 * S),
               (210 * S, 208 * S)], fill=(20, 128, 116, 255))
    # body: rotated ellipse with belly and wing
    body = Image.new("RGBA", (240 * S, 190 * S), (0, 0, 0, 0))
    bd = ImageDraw.Draw(body)
    bd.ellipse([14 * S, 26 * S, 226 * S, 168 * S], fill=(24, 138, 120, 255))
    bd.ellipse([58 * S, 82 * S, 218 * S, 172 * S], fill=(250, 214, 150, 255))
    bd.ellipse([34 * S, 34 * S, 178 * S, 140 * S], fill=(16, 96, 120, 255))
    bd.ellipse([54 * S, 48 * S, 162 * S, 122 * S], fill=(38, 150, 168, 255))
    for i in range(4):
        bd.arc([(58 + i * 9) * S, (50 + i * 7) * S, (158 - i * 5) * S,
                (126 - i * 3) * S], start=195, end=335,
               fill=(220, 245, 240, 200), width=3 * S)
    body = body.rotate(16, resample=Image.BICUBIC, expand=True)
    img.alpha_composite(body, (int(30 * S), int(138 * S)))
    d = ImageDraw.Draw(img)
    # head, crest, beak, eye
    d.ellipse([172 * S, 66 * S, 244 * S, 140 * S], fill=(20, 128, 116, 255))
    d.ellipse([190 * S, 86 * S, 240 * S, 138 * S], fill=(250, 214, 150, 255))
    for ang in (-80, -60, -40):
        a = math.radians(ang)
        ex, ey = 202 + 48 * math.cos(a), 72 + 48 * math.sin(a)
        d.line([202 * S, 72 * S, ex * S, ey * S], fill=RED + (255,),
               width=5 * S)
        d.ellipse([(ex - 7) * S, (ey - 7) * S, (ex + 7) * S, (ey + 7) * S],
                  fill=RED + (255,))
    d.polygon([(238 * S, 96 * S), (272 * S, 108 * S), (236 * S, 120 * S)],
              fill=(240, 150, 40, 255))
    d.ellipse([206 * S, 92 * S, 222 * S, 108 * S], fill=(20, 20, 28, 255))
    d.ellipse([211 * S, 95 * S, 217 * S, 101 * S], fill=(255, 255, 255, 255))
    # bamboo branch in front at the bottom, legs gripping it
    d.line([46 * S, 340 * S, 244 * S, 302 * S], fill=GREEN_D + (255,),
           width=10 * S)
    d.line([46 * S, 336 * S, 244 * S, 298 * S], fill=GREEN_L + (255,),
           width=3 * S)
    for x, y, ang in [(66, 334, -30), (224, 306, -48), (240, 304, -14)]:
        leaf(d, x, y, 48, ang, GREEN)
    for x, yb in [(148, 321), (180, 315)]:
        d.line([x * S, 292 * S, (x - 4) * S, yb * S],
               fill=(150, 96, 40, 255), width=5 * S)
        d.line([(x - 14) * S, yb * S, (x + 8) * S, yb * S],
               fill=(150, 96, 40, 255), width=4 * S)


def tile_bamboo(n):
    img = tile_base()
    if n == 1:
        draw_bird(img)
    else:
        d = ImageDraw.Draw(img)
        sizes = {2: (40, 96), 3: (38, 88), 4: (38, 92), 5: (36, 84),
                 6: (36, 76), 7: (34, 62), 8: (34, 60), 9: (32, 72)}
        w, h = sizes[n]
        pts = pip_points(n)
        for i, (x, y) in enumerate(pts):
            if n == 2:
                cols = (BLUE, BLUE_D := (18, 58, 120), BLUE_L) if i == 0 \
                    else (GREEN, GREEN_D, GREEN_L)
            elif n == 5 and i == 4:
                cols = (RED, RED_D, (244, 150, 140))
            elif n == 7 and i == 0:
                cols = (RED, RED_D, (244, 150, 140))
            elif i % 3 == 2 and n >= 6:
                cols = (BLUE, (18, 58, 120), BLUE_L)
            else:
                cols = (GREEN, GREEN_D, GREEN_L)
            bamboo_stick(d, x, y, w, h, *cols)
    index_digit(img, n, GREEN_D)
    return img.resize((TW, TH), Image.LANCZOS)


def circle_pip(d, cx, cy, r, main, dark, light):
    cx, cy, r = cx * S, cy * S, r * S
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=main + (255,),
              outline=dark + (255,), width=2 * S)
    d.ellipse([cx - r * 0.78, cy - r * 0.78, cx + r * 0.78, cy + r * 0.78],
              fill=(255, 252, 242, 255))
    d.ellipse([cx - r * 0.58, cy - r * 0.58, cx + r * 0.58, cy + r * 0.58],
              fill=light + (255,), outline=dark + (255,), width=1 * S)
    d.ellipse([cx - r * 0.36, cy - r * 0.36, cx + r * 0.36, cy + r * 0.36],
              fill=(255, 252, 242, 255))
    d.ellipse([cx - r * 0.20, cy - r * 0.20, cx + r * 0.20, cy + r * 0.20],
              fill=dark + (255,))
    for k in range(8):
        a = k * math.pi / 4
        px, py = cx + math.cos(a) * r * 0.68, cy + math.sin(a) * r * 0.68
        d.ellipse([px - 2.4 * S, py - 2.4 * S, px + 2.4 * S, py + 2.4 * S],
                  fill=main + (255,))


def tile_circles(n):
    img = tile_base()
    d = ImageDraw.Draw(img)
    palette = [(BLUE, (18, 58, 120), BLUE_L), (GREEN, GREEN_D, GREEN_L),
               (RED, RED_D, (244, 150, 140))]
    if n == 1:
        cx, cy = 144, 196
        for r, col in [(104, BLUE), (86, GREEN), (68, RED), (50, BLUE)]:
            d.ellipse([(cx - r) * S, (cy - r) * S, (cx + r) * S, (cy + r) * S],
                      outline=col + (255,), width=13 * S)
        d.ellipse([(cx - 30) * S, (cy - 30) * S, (cx + 30) * S, (cy + 30) * S],
                  fill=RED + (255,))
        d.ellipse([(cx - 12) * S, (cy - 12) * S, (cx + 12) * S, (cy + 12) * S],
                  fill=(255, 226, 170, 255))
        for k in range(12):
            a = k * math.pi / 6
            px, py = cx + math.cos(a) * 95, cy + math.sin(a) * 95
            d.ellipse([(px - 6) * S, (py - 6) * S, (px + 6) * S, (py + 6) * S],
                      fill=GOLD + (255,))
    else:
        radii = {2: 46, 3: 42, 4: 42, 5: 40, 6: 36, 7: 32, 8: 30, 9: 34}
        for i, (x, y) in enumerate(pip_points(n)):
            if n == 5 and i == 4:
                col = palette[2]
            elif n == 2:
                col = palette[i % 2]
            else:
                col = palette[i % 3]
            circle_pip(d, x, y, radii[n], *col)
    index_digit(img, n, (18, 58, 120))
    return img.resize((TW, TH), Image.LANCZOS)


NUMERALS = "一二三四五六七八九"


def tile_characters(n):
    img = tile_base()
    d = ImageDraw.Draw(img)
    draw_text_center(d, 144 * S, 112 * S, NUMERALS[n - 1],
                     font(SERIF, 122 * S), (26, 52, 110, 255))
    d.line([74 * S, 186 * S, 214 * S, 186 * S], fill=GOLD + (200,),
           width=2 * S)
    draw_text_center(d, 144 * S, 272 * S, "萬", font(SERIF, 138 * S),
                     RED + (255,))
    index_digit(img, n, RED_D)
    return img.resize((TW, TH), Image.LANCZOS)


def tile_glyph(glyph, color, size=196, cy=196):
    img = tile_base()
    d = ImageDraw.Draw(img)
    draw_text_center(d, 144 * S, cy * S, glyph, font(SERIF, size * S),
                     color + (255,))
    return img


def tile_white_dragon():
    img = tile_base()
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([58 * S, 66 * S, 230 * S, 318 * S], radius=14 * S,
                        outline=BLUE + (255,), width=9 * S)
    d.rounded_rectangle([78 * S, 86 * S, 210 * S, 298 * S], radius=10 * S,
                        outline=BLUE_L + (255,), width=4 * S)
    for cx, cy in [(58, 66), (230, 66), (58, 318), (230, 318)]:
        d.polygon([(cx * S, (cy - 16) * S), ((cx + 16) * S, cy * S),
                   (cx * S, (cy + 16) * S), ((cx - 16) * S, cy * S)],
                  fill=BLUE + (255,))
        d.ellipse([(cx - 5) * S, (cy - 5) * S, (cx + 5) * S, (cy + 5) * S],
                  fill=(255, 250, 238, 255))
    cx, cy = 144, 192
    d.polygon([(cx * S, (cy - 52) * S), ((cx + 52) * S, cy * S),
               (cx * S, (cy + 52) * S), ((cx - 52) * S, cy * S)],
              outline=BLUE + (255,), width=6 * S)
    d.ellipse([(cx - 17) * S, (cy - 17) * S, (cx + 17) * S, (cy + 17) * S],
              fill=RED + (255,))
    d.ellipse([(cx - 6) * S, (cy - 6) * S, (cx + 6) * S, (cy + 6) * S],
              fill=(255, 226, 170, 255))
    return img.resize((TW, TH), Image.LANCZOS)


def blossom(d, cx, cy, r, petal, centre):
    for k in range(5):
        a = -math.pi / 2 + k * 2 * math.pi / 5
        px, py = cx + math.cos(a) * r * 0.62, cy + math.sin(a) * r * 0.62
        d.ellipse([(px - r * 0.55) * S, (py - r * 0.55) * S,
                   (px + r * 0.55) * S, (py + r * 0.55) * S],
                  fill=petal + (255,))
    d.ellipse([(cx - r * 0.3) * S, (cy - r * 0.3) * S,
               (cx + r * 0.3) * S, (cy + r * 0.3) * S], fill=centre + (255,))


def flower_motif(d, kind):
    if kind == 0:  # plum branch with large blossoms
        d.line([52 * S, 344 * S, 132 * S, 252 * S, 228 * S, 282 * S],
               fill=(96, 58, 44, 255), width=11 * S, joint="curve")
        d.line([132 * S, 252 * S, 104 * S, 196 * S],
               fill=(96, 58, 44, 255), width=7 * S)
        blossom(d, 104, 282, 46, (244, 150, 178), (255, 226, 140))
        blossom(d, 186, 258, 40, (250, 182, 200), (255, 226, 140))
        blossom(d, 222, 316, 30, (240, 128, 164), (255, 240, 190))
        blossom(d, 66, 326, 26, (250, 200, 214), (255, 226, 140))
        blossom(d, 100, 200, 24, (250, 190, 208), (255, 226, 140))
    elif kind == 1:  # orchid
        for ang, ln in [(-162, 104), (-128, 118), (-52, 118), (-18, 104)]:
            leaf(d, 144, 342, ln, ang, GREEN)
        for cx, cy in [(96, 252), (144, 226), (192, 252)]:
            d.line([144 * S, 342 * S, cx * S, (cy + 18) * S],
                   fill=GREEN_D + (255,), width=5 * S)
        for cx, cy, r in [(96, 248, 38), (144, 220, 44), (192, 248, 38)]:
            blossom(d, cx, cy, r, (168, 116, 214), (255, 240, 200))
            d.ellipse([(cx - 8) * S, (cy + 6) * S, (cx + 8) * S,
                       (cy + 24) * S], fill=(110, 64, 170, 255))
    elif kind == 2:  # chrysanthemum
        d.line([144 * S, 344 * S, 144 * S, 300 * S], fill=GREEN_D + (255,),
               width=8 * S)
        leaf(d, 144, 330, 70, 198, GREEN)
        leaf(d, 144, 338, 70, -18, GREEN)
        for ring, (r, col) in enumerate([(78, (240, 150, 40)),
                                         (58, (250, 190, 60)),
                                         (38, (252, 220, 110))]):
            count = 16 - ring * 3
            for k in range(count):
                a = k * 2 * math.pi / count + ring * 0.2
                px, py = 144 + math.cos(a) * r * 0.62, 252 + math.sin(a) * r * 0.62
                d.ellipse([(px - r * 0.34) * S, (py - r * 0.34) * S,
                           (px + r * 0.34) * S, (py + r * 0.34) * S],
                          fill=col + (255,))
        d.ellipse([122 * S, 230 * S, 166 * S, 274 * S],
                  fill=(198, 110, 30, 255))
        d.ellipse([134 * S, 242 * S, 154 * S, 262 * S],
                  fill=(226, 140, 52, 255))
    else:  # bamboo grove
        for x, top in [(92, 206), (144, 182), (196, 214)]:
            bamboo_stick(d, x, (top + 344) / 2, 36, 344 - top)
        for x, y, ang in [(92, 220, -142), (92, 252, -28), (144, 198, -152),
                          (144, 232, -24), (196, 228, -140), (196, 262, -34)]:
            leaf(d, x, y, 66, ang, GREEN)


def season_motif(d, kind):
    if kind == 0:
        blossom(d, 88, 308, 24, (250, 182, 200), (255, 226, 140))
        blossom(d, 144, 326, 28, (244, 150, 178), (255, 240, 190))
        blossom(d, 200, 308, 24, (250, 200, 214), (255, 226, 140))
    elif kind == 1:
        cx, cy = 144, 312
        for k in range(12):
            a = k * math.pi / 6
            d.line([(cx + math.cos(a) * 30) * S, (cy + math.sin(a) * 30) * S,
                    (cx + math.cos(a) * 46) * S, (cy + math.sin(a) * 46) * S],
                   fill=(240, 150, 40, 255), width=6 * S)
        d.ellipse([(cx - 27) * S, (cy - 27) * S, (cx + 27) * S,
                   (cy + 27) * S], fill=(252, 196, 64, 255))
    elif kind == 2:
        maple = [(0, -40), (8, -19), (25, -32), (21, -11), (40, -13),
                 (25, 2), (38, 13), (17, 13), (21, 32), (6, 19), (3, 40),
                 (-3, 40), (-6, 19), (-21, 32), (-17, 13), (-38, 13),
                 (-25, 2), (-40, -13), (-21, -11), (-25, -32), (-8, -19)]
        for cx, cy, col in [(88, 306, (216, 96, 36)), (144, 326, (198, 52, 40)),
                            (200, 306, (240, 150, 40))]:
            d.polygon([((cx + px) * S, (cy + py) * S) for px, py in maple],
                      fill=col + (255,))
            d.line([cx * S, (cy + 36) * S, cx * S, (cy + 48) * S],
                   fill=(140, 70, 30, 255), width=4 * S)
    else:
        cx, cy = 144, 314
        for k in range(6):
            a = k * math.pi / 3
            ex, ey = cx + math.cos(a) * 40, cy + math.sin(a) * 40
            d.line([cx * S, cy * S, ex * S, ey * S], fill=BLUE_L + (255,),
                   width=6 * S)
            for t in (0.55, 0.8):
                bx, by = cx + math.cos(a) * 40 * t, cy + math.sin(a) * 40 * t
                for sgn in (-1, 1):
                    ba = a + sgn * 0.7
                    d.line([bx * S, by * S, (bx + math.cos(ba) * 14) * S,
                            (by + math.sin(ba) * 14) * S],
                           fill=BLUE_L + (255,), width=4 * S)
        d.ellipse([(cx - 8) * S, (cy - 8) * S, (cx + 8) * S, (cy + 8) * S],
                  fill=BLUE + (255,))


def make_tiles():
    tiles = []
    for n in range(1, 10):
        tiles.append(tile_bamboo(n))
    for n in range(1, 10):
        tiles.append(tile_circles(n))
    for n in range(1, 10):
        tiles.append(tile_characters(n))
    for glyph in "東南西北":
        tiles.append(tile_glyph(glyph, INK).resize((TW, TH), Image.LANCZOS))
    tiles.append(tile_glyph("中", RED).resize((TW, TH), Image.LANCZOS))
    tiles.append(tile_glyph("發", GREEN_D).resize((TW, TH), Image.LANCZOS))
    tiles.append(tile_white_dragon())
    flower_cols = [(198, 64, 110), (110, 64, 170), (198, 110, 30), GREEN_D]
    for i, glyph in enumerate("梅蘭菊竹"):
        img = tile_glyph(glyph, flower_cols[i], size=100, cy=96)
        flower_motif(ImageDraw.Draw(img), i)
        tiles.append(img.resize((TW, TH), Image.LANCZOS))
    season_cols = [(198, 64, 110), (28, 128, 72), (198, 76, 32), (30, 84, 168)]
    for i, glyph in enumerate("春夏秋冬"):
        img = tile_glyph(glyph, season_cols[i], size=168, cy=156)
        season_motif(ImageDraw.Draw(img), i)
        tiles.append(img.resize((TW, TH), Image.LANCZOS))
    assert len(tiles) == 42
    return tiles


# ---------------------------------------------------------------- backgrounds

BW, BH = 1080, 1920


def ridge_layer(base_y, amp, color, seed, alpha=255):
    rng = np.random.default_rng(seed)
    xs = np.linspace(0, BW, 25)
    ctrl = rng.normal(0, 1, 25)
    ctrl = np.convolve(np.pad(ctrl, 2, mode="edge"),
                       np.ones(5) / 5, mode="valid")
    ctrl = ctrl / (np.max(np.abs(ctrl)) + 1e-6)
    ys = base_y + ctrl * amp + 60 * np.sin(xs / BW * 3.1 + seed)
    layer = Image.new("RGBA", (BW, BH), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    pts = list(zip(xs.tolist(), ys.tolist())) + [(BW, BH), (0, BH)]
    d.polygon(pts, fill=color + (alpha,))
    return layer


def fog_band(img, y, height, alpha):
    layer = Image.new("RGBA", (BW, BH), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    d.ellipse([-200, y - height / 2, BW + 200, y + height / 2],
              fill=(235, 242, 248, alpha))
    layer = layer.filter(ImageFilter.GaussianBlur(46))
    img.alpha_composite(layer)


def pagoda(img, cx, base_y, scale, color, lit):
    layer = Image.new("RGBA", (BW, BH), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    tiers = 5
    tier_h = 118 * scale
    for i in range(tiers):
        t = i / (tiers - 1)
        w = (300 - 150 * t) * scale
        y_base = base_y - i * tier_h
        body_h = 74 * scale
        # body
        d.rectangle([cx - w * 0.34, y_base - body_h, cx + w * 0.34, y_base],
                    fill=color + (255,))
        if lit:
            for wx in (-0.18, 0.0, 0.18):
                d.rectangle([cx + wx * w - 9 * scale, y_base - body_h * 0.68,
                             cx + wx * w + 9 * scale, y_base - body_h * 0.30],
                            fill=(255, 196, 96, 235))
        # roof with upturned eaves
        ry = y_base - body_h
        roof = [(cx - w / 2, ry - 26 * scale), (cx - w * 0.36, ry + 6 * scale),
                (cx, ry - 52 * scale), (cx + w * 0.36, ry + 6 * scale),
                (cx + w / 2, ry - 26 * scale), (cx + w * 0.40, ry + 16 * scale),
                (cx - w * 0.40, ry + 16 * scale)]
        d.polygon(roof, fill=color + (255,))
    top_y = base_y - (tiers - 1) * tier_h - 74 * scale - 52 * scale
    d.line([cx, top_y, cx, top_y - 92 * scale], fill=color + (255,),
           width=max(3, int(7 * scale)))
    for i in range(4):
        yy = top_y - (18 + i * 20) * scale
        r = (16 - i * 3) * scale
        d.ellipse([cx - r, yy - r * 0.5, cx + r, yy + r * 0.5],
                  fill=color + (255,))
    img.alpha_composite(layer)


def bamboo_edge(img, side, color, seed, alpha=218):
    rng = np.random.default_rng(seed)
    layer = Image.new("RGBA", (BW, BH), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    for i in range(4):
        if side == "left":
            x = 16 + i * 40 + rng.normal(0, 7)
            lean = rng.normal(26, 10)
        else:
            x = BW - 16 - i * 40 + rng.normal(0, 7)
            lean = rng.normal(-26, 10)
        wdt = 15 - i * 1.8
        d.line([x, BH + 40, x + lean, -60], fill=color + (alpha,),
               width=int(wdt))
        for yy in range(120, BH, 210):
            t = yy / BH
            xx = x + lean * (1 - t)
            d.line([xx - wdt / 2, yy, xx + wdt / 2, yy],
                   fill=(0, 0, 0, 70), width=5)
        for _ in range(7):
            yy = rng.uniform(60, BH * 0.72)
            t = yy / BH
            xx = x + lean * (1 - t)
            direction = 1 if side == "left" else -1
            ang = rng.uniform(-52, 8) if direction > 0 else rng.uniform(172, 232)
            length = rng.uniform(90, 175)
            a = math.radians(ang)
            pts = []
            for tt in np.linspace(0, 1, 12):
                wid = math.sin(math.pi * tt) * length * 0.10
                px = xx + math.cos(a) * length * tt
                py = yy + math.sin(a) * length * tt + 34 * tt * tt
                pts.append((px - math.sin(a) * wid, py + math.cos(a) * wid))
            for tt in np.linspace(1, 0, 12):
                wid = math.sin(math.pi * tt) * length * 0.10
                px = xx + math.cos(a) * length * tt
                py = yy + math.sin(a) * length * tt + 34 * tt * tt
                pts.append((px + math.sin(a) * wid, py - math.cos(a) * wid))
            d.polygon(pts, fill=color + (alpha,))
    layer = layer.filter(ImageFilter.GaussianBlur(1.2))
    img.alpha_composite(layer)


def vignette(img, strength):
    y, x = np.mgrid[0:BH, 0:BW]
    dist = np.sqrt(((x - BW / 2) / (BW * 0.72)) ** 2 +
                   ((y - BH / 2) / (BH * 0.72)) ** 2)
    alpha = np.clip((dist - 0.55) * strength, 0, 200).astype(np.uint8)
    black = Image.new("RGBA", (BW, BH), (4, 8, 16, 255))
    black.putalpha(Image.fromarray(alpha))
    img.alpha_composite(black)


def make_background(menu=True):
    if menu:
        img = vgradient(BW, BH, [(0, (24, 30, 72)), (0.30, (66, 92, 138)),
                                 (0.46, (222, 146, 112)),
                                 (0.58, (252, 202, 142)),
                                 (0.74, (120, 110, 116)),
                                 (1, (36, 62, 84))]).convert("RGBA")
    else:
        img = vgradient(BW, BH, [(0, (10, 22, 40)), (0.45, (18, 48, 66)),
                                 (0.75, (24, 66, 78)),
                                 (1, (12, 34, 46))]).convert("RGBA")
    d = ImageDraw.Draw(img)
    rng = np.random.default_rng(7 if menu else 11)
    for _ in range(150 if menu else 90):
        x, y = rng.uniform(0, BW), rng.uniform(0, BH * 0.42)
        r = rng.uniform(1, 3.2)
        a = int(rng.uniform(70, 210))
        d.ellipse([x - r, y - r, x + r, y + r], fill=(255, 250, 230, a))
    # moon / low sun with glow
    mx, my, mr = (728, 336, 92) if menu else (786, 286, 66)
    glow = Image.new("RGBA", (BW, BH), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.ellipse([mx - mr * 3.2, my - mr * 3.2, mx + mr * 3.2, my + mr * 3.2],
               fill=(255, 214, 150, 110) if menu else (210, 228, 245, 80))
    img.alpha_composite(glow.filter(ImageFilter.GaussianBlur(90)))
    d = ImageDraw.Draw(img)
    d.ellipse([mx - mr, my - mr, mx + mr, my + mr],
              fill=(255, 238, 200, 255) if menu else (232, 240, 248, 255))
    if not menu:
        d.ellipse([mx - mr * 0.25, my - mr * 1.08, mx + mr * 1.25,
                   my + mr * 0.92], fill=(14, 34, 56, 255))
    else:
        for cx, cy, r in [(698, 306, 16), (756, 368, 12), (734, 276, 9)]:
            d.ellipse([cx - r, cy - r, cx + r, cy + r],
                      fill=(242, 214, 168, 160))

    layers = [
        (900, 140, (96, 112, 152) if menu else (34, 66, 88), 3, 195),
        (1100, 165, (62, 90, 124) if menu else (26, 56, 76), 5, 228),
        (1310, 175, (40, 72, 98) if menu else (20, 46, 64), 8, 255),
        (1550, 165, (25, 53, 73) if menu else (15, 38, 54), 13, 255),
        (1790, 145, (14, 36, 52) if menu else (10, 28, 42), 17, 255),
    ]
    for i, (base_y, amp, col, seed, alpha) in enumerate(layers):
        layer = ridge_layer(base_y, amp, col, seed, alpha)
        layer = layer.filter(ImageFilter.GaussianBlur(3 if i < 2 else 1.2))
        img.alpha_composite(layer)
        if i < 3:
            fog_band(img, base_y + 90, 150, 62 if menu else 44)
    # pagoda on the right hill
    if menu:
        pagoda(img, 700, 1490, 0.98, (16, 30, 48), lit=True)
    else:
        pagoda(img, 796, 1400, 0.78, (10, 26, 40), lit=False)
    fog_band(img, 1560, 190, 48 if menu else 36)
    bamboo_edge(img, "left", (10, 34, 34) if menu else (8, 28, 32), 21)
    bamboo_edge(img, "right", (10, 34, 34) if menu else (8, 28, 32), 23)
    # drifting petals on the menu only
    if menu:
        d = ImageDraw.Draw(img)
        rng = np.random.default_rng(31)
        for _ in range(46):
            x, y = rng.uniform(60, BW - 60), rng.uniform(120, BH * 0.8)
            r = rng.uniform(6, 15)
            a = rng.uniform(0, math.pi)
            pts = [(x + math.cos(a + k * math.pi / 2) * r * (1 if k % 2 == 0 else 0.45),
                    y + math.sin(a + k * math.pi / 2) * r * (1 if k % 2 == 0 else 0.45))
                   for k in range(4)]
            d.polygon(pts, fill=(250, 190, 205, int(rng.uniform(90, 190))))
    vignette(img, 260 if menu else 220)
    return img.convert("RGB")


# ---------------------------------------------------------------- icons

IS = 4  # supersample factor for icons
CREAM = (255, 248, 230)
DARK = (22, 44, 52)
GOLD_I = (250, 196, 64)


def icon_canvas():
    return Image.new("RGBA", (192 * IS, 192 * IS), (0, 0, 0, 0))


def finish_icon(img):
    return img.resize((192, 192), Image.LANCZOS)


def star_points(cx, cy, r_out, r_in=None):
    r_in = r_in or r_out * 0.46
    pts = []
    for k in range(10):
        a = -math.pi / 2 + k * math.pi / 5
        r = r_out if k % 2 == 0 else r_in
        pts.append(((cx + math.cos(a) * r) * IS, (cy + math.sin(a) * r) * IS))
    return pts


def thick_line(d, pts, color, width):
    d.line([(x * IS, y * IS) for x, y in pts], fill=color + (255,),
           width=int(width * IS), joint="curve")
    for x, y in (pts[0], pts[-1]):
        r = width / 2
        d.ellipse([(x - r) * IS, (y - r) * IS, (x + r) * IS, (y + r) * IS],
                  fill=color + (255,))


def arrow_head(d, tip, angle_deg, size, color):
    a = math.radians(angle_deg)
    pts = [tip]
    for sgn in (-1, 1):
        ba = a + math.pi + sgn * 0.62
        pts.append((tip[0] + math.cos(ba) * size,
                    tip[1] + math.sin(ba) * size))
    d.polygon([(x * IS, y * IS) for x, y in pts], fill=color + (255,))


def arc_pts(cx, cy, r, start, end, n=40):
    return [(cx + math.cos(math.radians(t)) * r,
             cy + math.sin(math.radians(t)) * r)
            for t in np.linspace(start, end, n)]


def make_icons():
    icons = {}

    # hint: light bulb
    img = icon_canvas(); d = ImageDraw.Draw(img)
    for ang in range(-160, -19, 28):
        a = math.radians(ang)
        thick_line(d, [(96 + math.cos(a) * 62, 88 + math.sin(a) * 62),
                       (96 + math.cos(a) * 80, 88 + math.sin(a) * 80)],
                   GOLD_I, 9)
    d.ellipse([48 * IS, 34 * IS, 144 * IS, 130 * IS],
              fill=(255, 222, 110, 255), outline=DARK + (255,), width=5 * IS)
    d.ellipse([66 * IS, 50 * IS, 98 * IS, 84 * IS], fill=(255, 248, 205, 220))
    thick_line(d, [(84, 112), (96, 88), (108, 112)], (198, 120, 30), 6)
    d.rounded_rectangle([76 * IS, 128 * IS, 116 * IS, 158 * IS], radius=7 * IS,
                        fill=(150, 160, 170, 255), outline=DARK + (255,),
                        width=4 * IS)
    for yy in (138, 148):
        d.line([78 * IS, yy * IS, 114 * IS, yy * IS], fill=DARK + (255,),
               width=4 * IS)
    d.rounded_rectangle([86 * IS, 158 * IS, 106 * IS, 170 * IS], radius=5 * IS,
                        fill=DARK + (255,))
    icons["icon_hint"] = finish_icon(img)

    # undo
    img = icon_canvas(); d = ImageDraw.Draw(img)
    pts = arc_pts(104, 100, 56, -128, 148)
    thick_line(d, pts, DARK, 25)
    thick_line(d, pts, CREAM, 15)
    arrow_head(d, (34, 62), 180, 42, DARK)
    arrow_head(d, (38, 62), 180, 34, CREAM)
    icons["icon_undo"] = finish_icon(img)

    # shuffle
    img = icon_canvas(); d = ImageDraw.Draw(img)
    for flip in (0, 1):
        y0, y1 = (58, 134) if flip == 0 else (134, 58)
        pts = [(30, y0), (78, y0), (118, y1), (146, y1)]
        thick_line(d, pts, DARK, 24)
        thick_line(d, pts, CREAM, 14)
        arrow_head(d, (170, y1), 0, 40, DARK)
        arrow_head(d, (166, y1), 0, 32, CREAM)
    icons["icon_shuffle"] = finish_icon(img)

    # pause / play
    img = icon_canvas(); d = ImageDraw.Draw(img)
    for x in (56, 112):
        d.rounded_rectangle([x * IS, 40 * IS, (x + 26) * IS, 152 * IS],
                            radius=9 * IS, fill=CREAM + (255,),
                            outline=DARK + (255,), width=5 * IS)
    icons["icon_pause"] = finish_icon(img)

    img = icon_canvas(); d = ImageDraw.Draw(img)
    d.polygon([(62 * IS, 38 * IS), (62 * IS, 154 * IS), (156 * IS, 96 * IS)],
              fill=CREAM + (255,), outline=DARK + (255,), width=5 * IS)
    icons["icon_play"] = finish_icon(img)

    # stars
    img = icon_canvas(); d = ImageDraw.Draw(img)
    d.polygon(star_points(96, 100, 76), fill=GOLD_I + (255,),
              outline=(168, 108, 20, 255), width=5 * IS)
    icons["icon_star"] = finish_icon(img)

    img = icon_canvas(); d = ImageDraw.Draw(img)
    d.polygon(star_points(96, 100, 76), fill=(120, 132, 142, 255),
              outline=(70, 82, 92, 255), width=5 * IS)
    icons["icon_star_empty"] = finish_icon(img)

    # lock
    img = icon_canvas(); d = ImageDraw.Draw(img)
    thick_line(d, arc_pts(96, 88, 40, 180, 360), DARK, 26)
    thick_line(d, arc_pts(96, 88, 40, 180, 360), (190, 198, 206), 15)
    d.rounded_rectangle([44 * IS, 88 * IS, 148 * IS, 164 * IS], radius=14 * IS,
                        fill=GOLD_I + (255,), outline=DARK + (255,),
                        width=5 * IS)
    d.ellipse([84 * IS, 108 * IS, 108 * IS, 132 * IS], fill=DARK + (255,))
    d.polygon([(90 * IS, 124 * IS), (102 * IS, 124 * IS), (106 * IS, 148 * IS),
               (86 * IS, 148 * IS)], fill=DARK + (255,))
    icons["icon_lock"] = finish_icon(img)

    # sound on / off
    for name, on in [("icon_sound_on", True), ("icon_sound_off", False)]:
        img = icon_canvas(); d = ImageDraw.Draw(img)
        speaker = [(34, 78), (66, 78), (108, 44), (108, 148), (66, 114),
                   (34, 114)]
        d.polygon([(x * IS, y * IS) for x, y in speaker], fill=CREAM + (255,),
                  outline=DARK + (255,), width=5 * IS)
        if on:
            for r in (34, 54):
                thick_line(d, arc_pts(112, 96, r, -52, 52), DARK, 19)
                thick_line(d, arc_pts(112, 96, r, -52, 52), CREAM, 10)
        else:
            thick_line(d, [(126, 70), (168, 122)], DARK, 22)
            thick_line(d, [(168, 70), (126, 122)], DARK, 22)
            thick_line(d, [(126, 70), (168, 122)], (226, 76, 70), 12)
            thick_line(d, [(168, 70), (126, 122)], (226, 76, 70), 12)
        icons[name] = finish_icon(img)

    # back chevron
    img = icon_canvas(); d = ImageDraw.Draw(img)
    thick_line(d, [(126, 38), (62, 96), (126, 154)], DARK, 34)
    thick_line(d, [(126, 38), (62, 96), (126, 154)], CREAM, 21)
    icons["icon_back"] = finish_icon(img)

    # home
    img = icon_canvas(); d = ImageDraw.Draw(img)
    d.polygon([(96 * IS, 30 * IS), (166 * IS, 94 * IS), (146 * IS, 94 * IS),
               (146 * IS, 160 * IS), (46 * IS, 160 * IS), (46 * IS, 94 * IS),
               (26 * IS, 94 * IS)], fill=CREAM + (255,),
              outline=DARK + (255,), width=5 * IS)
    d.rounded_rectangle([80 * IS, 116 * IS, 112 * IS, 160 * IS], radius=6 * IS,
                        fill=(198, 76, 60, 255))
    icons["icon_home"] = finish_icon(img)

    # restart
    img = icon_canvas(); d = ImageDraw.Draw(img)
    pts = arc_pts(96, 100, 58, -40, 300)
    thick_line(d, pts, DARK, 26)
    thick_line(d, pts, CREAM, 16)
    tip = (96 + math.cos(math.radians(-40)) * 58,
           100 + math.sin(math.radians(-40)) * 58)
    arrow_head(d, tip, 50, 44, DARK)
    arrow_head(d, tip, 50, 35, CREAM)
    icons["icon_restart"] = finish_icon(img)

    # levels grid
    img = icon_canvas(); d = ImageDraw.Draw(img)
    cols = [(244, 150, 178), GOLD_I, (96, 190, 150), (96, 155, 224)]
    for i, (x, y) in enumerate([(38, 38), (104, 38), (38, 104), (104, 104)]):
        d.rounded_rectangle([x * IS, y * IS, (x + 52) * IS, (y + 52) * IS],
                            radius=12 * IS, fill=cols[i] + (255,),
                            outline=DARK + (255,), width=5 * IS)
    icons["icon_levels"] = finish_icon(img)

    # trophy
    img = icon_canvas(); d = ImageDraw.Draw(img)
    for sgn in (-1, 1):
        pts = arc_pts(96 + sgn * 52, 76, 30, -90 if sgn > 0 else 90,
                      90 if sgn > 0 else 270)
        thick_line(d, pts, (168, 108, 20), 17)
        thick_line(d, pts, GOLD_I, 9)
    d.polygon([(52 * IS, 34 * IS), (140 * IS, 34 * IS), (134 * IS, 104 * IS),
               (112 * IS, 126 * IS), (80 * IS, 126 * IS), (58 * IS, 104 * IS)],
              fill=GOLD_I + (255,), outline=(168, 108, 20, 255), width=5 * IS)
    d.polygon(star_points(96, 76, 26), fill=(255, 246, 214, 255))
    d.rectangle([86 * IS, 126 * IS, 106 * IS, 146 * IS],
                fill=(220, 164, 44, 255))
    d.rounded_rectangle([58 * IS, 146 * IS, 134 * IS, 166 * IS], radius=7 * IS,
                        fill=(168, 108, 20, 255))
    icons["icon_trophy"] = finish_icon(img)

    # sakura petal: narrow base at the bottom, wide notched top
    img = icon_canvas(); d = ImageDraw.Draw(img)
    def petal_pts(scale, cy_off=0):
        pts = []
        for t in np.linspace(0, 1, 40):  # right side, base to top
            wdt = 60 * scale * (math.sin(math.pi * (0.12 + 0.76 * t)) ** 0.8)
            pts.append(((96 + wdt) * IS, (166 - 128 * scale * t + cy_off) * IS))
        pts.append((96 * IS, (52 + cy_off) * IS))  # notch dip
        for t in np.linspace(1, 0, 40):  # left side, top to base
            wdt = 60 * scale * (math.sin(math.pi * (0.12 + 0.76 * t)) ** 0.8)
            pts.append(((96 - wdt) * IS, (166 - 128 * scale * t + cy_off) * IS))
        return pts
    d.polygon(petal_pts(1.0), fill=(250, 178, 200, 255),
              outline=(216, 110, 150, 255), width=4 * IS)
    d.polygon(petal_pts(0.68, 16), fill=(252, 206, 220, 235))
    thick_line(d, [(96, 158), (96, 78)], (238, 138, 170), 6)
    icons["petal"] = finish_icon(img)

    # spark: soft radial glow
    y, x = np.mgrid[0:192, 0:192]
    dist = np.sqrt((x - 96) ** 2 + (y - 96) ** 2) / 96
    alpha = np.clip(1 - dist, 0, 1) ** 2.2
    arr = np.zeros((192, 192, 4), dtype=np.uint8)
    arr[:, :, 0] = 255
    arr[:, :, 1] = 240
    arr[:, :, 2] = 205
    arr[:, :, 3] = (alpha * 255).astype(np.uint8)
    icons["spark"] = Image.fromarray(arr, "RGBA")

    return icons


# ---------------------------------------------------------------- audio

def wav_bytes(samples):
    samples = np.asarray(samples, dtype=np.float64)
    peak = np.max(np.abs(samples)) if len(samples) else 0
    if peak > 0.92:
        samples = samples / peak * 0.92
    pcm = (np.clip(samples, -1, 1) * 32767).astype("<i2")
    buf = io.BytesIO()
    with wave.open(buf, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())
    return buf.getvalue()


def tone(freq, dur, decay=6.0, harmonics=(1.0, 0.35, 0.12), attack=0.004):
    t = np.arange(int(SR * dur)) / SR
    sig = np.zeros_like(t)
    for i, amp in enumerate(harmonics):
        sig += amp * np.sin(2 * np.pi * freq * (i + 1) * t)
    env = np.exp(-decay * t) * np.minimum(1, t / attack)
    return sig * env


def bell(freq, dur=1.1):
    t = np.arange(int(SR * dur)) / SR
    sig = (np.sin(2 * np.pi * freq * t)
           + 0.45 * np.sin(2 * np.pi * freq * 2.76 * t) * np.exp(-9 * t)
           + 0.22 * np.sin(2 * np.pi * freq * 5.4 * t) * np.exp(-16 * t)
           + 0.35 * np.sin(2 * np.pi * freq * 2 * t) * np.exp(-5 * t))
    return sig * np.exp(-3.6 * t) * np.minimum(1, t / 0.003)


def noise_burst(dur, smooth=24, decay=26.0, rng=None):
    rng = rng or np.random.default_rng(5)
    n = int(SR * dur)
    sig = rng.normal(0, 1, n)
    kernel = np.ones(smooth) / smooth
    sig = np.convolve(sig, kernel, mode="same") * math.sqrt(smooth)
    t = np.arange(n) / SR
    return sig * np.exp(-decay * t) * np.minimum(1, t / 0.002)


def mix_at(base, sig, start_sec, gain=1.0, wrap=False):
    start = int(start_sec * SR)
    if wrap:
        idx = (start + np.arange(len(sig))) % len(base)
        np.add.at(base, idx, sig * gain)
    else:
        end = min(len(base), start + len(sig))
        if end > start:
            base[start:end] += sig[:end - start] * gain
    return base


def make_sounds():
    sounds = {}
    rng = np.random.default_rng(42)

    # click: short wooden knock
    sig = np.zeros(int(SR * 0.16))
    mix_at(sig, noise_burst(0.05, smooth=10, decay=90, rng=rng), 0, 0.55)
    mix_at(sig, tone(190, 0.14, decay=42, harmonics=(1, 0.5, 0.2)), 0, 0.85)
    mix_at(sig, tone(620, 0.05, decay=80, harmonics=(1, 0.2)), 0, 0.25)
    sounds["click"] = sig

    # select: soft high tap
    sig = np.zeros(int(SR * 0.22))
    mix_at(sig, tone(880, 0.2, decay=20, harmonics=(1, 0.25)), 0, 0.6)
    mix_at(sig, noise_burst(0.03, smooth=6, decay=110, rng=rng), 0, 0.18)
    sounds["select"] = sig

    # match: two pentatonic bells
    sig = np.zeros(int(SR * 1.15))
    mix_at(sig, bell(659.25), 0, 0.55)          # E5
    mix_at(sig, bell(987.77), 0.13, 0.5)        # B5
    sounds["match"] = sig

    # error: low dull thud
    sig = np.zeros(int(SR * 0.34))
    mix_at(sig, tone(128, 0.32, decay=15, harmonics=(1, 0.45, 0.1)), 0, 0.95)
    mix_at(sig, tone(96, 0.3, decay=13, harmonics=(1, 0.3)), 0.01, 0.6)
    mix_at(sig, noise_burst(0.06, smooth=30, decay=55, rng=rng), 0, 0.3)
    sounds["error"] = sig

    # shuffle: several tile clatters
    sig = np.zeros(int(SR * 0.85))
    for i in range(14):
        start = rng.uniform(0, 0.68)
        mix_at(sig, noise_burst(0.07, smooth=int(rng.integers(6, 16)),
                                decay=60, rng=rng), start,
               float(rng.uniform(0.25, 0.6)))
        mix_at(sig, tone(float(rng.uniform(320, 760)), 0.06, decay=70,
                         harmonics=(1, 0.3)), start, 0.22)
    sounds["shuffle"] = sig

    # deal: light knock
    sig = np.zeros(int(SR * 0.18))
    mix_at(sig, noise_burst(0.04, smooth=12, decay=80, rng=rng), 0, 0.4)
    mix_at(sig, tone(300, 0.15, decay=34, harmonics=(1, 0.4)), 0, 0.6)
    sounds["deal"] = sig

    # win: rising arpeggio, five notes
    sig = np.zeros(int(SR * 1.9))
    for i, freq in enumerate([523.25, 587.33, 659.25, 783.99, 1046.5]):
        mix_at(sig, bell(freq, 1.2), i * 0.16, 0.5)
    sounds["win"] = sig

    # lose: two notes down
    sig = np.zeros(int(SR * 1.3))
    mix_at(sig, tone(392, 0.7, decay=4.5, harmonics=(1, 0.3, 0.1)), 0, 0.65)
    mix_at(sig, tone(293.66, 0.95, decay=3.4, harmonics=(1, 0.3, 0.1)),
           0.34, 0.65)
    sounds["lose"] = sig

    # button: soft UI click
    sig = np.zeros(int(SR * 0.14))
    mix_at(sig, tone(540, 0.12, decay=30, harmonics=(1, 0.2)), 0, 0.5)
    mix_at(sig, noise_burst(0.025, smooth=8, decay=120, rng=rng), 0, 0.2)
    sounds["button"] = sig

    sounds["music"] = make_music()
    return sounds


def make_music():
    """32 second seamless loop: plucked pentatonic melody over a soft pad."""
    dur = 32.0
    sig = np.zeros(int(SR * dur))
    # chord roots (Hz): D, Bm, G, A, D, Bm, G, A  (4 s each)
    chords = [
        [146.83, 220.0, 293.66, 369.99],    # D major
        [123.47, 185.0, 246.94, 293.66],    # B minor
        [98.0, 196.0, 246.94, 293.66],      # G major
        [110.0, 220.0, 277.18, 329.63],     # A major
    ] * 2
    for ci, chord in enumerate(chords):
        start = ci * 4.0
        seg_dur = 5.2  # overlaps into the next chord, wraps at the end
        t = np.arange(int(SR * seg_dur)) / SR
        env = np.minimum(1, t / 1.4) * np.minimum(1, (seg_dur - t) / 1.6)
        env = np.clip(env, 0, 1) ** 1.5
        pad = np.zeros_like(t)
        for freq in chord:
            pad += np.sin(2 * np.pi * freq * t)
            pad += 0.35 * np.sin(2 * np.pi * freq * 2 * t + 0.4)
            pad += 0.5 * np.sin(2 * np.pi * freq * 1.003 * t)  # gentle chorus
        mix_at(sig, pad * env, start, 0.052, wrap=True)

    # plucked melody: D major pentatonic, sparse, deterministic
    scale = {"D4": 293.66, "E4": 329.63, "F4": 369.99, "A4": 440.0,
             "B4": 493.88, "D5": 587.33, "E5": 659.25, "F5": 739.99,
             "A5": 880.0}
    melody = [
        (0.0, "F4"), (1.0, "A4"), (2.0, "D5"), (3.5, "B4"),
        (4.0, "A4"), (5.5, "F4"), (6.5, "E4"), (7.5, "D4"),
        (8.0, "E4"), (9.0, "F4"), (10.0, "A4"), (11.5, "B4"),
        (12.0, "A4"), (13.0, "E5"), (14.5, "D5"), (15.5, "B4"),
        (16.0, "D5"), (17.0, "F5"), (18.0, "E5"), (19.5, "D5"),
        (20.0, "B4"), (21.5, "A4"), (22.5, "F4"), (23.5, "E4"),
        (24.0, "F4"), (25.0, "A4"), (26.0, "B4"), (27.5, "A4"),
        (28.0, "E4"), (29.0, "F4"), (30.0, "E4"), (31.0, "D4"),
    ]
    for start, note in melody:
        pluck = tone(scale[note], 1.8, decay=3.2,
                     harmonics=(1.0, 0.42, 0.18, 0.06), attack=0.003)
        mix_at(sig, pluck, start, 0.20, wrap=True)
    # low plucked bass on chord changes
    for ci, chord in enumerate(chords):
        bass = tone(chord[0] / 2, 2.4, decay=2.2, harmonics=(1.0, 0.3))
        mix_at(sig, bass, ci * 4.0, 0.16, wrap=True)

    peak = np.max(np.abs(sig))
    return sig / peak * 0.72


# ---------------------------------------------------------------- previews

def contact_sheets(tiles, backgrounds, icons):
    PREVIEW_DIR.mkdir(parents=True, exist_ok=True)
    cols, rows = 7, 6
    cw, ch = 152, 204
    sheet = Image.new("RGB", (cols * cw + 16, rows * ch + 16), (24, 44, 52))
    d = ImageDraw.Draw(sheet)
    f = font(SANS, 17)
    for i, tile in enumerate(tiles):
        x = 8 + (i % cols) * cw
        y = 8 + (i // cols) * ch
        sheet.paste(tile.resize((144, 192), Image.LANCZOS), (x, y), tile.resize((144, 192), Image.LANCZOS))
        d.rectangle([x, y + 172, x + 44, y + 194], fill=(10, 20, 28))
        d.text((x + 6, y + 175), str(i), font=f, fill=(255, 240, 210))
    sheet.save(PREVIEW_DIR / "tiles_contact.png")

    names = list(icons.keys())
    sheet2 = Image.new("RGB", (1080, 1080), (18, 34, 46))
    for i, (name, bg) in enumerate(backgrounds.items()):
        sheet2.paste(bg.resize((270, 480), Image.LANCZOS), (24 + i * 294, 24))
    d = ImageDraw.Draw(sheet2)
    f2 = font(SANS, 20)
    for i, name in enumerate(names):
        x = 24 + (i % 6) * 172
        y = 540 + (i // 6) * 172
        d.rounded_rectangle([x, y, x + 150, y + 150], radius=18,
                            fill=(34, 62, 76), outline=(90, 130, 145))
        icon = icons[name].resize((128, 128), Image.LANCZOS)
        sheet2.paste(icon, (x + 11, y + 4), icon)
        d.text((x + 6, y + 128), name.replace("icon_", ""), font=f2,
               fill=(255, 240, 210))
    sheet2.save(PREVIEW_DIR / "bg_icons_contact.png")


# ---------------------------------------------------------------- main

def main():
    written = []
    tiles = make_tiles()
    for i, tile in enumerate(tiles):
        written.append(save_art(f"tile_{i:02d}", tile, quantize=True))

    backgrounds = {"bg_menu": make_background(menu=True),
                   "bg_game": make_background(menu=False)}
    for name, bg in backgrounds.items():
        written.append(save_art(name, bg, quantize=True))

    icons = make_icons()
    for name, icon in icons.items():
        written.append(save_art(name, icon, quantize=(name != "spark")))

    sounds = make_sounds()
    for name, sig in sounds.items():
        written.append(write_b64(AUDIO_DIR, name, wav_bytes(sig)))

    contact_sheets(tiles, backgrounds, icons)

    total = sum(p.stat().st_size for p in written)
    for p in written:
        print(f"{p.name:24s} {p.stat().st_size:>9d}")
    print(f"files: {len(written)}  total txt bytes: {total} "
          f"({total / 1024 / 1024:.2f} MiB)")
    print(f"previews: {PREVIEW_DIR}/tiles_contact.png "
          f"{PREVIEW_DIR}/bg_icons_contact.png")


if __name__ == "__main__":
    main()
