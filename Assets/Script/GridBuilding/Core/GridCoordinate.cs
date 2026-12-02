using System;
using UnityEngine;

namespace Endfield.GridBuilding
{
    /// <summary>
    /// 二维网格的逻辑坐标：
    /// A cell coordinate in a build surface's local 2D grid.
    /// X maps to the surface's local U axis and Y maps to its local V axis.
    /// This type intentionally does not contain world-position conversion logic.
    /// </summary>
    [Serializable]
    public struct GridCoordinate : IEquatable<GridCoordinate>
    {
        public int x;
        public int y;

        public GridCoordinate(int x, int y)
        {
            this.x = x;
            this.y = y;
        }

        public static GridCoordinate Zero => new GridCoordinate(0, 0);

        public Vector2Int ToVector2Int()
        {
            return new Vector2Int(x, y);
        }

        public static GridCoordinate FromVector2Int(Vector2Int value)
        {
            return new GridCoordinate(value.x, value.y);
        }

        public static GridCoordinate operator +(GridCoordinate left, GridCoordinate right)
        {
            return new GridCoordinate(left.x + right.x, left.y + right.y);
        }

        public static GridCoordinate operator -(GridCoordinate left, GridCoordinate right)
        {
            return new GridCoordinate(left.x - right.x, left.y - right.y);
        }

        public static bool operator ==(GridCoordinate left, GridCoordinate right)
        {
            return left.x == right.x && left.y == right.y;
        }

        public static bool operator !=(GridCoordinate left, GridCoordinate right)
        {
            return !(left == right);
        }

        public bool Equals(GridCoordinate other)
        {
            return x == other.x && y == other.y;
        }

        public override bool Equals(object obj)
        {
            return obj is GridCoordinate other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (x * 712) ^ y;
            }
        }

        public override string ToString()
        {
            return $"({x}, {y})";
        }
    }
}
