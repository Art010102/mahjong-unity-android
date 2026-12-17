#!/usr/bin/env python3
"""Generate Google Play store graphics from the game's own art.

Decodes the base64 art in Assets/_Project/Resources/ArtB64 (background,
tiles, sakura petal) and composes, with PIL only:
  store-listing/graphics/icon-512.png            512x512
  store-listing/graphics/feature-graphic-1024x500.png  1024x500
  store-listing/graphics/promo-MOCKUP-1080x1920.png    promo mockup, NOT gameplay

Next to every PNG a .png.b64.txt twin is written (base64 of the PNG bytes),
because this repository is pushed as text only and binary files may not
survive the push. Restore the PNGs on any machine with:
  python3 tools/generate_store_art.py --restore
That decodes every store-listing/graphics/*.png.b64.txt back to its PNG.
Running without arguments regenerates everything from the game art.
"""
import base64
import io
import os
import random
import sys

from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ART = os.path.join(ROOT, "Assets", "_Project", "Resources", "ArtB64")
OUT = os.path.join(ROOT, "store-listing", "graphics")

FONT_CANDIDATES = [
    "/usr/share/fonts/truetype/noto/NotoSerif-Bold.ttf",
    "/usr/share/fonts/truetype/dejavu/DejaVuSerif-Bold.ttf",
]
SANS_CANDIDATES = [
    "/usr/share/fonts/truetype/noto/NotoSans-Bold.ttf",
    "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
]


def load_art(name):
    with open(os.path.join(ART, name + ".txt"), "r", encoding="ascii") as fh:
        raw = base64.b64decode(fh.read().strip())
    return Image.open(io.BytesIO(raw)).convert("RGBA")


def font(candidates, size):
    for path in candidates:
        if os.path.exists(path):
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def cover(im, w, h, focus_y=0.42):
    """Scale image to cover w x h, crop around vertical focus point."""
    scale = max(w / im.width, h / im.height)
    nw, nh = round(im.width * scale), round(im.height * scale)
    im = im.resize((nw, nh), Image.LANCZOS)
    x = (nw - w) // 2
    y = min(max(round((nh - h) * focus_y), 0), nh - h)
    return im.crop((x, y, x + w, y + h))


def paste_rotated(base, im, cx, cy, angle):
    rot = im.rotate(angle, expand=True, resample=Image.BICUBIC)
    base.alpha_composite(rot, (round(cx - rot.width / 2), round(cy - rot.height / 2)))


def tile_shadowed(name, height):
    tile = load_art(name)
    w = round(tile.width * height / tile.height)
    tile = tile.resize((w, height), Image.LANCZOS)
    shadow = Image.new("RGBA", (w + 40, height + 40), (0, 0, 0, 0))
    sil = Image.new("RGBA", tile.size, (4, 6, 20, 190))
    sil.putalpha(tile.getchannel("A").point(lambda a: int(a * 0.75)))
    shadow.alpha_composite(sil, (20, 26))
    shadow = shadow.filter(ImageFilter.GaussianBlur(10))
    shadow.alpha_composite(tile, (20, 20))
    return shadow


