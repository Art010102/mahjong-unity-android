#!/usr/bin/env python3
"""Validate the Google Play store listing package in store-listing/.

Checks character limits (title 30, short description 80, full 4000),
PNG sizes (icon 512x512, feature graphic 1024x500), that every PNG has a
base64 twin decoding to the same bytes, required files, screenshot sizes
when present, and that TODO placeholders are still marked as TODO.
Prints the numbers, exits 1 on any failure.
"""
import base64
import io
import os
import sys

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SL = os.path.join(ROOT, "store-listing")

failures = []


def check(ok, label, detail=""):
    print(("OK  " if ok else "FAIL"), label, detail)
    if not ok:
        failures.append(label)


def text_len(path):
    with open(path, "r", encoding="utf-8") as fh:
        return len(fh.read().strip())


def png_size(path):
    with open(path, "rb") as fh:
        data = fh.read()
    im = Image.open(io.BytesIO(data))
    return im.size, len(data), data


def main():
    limits = [
        ("de-DE/title.txt", 30),
        ("de-DE/short-description.txt", 80),
        ("de-DE/full-description.txt", 4000),
    ]
    for rel, limit in limits:
        path = os.path.join(SL, rel)
        if not os.path.exists(path):
            check(False, rel, "missing")
            continue
        n = text_len(path)
        check(n <= limit, rel, f"{n} chars, limit {limit}")

    required = [
        "de-DE/listing.md",
        "console-answers-ru.md",
        "RELEASE_CHECKLIST.md",
        "privacy-policy.html",
        "screenshots/README.md",
        "README.md",
    ]
    for rel in required:
        check(os.path.exists(os.path.join(SL, rel)), rel, "exists")

    graphics = [
        ("graphics/icon-512.png", (512, 512), 1024 * 1024),
        ("graphics/feature-graphic-1024x500.png", (1024, 500), None),
        ("graphics/promo-MOCKUP-1080x1920.png", (1080, 1920), None),
    ]
    for rel, want, max_bytes in graphics:
        path = os.path.join(SL, rel)
        twin = path + ".b64.txt"
        if not os.path.exists(path):
            check(False, rel, "PNG missing, run tools/generate_store_art.py --restore")
            continue
        size, nbytes, data = png_size(path)
        check(size == want, rel, f"{size[0]}x{size[1]}, want {want[0]}x{want[1]}, {nbytes} bytes")
        if max_bytes:
            check(nbytes <= max_bytes, rel + " size cap", f"{nbytes} <= {max_bytes} bytes")
        if not os.path.exists(twin):
            check(False, rel + ".b64.txt", "base64 twin missing")
            continue
        with open(twin, "r", encoding="ascii") as fh:
            decoded = base64.b64decode(fh.read())
        check(decoded == data, rel + ".b64.txt", f"decodes to same {len(decoded)} bytes")

    shots_dir = os.path.join(SL, "screenshots")
    shots = [n for n in sorted(os.listdir(shots_dir))
             if n.lower().endswith((".png", ".jpg", ".jpeg"))]
    print(f"INFO screenshots present: {len(shots)} (Console needs 2 to 8 phone shots)")
    for name in shots:
        size, nbytes, _ = png_size(os.path.join(shots_dir, name))
        ok = all(320 <= s <= 3840 for s in size)
        check(ok, "screenshots/" + name, f"{size[0]}x{size[1]}, {nbytes} bytes")

    for rel in ["de-DE/listing.md", "privacy-policy.html"]:
        with open(os.path.join(SL, rel), "r", encoding="utf-8") as fh:
            body = fh.read()
        check("TODO" in body, rel + " TODO marker", "placeholder still marked TODO")

    print("RESULT:", "FAIL " + ", ".join(failures) if failures else "all checks passed")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
