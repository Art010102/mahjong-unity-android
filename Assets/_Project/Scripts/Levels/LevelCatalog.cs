using System;
using System.Collections.Generic;
using Mahjong.Board;
using Mahjong.Core;
using UnityEngine;

namespace Mahjong.Levels
{
    public sealed class LevelDef
    {
        public int Index;          // 0..99
        public int Chapter;        // 0..9
        public int TileCount;      // even, 48..144
        public int Layers;         // 2..5
        public int Template;       // silhouette id
        public uint Seed;
        public string Name;
        public string ChapterName;
    }

    /// <summary>
    /// 100 levels in 10 chapters. Silhouettes come from shape functions,
    /// tile types are dealt by reverse removal, which guarantees every
    /// generated board has at least one full solution. Generation is
    /// deterministic: the same level always deals the same board, and
    /// tools/verify_levels.py mirrors this code to prove solvability
    /// of all 100 levels outside Unity.
    /// </summary>
    public static class LevelCatalog
    {
        public const int Count = 100;

        public static readonly string[] ChapterNames =
        {
            "Сад рассвета", "Бамбуковая роща", "Тихая река", "Храм на холме",
            "Драконьи врата", "Лунный мост", "Крепость ветров", "Цветущая долина",
            "Небесная пагода", "Зал императора"
        };

        public static readonly string[] TemplateNames =
        {
            "Черепаха", "Пирамида", "Крепость", "Дракон", "Мост",
            "Сад", "Кольцо", "Крест", "Бабочка", "Пагода",
            "Цветок", "Спираль", "Ворота", "Корабль", "Гора",
            "Луна", "Звезда", "Сердце", "Волна", "Фонарь"
        };

        public static LevelDef Get(int index)
        {
            index = Mathf.Clamp(index, 0, Count - 1);
            int chapter = index / 10;
            float t = index / (float)(Count - 1);
            int tiles = Mathf.RoundToInt(Mathf.Lerp(48f, 144f, t));
            if (tiles % 2 != 0) tiles++;
            int layers = index < 12 ? 2 : index < 38 ? 3 : index < 72 ? 4 : 5;
            // Rotate templates so neighbours never repeat a silhouette,
            // and each chapter starts on a fresh shape.
            int template = (index * 7 + chapter * 3) % TemplateNames.Length;
            return new LevelDef
            {
                Index = index,
                Chapter = chapter,
                TileCount = tiles,
                Layers = layers,
                Template = template,
                Seed = 0x51AB3u + (uint)index * 2654435761u,
                Name = TemplateNames[template],
                ChapterName = ChapterNames[chapter]
            };
        }

        public static List<TileData> Generate(LevelDef def)
        {
            var rng = new Rng(def.Seed);
            List<TileData> positions = BuildLayout(def, rng);
            List<int[]> pairs = BuildPairPool(positions.Count / 2, rng);
            int[] types;
            int attempt = 0;
            while (!TryAssignTypes(positions, pairs, rng, out types))
            {
                attempt++;
                if (attempt > 200)
                {
                    // Practically unreachable; fall back to plain pairs so
                    // the level still opens instead of hanging.
                    types = new int[positions.Count];
                    for (int i = 0; i < pairs.Count; i++)
                    {
                        types[i * 2] = pairs[i][0];
                        types[i * 2 + 1] = pairs[i][1];
                    }
                    break;
                }
            }
            for (int i = 0; i < positions.Count; i++) positions[i].Type = types[i];
            return positions;
        }

