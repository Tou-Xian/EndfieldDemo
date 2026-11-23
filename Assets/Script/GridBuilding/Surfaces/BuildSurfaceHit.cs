using UnityEngine;

namespace Endfield.GridBuilding
{
    /// <summary>
    /// 单次表面建造的结果
    /// Cell 是查询时状态快照，后续使用刚重新查询
    /// </summary>
    public readonly struct BuildSurfaceHit
    {
        public BuildSurfaceDomain domain { get; }
        public BuildSurfacePatch patch { get; }
        public GridCoordinate coordinate { get; }
        public SurfaceCell cell { get; }
        public RaycastHit physicsHit { get; }

        public BuildSurfaceHit(BuildSurfaceDomain domain, BuildSurfacePatch patch, GridCoordinate coordinate,
            SurfaceCell cell, RaycastHit physicsHit)
        {
            this.domain = domain;
            this.patch = patch;
            this.coordinate = coordinate;
            this.cell = cell;
            this.physicsHit = physicsHit;
        }
    }
}