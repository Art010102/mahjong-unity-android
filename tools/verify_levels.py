#!/usr/bin/env python3
"""Mirror of the C# level generation (LevelCatalog.cs) used to prove
that all 100 levels are solvable before the project ever reaches Unity.

The deal works by reverse removal: pairs are assigned to two free
tiles at a time and those tiles are removed. The removal order is a
legal solution, and this script replays it with an independent rules
check (free tile definition and match groups) for every level.
"""
import json
import math
import sys


class Rng:
    """xorshift32, identical to Mahjong.Core.Rng."""

    def __init__(self, seed):
        self.state = seed & 0xFFFFFFFF or 0x9E3779B9
        for _ in range(8):
            self.next_uint()

    def next_uint(self):
        x = self.state
        x ^= (x << 13) & 0xFFFFFFFF
        x ^= x >> 17
        x ^= (x << 5) & 0xFFFFFFFF
        self.state = x & 0xFFFFFFFF
        return self.state

    def next_int(self, max_exclusive):
        if max_exclusive <= 1:
            return 0
        return self.next_uint() % max_exclusive

    def next_float(self):
        return (self.next_uint() >> 8) / 16777216.0

    def shuffle(self, items):
        for i in range(len(items) - 1, 0, -1):
            j = self.next_int(i + 1)
            items[i], items[j] = items[j], items[i]


TEMPLATE_NAMES = [
    "Turtle", "Pyramid", "Fortress", "Dragon", "Bridge", "Garden",
    "Ring", "Cross", "Butterfly", "Pagoda", "Flower", "Spiral",
    "Gate", "Ship", "Mountain", "Moon", "Star", "Heart", "Wave",
    "Lantern",
]


def level_def(index):
    chapter = index // 10
    t = index / 99.0
    tiles = round(48 + (144 - 48) * t)
    if tiles % 2:
        tiles += 1
    layers = 2 if index < 12 else 3 if index < 38 else 4 if index < 72 else 5
    template = (index * 7 + chapter * 3) % len(TEMPLATE_NAMES)
    seed = (0x51AB3 + index * 2654435761) & 0xFFFFFFFF
    return tiles, layers, template, seed


def sq(x):
    return x * x


