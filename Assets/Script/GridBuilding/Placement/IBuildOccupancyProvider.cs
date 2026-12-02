namespace Endfield.GridBuilding
{
    /// <summary>
    /// 查询指定网格空间的占用状态。
    /// </summary>
    public interface IBuildOccupancyProvider
    {
        bool IsOccupied(
            BuildSurfaceDomain domain,
            GridCoordinate coordinate);
    }
}
