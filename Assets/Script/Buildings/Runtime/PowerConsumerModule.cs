using System;

namespace Endfield.Buildings
{
    /// <summary>独立的用电需求状态。实际获电由后续电网系统处理。</summary>
    public sealed class PowerConsumerModule : BuildingModule
    {
        public float IdlePowerWatts { get; }
        public float WorkingPowerWatts { get; }
        public int Priority { get; }
        public bool IsWorkingRequested { get; private set; }
        public float RequestedPowerWatts =>
            !IsInitialized || IsDisposed || !Owner.IsEnabled
                ? 0f
                : IsWorkingRequested ? WorkingPowerWatts : IdlePowerWatts;

        public PowerConsumerModule(string moduleID, float idlePowerWatts, float workingPowerWatts, int priority)
            : base(moduleID)
        {
            if (!IsValidPower(idlePowerWatts) || !IsValidPower(workingPowerWatts) || priority < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(idlePowerWatts), "Invalid power parameters.");
            }

            IdlePowerWatts = idlePowerWatts;
            WorkingPowerWatts = workingPowerWatts;
            Priority = priority;
        }

        public bool TrySetWorking(bool working)
        {
            if (!IsInitialized || IsDisposed || !Owner.IsReady)
            {
                return false;
            }

            IsWorkingRequested = working;
            return true;
        }

        private static bool IsValidPower(float value)
        {
            return value >= 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
