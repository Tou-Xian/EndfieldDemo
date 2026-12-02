using System;
using System.Collections.Generic;

namespace Endfield.Buildings
{
    /// <summary>一对绑定和清理动作。绑定可能部分失败，因此清理必须能处理未完成的绑定。</summary>
    public sealed class BuildingBindingStep
    {
        internal Action Bind { get; }
        internal Action Unbind { get; }

        public BuildingBindingStep(Action bind, Action unbind)
        {
            Bind = bind ?? throw new ArgumentNullException(nameof(bind));
            Unbind = unbind ?? throw new ArgumentNullException(nameof(unbind));
        }
    }

    /// <summary>单线程绑定事务；失败时逆序清理全部已尝试步骤，解绑可在绑定回调中请求。</summary>
    public sealed class BuildingBindingSession
    {
        private readonly List<BuildingBindingStep> attempted = new List<BuildingBindingStep>();
        private bool cancellationRequested;

        public bool IsBound { get; private set; }
        public bool IsBinding { get; private set; }
        public bool IsUnbinding { get; private set; }

        public bool TryBind(IReadOnlyList<BuildingBindingStep> steps, Func<bool> isContextValid, out string error)
        {
            error = null;
            if (IsBound || IsBinding || IsUnbinding)
            { error = "The binding session is already bound or busy."; return false; }
            if (steps == null || isContextValid == null)
            { error = "Binding steps and a context validator are required."; return false; }
            BuildingBindingStep[] snapshot = new BuildingBindingStep[steps.Count];
            for (int i = 0; i < snapshot.Length; i++)
            {
                if (steps[i] == null) { error = "A binding step is missing."; return false; }
                snapshot[i] = steps[i];
            }

            IsBinding = true;
            cancellationRequested = false;
            try
            {
                EnsureValid(isContextValid);
                foreach (BuildingBindingStep step in snapshot)
                {
                    // 回调抛错前可能已经订阅事件，失败的当前步骤也必须收到清理。
                    attempted.Add(step);
                    step.Bind();
                    EnsureValid(isContextValid);
                }
                IsBound = true;
                return true;
            }
            catch (Exception exception)
            {
                error = "Building view binding failed: " + exception.Message;
                IsBinding = false;
                try { Unbind(); }
                catch (Exception cleanup) { error += " Cleanup: " + cleanup.Message; }
                return false;
            }
            finally { IsBinding = false; }
        }

        public void Unbind()
        {
            if (IsBinding) { cancellationRequested = true; return; }
            if (IsUnbinding) return;
            IsUnbinding = true;
            IsBound = false;
            List<Exception> errors = null;
            try
            {
                while (attempted.Count > 0)
                {
                    int index = attempted.Count - 1;
                    BuildingBindingStep step = attempted[index];
                    attempted.RemoveAt(index);
                    try { step.Unbind(); }
                    catch (Exception exception)
                    {
                        if (errors == null) errors = new List<Exception>();
                        errors.Add(exception);
                    }
                }
            }
            finally { IsUnbinding = false; cancellationRequested = false; }
            if (errors != null) throw new AggregateException("Some building view bindings failed to clean up.", errors);
        }

        private void EnsureValid(Func<bool> validator)
        {
            if (cancellationRequested || !validator() || cancellationRequested)
                throw new InvalidOperationException("The building binding context became unavailable or binding was cancelled.");
        }
    }
}
