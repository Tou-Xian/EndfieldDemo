using System;
using System.Diagnostics;
using UnityEngine;

namespace Endfield.GridBuilding
{
    public static class GridHelper
    {
        /// <summary>
        /// 返回单元在局部 U/V 平面上的最小角点。
        /// </summary>
        /// <param name="grid"></param>
        /// <param name="coordinate"></param>
        /// <returns></returns>
        public static Vector3 GetCellMinCorner(SurfaceGrid grid, GridCoordinate coordinate)
        {
            ValidateCoordinates(grid, coordinate);

            float offsetU = coordinate.x * grid.Settings.CellSize;
            float offsetV = coordinate.y * grid.Settings.CellSize;
            
            return grid.Origin + grid.AxisU *  offsetU + grid.AxisV * offsetV;
        }

        /// <summary>
        /// 返回单元中心对应的世界空间采样位置。
        /// 注意：这里返回的是采样前的位置，不一定在实际表面上。
        /// </summary>
        /// <param name="grid"></param>
        /// <param name="coordinate"></param>
        /// <returns></returns>
        public static Vector3 GetCellCenter(SurfaceGrid grid, GridCoordinate coordinate)
        {
            ValidateCoordinates(grid, coordinate);
            
            float halfCellSize = grid.Settings.CellSize * 0.5f;
            
            return GetCellMinCorner(grid, coordinate) + grid.AxisU * halfCellSize +  grid.AxisV * halfCellSize;
        }

        /// <summary>
        /// 返回单元内部指定归一化位置对应的世界空间位置。
        /// localU 和 localV 的有效范围为 0 到 1。
        /// </summary>
        /// <param name="grid"></param>
        /// <param name="coordinate"></param>
        /// <param name="localU"></param>
        /// <param name="localV"></param>
        /// <returns></returns>
        public static Vector3 GetCellPoint(SurfaceGrid grid, GridCoordinate coordinate, float localU, float localV)
        {
            ValidateCoordinates(grid, coordinate);

            if (localU < 0f || localU > 1f)
            {
                throw new ArgumentOutOfRangeException(nameof(localU), "Local U must be between 0 and 1.");
            }

            if (localV < 0f || localV > 1f)
            {
                throw new ArgumentOutOfRangeException(nameof(localV), "Local V must be between 0 and 1.");
            }
            
            float cellSize = grid.Settings.CellSize;
            Vector3 minCorner = GetCellMinCorner(grid, coordinate);
            
            return minCorner +
                   grid.AxisU * (localU * cellSize) +
                   grid.AxisV * (localV * cellSize);
        }

        /// <summary>
        /// 将世界位置转换为网格坐标。
        /// 返回的坐标可能位于网格范围之外。
        /// </summary>
        /// <param name="grid"></param>
        /// <param name="worldPosition"></param>
        /// <returns></returns>
        /// <exception cref="ArgumentNullException"></exception>
        public static GridCoordinate WorldToCoordinate(SurfaceGrid grid, Vector3 worldPosition)
        {
            if (grid == null)
            {
                throw new ArgumentNullException(nameof(grid));
            }
            
            Vector3 offset = worldPosition - grid.Origin;
            
            float distanceU = Vector3.Dot(offset, grid.AxisU);
            float distanceV = Vector3.Dot(offset, grid.AxisV);
            
            int coordinateU = Mathf.FloorToInt(distanceU / grid.Settings.CellSize);
            int coordinateV = Mathf.FloorToInt(distanceV / grid.Settings.CellSize);
            
            return new GridCoordinate(coordinateU, coordinateV);
        }

        /// <summary>
        /// 尝试将世界位置转换为网格范围内的坐标。
        /// </summary>
        /// <param name="grid"></param>
        /// <param name="worldPosition"></param>
        /// <param name="coordinate"></param>
        /// <returns></returns>
        public static bool TryWorldToCoordinate(SurfaceGrid grid, Vector3 worldPosition, out GridCoordinate coordinate)
        {
            coordinate = WorldToCoordinate(grid, worldPosition);
            return grid.Contains(coordinate);
        }

        private static void ValidateCoordinates(SurfaceGrid grid, GridCoordinate coordinate)
        {
            if (grid == null)
            {
                throw new ArgumentNullException(nameof(grid));
            }

            if (!grid.Contains(coordinate))
            {
                throw new ArgumentOutOfRangeException(nameof(coordinate), $"Coordinate {coordinate} is outside the grid.");
            }
        }
    }
}
