using System;
using Endfield.GridBuilding;
using UnityEngine;

namespace Endfield.GridBuilding
{
    /// <summary>
    /// 建造表面的网格数据容器
    /// 负责保存网格原点，局部UV轴，网格设置，所有的SurfaceCell
    /// 根据GridCoordinate查询和写入单元
    /// </summary>
    public class SurfaceGrid
    {
        private readonly Vector3 origin;
        private readonly Vector3 axisU;
        private readonly Vector3 axisV;
        private readonly SurfaceGridSettings settings;
        private readonly SurfaceCell[]  cells;
        private readonly bool[] initializedCells;

        public Vector3  Origin => origin;
        public Vector3 AxisU => axisU;
        public Vector3 AxisV => axisV;
        public SurfaceGridSettings Settings => settings;
        
        public int CellCount => cells.Length;
        
        public SurfaceGrid(Vector3 origin, Vector3 axisU, Vector3 axisV, SurfaceGridSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            if (!settings.IsValid())
            {
                throw new ArgumentException("Surface grid settings are invalid.", nameof(settings));
            }
            
            VaildateAxis(axisU, nameof(axisU));
            VaildateAxis(axisV, nameof(axisV));
            
            Vector3 normalizedU = axisU.normalized;
            Vector3 normalizedV = axisV.normalized;

            if (Mathf.Abs(Vector3.Dot(normalizedU, normalizedV)) > 0.001f)
            {
                throw new ArgumentException("Surface grid axes must be perpendicular.");
            }
            
            this.origin = origin;
            this.axisU = normalizedU;
            this.axisV = normalizedV;
            this.settings = settings;
            
            cells =  new SurfaceCell[settings.CellCount];
            initializedCells = new bool[settings.CellCount];
        }

        public bool Contains(GridCoordinate coordinate)
        {
            return coordinate.x >= 0 &&
                   coordinate.x < settings.CellCountU &&
                   coordinate.y >= 0 &&
                   coordinate.y < settings.CellCountV;
        }

        public void SetCell(GridCoordinate coordinate, SurfaceCell cell)
        {
            if (!Contains(coordinate))
            {
                throw new ArgumentOutOfRangeException(nameof(coordinate), $"Coordinate {coordinate} is outside the grid.");
            }

            if (cell.gridCoordinate != coordinate)
            {
                throw new ArgumentException("The cell coordinate does not match the target coordinate.", nameof(cell));
            }
            
            int index = GetIndex(coordinate);
            
            cells[index] = cell;
            initializedCells[index] = true;
        }

        public bool TryGetCell(GridCoordinate coordinate, out SurfaceCell cell)
        {
            if (!Contains(coordinate))
            {
                cell = default;
                return false;
            }
            
            int index = GetIndex(coordinate);

            if (!initializedCells[index])
            {
                cell = default;
                return false;
            }
            
            cell = cells[index];
            return true;
        }

        public SurfaceCell GetCell(GridCoordinate coordinate)
        {
            if (!TryGetCell(coordinate, out SurfaceCell cell))
            {
                throw new InvalidOperationException($"Cell {coordinate} does not exist or has not been initialized.");
            }
            
            return cell;
        }

        private int GetIndex(GridCoordinate coordinate)
        {
            return coordinate.y * settings.CellCountU + coordinate.x;
        }

        private static void VaildateAxis(Vector3 axis, string parameterName)
        {
            if (axis.sqrMagnitude < 0.000001f)
            {
                throw new ArgumentException("Grid axis cannot be a zero vector.", parameterName);
            }
        }
    }
}