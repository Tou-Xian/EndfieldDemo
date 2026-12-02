using System;
using System.Collections.Generic;
using Endfield.Buildings;

namespace Endfield.GridBuilding
{
    public enum PlacementFailureReason
    {
        None,
        InvalidDefinition,
        UnsupportedRotation,
        UnsupportedSurface,
        OutsideDomain,
        MissingCell,
        InvalidSurface,
        UnbuildableSurface,
        HeightRangeExceeded,
        Occupied,
        MissingResourcePoint,
        ResourceTypeMismatch,
        ResourceDisabled,
        ResourceOccupied
    }

    /// <summary>
    /// 放置校验结果。占地坐标是本次查询的独立快照。
    /// </summary>
    public readonly struct PlacementValidationResult
    {
        public bool IsValid { get; }
        public PlacementFailureReason FailureReason { get; }
        public GridCoordinate FailedCoordinate { get; }
        public IReadOnlyList<GridCoordinate> OccupiedCoordinates { get; }

        private PlacementValidationResult(
            bool isValid,
            PlacementFailureReason failureReason,
            GridCoordinate failedCoordinate,
            IReadOnlyList<GridCoordinate> occupiedCoordinates)
        {
            IsValid = isValid;
            FailureReason = failureReason;
            FailedCoordinate = failedCoordinate;
            OccupiedCoordinates = occupiedCoordinates;
        }

        public static PlacementValidationResult Success(
            IReadOnlyList<GridCoordinate> coordinates)
        {
            return new PlacementValidationResult(
                true,
                PlacementFailureReason.None,
                default,
                coordinates);
        }

        public static PlacementValidationResult Failure(
            PlacementFailureReason reason,
            GridCoordinate coordinate,
            IReadOnlyList<GridCoordinate> coordinates)
        {
            return new PlacementValidationResult(
                false,
                reason,
                coordinate,
                coordinates);
        }
    }