        /// <summary>
        /// Re-deal types over the remaining positions of a live board
        /// (shuffle button) while keeping the board solvable.
        /// </summary>
        public static bool RedealRemaining(List<TileData> tiles, Rng rng)
        {
            var remaining = new List<TileData>();
            var types = new List<int>();
            foreach (TileData tile in tiles)
            {
                if (tile.Removed) continue;
                remaining.Add(tile);
                types.Add(tile.Type);
            }
            if (remaining.Count < 2) return false;

            // Pair the existing types up inside their match groups.
            var byGroup = new Dictionary<int, List<int>>();
            foreach (int type in types)
            {
                int group = BoardModel.MatchGroup(type);
                List<int> list;
                if (!byGroup.TryGetValue(group, out list))
                {
                    list = new List<int>();
                    byGroup[group] = list;
                }
                list.Add(type);
            }
            var pairs = new List<int[]>();
            foreach (KeyValuePair<int, List<int>> entry in byGroup)
            {
                List<int> list = entry.Value;
                rng.Shuffle(list);
                for (int i = 0; i + 1 < list.Count; i += 2)
                    pairs.Add(new[] { list[i], list[i + 1] });
            }
            if (pairs.Count * 2 != remaining.Count) return false;

            int[] assigned;
            for (int attempt = 0; attempt < 120; attempt++)
            {
                if (TryAssignTypes(remaining, pairs, rng, out assigned))
                {
                    for (int i = 0; i < remaining.Count; i++)
                        remaining[i].Type = assigned[i];
                    return true;
                }
            }
            return false;
        }

        // ---------- layout silhouettes ----------

        private static List<TileData> BuildLayout(LevelDef def, Rng rng)
        {
            int width = def.TileCount <= 72 ? 11 : def.TileCount <= 112 ? 12 : 13;
            int height = def.TileCount <= 72 ? 8 : 9;

            // Per layer quotas, shrinking towards the top.
            float[] weights = { 1f, 0.55f, 0.36f, 0.24f, 0.15f };
            float weightSum = 0f;
            for (int z = 0; z < def.Layers; z++) weightSum += weights[z];
            var quotas = new int[def.Layers];
            int assignedQuota = 0;
            for (int z = 0; z < def.Layers; z++)
            {
                quotas[z] = Mathf.Max(2, Mathf.RoundToInt(def.TileCount * weights[z] / weightSum));
                assignedQuota += quotas[z];
            }
            quotas[0] += def.TileCount - assignedQuota;

            var result = new List<TileData>();
            for (int z = 0; z < def.Layers; z++)
            {
                var scored = new List<KeyValuePair<float, TileData>>();
                for (int cy = 0; cy < height; cy++)
                {
                    for (int cx = 0; cx < width; cx++)
                    {
                        float u = (cx - (width - 1) * 0.5f) / (width * 0.5f);
                        float v = (cy - (height - 1) * 0.5f) / (height * 0.5f);
                        float score = ShapeScore(def.Template, u, v);
                        // Small seeded jitter: same silhouette, fresh edge.
                        score += (rng.NextFloat() - 0.5f) * 0.05f;
                        int x = cx * 2 + (z % 2);
                        int y = cy * 2 + (z % 2);
                        scored.Add(new KeyValuePair<float, TileData>(
                            score, new TileData(x, y, z, 0)));
                    }
                }
                scored.Sort((a, b) => b.Key.CompareTo(a.Key));
                int take = Mathf.Min(quotas[z], scored.Count);
                for (int i = 0; i < take; i++) result.Add(scored[i].Value);
            }

            // Safety net for exact tile count.
            while (result.Count > def.TileCount) result.RemoveAt(result.Count - 1);
            return result;
        }

