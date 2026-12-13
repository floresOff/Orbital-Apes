using OrbitalApes.Coordinates;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OrbitalApes.Demo
{
    [RequireComponent(typeof(ElyriaCamera))]
    [DefaultExecutionOrder(600)]
    public sealed class SurfaceDiagnostics : MonoBehaviour
    {
        static readonly string[] Modes = { "GRID", "SOLID", "NORMALS" };
        static readonly Color Mint = new(0.39f, 0.94f, 0.86f);
        MaterialPropertyBlock properties;
        ElyriaCamera rig;
        MeshRenderer surface;
        GUIStyle heading, label, value;
        float elapsed;
        int frames, mode, lastCells;
        bool hidden, details = true;
        readonly string[] components = new string[9];
        string centre, shifts, last, error, title, modeTitle;
        const string Keys = "1   Home     2   Orbit     3   Deep space     4   Surface      /      R   Shift origin     Tab   Details     G   View     H   HUD";
        const string Motion = "WASD + QE   Fly      Shift   Boost      Wheel   Speed      RMB   Look      LMB   Orbit";
        string fps = "…", altitude, triangles, speed;

        void Start()
        {
            properties = new MaterialPropertyBlock();
            rig = GetComponent<ElyriaCamera>();
            surface = rig.planet.GetComponent<MeshRenderer>();
            SetMode(0);
        }

        public void SetMode(int index)
        {
            mode = index % Modes.Length;
            lastCells = rig.planet.CellsPerEdge;
            properties.SetFloat("_Cells", lastCells);
            properties.SetFloat("_View", mode);
            surface.SetPropertyBlock(properties);
        }

        void LateUpdate()
        {
            var keys = Keyboard.current;
            if (keys != null && keys.hKey.wasPressedThisFrame) hidden = !hidden;
            if (keys != null && keys.gKey.wasPressedThisFrame) SetMode(mode + 1);
            if (lastCells != rig.planet.CellsPerEdge) SetMode(mode);
            if (keys != null && keys.tabKey.wasPressedThisFrame) details = !details;
            if (hidden) return;
            elapsed += Time.unscaledDeltaTime;
            frames++;
            if (elapsed < 0.2f && altitude != null) return;
            if (elapsed >= 0.2f)
            {
                fps = Mathf.RoundToInt(frames / elapsed).ToString();
                elapsed = 0;
                frames = 0;
            }
            var space = rig.Space;
            title = "ELYRIA    /    " + Modes[mode];
            modeTitle = rig.Preset;
            altitude = Distance(rig.Altitude);
            centre = Distance(rig.Distance);
            speed = Distance(rig.SpeedMetresPerSecond) + "/s";
            triangles = rig.planet.TriangleCount.ToString("N0");
            if (!details) return;
            var local = transform.position;
            Save(0, rig.Eye.Global);
            Save(3, new double3(local.x, local.y, local.z));
            Save(6, space.Origin);
            shifts = space.ShiftCount.ToString("N0");
            last = Distance(space.LastShiftMetres);
            var roundTrip = RenderSpace.Global(local, space.Origin);
            error = math.distance(roundTrip, rig.Eye.Global).ToString("0.000E+0") + " m";
        }

        void Save(int start, double3 xyz)
        {
            for (int i = 0; i < 3; i++)
                components[start + i] = xyz[i].ToString("N4");
        }

        static string Distance(double m) => m >= 1e9 ? $"{m / 1e9:N3} Gm" :
            m >= 10000 ? $"{m / 1000:N2} km" : $"{m:N3} m";

        static GUIStyle Text(int size, Color color, bool bold = false) => new(GUI.skin.label)
        {
            fontSize = size, alignment = TextAnchor.MiddleLeft,
            fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
            normal = { textColor = color }
        };

        static void Panel(float x, float y, float w, float h)
        {
            var color = GUI.color;
            GUI.color = new Color(0.018f, 0.045f, 0.09f, 0.88f);
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = color;
        }

        void OnGUI()
        {
            if (hidden || Event.current.type != EventType.Repaint || altitude == null) return;
            if (label == null)
            {
                heading = Text(14, Mint, true);
                label = Text(12, new Color(0.71f, 0.79f, 0.89f));
                value = Text(14, Color.white, true);
            }
            var saved = GUI.matrix;
            float scale = Mathf.Max(0.5f, Mathf.Min(Screen.width / 1100f, Screen.height / 620f));
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float w = Screen.width / scale, h = Screen.height / scale;
            Panel(14, 14, 232, 183);
            GUI.Label(new Rect(27, 21, 213, 23), title, heading);
            GUI.Label(new Rect(27, 44, 213, 22), modeTitle, label);
            Row(27, 71, "FPS", fps);
            Row(27, 94, "ALT", altitude);
            Row(27, 117, "CENTRE", centre);
            Row(27, 140, "SPEED", speed);
            Row(27, 163, "TRIS", triangles);
            if (details && error != null)
            {
                float x = w - 257;
                Panel(x - 13, 14, 256, 409);
                GUI.Label(new Rect(x, 21, 235, 22), "FLOATING ORIGIN    /    SI", heading);
                VectorBlock(x, 53, "UNIVERSE   ·   CAMERA (m)", 0);
                VectorBlock(x, 143, "RENDER   ·   CAMERA (m)", 3);
                VectorBlock(x, 233, "UNIVERSE   ·   ORIGIN (m)", 6);
                Row(x, 334, "SHIFTS", shifts);
                Row(x, 359, "LAST", last);
                Row(x, 384, "ERROR", error);
            }
            if (rig.Distance > 2000d * rig.planet.RadiusMetres)
            {
                // A labelled pointer, never a scaled-up proxy for the subpixel body.
                var point = rig.GetComponent<Camera>().WorldToViewportPoint(rig.planet.transform.position);
                if (point.z > 0 && point.x > 0 && point.x < 1 && point.y > 0 && point.y < 1)
                {
                    GUI.Label(new Rect(w * point.x - 6, h * (1 - point.y) - 12, 24, 24), "+", heading);
                    GUI.Label(new Rect(w * point.x - 62, h * (1 - point.y) + 10, 160, 24), "ELYRIA   /   < 1 px", label);
                }
            }
            Panel(14, h - 70, 715, 56);
            GUI.Label(new Rect(27, h - 66, 696, 23), Keys, label);
            GUI.Label(new Rect(27, h - 42, 696, 23), Motion, label);
            GUI.matrix = saved;
        }

        void VectorBlock(float x, float y, string name, int index)
        {
            GUI.Label(new Rect(x, y, 225, 21), name, label);
            for (int i = 0; i < 3; i++)
            {
                float top = y + 20 * (i + 1);
                GUI.Label(new Rect(x, top, 24, 22), i == 0 ? "X" : i == 1 ? "Y" : "Z", label);
                GUI.Label(new Rect(x + 24, top, 208, 22), components[index + i], value);
            }
        }

        void Row(float x, float y, string key, string reading)
        {
            GUI.Label(new Rect(x, y, 64, 22), key, label);
            GUI.Label(new Rect(x + 70, y, 155, 22), reading, value);
        }
    }
}
