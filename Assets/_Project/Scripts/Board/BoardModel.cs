using System.Collections.Generic;

namespace Mahjong.Board
{
    /// <summary>One tile on the half step grid. Footprint is 2x2 half steps.</summary>
    public sealed class TileData
    {
        public int X;
        public int Y;
        public int Z;
        public int Type;
        public bool Removed;

        public TileData(int x, int y, int z, int type)
        {
            X = x;
            Y = y;
            Z = z;
            Type = type;
        }

        public TileData Clone()
        {
            return new TileData(X, Y, Z, Type) { Removed = Removed };
        }
    }

    /// <summary>
    /// Mahjong Solitaire rules. A tile is free when nothing overlaps it
    /// from a higher layer and its left or right side is open. Flowers
    /// match flowers, seasons match seasons, everything else matches
    /// only its own type.
    /// </summary>
    public static class BoardModel
    {
        public static int MatchGroup(int type)
        {
            if (type >= 34 && type <= 37) return 34;
            if (type >= 38 && type <= 41) return 38;
            return type;
        }

        public static bool Matches(TileData a, TileData b)
        {
            return a != b && MatchGroup(a.Type) == MatchGroup(b.Type);
        }

        private static bool Overlaps(TileData a, TileData b)
        {
            int dx = a.X - b.X;
            int dy = a.Y - b.Y;
            if (dx < 0) dx = -dx;
            if (dy < 0) dy = -dy;
            return dx < 2 && dy < 2;
        }

        public static bool IsFree(IList<TileData> tiles, TileData tile)
        {
            if (tile.Removed) return false;
            bool leftBlocked = false;
            bool rightBlocked = false;
            for (int i = 0; i < tiles.Count; i++)
            {
                TileData other = tiles[i];
                if (other == tile || other.Removed) continue;
                if (other.Z > tile.Z && Overlaps(tile, other)) return false;
                if (other.Z == tile.Z)
                {
                    int dy = other.Y - tile.Y;
                    if (dy < 0) dy = -dy;
                    if (dy < 2)
                    {
                        if (other.X == tile.X - 2) leftBlocked = true;
                        else if (other.X == tile.X + 2) rightBlocked = true;
                    }
                }
            }
            return !leftBlocked || !rightBlocked;
        }

        public static List<TileData> FreeTiles(IList<TileData> tiles)
        {
            var free = new List<TileData>();
            for (int i = 0; i < tiles.Count; i++)
                if (IsFree(tiles, tiles[i])) free.Add(tiles[i]);
            return free;
        }

        /// <summary>First available matching pair among free tiles, or null.</summary>
        public static TileData[] FindPair(IList<TileData> tiles)
        {
            List<TileData> free = FreeTiles(tiles);
            for (int i = 0; i < free.Count; i++)
                for (int j = i + 1; j < free.Count; j++)
                    if (Matches(free[i], free[j]))
                        return new[] { free[i], free[j] };
            return null;
        }

        public static int Remaining(IList<TileData> tiles)
        {
            int count = 0;
            for (int i = 0; i < tiles.Count; i++)
                if (!tiles[i].Removed) count++;
            return count;
        }
    }
}
