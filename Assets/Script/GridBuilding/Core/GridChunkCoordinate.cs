using System;

namespace Endfield.GridBuilding
{
    [Serializable]
    public struct GridChunkCoordinate : IEquatable<GridChunkCoordinate>
    {
        public int x;
        public int y;

        public GridChunkCoordinate(int x, int y)
        {
            this.x = x;
            this.y = y;
        }

        public static GridChunkCoordinate FromCell(GridCoordinate cell, int chunkSize)
        {
            if (chunkSize <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(chunkSize));
            }
            
            return new GridChunkCoordinate(FloorDivide(cell.x, chunkSize), FloorDivide(cell.y, chunkSize));
        }
        
        public GridCoordinate ToLocalCoordinate(GridCoordinate coordinate, int chunkSize)
        {
            return new GridCoordinate(PositiveModulo(coordinate.x, chunkSize), PositiveModulo(coordinate.y, chunkSize));
        }

        private static int FloorDivide(int value, int divisor)
        {
            int quotient = value / divisor;
            int remainder = value % divisor;

            if (remainder < 0)
            {
                quotient--;
            }
            
            return quotient;
        }

        private static int PositiveModulo(int value, int divisor)
        {
            int remainder = value % divisor;
            return remainder < 0 ? remainder + divisor : remainder;
        }

        public bool Equals(GridChunkCoordinate other)
        {
            return x == other.x && y == other.y;
        }
        
        public override bool Equals(object obj)
        {
            return obj is GridChunkCoordinate coordinates && Equals(coordinates);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (x * 712) ^ y;
            }
        }
        
        public static bool operator ==(GridChunkCoordinate left, GridChunkCoordinate right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(GridChunkCoordinate left, GridChunkCoordinate right)
        {
            return !left.Equals(right);
        }

        public override string ToString()
        {
            return $"({x}, {y})";
        }
    }
}