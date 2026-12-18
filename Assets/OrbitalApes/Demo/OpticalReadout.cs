using UnityEngine;

namespace OrbitalApes.Demo
{
    // One callback only while using an instrument. The surface refreshes at 550.
    [DefaultExecutionOrder(740)]
    public sealed class OpticalReadout : MonoBehaviour
    {
        internal AurelisView Owner;
        void LateUpdate()
        {
            if(Owner && Owner.isActiveAndEnabled)Owner.RefreshLens();
        }
    }
}
