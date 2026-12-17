#!/usr/bin/env python3
"""Screen matrix audit for Mahjong: Garten der Steine.

Mirrors the layout formulas in the Unity code, keep in sync:
  GameApp.cs      CanvasScaler reference 1080x1920, match by aspect
                  (ResponsiveScaler in UiKit.cs): match 0.5 up to
                  aspect 0.75, then rising to 1.0 at aspect 1.3.
  SafeAreaFitter  working area = safe area minus reserved banner.
  AdsManager.cs   banner estimate in dp by safe width, the native
                  banner only shows after the reserve is confirmed,
                  so the estimate only sizes the placeholder strip.
  GameScreen.cs   board area offsets 18/18 sides, 184 top, 168 bottom.
  BoardView.cs    tile fit: cols 13, rows 9, max layer 4, depth
                  0.10 x / 0.075 y tile per layer, glow margin.
  UiKit.cs        hit areas: primary +5u pad per side by default,
                  icon buttons padded to 132u, map nodes to 140u.

Density and safe insets per case are typical Android buckets, not
measurements of a specific phone. Exit code 1 on hard layout
failures (overflow, board outside its area, menu or popup not
fitting the working area, portrait hit target under 35 dp, a
German or Finnish button string that cannot shrink to fit).
Landscape hit sizes are reported as warnings: the game is portrait
first and landscape is a fallback that must stay reachable, not
pretty.
"""

import math
import re
import sys
from pathlib import Path

REF_W, REF_H = 1080.0, 1920.0

# name, width px, height px, density (dpi/160), safe insets dp
# (left, right, top, bottom)
CASES = [
    ("720x1280",   720, 1280, 2.0,   (0, 0, 24, 16)),
    ("1080x1920", 1080, 1920, 2.625, (0, 0, 24, 16)),
    ("1080x2340", 1080, 2340, 2.625, (0, 0, 28, 16)),
    ("1080x2400", 1080, 2400, 2.625, (0, 0, 28, 16)),
    ("1440x3120", 1440, 3120, 3.5,   (0, 0, 28, 16)),
    ("720x1600",   720, 1600, 2.0,   (0, 0, 28, 16)),
    ("1600x2560 tablet", 1600, 2560, 2.0, (0, 0, 24, 16)),
    ("1920x1080 landscape", 1920, 1080, 2.625, (28, 0, 0, 16)),
    ("2400x1080 landscape", 2400, 1080, 2.625, (28, 0, 0, 16)),
]


def match_width_or_height(w, h):
    aspect = w / h
    if aspect <= 0.75:
        return 0.5
    if aspect >= 1.3:
        return 1.0
    return 0.5 + 0.5 * (aspect - 0.75) / 0.55


def canvas_scale(w, h):
    m = match_width_or_height(w, h)
    return math.exp((1 - m) * math.log(w / REF_W) + m * math.log(h / REF_H))


def banner_estimate_dp(safe_width_dp, portrait):
    if portrait:
        if safe_width_dp <= 500:
            return 64.0
        return min(120.0, 64.0 + (safe_width_dp - 500) * 0.15)
    if safe_width_dp <= 700:
        return 50.0
    return min(80.0, 50.0 + (safe_width_dp - 700) * 0.06)


def check_case(case):
    name, w, h, density, (sl, sr, st, sb) = case
    portrait = h >= w
    scale = canvas_scale(w, h)
    canvas_w, canvas_h = w / scale, h / scale
    upd = density / scale  # canvas units per dp
    safe_w_dp = w / density - sl - sr
    banner_dp = banner_estimate_dp(safe_w_dp, portrait)
    work_w = canvas_w - (sl + sr) * upd
    work_h = canvas_h - (st + sb + banner_dp) * upd

    fails, warns = [], []

    # Board: area offsets from GameScreen, tile fit from BoardView.
    area_w, area_h = work_w - 36, work_h - 184 - 168
    cols, rows, max_z = 13, 9, 4
    tile_w = min(area_w / (cols + 0.10 * max_z + 0.14),
                 area_h / ((rows + 0.075 * max_z + 0.11) * 1.3333))
    tile_h = tile_w * 1.3333
    extent_w = (cols + 0.10 * max_z + 0.14) * tile_w
    extent_h = (rows + 0.075 * max_z + 0.11) * tile_h
    if extent_w > area_w + 0.5 or extent_h > area_h + 0.5:
        fails.append("board extent %.0fx%.0f over area %.0fx%.0f"
                     % (extent_w, extent_h, area_w, area_h))
    if area_h < 300:
        fails.append("board area height %.0fu too small" % area_h)

    # Menu: Y positions scale by k = clamp(work_h/1750, 0.82, 1) in
    # GameApp.ShowMenu. Title top 335k+85, sound bottom -(545k+52)
    # from the working centre, privacy top 169u above working bottom.
    k = min(1.0, max(0.82, work_h / 1750))
    title_gap = work_h / 2 - (335 * k + 85)
    sound_gap = work_h / 2 - (545 * k + 52) - 169
    if title_gap < 0:
        fails.append("menu title overflows top by %.0fu" % -title_gap)
    if sound_gap < 0:
        fails.append("menu sound overlaps privacy by %.0fu" % -sound_gap)
    if canvas_w < 950:  # language grid extent 950u is the widest fixed row
        fails.append("canvas width %.0fu under language grid 950u" % canvas_w)

    # Popups: win 820x980 is the largest, pause 760x860.
    if 820 > work_w or 980 > work_h:
        fails.append("win popup 820x980 over working %.0fx%.0f" % (work_w, work_h))
    if 760 > work_w or 860 > work_h:
        fails.append("pause popup over working area")

    # HUD title stretch width: HUD is canvas-44, title from x140 to
    # 355u short of the right edge (chips and pause live there).
    hud_title_w = (work_w - 44) - 140 - 355
    if hud_title_w < 380:
        fails.append("HUD title width %.0fu too narrow" % hud_title_w)

    # Hit targets in dp. Visual height, hit height with UiKit pads.
    hits = {
        "primary104": 114, "icon88": 132, "tool96": 132,
        "node118": 140, "lang100": 116, "copy76": 108,
        "privacy74": 98, "tileW": tile_w,
    }
    hit_dp = {k: v / upd for k, v in hits.items()}
    for key in ("primary104", "icon88", "tool96", "node118", "lang100"):
        if hit_dp[key] < 35:
            (fails if portrait else warns).append(
                "%s hit %.1f dp" % (key, hit_dp[key]))

    print("%-22s canvas %4.0fx%-4.0f work %4.0fx%-4.0f banner %3.0fdp "
          "tile %4.1fx%-4.1fdp hits dp: primary %.0f icon %.0f node %.0f "
          "lang %.0f copy %.0f | menu gaps top %.0fu sound %.0fu"
          % (name, canvas_w, canvas_h, work_w, work_h, banner_dp,
             tile_w / upd, tile_h / upd, hit_dp["primary104"],
             hit_dp["icon88"], hit_dp["node118"], hit_dp["lang100"],
             hit_dp["copy76"], title_gap, sound_gap))
    for f in fails:
        print("  FAIL " + f)
    for f in warns:
        print("  warn " + f)
    return len(fails)