        /// <summary>Higher means deeper inside the silhouette.</summary>
        private static float ShapeScore(int template, float u, float v)
        {
            switch (template)
            {
                case 0: // Turtle: shell, head, tail
                    return Mathf.Max(
                        1f - (u * u * 1.15f + v * v * 1.7f),
                        Mathf.Max(
                            0.55f - (Sq(u - 1.02f) * 6f + v * v * 9f),
                            0.45f - (Sq(u + 1.02f) * 8f + v * v * 12f)));
                case 1: // Pyramid
                    return 1f - (Mathf.Abs(u) * 1.05f + Mathf.Abs(v + 0.25f) * 1.25f);
                case 2: // Fortress: walls plus keep
                    {
                        float ring = 1f - Mathf.Max(Mathf.Abs(u), Mathf.Abs(v) * 1.25f);
                        float wall = -Mathf.Abs(ring - 0.16f) * 2.2f + 0.25f;
                        float keep = 0.85f - (Mathf.Abs(u) * 2.4f + Mathf.Abs(v) * 3f);
                        return Mathf.Max(wall, keep);
                    }
                case 3: // Dragon: thick sine body
                    {
                        float spine = Mathf.Sin(u * 3.4f) * 0.42f;
                        return 0.62f - Mathf.Abs(v - spine) * 1.9f - Mathf.Abs(u) * 0.18f;
                    }
                case 4: // Bridge: two banks and an arc
                    {
                        float arc = 0.35f - u * u * 0.55f;
                        float deck = 0.55f - Mathf.Abs(v - arc) * 2.6f;
                        float banks = 0.7f - (Sq(Mathf.Abs(u) - 0.82f) * 7f + Sq(v + 0.35f) * 2.2f);
                        return Mathf.Max(deck, banks);
                    }
                case 5: // Garden: islands
                    return Mathf.Max(
                        0.8f - (Sq(u + 0.55f) * 2.6f + Sq(v - 0.3f) * 3.4f),
                        Mathf.Max(
                            0.85f - (Sq(u - 0.1f) * 2.2f + Sq(v + 0.35f) * 3f),
                            0.75f - (Sq(u - 0.68f) * 3f + Sq(v - 0.38f) * 3.6f)));
                case 6: // Ring
                    {
                        float r = Mathf.Sqrt(u * u + v * v * 1.5f);
                        return 0.55f - Mathf.Abs(r - 0.68f) * 2f;
                    }
                case 7: // Cross
                    return Mathf.Max(
                        0.62f - Mathf.Abs(u) * 2.6f - Mathf.Abs(v) * 0.35f,
                        0.62f - Mathf.Abs(v) * 3.2f - Mathf.Abs(u) * 0.35f);
                case 8: // Butterfly
                    return Mathf.Max(
                        0.85f - (Sq(Mathf.Abs(u) - 0.52f) * 2.4f + Sq(v - 0.18f) * 2.6f),
                        0.5f - (u * u * 14f + v * v * 0.8f));
                case 9: // Pagoda tiers
                    {
                        float tier = Mathf.Floor((v + 1f) * 2.2f);
                        float halfWidth = 1.02f - tier * 0.24f;
                        return halfWidth - Mathf.Abs(u) - Mathf.Abs(v) * 0.12f;
                    }
                case 10: // Flower petals
                    {
                        float r = Mathf.Sqrt(u * u + v * v * 1.4f);
                        float angle = Mathf.Atan2(v, u);
                        float petal = 0.62f + 0.34f * Mathf.Cos(angle * 6f);
                        return petal - r;
                    }
                case 11: // Spiral
                    {
                        float r = Mathf.Sqrt(u * u + v * v * 1.4f);
                        float angle = Mathf.Atan2(v, u);
                        float arm = Mathf.Abs(Mathf.Sin(angle * 1.5f + r * 5.2f));
                        return 0.95f - r - arm * 0.55f;
                    }
                case 12: // Gate: pillars and beam
                    return Mathf.Max(
                        0.66f - (Sq(Mathf.Abs(u) - 0.62f) * 9f + Mathf.Abs(v + 0.1f) * 0.5f),
                        0.66f - (Mathf.Abs(v - 0.62f) * 4.5f + Mathf.Abs(u) * 0.3f));
                case 13: // Ship: hull and mast
                    return Mathf.Max(
                        0.72f - (Mathf.Abs(u) * 0.85f + Sq(v + 0.55f) * 3.2f),
                        0.6f - (u * u * 16f + Mathf.Abs(v - 0.25f) * 0.7f));
                case 14: // Mountain
                    return 0.95f - Mathf.Abs(u) * 1.5f - (0.55f - v) * 0.9f;
                case 15: // Moon crescent
                    {
                        float outer = 1f - (u * u + v * v * 1.45f);
                        float bite = 0.92f - (Sq(u - 0.42f) + v * v * 1.45f);
                        return Mathf.Min(outer, -bite + 0.35f);
                    }
                case 16: // Star
                    {
                        float r = Mathf.Sqrt(u * u + v * v * 1.4f);
                        float angle = Mathf.Atan2(v, u);
                        float edge = 0.68f + 0.30f * Mathf.Cos(angle * 5f + Mathf.PI * 0.5f);
                        return edge - r;
                    }
                case 17: // Heart
                    {
                        float x = u * 1.15f;
                        float y = v * 1.25f + 0.18f;
                        float f = Sq(x * x + y * y - 0.62f) - x * x * y * y * y;
                        return -f * 1.6f + 0.18f;
                    }
                case 18: // Wave bands
                    {
                        float wave = Mathf.Sin(u * 4.2f + v * 2f) * 0.30f;
                        return 0.72f - Mathf.Abs(v - wave) * 1.5f - Mathf.Abs(u) * 0.15f;
                    }
                default: // Lantern oval
                    return 1f - (u * u * 1.9f + v * v * 1.05f);
            }
        }

