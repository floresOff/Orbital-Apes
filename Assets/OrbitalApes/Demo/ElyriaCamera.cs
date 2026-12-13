using OrbitalApes.Planets;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OrbitalApes.Demo
{
    [RequireComponent(typeof(Camera))]
    public sealed class ElyriaCamera : MonoBehaviour
    {
        public PlanetSurface planet;
        [SerializeField, Min(0.01f)] float sensitivity = 0.15f;
        [SerializeField, Min(0.001f)] float speedInRadii = 0.4f;

        Camera view;
        public float SpeedMetresPerSecond { get; private set; }
        public float Altitude => planet.AltitudeMetres(transform.position);

        void Start()
        {
            view = GetComponent<Camera>();
            FramePlanet();
        }

        public void FramePlanet()
        {
            var direction = new Vector3(0.48f, 0.32f, -1f).normalized;
            float halfAngle = view.fieldOfView * Mathf.Deg2Rad * 0.5f;
            float distance = planet.RadiusMetres * 1.24f / Mathf.Sin(halfAngle * Mathf.Min(1, view.aspect));
            transform.SetPositionAndRotation(planet.transform.position + direction * distance,
                Quaternion.LookRotation(-direction, Vector3.up));
        }

        void Update()
        {
            if (!planet) return;
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            Vector3 travel = Vector3.zero;
            bool fast = false;
            if (keys != null)
            {
                if (keys.fKey.wasPressedThisFrame) FramePlanet();
                fast = keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed;
                travel = new Vector3(keys.dKey.ReadValue() - keys.aKey.ReadValue(),
                    keys.eKey.ReadValue() - keys.qKey.ReadValue(),
                    keys.wKey.ReadValue() - keys.sKey.ReadValue());
            }
            if (mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel != 0) speedInRadii = Mathf.Clamp(speedInRadii * Mathf.Pow(1.5f, Mathf.Sign(wheel)), 1e-6f, 8);
                Vector2 drag = mouse.delta.ReadValue() * sensitivity;
                if (mouse.rightButton.isPressed)
                {
                    transform.Rotate(Vector3.up, drag.x, Space.World);
                    transform.Rotate(Vector3.right, -drag.y, Space.Self);
                }
                else if (mouse.leftButton.isPressed)
                {
                    transform.RotateAround(planet.transform.position, Vector3.up, -drag.x);
                    transform.RotateAround(planet.transform.position, transform.right, drag.y);
                    transform.LookAt(planet.transform.position, transform.up);
                }
            }

            float r = planet.RadiusMetres;
            SpeedMetresPerSecond = Mathf.Clamp(speedInRadii, 1e-6f, 8) * r * (fast ? 5 : 1);
            if (travel.sqrMagnitude > 0)
            {
                // A stalled Editor frame must not propel the camera through the planet.
                float step = SpeedMetresPerSecond * Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                Vector3 heading = transform.TransformDirection(travel.normalized);
                Vector3 toCentre = planet.transform.position - transform.position;
                float inward = Vector3.Dot(toCentre, heading);
                float chordSquared = r * r - (toCentre - heading * inward).sqrMagnitude;
                if (inward > 0 && chordSquared > 0)
                    step = Mathf.Clamp(inward - Mathf.Sqrt(chordSquared), 0, step);
                transform.position += heading * step;
            }

            // Keep the inspection camera outside the shell, without a physics collider.
            Vector3 offset = transform.position - planet.transform.position;
            float distance = offset.magnitude;
            float minimum = r * 1.00001f;
            if (distance < minimum)
            {
                transform.position = planet.transform.position +
                    (distance > 0 ? offset.normalized : -transform.forward) * minimum;
                distance = minimum;
            }
            view.nearClipPlane = Mathf.Max(0.00001f, (distance - r) * 0.02f);
            view.farClipPlane = distance + 1.2f * r;
        }
    }
}
