using UnityEngine;

namespace Endfield.Buildings
{
    /// <summary>
    /// 所有建筑功能配置的基类。配置资产共享且在运行时按只读使用，
    /// 每座建筑的可变状态由后续运行模块单独保存。
    /// </summary>
    public abstract class BuildingModuleDefinition : ScriptableObject
    {
        public bool IsValid()
        {
            return TryValidate(out _);
        }

        /// <summary>
        /// 校验本模块的固定参数；成功时 error 为 null。
        /// </summary>
        public abstract bool TryValidate(out string error);

        /// <summary>校验当前建筑内的模块引用；调用前全部条目已完成基础校验。</summary>
        public virtual bool TryValidateForBuilding(BuildingDefinition building, string moduleID, out string error)
        {
            error = null;
            return true;
        }
    }
}