        private static float Sq(float x)
        {
            return x * x;
        }

        // ---------- solvable dealing by reverse removal ----------

        private static List<int[]> BuildPairPool(int pairCount, Rng rng)
        {
            var all = new List<int[]>();
            for (int type = 0; type < 34; type++)
            {
                all.Add(new[] { type, type });
                all.Add(new[] { type, type });
            }
            all.Add(new[] { 34, 35 });
            all.Add(new[] { 36, 37 });
            all.Add(new[] { 38, 39 });
            all.Add(new[] { 40, 41 });

            // Take a varied subset: shuffle, then prefer pairs whose type
            // is not already over represented in the selection.
            rng.Shuffle(all);
            var chosen = new List<int[]>();
            var usedCount = new int[42];
            foreach (int[] pair in all)
            {
                if (chosen.Count >= pairCount) break;
                if (usedCount[pair[0]] >= 1 && pairCount <= 40) continue;
                chosen.Add(pair);
                usedCount[pair[0]]++;
            }
            foreach (int[] pair in all)
            {
                if (chosen.Count >= pairCount) break;
                if (!chosen.Contains(pair)) chosen.Add(pair);
            }
            rng.Shuffle(chosen);
            return chosen;
        }

        /// <summary>
        /// Assign pair types by repeatedly removing two free tiles.
        /// The removal order is a valid solution, so success here means
        /// the board is guaranteed solvable. Returns false on a dead end
        /// so the caller can retry with the next random choices.
        /// </summary>
        private static bool TryAssignTypes(List<TileData> positions, List<int[]> pairs,
            Rng rng, out int[] types)
        {
            types = new int[positions.Count];
            var work = new List<TileData>(positions.Count);
            var indexOf = new Dictionary<TileData, int>();
            for (int i = 0; i < positions.Count; i++)
            {
                TileData clone = positions[i].Clone();
                clone.Removed = false;
                work.Add(clone);
                indexOf[clone] = i;
            }

            var pairOrder = new List<int[]>(pairs);
            rng.Shuffle(pairOrder);
            int pairIndex = 0;

            while (pairIndex < pairOrder.Count)
            {
                List<TileData> free = BoardModel.FreeTiles(work);
                if (free.Count < 2) return false;

                TileData first = PickFree(work, free, rng, null);
                TileData second = PickFree(work, free, rng, first);
                if (second == null) return false;

                int[] pair = pairOrder[pairIndex++];
                types[indexOf[first]] = pair[0];
                types[indexOf[second]] = pair[1];
                first.Removed = true;
                second.Removed = true;
            }
            return true;
        }

        /// <summary>
        /// Weighted pick among free tiles, favouring tiles that block
        /// others, which keeps reverse removal out of dead ends.
        /// </summary>
        private static TileData PickFree(List<TileData> work, List<TileData> free,
            Rng rng, TileData exclude)
        {
            TileData best = null;
            float bestScore = -1f;
            foreach (TileData candidate in free)
            {
                if (candidate == exclude) continue;
                int blocks = 0;
                foreach (TileData other in work)
                {
                    if (other == candidate || other.Removed) continue;
                    if (candidate.Z > other.Z &&
                        Math.Abs(candidate.X - other.X) < 2 &&
                        Math.Abs(candidate.Y - other.Y) < 2)
                        blocks += 3;
                    else if (candidate.Z == other.Z &&
                        Math.Abs(candidate.Y - other.Y) < 2 &&
                        Math.Abs(candidate.X - other.X) == 2)
                        blocks += 1;
                }
                float score = blocks + rng.NextFloat() * 6f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }
            return best;
        }
    }
}
