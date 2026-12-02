using System;

namespace Endfield.Buildings
{
    public interface IBuildingModule : IDisposable
    {
        string ModuleID { get; }
        BuildingRuntime Owner { get; }
        bool IsInitialized { get; }
        bool IsDisposed { get; }

        // 所有模块构造完成后调用；此阶段绑定依赖，不启动模拟或修改世界。
        void Initialize(BuildingRuntime owner);
    }
}
