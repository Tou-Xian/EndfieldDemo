using System;
using UnityEngine;

namespace Endfield.Buildings
{
    /// <summary>
    /// 建筑定义中的一个功能配置引用。同一类型可出现多次，以 ModuleID 区分。
    /// </summary>
    [Serializable]
    public sealed class BuildingModuleEntry
    {
        [Tooltip("在当前建筑内唯一，区分大小写，例如 input、output、power。作为稳定身份请勿随意更改。")]
        [SerializeField] private string moduleID;
        [SerializeField] private BuildingModuleDefinition definition;

        public string ModuleID => moduleID;
        public BuildingModuleDefinition Definition => definition;

        public BuildingModuleEntry()
        {
        }

        public BuildingModuleEntry(string moduleID, BuildingModuleDefinition definition)
        {
            this.moduleID = moduleID;
            this.definition = definition;
        }

        public bool TryValidate(out string error)
        {
            if (string.IsNullOrWhiteSpace(moduleID))
            {
                error = "Module ID 不能为空。";
                return false;
            }

            if (definition == null)
            {
                error = $"模块 {moduleID} 必须引用一个功能配置资产。";
                return false;
            }

            if (!definition.TryValidate(out string definitionError))
            {
                error = $"模块 {moduleID} 的配置无效：{definitionError}";
                return false;
            }

            error = null;
            return true;
        }
    }
}