    /// <summary>
    /// 查询当前网格并校验建筑放置条件，不修改网格或创建建筑。
    /// </summary>
    public sealed class BuildPlacementValidator
    {
        /// <summary>
        /// occupancyProvider 为 null 时只校验表面，不检查建筑占用。
        /// 正式放置前应传入占用查询实现，并重新执行校验。
        /// </summary>
        public PlacementValidationResult Validate(
            BuildSurfaceHit surfaceHit,
            BuildingDefinition definition,
            BuildingRotation rotation,
            IBuildOccupancyProvider occupancyProvider = null)
        {
            IReadOnlyList<GridCoordinate> emptyCoordinates =
                Array.Empty<GridCoordinate>();

            if (definition == null ||
                !definition.IsValid() ||
                float.IsNaN(definition.MaximumHeightRange) ||
                float.IsInfinity(definition.MaximumHeightRange) ||
                definition.MaximumHeightRange < 0f)
            {
                return PlacementValidationResult.Failure(
                    PlacementFailureReason.InvalidDefinition,
                    surfaceHit.coordinate,
                    emptyCoordinates);
            }

            if ((int)rotation < 0 ||
                (int)rotation > 3 ||
                !definition.SupportsRotation(rotation))
            {
                return PlacementValidationResult.Failure(
                    PlacementFailureReason.UnsupportedRotation,
                    surfaceHit.coordinate,
                    emptyCoordinates);
            }

            BuildSurfaceDomain domain = surfaceHit.domain;
            BuildSurfacePatch patch = surfaceHit.patch;

            if (domain == null ||
                !domain.isActiveAndEnabled ||
                !domain.HasGrid ||
                domain.Registry == null ||
                patch == null ||
                !patch.isActiveAndEnabled ||
                patch.Domain != domain ||
                !patch.IsGenerated)
            {
                return PlacementValidationResult.Failure(
                    PlacementFailureReason.InvalidSurface,
                    surfaceHit.coordinate,
                    emptyCoordinates);
            }

            if (!definition.SupportsSurface(patch))
            {
                return PlacementValidationResult.Failure(
                    PlacementFailureReason.UnsupportedSurface,
                    surfaceHit.coordinate,
                    emptyCoordinates);
            }

            // 先围绕零坐标旋转，再使用 long 平移，防止整数溢出后绕回网格。
            List<GridCoordinate> coordinates = new List<GridCoordinate>();
            definition.Footprint.FillCoordinates(
                GridCoordinate.Zero,
                rotation,
                coordinates);

            for (int i = 0; i < coordinates.Count; i++)
            {
                long x = (long)surfaceHit.coordinate.x + coordinates[i].x;
                long y = (long)surfaceHit.coordinate.y + coordinates[i].y;

                if (x < int.MinValue || x > int.MaxValue ||
                    y < int.MinValue || y > int.MaxValue)
                {
                    return PlacementValidationResult.Failure(
                        PlacementFailureReason.OutsideDomain,
                        surfaceHit.coordinate,
                        emptyCoordinates);
                }

                coordinates[i] = new GridCoordinate((int)x, (int)y);
            }

            IReadOnlyList<GridCoordinate> occupiedCoordinates =
                coordinates.AsReadOnly();

            SurfaceGrid grid = domain.Grid;
            float minimumHeight = float.PositiveInfinity;
            float maximumHeight = float.NegativeInfinity;

            foreach (GridCoordinate coordinate in coordinates)
            {
                if (!grid.Contains(coordinate))
                {
                    return PlacementValidationResult.Failure(
                        PlacementFailureReason.OutsideDomain,
                        coordinate,
                        occupiedCoordinates);
                }

                // 重新查询当前网格，不依赖 surfaceHit.cell 中的旧快照。
                if (!grid.TryGetCell(coordinate, out SurfaceCell cell))
                {
                    return PlacementValidationResult.Failure(
                        PlacementFailureReason.MissingCell,
                        coordinate,
                        occupiedCoordinates);
                }

                // 同一 Domain 内允许跨 Patch，但每格来源都须符合建筑规则。
                if (!domain.Registry.TryGetCellPatch(
                        domain,
                        coordinate,
                        out BuildSurfacePatch cellPatch) ||
                    (coordinate == surfaceHit.coordinate && cellPatch != patch))
                {
                    return PlacementValidationResult.Failure(
                        PlacementFailureReason.InvalidSurface,
                        coordinate,
                        occupiedCoordinates);
                }

                if (!definition.SupportsSurface(cellPatch))
                {
                    return PlacementValidationResult.Failure(
                        PlacementFailureReason.UnsupportedSurface,
                        coordinate,
                        occupiedCoordinates);
                }

                if (!cell.surfaceValid ||
                    float.IsNaN(cell.minHeight) ||
                    float.IsNaN(cell.maxHeight) ||
                    float.IsInfinity(cell.minHeight) ||
                    float.IsInfinity(cell.maxHeight) ||
                    cell.minHeight > cell.maxHeight)
                {
                    return PlacementValidationResult.Failure(
                        PlacementFailureReason.InvalidSurface,
                        coordinate,
                        occupiedCoordinates);
                }

                if (!cell.buildable)
                {
                    return PlacementValidationResult.Failure(
                        PlacementFailureReason.UnbuildableSurface,
                        coordinate,
                        occupiedCoordinates);
                }

                minimumHeight = Math.Min(minimumHeight, cell.minHeight);
                maximumHeight = Math.Max(maximumHeight, cell.maxHeight);

                // 建筑保持水平，因此检查整个占地区域的最高点与最低点。
                if (maximumHeight - minimumHeight > definition.MaximumHeightRange)
                {
                    return PlacementValidationResult.Failure(
                        PlacementFailureReason.HeightRangeExceeded,
                        coordinate,
                        occupiedCoordinates);
                }

                if (occupancyProvider != null &&
                    occupancyProvider.IsOccupied(domain, coordinate))
                {
                    return PlacementValidationResult.Failure(
                        PlacementFailureReason.Occupied,
                        coordinate,
                        occupiedCoordinates);
                }
            }

            return PlacementValidationResult.Success(occupiedCoordinates);
        }
    }
}
