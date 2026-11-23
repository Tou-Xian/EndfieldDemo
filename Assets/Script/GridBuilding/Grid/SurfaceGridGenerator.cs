using System;
using UnityEngine;

namespace Endfield.GridBuilding
{
    public sealed class SurfaceGridGenerator
    {
        private readonly IBuildSurfaceSampler sampler;
        
        public SurfaceGridGenerator(IBuildSurfaceSampler sampler)
        {
            this.sampler = sampler ?? throw new ArgumentNullException(nameof(sampler));
        }

        /// <summary>
        /// 将 Patch 网格数据写入已有 Domain 网格数据
        /// </summary>
        /// <param name="targetGrid"></param>
        /// <param name="coordinateBounds"></param>
        /// <returns></returns>
        /// <exception cref="ArgumentNullException"></exception>
        /// <exception cref="ArgumentException"></exception>
        public int GenerateInto(SurfaceGrid targetGrid, GridCoordinateBounds coordinateBounds, int ownerID, int priority)
        {
            if (targetGrid == null)
            {
                throw new ArgumentNullException(nameof(targetGrid));
            }
            
            if (!coordinateBounds.IsValid)
            {
                throw new ArgumentException("Coordinate bounds are invalid.", nameof(coordinateBounds));
            }
            
            if (ownerID == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ownerID));
            }

            if (!targetGrid.Bounds.Contains(coordinateBounds))
            {
                throw new ArgumentException("Patch bounds are outside the target grid bounds.", nameof(coordinateBounds));
            }
            
            int acceptedCount = 0;
            GridCoordinate maximumExclusive = coordinateBounds.MaximumExclusive;

            for (int y = coordinateBounds.minimum.y; y < maximumExclusive.y; y++)
            {
                for (int x = coordinateBounds.minimum.x; x < maximumExclusive.x; x++)
                {
                    GridCoordinate coordinate = new GridCoordinate(x, y);

                    SurfaceCell cell = GenerateCell(targetGrid, coordinate);

                    SurfaceGridWriteResult result =
                        targetGrid.TryWriteCell(coordinate, cell, ownerID, priority);

                    if (result == SurfaceGridWriteResult.Written || result == SurfaceGridWriteResult.Updated || result == SurfaceGridWriteResult.Replaced)
                    {
                        acceptedCount++;
                    }
                }
            }

            return acceptedCount;
        }

        public SurfaceCell GenerateCell(SurfaceGrid surfaceGrid, GridCoordinate coordinate)
        {
            Vector3 minUMinVPosition = GridHelper.GetCellPoint(surfaceGrid, coordinate, 0f, 0f);
            Vector3 maxUMinVPosition = GridHelper.GetCellPoint(surfaceGrid, coordinate, 1f, 0f);
            Vector3 maxUMaxVPosition = GridHelper.GetCellPoint(surfaceGrid, coordinate, 1f, 1f);
            Vector3 minUMaxVPosition = GridHelper.GetCellPoint(surfaceGrid, coordinate, 0f, 1f);
            Vector3 centerPosition = GridHelper.GetCellPoint(surfaceGrid, coordinate, 0.5f, 0.5f);

            SurfaceSample minUMinV = sampler.Sample(minUMinVPosition);
            SurfaceSample maxUMinV = sampler.Sample(maxUMinVPosition);
            SurfaceSample maxUMaxV = sampler.Sample(maxUMaxVPosition);
            SurfaceSample minUMaxV = sampler.Sample(minUMaxVPosition);
            SurfaceSample center = sampler.Sample(centerPosition);

            return new SurfaceCell(coordinate, minUMinV, maxUMinV, maxUMaxV, minUMaxV, center,
                surfaceGrid.Settings.MaximumHeightRange, surfaceGrid.Settings.MaximumSlopeAngle);
        }
    }
}
