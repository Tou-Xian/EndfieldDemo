using UnityEngine;

namespace Endfield.Buildings
{
    /// <summary>
    /// 用电需求配置。实际获电、断电和电网连接状态由运行系统维护。
    /// </summary>
    [CreateAssetMenu(fileName = "PowerConsumerModule", menuName = "Endfield/Grid Building/Modules/Power Consumer")]
    public sealed class PowerConsumerModuleDefinition : BuildingModuleDefinition
    {
        [Tooltip("待机时的总功率，单位瓦。")]
        [SerializeField, Min(0f)] private float idlePowerWatts;
        [Tooltip("工作时的总功率，单位瓦；不与待机功率相加。")]
        [SerializeField, Min(0f)] private float workingPowerWatts = 100f;
        [Tooltip("供电优先级，数值越大优先级越高。")]
        [SerializeField, Min(0)] private int priority;

        public float IdlePowerWatts => idlePowerWatts;
        public float WorkingPowerWatts => workingPowerWatts;
        public int Priority => priority;

        public override bool TryValidate(out string error)
        {
            if (!IsNonNegativeFinite(idlePowerWatts) ||
                !IsNonNegativeFinite(workingPowerWatts))
            {
                error = "待机功率和工作功率必须为有限的非负数。";
                return false;
            }

            if (priority < 0)
            {
                error = "供电优先级不能为负数。";
                return false;
            }

            error = null;
            return true;
        }

        private static bool IsNonNegativeFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0f;
        }
    }
}
