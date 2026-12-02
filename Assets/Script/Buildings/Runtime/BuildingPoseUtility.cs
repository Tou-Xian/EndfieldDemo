using System.Collections.Generic;
using Endfield.GridBuilding;
using UnityEngine;

namespace Endfield.Buildings
{
    /// <summary>
    /// 计算建筑和预览共用的世界姿态。
    /// 预制体根节点位于锚点格中心的底部，局部 X/Z 对应网格 U/V。
    /// </summary>
    public static class BuildingPoseUtility
    {
        public static bool TryCalculate(
            BuildSurfaceDomain domain,
            GridCoordinate origin,
            BuildingRotation rotation,
            IReadOnlyList<GridCoordinate> occupiedCells,
            out Pose pose)
        {
            pose = default;

            if (domain == null ||
                !domain.isActiveAndEnabled ||
                !domain.HasGrid ||
                occupiedCells == null ||
                occupiedCells.Count == 0 ||
                (int)rotation < 0 ||
                (int)rotation > 3)
            {
                return false;
            }

            SurfaceGrid grid = domain.Grid;

            if (!grid.Contains(origin))
            {
                return false;
            }

            // 建筑保持水平，第一版只支持水平的网格坐标系。
            if (Mathf.Abs(grid.AxisU.y) > 0.001f ||
                Mathf.Abs(grid.AxisV.y) > 0.001f)
            {
                return false;
            }

            Vector3 gridUp = Vector3.Cross(grid.AxisV, grid.AxisU);

            if (Vector3.Dot(gridUp, Vector3.up) < 0.999f)
            {
                return false;
            }

            float foundationHeight = float.NegativeInfinity;

            foreach (GridCoordinate coordinate in occupiedCells)
            {
                if (!grid.TryGetCell(coordinate, out SurfaceCell cell) ||
                    !cell.surfaceValid ||
                    !IsFinite(cell.maxHeight))
                {
                    return false;
                }

                foundationHeight = Mathf.Max(foundationHeight, cell.maxHeight);
            }

            Vector3 position = GridHelper.GetCellCenter(grid, origin);

            // SurfaceSample.height 为世界 Y 高度，不需要再叠加网格原点高度。
            position.y = foundationHeight;

            if (!IsFinite(position.x) ||
                !IsFinite(position.y) ||
                !IsFinite(position.z))
            {
                return false;
            }

            // 消除允许误差内的微小倾斜，确保建筑始终保持水平。
            Vector3 forward = Vector3.ProjectOnPlane(grid.AxisV, Vector3.up);
            Quaternion baseRotation = Quaternion.LookRotation(forward, Vector3.up);

            // footprint 的 90° 映射为 (-V, U)，对应 Unity 绕 Y 轴旋转 -90°。
            Quaternion rotationOffset = Quaternion.AngleAxis(
                -(int)rotation * 90f,
                Vector3.up);

            pose = new Pose(position, rotationOffset * baseRotation);
            return true;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
