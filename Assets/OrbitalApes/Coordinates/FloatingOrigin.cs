using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Coordinates
{
    public readonly struct OriginShift
    {
        public readonly double3 Before, After;
        public double3 RenderDelta => Before - After;
        public OriginShift(double3 before, double3 after) { Before = before; After = after; }
    }

    [DefaultExecutionOrder(500), DisallowMultipleComponent]
    public sealed class FloatingOrigin : MonoBehaviour
    {
        [SerializeField] UniversePosition focus;
        [SerializeField, Min(1)] double thresholdMetres = 1024;
        readonly List<UniversePosition> roots = new();
        bool notifying;

        public UniversePosition Focus { get => focus; set => focus = value; }
        public double Threshold
        {
            get => thresholdMetres;
            set => thresholdMetres = double.IsFinite(value) && value >= 1 ? value :
                throw new ArgumentOutOfRangeException(nameof(value));
        }
        public double3 Origin { get; private set; }
        public int ShiftCount { get; private set; }
        public double LastShiftMetres { get; private set; }
        public int Count => roots.Count;
        public event Action<OriginShift> Shifted;

        internal void Register(UniversePosition root)
        {
            if (root.transform.parent) throw new InvalidOperationException("Bind a scene root, not its children.");
            if (!roots.Contains(root)) roots.Add(root);
            root.Project(Origin, true);
        }

        internal void Unregister(UniversePosition root) => roots.Remove(root);

        void OnValidate()
        {
            if (!double.IsFinite(thresholdMetres) || thresholdMetres < 1) thresholdMetres = 1024;
        }

        void LateUpdate() => Synchronize();

        public void Synchronize()
        {
            if (focus && focus.isActiveAndEnabled && focus.Origin == this &&
                math.distancesq(focus.Global, Origin) >= thresholdMetres * thresholdMetres)
                ShiftTo(math.round(focus.Global));
            else
                ProjectAll(false);
        }

        // Recompute from absolute state, never add a float delta to a previous projection.
        public void ShiftTo(double3 next)
        {
            ReferenceFrame.Validate(next);
            if (notifying) throw new InvalidOperationException("Recursive origin shift.");
            var shift = new OriginShift(Origin, next);
            if (next.Equals(Origin)) { ProjectAll(false); return; }
            Origin = next;
            LastShiftMetres = math.length(shift.RenderDelta);
            ShiftCount++;
            ProjectAll(true);
            notifying = true;
            try { Shifted?.Invoke(shift); }
            finally { notifying = false; }
        }

        void ProjectAll(bool force)
        {
            for (int i = 0; i < roots.Count; i++) roots[i].Project(Origin, force);
        }
    }
}