def shape_score(template, u, v):
    if template == 0:
        return max(1 - (u * u * 1.15 + v * v * 1.7),
                   0.55 - (sq(u - 1.02) * 6 + v * v * 9),
                   0.45 - (sq(u + 1.02) * 8 + v * v * 12))
    if template == 1:
        return 1 - (abs(u) * 1.05 + abs(v + 0.25) * 1.25)
    if template == 2:
        ring = 1 - max(abs(u), abs(v) * 1.25)
        wall = -abs(ring - 0.16) * 2.2 + 0.25
        keep = 0.85 - (abs(u) * 2.4 + abs(v) * 3)
        return max(wall, keep)
    if template == 3:
        spine = math.sin(u * 3.4) * 0.42
        return 0.62 - abs(v - spine) * 1.9 - abs(u) * 0.18
    if template == 4:
        arc = 0.35 - u * u * 0.55
        deck = 0.55 - abs(v - arc) * 2.6
        banks = 0.7 - (sq(abs(u) - 0.82) * 7 + sq(v + 0.35) * 2.2)
        return max(deck, banks)
    if template == 5:
        return max(0.8 - (sq(u + 0.55) * 2.6 + sq(v - 0.3) * 3.4),
                   0.85 - (sq(u - 0.1) * 2.2 + sq(v + 0.35) * 3),
                   0.75 - (sq(u - 0.68) * 3 + sq(v - 0.38) * 3.6))
    if template == 6:
        r = math.sqrt(u * u + v * v * 1.5)
        return 0.55 - abs(r - 0.68) * 2
    if template == 7:
        return max(0.62 - abs(u) * 2.6 - abs(v) * 0.35,
                   0.62 - abs(v) * 3.2 - abs(u) * 0.35)
    if template == 8:
        return max(0.85 - (sq(abs(u) - 0.52) * 2.4 + sq(v - 0.18) * 2.6),
                   0.5 - (u * u * 14 + v * v * 0.8))
    if template == 9:
        tier = math.floor((v + 1) * 2.2)
        half_width = 1.02 - tier * 0.24
        return half_width - abs(u) - abs(v) * 0.12
    if template == 10:
        r = math.sqrt(u * u + v * v * 1.4)
        angle = math.atan2(v, u)
        return 0.62 + 0.34 * math.cos(angle * 6) - r
    if template == 11:
        r = math.sqrt(u * u + v * v * 1.4)
        angle = math.atan2(v, u)
        arm = abs(math.sin(angle * 1.5 + r * 5.2))
        return 0.95 - r - arm * 0.55
    if template == 12:
        return max(0.66 - (sq(abs(u) - 0.62) * 9 + abs(v + 0.1) * 0.5),
                   0.66 - (abs(v - 0.62) * 4.5 + abs(u) * 0.3))
    if template == 13:
        return max(0.72 - (abs(u) * 0.85 + sq(v + 0.55) * 3.2),
                   0.6 - (u * u * 16 + abs(v - 0.25) * 0.7))
    if template == 14:
        return 0.95 - abs(u) * 1.5 - (0.55 - v) * 0.9
    if template == 15:
        outer = 1 - (u * u + v * v * 1.45)
        bite = 0.92 - (sq(u - 0.42) + v * v * 1.45)
        return min(outer, -bite + 0.35)
    if template == 16:
        r = math.sqrt(u * u + v * v * 1.4)
        angle = math.atan2(v, u)
        return 0.68 + 0.30 * math.cos(angle * 5 + math.pi * 0.5) - r
    if template == 17:
        x = u * 1.15
        y = v * 1.25 + 0.18
        f = sq(x * x + y * y - 0.62) - x * x * y * y * y
        return -f * 1.6 + 0.18
    if template == 18:
        wave = math.sin(u * 4.2 + v * 2) * 0.30
        return 0.72 - abs(v - wave) * 1.5 - abs(u) * 0.15
    return 1 - (u * u * 1.9 + v * v * 1.05)


def build_layout(tile_count, layers, template, rng):
    width = 11 if tile_count <= 72 else 12 if tile_count <= 112 else 13
    height = 8 if tile_count <= 72 else 9
    weights = [1.0, 0.55, 0.36, 0.24, 0.15]
    weight_sum = sum(weights[:layers])
    quotas = [max(2, round(tile_count * weights[z] / weight_sum))
              for z in range(layers)]
    quotas[0] += tile_count - sum(quotas)

    result = []
    for z in range(layers):
        scored = []
        for cy in range(height):
            for cx in range(width):
                u = (cx - (width - 1) * 0.5) / (width * 0.5)
                v = (cy - (height - 1) * 0.5) / (height * 0.5)
                score = shape_score(template, u, v)
                score += (rng.next_float() - 0.5) * 0.05
                scored.append((score, (cx * 2 + (z % 2), cy * 2 + (z % 2), z)))
        scored.sort(key=lambda item: -item[0])
        result.extend(pos for _, pos in scored[:quotas[z]])
    return result[:tile_count]


def build_pair_pool(pair_count, rng):
    all_pairs = []
    for tile_type in range(34):
        all_pairs.append((tile_type, tile_type))
        all_pairs.append((tile_type, tile_type))
    all_pairs += [(34, 35), (36, 37), (38, 39), (40, 41)]
    rng.shuffle(all_pairs)
    chosen = []
    chosen_ids = set()
    used = [0] * 42
    for pair in all_pairs:
        if len(chosen) >= pair_count:
            break
        if used[pair[0]] >= 1 and pair_count <= 40:
            continue
        chosen.append(pair)
        chosen_ids.add(id(pair))
        used[pair[0]] += 1
    for pair in all_pairs:
        if len(chosen) >= pair_count:
            break
        if id(pair) not in chosen_ids:
            chosen.append(pair)
            chosen_ids.add(id(pair))
    rng.shuffle(chosen)
    return chosen


def match_group(tile_type):
    if 34 <= tile_type <= 37:
        return 34
    if 38 <= tile_type <= 41:
        return 38
    return tile_type


