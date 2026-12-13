using UnityEngine;
using UnityEngine.InputSystem;

namespace OrbitalApes.Demo
{
    [RequireComponent(typeof(ElyriaCamera))]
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
        bool hidden;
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
            mode = Mathf.Clamp(index, 0, Modes.Length - 1);
            lastCells = rig.planet.CellsPerEdge;
            properties.SetFloat("_Cells", lastCells);
            properties.SetFloat("_View", mode);
            surface.SetPropertyBlock(properties);
        }

        void LateUpdate()
        {
            var keys = Keyboard.current;
            if (keys != null && keys.hKey.wasPressedThisFrame) hidden = !hidden;
            if (keys != null && keys.gKey.wasPressedThisFrame) SetMode((mode + 1) % Modes.Length);
            if (lastCells != rig.planet.CellsPerEdge) SetMode(mode);
            elapsed += Time.unscaledDeltaTime;
            frames++;
            if (elapsed < 0.25f && altitude != null) return;
            if (elapsed >= 0.25f)
            {
                fps = Mathf.RoundToInt(frames / elapsed).ToString();
                elapsed = 0;
                frames = 0;
            }
            altitude = Distance(rig.Altitude);
            speed = Distance(rig.SpeedMetresPerSecond) + "/s";
            triangles = rig.planet.TriangleCount.ToString("N0");
        }

        static string Distance(float metres) =>
            metres >= 10000 ? $"{metres / 1000:N1} km" : $"{metres:N1} m";

        static GUIStyle Text(int size, Color color, bool bold = false) => new(GUI.skin.label)
        {
            fontSize = size, alignment = TextAnchor.MiddleLeft,
            fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
            normal = { textColor = color }
        };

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
            float scale = Mathf.Clamp(Mathf.Min(Screen.width / 900f, Screen.height / 540f), 0.75f, 2f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float w = Screen.width / scale, h = Screen.height / scale;
            var bg = GUI.color;
            GUI.color = new Color(0.018f, 0.045f, 0.09f, 0.85f);
            GUI.DrawTexture(new Rect(12, 12, 212, 135), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(12, h - 40, Mathf.Min(656, w - 24), 30), Texture2D.whiteTexture);
            GUI.color = Mint;
            GUI.DrawTexture(new Rect(12, 17, 3, 21), Texture2D.whiteTexture);
            GUI.color = bg;
            GUI.Label(new Rect(24, 16, 200, 22), "ELYRIA   /   " + Modes[mode], heading);
            Row(46, "FPS", fps);
            Row(69, "ALT", altitude);
            Row(92, "TRIS", triangles);
            Row(115, "SPEED", speed);
            string hint = w >= 675
                ? "WASD + QE   Fly     Shift   Boost     Wheel   Speed     RMB   Look     LMB   Orbit     F   Reset     G   View     H   HUD"
                : "WASD + QE    Shift    Wheel    RMB / LMB    F    G    H";
            GUI.Label(new Rect(22, h - 36, w - 38, 22), hint, label);
            GUI.matrix = saved;
        }

        void Row(float y, string key, string reading)
        {
            GUI.Label(new Rect(24, y, 62, 22), key, label);
            GUI.Label(new Rect(89, y, 133, 22), reading, value);
        }
    }
}
