using System;
using System.Collections.Generic;
using Endfield.GridBuilding;
using UnityEngine;

namespace Endfield.GridBuilding
{
    public enum SurfaceGridWriteResult
    {
        Written,                //空单元首次写入
        Updated,                //同一个Patch更新自己的单元
        Replaced,               //更高优先级Patch替换旧单元
        RejectedByPriority,     //当前patch优先级较低，拒绝写入
        Conflicted              //优先级相同的不同Patch发生冲突
    }
    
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
        private readonly int chunkSize;
        private readonly GridCoordinateBounds bounds;
        
        private readonly Dictionary<GridChunkCoordinate, SurfaceGridChunk> chunks = new Dictionary<GridChunkCoordinate, SurfaceGridChunk>();

        public Vector3  Origin => origin;
        public Vector3 AxisU => axisU;
        public Vector3 AxisV => axisV;
        public SurfaceGridSettings Settings => settings;
        
        public int ChunkSize => chunkSize;
        public int LoadedChunkCount => chunks.Count;
        
        public GridCoordinateBounds Bounds => bounds;
        
        public IEnumerable<GridChunkCoordinate> LoadedChunks => chunks.Keys;
        
        public SurfaceGrid(Vector3 origin, Vector3 axisU, Vector3 axisV, SurfaceGridSettings settings, GridCoordinateBounds bounds)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            if (!settings.IsValid())
            {
                throw new ArgumentException("Surface grid settings are invalid.", nameof(settings));
            }

            if (settings.ChunkSize <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(settings.ChunkSize));
            }

            if (!bounds.IsValid)
            {
                throw new ArgumentException(
                    "Surface grid bounds are invalid.",
                    nameof(bounds));
            }
            
            ValidateAxis(axisU, nameof(axisU));
            ValidateAxis(axisV, nameof(axisV));
            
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
            this.chunkSize = settings.ChunkSize;
            this.bounds = bounds;
        }

        public SurfaceGridWriteResult TryWriteCell(GridCoordinate coordinate, SurfaceCell cell, int ownerID, int priority)
        {
            if (!Contains(coordinate))
            {
                throw new ArgumentOutOfRangeException(nameof(coordinate), $"Coordinate {coordinate} is outside the grid bounds.");
            }

            if (cell.gridCoordinate != coordinate)
            {
                throw new ArgumentException("The cell coordinate does not match the target coordinate.", nameof(cell));
            }
            
            GridChunkCoordinate chunkCoordinate = GridChunkCoordinate.FromCell(coordinate, chunkSize);
            GridCoordinate localCoordinate = chunkCoordinate.ToLocalCoordinate(coordinate, chunkSize);
            
            SurfaceGridChunk chunk = GetOrCreateChunk(chunkCoordinate);
            
            return chunk.TryWriteCell(localCoordinate, cell, ownerID, priority);
        }

        public int RemoveCellsOwnedBy(int ownerID, GridCoordinateBounds bounds)
        {
            if (ownerID == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ownerID));
            }

            if (!this.bounds.Contains(bounds))
            {
                throw new ArgumentException(
                    "The removal bounds are outside the grid.",
                    nameof(bounds));
            }
            
            int removeCount = 0;
            GridCoordinate maximumExclusive = bounds.MaximumExclusive;
            
            for (int y = bounds.minimum.y; y < maximumExclusive.y; y++)
            {
                for (int x = bounds.minimum.x; x < maximumExclusive.x; x++)
                {
                    GridCoordinate coordinate = new GridCoordinate(x, y);

                    GridChunkCoordinate chunkCoordinate = GridChunkCoordinate.FromCell(coordinate, chunkSize);

                    if (!chunks.TryGetValue(chunkCoordinate, out SurfaceGridChunk chunk))
                    {
                        continue;
                    }

                    GridCoordinate localCoordinate = chunkCoordinate.ToLocalCoordinate(coordinate, chunkSize);

                    if (chunk.RemoveCellIfOwned(localCoordinate, ownerID))
                    {
                        removeCount++;
                    }

                    if (chunk.IsEmpty)
                    {
                        chunks.Remove(chunkCoordinate);
                    }
                }
            }

            return removeCount;
        }

        public bool Contains(GridCoordinate coordinate)
        {
            return bounds.Contains(coordinate);
        }

        public bool TryGetCell(GridCoordinate coordinate, out SurfaceCell cell)
        {
            if (!Contains(coordinate))
            {
                cell = default;
                return false;
            }
            
            GridChunkCoordinate chunkCoordinate = GridChunkCoordinate.FromCell(coordinate, chunkSize);

            if (!chunks.TryGetValue(chunkCoordinate, out SurfaceGridChunk chunk))
            {
                cell = default;
                return false;
            }
            
            GridCoordinate localCoordinate = chunkCoordinate.ToLocalCoordinate(coordinate, chunkSize);
            
            return chunk.TryGetCell(localCoordinate, out cell);
        }

        public bool TryGetChunk(GridChunkCoordinate chunkCoordinate, out SurfaceGridChunk chunk)
        {
            return chunks.TryGetValue(chunkCoordinate, out chunk);
        }

        public SurfaceGridChunk GetOrCreateChunk(GridChunkCoordinate chunkCoordinate)
        {
            if (chunks.TryGetValue(chunkCoordinate, out SurfaceGridChunk chunk))
            {
                return chunk;
            }
            
            chunk = new SurfaceGridChunk(chunkSize);
            chunks.Add(chunkCoordinate, chunk);
            return chunk;
        }

        public bool RemoveChunk(GridChunkCoordinate chunkCoordinate)
        {
            return chunks.Remove(chunkCoordinate);
        }

        private static void ValidateAxis(Vector3 axis, string parameterName)
        {
            if (axis.sqrMagnitude < 0.000001f)
            {
                throw new ArgumentException("Grid axis cannot be a zero vector.", parameterName);
            }
        }
    }
}
