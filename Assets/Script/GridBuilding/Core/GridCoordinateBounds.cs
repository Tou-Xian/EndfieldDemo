using System;

namespace Endfield.GridBuilding
{
    [Serializable]
    public struct  GridCoordinateBounds
    {
        public GridCoordinate minimum;
        public int sizeU;
        public int sizeV;
        
        public bool IsValid
        {
            get
            {
                return sizeU > 0 && sizeV > 0 && (long)minimum.x + sizeU <= int.MaxValue && (long)minimum.y + sizeV <= int.MaxValue;
            }
        }
        
        public GridCoordinate MaximumExclusive
        {
            get
            {
                if (!IsValid)
                {
                    throw new InvalidOperationException($"Invalid grid coordinate bounds: {this}");
                }

                return new GridCoordinate(minimum.x + sizeU, minimum.y + sizeV);
            }
        }

        public GridCoordinateBounds(GridCoordinate minimum, int sizeU, int sizeV)
        {
            if (sizeU <= 0 || sizeV <= 0)
            {
                throw new ArgumentOutOfRangeException();
            }
            
            if ((long)minimum.x + sizeU > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(sizeU), "The X coordinate range overflows Int32.");
            }

            if ((long)minimum.y + sizeV > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(sizeV), "The Y coordinate range overflows Int32.");
            }
            
            this.minimum = minimum;
            this.sizeU = sizeU;
            this.sizeV = sizeV;
        }
        
        public bool Contains(GridCoordinate coordinate)
        {
            return IsValid &&
                   coordinate.x >= minimum.x &&
                   coordinate.x < minimum.x + sizeU &&
                   coordinate.y >= minimum.y &&
                   coordinate.y < minimum.y + sizeV;
        }
        
        public bool Contains(GridCoordinateBounds other)
        {
            if (!IsValid || !other.IsValid)
            {
                return false;
            }

            long thisMaxX = (long)minimum.x + sizeU;
            long thisMaxY = (long)minimum.y + sizeV;

            long otherMaxX = (long)other.minimum.x + other.sizeU;
            long otherMaxY = (long)other.minimum.y + other.sizeV;

            return other.minimum.x >= minimum.x &&
                   other.minimum.y >= minimum.y &&
                   otherMaxX <= thisMaxX &&
                   otherMaxY <= thisMaxY;
        }
        
        public override string ToString()
        {
            return $"Minimum: {minimum}, Size: ({sizeU}, {sizeV})";
        }
    }
}