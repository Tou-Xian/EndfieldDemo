using System;
using System.Collections;

namespace Endfield.GridBuilding
{
    public sealed class SurfaceGridChunk
    {
        private readonly int chunkSize;
        private readonly SurfaceCell[] cells;
        private readonly int[] ownerIDs;
        private readonly int[] priorities;
        /// <summary>
        /// 用于区分：
        /// 这个位置还没有生成
        /// 这个位置已经生成，但 SurfaceCell.surfaceValid == false
        /// </summary>
        private readonly BitArray initializedCells;
        
        public int ChunkSize { get { return chunkSize; } }
        
        public int InitializedCellsCount { get; private set; }

        public SurfaceGridChunk(int chunkSize)
        {
            if (chunkSize <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(chunkSize));
            }
            
            this.chunkSize = chunkSize;
            int cellCount = chunkSize * chunkSize;
            
            cells = new SurfaceCell[cellCount];
            initializedCells = new BitArray(cellCount);
            ownerIDs = new int[cellCount];
            priorities = new int[cellCount];
        }

        /// <summary>
        /// 尝试写入网格单元
        /// </summary>
        /// <param name="localCoordinate"></param>
        /// <param name="cell"></param>
        /// <param name="ownerID"></param>
        /// <param name="priority"></param>
        /// <returns></returns>
        /// <exception cref="ArgumentOutOfRangeException"></exception>
        public SurfaceGridWriteResult TryWriteCell(GridCoordinate localCoordinate, SurfaceCell cell, int ownerID, int priority)
        {
            if (!Contains(localCoordinate))
            {
                throw new ArgumentOutOfRangeException(nameof(localCoordinate), $"Coordinate {localCoordinate} is outside the chunk.");
            }
            
            if (ownerID == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ownerID), "Owner ID cannot be zero.");
            }
            
            int index = GetIndex(localCoordinate);

            if (!initializedCells[index])
            {
                cells[index] = cell;
                ownerIDs[index] = ownerID;
                priorities[index] = priority;
                initializedCells[index] = true;
                InitializedCellsCount++;

                return SurfaceGridWriteResult.Written;
            }
            
            int previousOwnerId = ownerIDs[index];
            int previousPriority = priorities[index];

            if (previousOwnerId == ownerID)
            {
                cells[index] = cell;
                priorities[index] = priority;
                
                return SurfaceGridWriteResult.Updated;
            }

            if (priority < previousPriority)
            {
                return SurfaceGridWriteResult.RejectedByPriority;
            }

            if (previousPriority == priority)
            {
                return SurfaceGridWriteResult.Conflicted;
            }
            
            cells[index] = cell;
            ownerIDs[index] = ownerID;
            priorities[index] = priority;

            return SurfaceGridWriteResult.Replaced;
        }

        public bool RemoveCellIfOwned(GridCoordinate coordinate, int ownerID)
        {
            if (!Contains(coordinate))
            {
                return false;
            }
            
            int index = GetIndex(coordinate);

            if (!initializedCells[index] || ownerIDs[index] != ownerID)
            {
                return false;
            }
            
            cells[index] = default;
            ownerIDs[index] = 0;
            priorities[index] = 0;
            initializedCells[index] = false;
            InitializedCellsCount--;

            return true;
        }
        
        public bool IsEmpty => InitializedCellsCount == 0;

        /// <summary>
        /// 尝试获取所属网格
        /// </summary>
        /// <returns></returns>
        public bool TryGetOwner(GridCoordinate coordinate, out int ownerID, out int priority)
        {
            ownerID = 0;
            priority = 0;

            if (!Contains(coordinate))
            {
                return false;
            }
            
            int index = GetIndex(coordinate);
            
            if (!initializedCells[index])
            {
                return false;
            }
            
            ownerID = ownerIDs[index];
            priority = priorities[index];
            
            return true;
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
        
        public bool Contains(GridCoordinate localCoordinate)
        {
            return localCoordinate.x >= 0 &&
                   localCoordinate.x < chunkSize &&
                   localCoordinate.y >= 0 &&
                   localCoordinate.y < chunkSize;
        }
        
        private int GetIndex(GridCoordinate localCoordinate)
        {
            return localCoordinate.y * chunkSize + localCoordinate.x;
        }
        
    }
}
