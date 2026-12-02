namespace Endfield.Buildings
{
    /// <summary>由世界以固定步长调用；运行时只推进启用的建筑。模块应自行处理工作许可。</summary>
    public interface IBuildingTickModule
    {
        void Tick(double deltaSeconds);
    }
}
