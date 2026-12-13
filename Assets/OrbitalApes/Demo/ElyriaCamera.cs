using System;
using OrbitalApes.Coordinates;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OrbitalApes.Demo
{
    [RequireComponent(typeof(Camera), typeof(UniversePosition), typeof(FloatingOrigin))]
    public sealed class ElyriaCamera : MonoBehaviour
    {
        public PlanetSurface planet;
        [SerializeField, Min(0.01f)] float sensitivity = 0.15f;
        [SerializeField, Min(0.001f)] float speedInRadii = 0.4f;

        Camera view;
        double speedFactor = 1;
        double3 residual;
        public UniversePosition Eye { get; private set; }
        public UniversePosition Body { get; private set; }
        public FloatingOrigin Space => Eye.Origin;
        public double SpeedMetresPerSecond { get; private set; }
        public double Distance => math.distance(Eye.Global, Body.Global);
        double HeightAt(double3 offset)
        {
            if (!planet.Atlas) return 0;
            var axes = ChunkManager.Rotation(planet.transform.rotation);
            return planet.Atlas.Elevation(math.mul(math.transpose(axes),math.normalize(offset)));
        }
        public double Altitude => Distance - planet.RadiusMetres - HeightAt(Eye.Global-Body.Global);
        public string Preset { get; private set; }

        void Start()
        {
            view = GetComponent<Camera>();
            Eye = GetComponent<UniversePosition>();
            Body = planet.GetComponent<UniversePosition>();
            FramePlanet();
            if (planet.Atlas) gameObject.AddComponent<AtlasGuide>();
        }

        public void FramePlanet()
        {
            double halfAngle = view.fieldOfView * Math.PI / 360;
            double distance = planet.RadiusMetres * 1.24 / Math.Sin(halfAngle * Math.Min(1, view.aspect));
            if (planet.Atlas) { Visit(PlanetAtlas.Direction(-85,12),distance-planet.RadiusMetres,"OVERVIEW"); return; }
            Place(math.normalize(new double3(0.48, 0.32, -1)) * distance, "OVERVIEW");
        }

        public void LowOrbit() => Place(new double3(0, 0, -planet.RadiusMetres - 100000d), "LOW ORBIT", 22);
        public void FarView() => Place(new double3(0, 0, -1e12), "DEEP SPACE");
        public void NearSurface(double height = 1) =>
            Place(new double3(0, 0, -planet.RadiusMetres - Math.Max(0.25, height)), "SURFACE", 6);

        public void Survey(double height, double longitude = 0, float depression = 26)
        {
            var radial = new double3(Math.Sin(longitude),0,-Math.Cos(longitude));
            Place(radial * (planet.RadiusMetres + Math.Max(.25, height)), "LOD SURVEY", depression);
        }

        public void Antipode() => Place(math.normalize(Body.Global-Eye.Global)*(planet.RadiusMetres+Altitude),"ANTIPODE",26);

        // A log-altitude round trip with stops at each decade.
        float flight = -1;
        public void ToggleFlight()
        {
            flight = flight < 0 ? 0 : -1;
            if (flight < 0) FramePlanet();
        }

        void Fly()
        {
            flight += Time.unscaledDeltaTime;
            if (flight >= 40) { flight = -1; FramePlanet(); return; }
            double phase = Math.Min(flight,40-flight) / 4;
            double decade = Math.Floor(phase);
            double f = Math.Min(1,(phase-decade)/.7);
            Survey(Math.Pow(10,6-decade-f*f*(3-2*f)),0, (float)math.lerp(18,90,math.saturate(1-phase)));
        }

        public void Visit(double3 direction, double clearance, string name, float depression = 90)
        {
            var axes = ChunkManager.Rotation(planet.transform.rotation);
            flight = -1;
            var radial = math.mul(axes,direction);
            Place(radial*(planet.RadiusMetres+clearance),name,depression);
            var up = math.abs(direction.y)>.999999 ? axes.c2 : axes.c1;
            transform.rotation = Quaternion.LookRotation(RenderSpace.Local(-radial,default),RenderSpace.Local(up,default))
                                 * Quaternion.Euler(depression-90,0,0);
        }

        void Place(double3 offset, string preset, float depression = 90)
        {
            Preset = preset;
            speedFactor = 1;
            residual = default;
            if (planet.Atlas && math.length(offset)<2*planet.RadiusMetres)
                offset += math.normalize(offset)*HeightAt(offset);
            residual = default;
            Eye.Global = Body.Global + offset;
            transform.rotation = Quaternion.LookRotation(RenderSpace.Local(-math.normalize(offset), default), Vector3.up)
                                 * Quaternion.Euler(depression - 90, 0, 0);
            Space.Synchronize();
            UpdatePlanes();
        }

        public void ForceShift()
        {
            // At rest on an exact grid point alternate with a small, visible test offset.
            var target = math.round(Eye.Global);
            if (target.Equals(Space.Origin))
                target.x += Math.Min(Space.Threshold * 0.25, 32);
            Space.ShiftTo(target);
        }

        static double3 Rotate(double3 v, double3 axis, double radians)
        {
            axis = math.normalize(axis);
            double c = Math.Cos(radians);
            return v * c + math.cross(axis, v) * Math.Sin(radians) + axis * math.dot(axis, v) * (1 - c);
        }

        static double3 Direction(Vector3 v) => new(v.x, v.y, v.z);

        void Update()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            Vector3 travel = Vector3.zero;
            bool fast = false;
            if (keys != null)
            {
                if (keys.f4Key.wasPressedThisFrame) ToggleFlight();
                if (keys.f5Key.wasPressedThisFrame) { flight = -1; Antipode(); }
                if (keys.digit1Key.wasPressedThisFrame || keys.digit2Key.wasPressedThisFrame ||
                    keys.digit3Key.wasPressedThisFrame || keys.digit4Key.wasPressedThisFrame || keys.fKey.wasPressedThisFrame)
                    flight = -1;
                if (keys.fKey.wasPressedThisFrame || keys.digit1Key.wasPressedThisFrame) FramePlanet();
                if (keys.digit2Key.wasPressedThisFrame) LowOrbit();
                if (keys.digit3Key.wasPressedThisFrame) FarView();
                if (keys.digit4Key.wasPressedThisFrame) NearSurface();
                if (keys.rKey.wasPressedThisFrame) ForceShift();
                fast = keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed;
                travel = new Vector3(keys.dKey.ReadValue() - keys.aKey.ReadValue(),
                    keys.eKey.ReadValue() - keys.qKey.ReadValue(),
                    keys.wKey.ReadValue() - keys.sKey.ReadValue());
            }
            if (flight >= 0) { Fly(); return; }
            if (mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel != 0) speedFactor = math.clamp(speedFactor * Math.Pow(1.5, Math.Sign(wheel)), 0.001, 1000);
                Vector2 drag = mouse.delta.ReadValue() * sensitivity;
                if (mouse.rightButton.isPressed)
                {
                    transform.Rotate(Vector3.up, drag.x, UnityEngine.Space.World);
                    transform.Rotate(Vector3.right, -drag.y, UnityEngine.Space.Self);
                }
                else if (mouse.leftButton.isPressed && drag.sqrMagnitude > 0)
                {
                    var v = Eye.Global - Body.Global;
                    var yaw = -drag.x * Math.PI / 180;
                    var axis = Rotate(Direction(transform.right), new double3(0, 1, 0), yaw);
                    v = Rotate(Rotate(v, new double3(0, 1, 0), yaw), axis, drag.y * Math.PI / 180);
                    Eye.Global = Body.Global + ClampOffset(v);
                    residual = default;
                    transform.rotation = Quaternion.LookRotation(RenderSpace.Local(-math.normalize(v), default), transform.up);
                }
            }

            // In metres per second. Near the ground the wheel can resolve sub-centimetre travel.
            double baseSpeed = Math.Min(1e11, Math.Max(1, Altitude) * speedInRadii);
            SpeedMetresPerSecond = baseSpeed * speedFactor * (fast ? 5 : 1);
            if (travel.sqrMagnitude > 0)
            {
                double step = SpeedMetresPerSecond * Math.Min(Time.unscaledDeltaTime, 0.05);
                var heading = math.normalize(Direction(transform.TransformDirection(travel.normalized)));
                Move(heading * step);
            }
            UpdatePlanes();
        }

        double3 ClampOffset(double3 v)
        {
            if (!planet.Atlas || math.length(v) > planet.RadiusMetres + PlanetAtlas.MaxHeight + 1) return v;
            double radius = planet.RadiusMetres + HeightAt(v) + .25;
            return math.length(v) < radius ? math.normalize(v)*radius : v;
        }

        public void Move(double3 displacement)
        {
            ReferenceFrame.Validate(displacement);
            var prior = Eye.Global;
            var delta = displacement + residual;
            double step = math.length(delta);
            if (step <= 0) return;
            var heading = delta / step;
            var toCentre = Body.Global - prior;
            double inward = math.dot(toCentre, heading);
            double radius = planet.RadiusMetres + 0.25;
            double chordSquared = radius * radius - math.lengthsq(toCentre - heading * inward);
            if (inward > 0 && chordSquared > 0 && step >= inward - Math.Sqrt(chordSquared))
            {
                delta = heading * Math.Max(0, inward - Math.Sqrt(chordSquared));
            }
            Eye.Global = prior + delta;
            if (planet.Atlas)
            {
                var v = Eye.Global-Body.Global;
                var corrected = ClampOffset(v);
                if (!v.Equals(corrected)) { Eye.Global = Body.Global+corrected; residual = default; return; }
            }
            // Keep increments smaller than the ULP of the absolute position.
            residual = delta - (Eye.Global - prior);
        }

        void UpdatePlanes()
        {
            double d = Distance;
            // Very large near planes break Unity screen-to-ray conversion on remote views.
            float near = (float)math.clamp(Altitude * 0.02, 0.01, 1000);
            float far = (float)(d + 1.2 * planet.RadiusMetres);
            if (near >= view.farClipPlane) view.farClipPlane = far;
            view.nearClipPlane = near;
            view.farClipPlane = far;
        }
    }
}
