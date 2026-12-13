using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Coordinates
{
    // Bind independent roots only. Children inherit their root's local render pose.
    [DisallowMultipleComponent]
    public sealed class UniversePosition : MonoBehaviour
    {
        [SerializeField] FloatingOrigin origin;
        [SerializeField] double3 initialMetres;
        double3 global;
        bool dirty = true;

        public double3 Global
        {
            get => global;
            set
            {
                ReferenceFrame.Validate(value);
                global = value;
                dirty = true;
            }
        }

        public FloatingOrigin Origin => origin;

        public void Bind(FloatingOrigin owner, double3 position)
        {
            if (!owner) throw new System.ArgumentNullException(nameof(owner));
            ReferenceFrame.Validate(position);
            if (origin) origin.Unregister(this);
            initialMetres = position;
            Global = position;
            origin = owner;
            if (isActiveAndEnabled) origin.Register(this);
        }

        void Awake() => Global = initialMetres;
        void OnEnable() { if (origin) origin.Register(this); }
        void OnDisable() { if (origin) origin.Unregister(this); }

        internal void Project(double3 centre, bool force)
        {
            if (!dirty && !force) return;
            transform.position = RenderSpace.Local(global, centre);
            dirty = false;
        }
    }
}