def scatter_petals(base, count, seed, size_range=(26, 64), alpha=235):
    rng = random.Random(seed)
    petal = load_art("petal")
    for _ in range(count):
        s = rng.randint(*size_range)
        p = petal.resize((s, s), Image.LANCZOS).rotate(
            rng.randint(0, 359), expand=True, resample=Image.BICUBIC)
        if alpha < 255:
            p.putalpha(p.getchannel("A").point(lambda a: a * alpha // 255))
        x = rng.randint(-20, base.width - 20)
        y = rng.randint(-20, base.height - 20)
        base.alpha_composite(p, (x, y))


def make_icon():
    bg = cover(load_art("bg_menu"), 512, 512, focus_y=0.30)
    bg = ImageEnhance.Brightness(bg).enhance(1.06)
    paste_rotated(bg, tile_shadowed("tile_09", 330), 128, 268, 10)
    paste_rotated(bg, tile_shadowed("tile_31", 330), 390, 268, -10)
    paste_rotated(bg, tile_shadowed("tile_00", 400), 256, 258, 0)
    scatter_petals(bg, 9, seed=7, size_range=(24, 52))
    return bg.convert("RGBA")


def make_feature():
    bg = cover(load_art("bg_menu"), 1024, 500, focus_y=0.30)
    bg = ImageEnhance.Brightness(bg).enhance(0.94)
    # Darken the left half so the title stays readable over the art.
    shade = Image.new("L", (1024, 1), 0)
    for x in range(1024):
        shade.putpixel((x, 0), max(0, int(150 * (1 - x / 700))))
    shade = shade.resize((1024, 500))
    black = Image.new("RGBA", (1024, 500), (5, 8, 26, 255))
    bg = Image.composite(black, bg, shade)
    paste_rotated(bg, tile_shadowed("tile_09", 300), 706, 262, 9)
    paste_rotated(bg, tile_shadowed("tile_31", 300), 912, 262, -9)
    paste_rotated(bg, tile_shadowed("tile_00", 372), 810, 252, 0)
    scatter_petals(bg, 14, seed=11, size_range=(22, 54))
    draw = ImageDraw.Draw(bg)
    cream = (252, 240, 214, 255)
    pink = (255, 183, 197, 255)
    draw.text((56, 108), "Mahjong", font=font(FONT_CANDIDATES, 104),
              fill=cream, stroke_width=2, stroke_fill=(10, 14, 40, 255))
    draw.text((60, 228), "Garten der Steine", font=font(FONT_CANDIDATES, 56),
              fill=pink, stroke_width=1, stroke_fill=(10, 14, 40, 255))
    draw.text((62, 322), "100 Level  ·  40 Sprachen",
              font=font(SANS_CANDIDATES, 34), fill=(235, 238, 250, 255))
    draw.text((62, 372), "Ruhiges Mahjong Solitaire mit Sakura",
              font=font(SANS_CANDIDATES, 27), fill=(205, 214, 238, 255))
    return bg.convert("RGBA")


def make_mockup():
    """Promo layout mockup. Clearly labelled, never a gameplay screenshot."""
    bg = cover(load_art("bg_menu"), 1080, 1920, focus_y=0.5)
    bg = ImageEnhance.Brightness(bg).enhance(0.92)
    paste_rotated(bg, tile_shadowed("tile_09", 560), 250, 1080, 9)
    paste_rotated(bg, tile_shadowed("tile_31", 560), 830, 1080, -9)
    paste_rotated(bg, tile_shadowed("tile_00", 700), 540, 1040, 0)
    scatter_petals(bg, 26, seed=23, size_range=(36, 90))
    draw = ImageDraw.Draw(bg)
    cream = (252, 240, 214, 255)
    pink = (255, 183, 197, 255)
    def center(text, y, fnt, fill):
        w = draw.textlength(text, font=fnt)
        draw.text(((1080 - w) / 2, y), text, font=fnt, fill=fill,
                  stroke_width=2, stroke_fill=(10, 14, 40, 255))
    center("Mahjong", 210, font(FONT_CANDIDATES, 150), cream)
    center("Garten der Steine", 400, font(FONT_CANDIDATES, 80), pink)
    center("100 Level  ·  40 Sprachen", 1520, font(SANS_CANDIDATES, 52),
           (235, 238, 250, 255))
    center("Ruhig spielen, Rekorde sammeln", 1610, font(SANS_CANDIDATES, 44),
           (205, 214, 238, 255))
    banner = Image.new("RGBA", (1080, 110), (200, 30, 60, 255))
    bg.alpha_composite(banner, (0, 1810))
    center("MOCKUP, KEIN GAMEPLAY", 1836, font(SANS_CANDIDATES, 56),
           (255, 255, 255, 255))
    return bg.convert("RGBA")


def save_with_twin(im, name):
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, name)
    im.save(path, "PNG", optimize=True)
    with open(path, "rb") as fh:
        data = fh.read()
    twin = path + ".b64.txt"
    with open(twin, "w", encoding="ascii") as fh:
        fh.write(base64.encodebytes(data).decode("ascii"))
    print(f"{name}: {im.width}x{im.height}, {len(data)} bytes, twin {os.path.basename(twin)}")


def restore():
    if not os.path.isdir(OUT):
        print("no graphics folder:", OUT)
        return 1
    done = 0
    for name in sorted(os.listdir(OUT)):
        if name.endswith(".png.b64.txt"):
            with open(os.path.join(OUT, name), "r", encoding="ascii") as fh:
                data = base64.b64decode(fh.read())
            target = os.path.join(OUT, name[: -len(".b64.txt")])
            with open(target, "wb") as fh:
                fh.write(data)
            im = Image.open(io.BytesIO(data))
            print(f"restored {os.path.basename(target)}: {im.width}x{im.height}, {len(data)} bytes")
            done += 1
    print("restored files:", done)
    return 0 if done else 1


def main():
    if "--restore" in sys.argv:
        return restore()
    save_with_twin(make_icon(), "icon-512.png")
    save_with_twin(make_feature(), "feature-graphic-1024x500.png")
    save_with_twin(make_mockup(), "promo-MOCKUP-1080x1920.png")
    return 0


if __name__ == "__main__":
    sys.exit(main())
