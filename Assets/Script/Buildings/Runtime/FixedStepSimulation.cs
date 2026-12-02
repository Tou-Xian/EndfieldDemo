using System;

namespace Endfield.Buildings
{
    /// <summary>有单帧步数上限的固定步长时钟。保留积压时间，不丢弃慢帧。</summary>
    public sealed class FixedStepSimulation
    {
        private bool advancing;
        public double StepSeconds { get; }
        public int MaximumStepsPerAdvance { get; }
        public double PendingSeconds { get; private set; }
        public long TickCount { get; private set; }

        public FixedStepSimulation(double stepSeconds = 0.1, int maximumStepsPerAdvance = 8)
        {
            if (stepSeconds <= 0 || double.IsNaN(stepSeconds) || double.IsInfinity(stepSeconds))
                throw new ArgumentOutOfRangeException(nameof(stepSeconds));
            if (maximumStepsPerAdvance <= 0) throw new ArgumentOutOfRangeException(nameof(maximumStepsPerAdvance));
            StepSeconds = stepSeconds;
            MaximumStepsPerAdvance = maximumStepsPerAdvance;
        }

        public int Advance(double elapsedSeconds, Action<double> step)
        {
            if (elapsedSeconds < 0 || double.IsNaN(elapsedSeconds) || double.IsInfinity(elapsedSeconds) ||
                double.IsInfinity(PendingSeconds + elapsedSeconds)) throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
            if (step == null) throw new ArgumentNullException(nameof(step));
            if (advancing) throw new InvalidOperationException("Simulation cannot advance recursively.");
            advancing = true;
            try
            {
                PendingSeconds += elapsedSeconds;
                int count = 0;
                // 避免 0.3 / 0.1 等二进制浮点误差漏掉边界上的一步。
                while (PendingSeconds + StepSeconds * 1e-9 >= StepSeconds && count < MaximumStepsPerAdvance)
                {
                    PendingSeconds = Math.Max(0, PendingSeconds - StepSeconds);
                    if (TickCount < long.MaxValue) TickCount++;
                    count++;
                    step(StepSeconds);
                }
                return count;
            }
            finally { advancing = false; }
        }
    }
}