# Button and label boxes for the longest German and Finnish strings.
# (key, box width u, font size, icon width u or 0, wrap box height u or 0)
# Text width estimate 0.52 em per character, bold Noto. Best fit in
# UiKit.Label shrinks down to 52 percent of the font size.
TEXT_BOXES = [
    ("play", 560, 48, 67, 0), ("all_levels", 560, 42, 58, 0),
    ("sound_off", 560, 42, 58, 0), ("privacy_settings", 470, 30, 0, 0),
    ("privacy_settings", 520, 30, 0, 0),  # records footer button
    ("shuffle_empty", 560, 48, 67, 0), ("undo_move", 560, 45, 63, 0),
    ("next_level", 580, 50, 69, 0), ("all_done", 580, 50, 69, 0),
    ("replay", 340, 43, 60, 0), ("copy", 240, 30, 0, 0),
    ("menu_progress", 920, 36, 0, 0), ("footer", 880, 30, 0, 0),
    ("tip1", 840, 31, 0, 120), ("privacy_unavailable", 880, 32, 0, 96),
    ("no_moves_text", 660, 37, 0, 120), ("win_info", 720, 37, 0, 120),
    ("records_empty", 860, 34, 0, 90),
]


def load_loc():
    path = Path(__file__).resolve().parent.parent / \
        "Assets/_Project/Scripts/Core/LocTable.cs"
    src = path.read_text(encoding="utf-8")
    langs = {}
    for lang, body in re.findall(
            r'\{ "(\w+)", new Dictionary.*?\n(.*?)\n            \} \}',
            src, re.S):
        langs[lang] = dict(re.findall(
            r'\{ "([^"]+)", "((?:[^"\\]|\\.)*)" \}', body))
    return langs


def check_text():
    langs = load_loc()
    counts = {k: len(v) for k, v in langs.items()}
    print("loc: %d languages, keys per language min %d max %d"
          % (len(langs), min(counts.values()), max(counts.values())))
    fails = 0
    if len(langs) != 40 or set(counts.values()) != {105}:
        print("  FAIL localization shape changed")
        fails += 1
    for lang in ("de", "fi"):
        worst = []
        for key, box_w, font, icon_w, wrap_h in TEXT_BOXES:
            text = langs[lang][key].replace("{0}", "100") \
                .replace("{1}", "Garten der Morgenröte") \
                .replace("{2}", "300").replace("{3}", "12345") \
                .replace("\\\\n", "\n")
            usable = box_w - (icon_w * 1.45 if icon_w else 0) - 28
            lines = text.split("\n")
            est = max(len(s) for s in lines) * font * 0.52
            if wrap_h:
                per_line = max(1, int(usable / (font * 0.52)))
                wrapped = sum(math.ceil(len(s) / per_line) for s in lines)
                need_h = wrapped * font * 1.2
                shrink = min(1.0, wrap_h / need_h) if need_h else 1.0
            else:
                shrink = min(1.0, usable / est) if est else 1.0
            worst.append((shrink, key, text.replace("\n", " / ")))
            if shrink < 0.52:
                print("  FAIL %s %s needs shrink %.2f under best-fit floor"
                      % (lang, key, shrink))
                fails += 1
        worst.sort()
        print("%s tightest: %s" % (lang, ", ".join(
            "%s %.2f" % (k, s) for s, k, _ in worst[:4])))
    return fails


def main():
    fails = sum(check_case(c) for c in CASES)
    fails += check_text()
    print("RESULT: %s" % ("OK" if fails == 0 else "%d FAILURES" % fails))
    return 1 if fails else 0


if __name__ == "__main__":
    sys.exit(main())
