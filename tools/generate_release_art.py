#!/usr/bin/env python3
"""Generate release art: app icon layers and splash logo.

Source art is the game's own base64 art (menu background and tiles).
Outputs are base64 text files in Assets/_Project/Resources/ArtB64,
because the repository travels as text. The Unity editor setup
(MahjongSetup.EnsureReleaseArt) decodes them on project open into
Assets/_Project/Generated and assigns the Android icon slots and
the splash screen. Splash background reuses bg_menu.txt directly,
so no second large background file is stored.

Run: python3 tools/generate_release_art.py
Previews (not for the repository) go to /tmp/mahjong-release-preview/.
"""
import base64
import io
import uuid
from pathlib import Path

from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[1]
ART_DIR = ROOT / "Assets/_Project/Resources/ArtB64"
PREVIEW_DIR = Path("/tmp/mahjong-release-preview")

SERIF_CANDIDATES = [
    "/usr/share/fonts/truetype/dejavu/DejaVuSerif-Bold.ttf",
    "/usr/share/fonts/truetype/liberation/LiberationSerif-Bold.ttf",
    "/usr/share/fonts/opentype/noto/NotoSerifCJK-Bold.ttc",
]
SERIF_PLAIN_CANDIDATES = [
    "/usr/share/fonts/truetype/dejavu/DejaVuSerif.ttf",
    "/usr/share/fonts/truetype/liberation/LiberationSerif-Regular.ttf",
]


def load_art(name):
    payload = (ART_DIR / f"{name}.txt").read_text().strip()
    return Image.open(io.BytesIO(base64.b64decode(payload))).convert("RGBA")


def font(candidates, size):
    for path in candidates:
        if Path(path).exists():
            return ImageFont.truetype(path, int(size))
    return ImageFont.load_default()


def write_b64(name, img, quantize=False):
    buf = io.BytesIO()
    out = img
    if quantize:
        out = img.quantize(colors=256, method=Image.FASTOCTREE,
                           dither=Image.NONE)
    out.save(buf, "PNG", optimize=True, compress_level=9)
    payload = buf.getvalue()
    path = ART_DIR / f"{name}.txt"
    path.write_text(base64.b64encode(payload).decode("ascii"))
    meta = ART_DIR / f"{name}.txt.meta"
    if not meta.exists():
        guid = uuid.uuid5(uuid.NAMESPACE_URL,
                          f"mahjong-garten-der-steine/{name}").hex
        meta.write_text(
            "fileFormatVersion: 2\n"
            f"guid: {guid}\n"
            "TextScriptImporter:\n"
            "  externalObjects: {}\n"
            "  userData: \n"
            "  assetBundleName: \n"
            "  assetBundleVariant: \n")
    print(f"{name}: {img.size[0]}x{img.size[1]}, "
          f"{len(payload)} png bytes, {path.stat().st_size} b64 chars")
    return payload


def tile_with_shadow(tile, height, angle, shadow_alpha=150):
    """Resize a tile, rotate it, and give it a soft drop shadow."""
    width = int(height * tile.size[0] / tile.size[1])
    resized = tile.resize((width, height), Image.LANCZOS)
    pad = 40
    canvas = Image.new("RGBA", (width + pad * 2, height + pad * 2),
                       (0, 0, 0, 0))
    shadow = Image.new("RGBA", resized.size, (4, 12, 16, shadow_alpha))
    shadow.putalpha(resized.getchannel("A").point(
        lambda a: int(a * shadow_alpha / 255)))
    shadow = shadow.filter(ImageFilter.GaussianBlur(10))
    canvas.alpha_composite(shadow, (pad + 6, pad + 12))
    canvas.alpha_composite(resized, (pad, pad))
    return canvas.rotate(angle, resample=Image.BICUBIC, expand=True)


def paste_center(base, layer, cx, cy):
    base.alpha_composite(layer,
                         (int(cx - layer.size[0] / 2),
                          int(cy - layer.size[1] / 2)))


