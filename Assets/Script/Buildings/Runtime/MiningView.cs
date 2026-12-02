using System;
using UnityEngine;

namespace Endfield.Buildings
{
    /// <summary>Presentation only: the world simulation decides when the drill is working.</summary>
    public sealed class MiningView : MonoBehaviour, IBuildingViewBinding
    {
        [SerializeField] private string miningModuleID = "mining";
        [SerializeField] private Transform drill;
        [SerializeField] private Vector3 localAxis = Vector3.forward;
        [SerializeField] private float degreesPerSecond = 180;
        private MiningModule mining;
        private Quaternion initialRotation;
        private float angle;

        public void OnBuildingBound(BuildingView view)
        {
            if (!view.TryGetModule(miningModuleID, out mining))
                throw new InvalidOperationException("The mining visual requires its configured mining module.");
            if (drill != null) initialRotation = drill.localRotation;
            angle = 0;
        }

        public void OnBuildingUnbound()
        {
            if (mining != null && drill != null) drill.localRotation = initialRotation;
            mining = null;
        }

        private void Update()
        {
            if (mining == null || drill == null || mining.State != MiningState.Working) return;
            angle = (angle + Time.deltaTime * degreesPerSecond) % 360;
            drill.localRotation = initialRotation * Quaternion.AngleAxis(angle, localAxis);
        }
    }
}
