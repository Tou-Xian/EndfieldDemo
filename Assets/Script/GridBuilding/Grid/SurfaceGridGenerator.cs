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

        public SurfaceGrid Generate(Vector3 origin, Vector3 axisU, Vector3 axisV, SurfaceGridSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            if (!settings.IsValid())
            {
                throw new ArgumentException("Surface grid settings are invalid.", nameof(settings));
            }

            SurfaceGrid surfaceGrid = new SurfaceGrid(origin, axisU, axisV, settings);

            for (int y = 0; y < settings.CellCountV; y++)
            {
                for (int x = 0; x < settings.CellCountU; x++)
                {
                    GridCoordinate coordinate = new GridCoordinate(x, y);
                    
                    SurfaceCell cell = GenerateCell(surfaceGrid, coordinate);
                    
                    surfaceGrid.SetCell(coordinate, cell);
                }
            }
            
            return surfaceGrid;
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