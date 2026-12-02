namespace Endfield.Buildings
{
    /// <summary>由建筑根入口显式调用，包含未启用的表现组件；不依赖 Awake/OnEnable 的时序。</summary>
    public interface IBuildingViewBinding
    {
        void OnBuildingBound(BuildingView view);

        // 也可能在 OnBuildingBound 部分执行后调用；需要释放订阅并允许重复安全清理。
        void OnBuildingUnbound();
    }
}