def icon_background(size=432):
    """Blurred garden colours from the exact generated app icon.

    app_icon_512.txt is the source of truth: it is byte for byte
    the generated 512 icon Sasha approved for the store and the
    phone. The adaptive background is that same artwork softened
    and darkened, so the launcher mask never reveals a different
    picture around the foreground.
    """
    icon = load_art("app_icon_512").resize((size, size), Image.LANCZOS)
    icon = icon.filter(ImageFilter.GaussianBlur(size * 0.045))
    icon = ImageEnhance.Brightness(icon).enhance(0.70)
    icon = ImageEnhance.Color(icon).enhance(0.92)
    vignette = Image.new("L", (size, size), 0)
    draw = ImageDraw.Draw(vignette)
    draw.ellipse((-size * 0.35, -size * 0.35, size * 1.35, size * 1.35),
                 fill=255)
    vignette = vignette.filter(ImageFilter.GaussianBlur(size // 6))
    dark = Image.new("RGBA", (size, size), (5, 16, 24, 255))
    return Image.composite(icon, dark, vignette)


def icon_foreground(size=432):
    """The exact generated icon inside the adaptive safe zone.

    An adaptive layer is 108dp, launchers show the central 72dp
    and only the central 66dp circle is guaranteed. The whole
    icon artwork, peacock tile, side tiles, moon and sakura, is
    scaled to 64 percent of the layer with rounded corners, so
    square and squircle masks show it complete and the circle
    mask only trims the card corners, never the central tile.
    """
    layer = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    inner = int(size * 0.64)
    icon = load_art("app_icon_512").resize((inner, inner), Image.LANCZOS)
    mask = Image.new("L", (inner, inner), 0)
    ImageDraw.Draw(mask).rounded_rectangle(
        (0, 0, inner - 1, inner - 1), radius=int(inner * 0.14), fill=255)
    icon.putalpha(mask)
    shadow = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    offset = (size - inner) // 2
    shadow.paste((3, 10, 14, 165), (offset, offset + int(size * 0.018)), mask)
    shadow = shadow.filter(ImageFilter.GaussianBlur(size * 0.018))
    layer.alpha_composite(shadow)
    layer.alpha_composite(icon, (offset, offset))
    return layer


def splash_logo(size=1024):
    """Tiles over the game title, transparent, for the splash screen."""
    logo = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    back = tile_with_shadow(load_art("tile_10"), 330, 12)
    front = tile_with_shadow(load_art("tile_32"), 380, -5)
    paste_center(logo, back, size * 0.42, size * 0.30)
    paste_center(logo, front, size * 0.58, size * 0.27)

    draw = ImageDraw.Draw(logo)
    title_font = font(SERIF_CANDIDATES, 150)
    subtitle_font = font(SERIF_PLAIN_CANDIDATES, 64)

    def centered(text, y, fnt, fill, tracking=0):
        widths = [draw.textlength(ch, font=fnt) for ch in text]
        total = sum(widths) + tracking * (len(text) - 1)
        x = (size - total) / 2
        for ch, w in zip(text, widths):
            draw.text((x + 3, y + 4), ch, font=fnt, fill=(3, 10, 14, 200))
            draw.text((x, y), ch, font=fnt, fill=fill)
            x += w + tracking

    centered("Mahjong", size * 0.55, title_font, (246, 236, 205, 255))
    centered("Garten der Steine", size * 0.72, subtitle_font,
             (226, 190, 120, 255), tracking=6)
    return logo


def main():
    PREVIEW_DIR.mkdir(parents=True, exist_ok=True)
    background = icon_background(432)
    foreground = icon_foreground(432)
    # Legacy and round slots use the exact generated icon as is.
    # Never rewrite app_icon_512 here: its bytes are the approved
    # store and phone icon, and quantizing would change them.
    legacy = load_art("app_icon_512")
    logo = splash_logo(1024)

    write_b64("app_icon_adaptive_background", background, quantize=True)
    write_b64("app_icon_adaptive_foreground", foreground, quantize=True)
    write_b64("splash_logo", logo, quantize=True)

    background.save(PREVIEW_DIR / "icon_background.png")
    foreground.save(PREVIEW_DIR / "icon_foreground.png")
    legacy.save(PREVIEW_DIR / "icon_512.png")
    # Splash preview over the real menu background.
    splash = load_art("bg_menu")
    logo_small = logo.resize((900, 900), Image.LANCZOS)
    splash.alpha_composite(logo_small, ((1080 - 900) // 2, 420))
    splash.save(PREVIEW_DIR / "splash_preview.png")
    print(f"previews in {PREVIEW_DIR}")


if __name__ == "__main__":
    main()