def is_free(tiles, removed, i):
    if removed[i]:
        return False
    x, y, z = tiles[i][:3]
    left = right = False
    for j, other in enumerate(tiles):
        if j == i or removed[j]:
            continue
        ox, oy, oz = other[:3]
        if oz > z and abs(x - ox) < 2 and abs(y - oy) < 2:
            return False
        if oz == z and abs(oy - y) < 2:
            if ox == x - 2:
                left = True
            elif ox == x + 2:
                right = True
    return not left or not right


def pick_free(tiles, removed, free, rng, exclude):
    best = None
    best_score = -1.0
    for cand in free:
        if cand == exclude:
            continue
        cx, cy, cz = tiles[cand][:3]
        blocks = 0
        for j, other in enumerate(tiles):
            if j == cand or removed[j]:
                continue
            ox, oy, oz = other[:3]
            if cz > oz and abs(cx - ox) < 2 and abs(cy - oy) < 2:
                blocks += 3
            elif cz == oz and abs(cy - oy) < 2 and abs(cx - ox) == 2:
                blocks += 1
        score = blocks + rng.next_float() * 6
        if score > best_score:
            best_score = score
            best = cand
    return best


def try_assign(positions, pairs, rng):
    """Returns (types, solution_order) or (None, None) on a dead end."""
    tiles = [(x, y, z, 0) for x, y, z in positions]
    removed = [False] * len(tiles)
    types = [0] * len(tiles)
    order = []
    pair_order = list(pairs)
    rng.shuffle(pair_order)
    for pair in pair_order:
        free = [i for i in range(len(tiles)) if is_free(tiles, removed, i)]
        if len(free) < 2:
            return None, None
        first = pick_free(tiles, removed, free, rng, None)
        second = pick_free(tiles, removed, free, rng, first)
        if second is None:
            return None, None
        types[first], types[second] = pair
        removed[first] = removed[second] = True
        order.append((first, second))
    return types, order


def generate(index):
    tile_count, layers, template, seed = level_def(index)
    rng = Rng(seed)
    positions = build_layout(tile_count, layers, template, rng)
    pairs = build_pair_pool(len(positions) // 2, rng)
    attempts = 0
    while True:
        attempts += 1
        types, order = try_assign(positions, pairs, rng)
        if types is not None:
            return positions, types, order, attempts, template, layers
        if attempts > 200:
            return positions, None, None, attempts, template, layers


def verify_solution(positions, types, order):
    """Independent replay: every move must be legal at its moment."""
    tiles = [(x, y, z, types[i]) for i, (x, y, z) in enumerate(positions)]
    removed = [False] * len(tiles)
    for first, second in order:
        if removed[first] or removed[second]:
            return False
        if not is_free(tiles, removed, first):
            return False
        if not is_free(tiles, removed, second):
            return False
        if match_group(types[first]) != match_group(types[second]):
            return False
        removed[first] = removed[second] = True
    return all(removed)


def main():
    report = []
    solved = 0
    max_attempts = 0
    for index in range(100):
        positions, types, order, attempts, template, layers = generate(index)
        ok = types is not None and verify_solution(positions, types, order)
        solved += 1 if ok else 0
        max_attempts = max(max_attempts, attempts)
        # Sanity: even count, unique positions per layer, valid types.
        assert len(positions) % 2 == 0, index
        assert len(set(positions)) == len(positions), index
        assert all(0 <= t <= 41 for t in types), index
        report.append({
            "level": index + 1,
            "template": TEMPLATE_NAMES[template],
            "tiles": len(positions),
            "layers": layers,
            "attempts": attempts,
            "solvable": ok,
        })
    print(f"solvable: {solved}/100, max generation attempts: {max_attempts}")
    for chapter in range(10):
        rows = report[chapter * 10:(chapter + 1) * 10]
        print(f"chapter {chapter + 1}: tiles {rows[0]['tiles']}-{rows[-1]['tiles']}, "
              f"layers {rows[0]['layers']}-{rows[-1]['layers']}, "
              f"templates {', '.join(r['template'] for r in rows)}")
    if "--json" in sys.argv:
        print(json.dumps(report, ensure_ascii=False))
    return 0 if solved == 100 else 1


if __name__ == "__main__":
    sys.exit(main())
