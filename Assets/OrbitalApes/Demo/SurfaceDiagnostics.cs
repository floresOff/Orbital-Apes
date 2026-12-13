using OrbitalApes.Coordinates;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OrbitalApes.Demo
{
    [RequireComponent(typeof(ElyriaCamera))]
    [DefaultExecutionOrder(600)]
    public sealed class SurfaceDiagnostics : MonoBehaviour
    {
        static readonly string[] Modes = { "GRID", "SOLID", "NORMALS", "ATLAS", "RELIEF", "BIOMES", "HEIGHT", "LAND", "LOD", "DELTA", "PROTECTION", "RUGGEDNESS" };
        static readonly Color Mint = new(0.39f, 0.94f, 0.86f);
        MaterialPropertyBlock properties;
        ElyriaCamera rig;
        MeshRenderer surface;
        GUIStyle heading, label, value;
        float elapsed;
        int frames, mode, lastCells;
        public bool Hidden { get => hidden; set => hidden = value; }
        bool hidden, details, edges = true, colours, queue = true;
        string time, range, activity, visible, budget, timings, memory, calls, cause, target;
        readonly DrawMetrics draws = new();
        void OnEnable() => draws.Start();
        void OnDisable() => draws.Dispose();
        const string AutoKeys = "9  Auto    5–8  Fixed    F1–3  Low / Balanced / High    F4  Flight    F5  Antipode    B  Borders    C  Levels    J  Queue    L  Hold";
        string layout, active, vertices, cells, builds, full, single, selected;
        const string SurfaceKeys = "9 Auto    5–8 Layout    [ ] Cells     B   Borders     C   Colours     Arrows   Select     Enter   Rebuild";
        readonly string[] components = new string[9];
        string centre, shifts, last, error, title, modeTitle;
        const string Keys = "1   Home     2   Orbit     3   Deep space     4   Surface      /      R   Shift origin     Tab   Details     G   View     H   HUD";
        const string Motion = "WASD + QE   Fly     RMB   Look     LMB   Orbit     M   Atlas     T   Tour     Page Up / Down   Regions";
        string fps = "…", altitude, triangles, speed;

        void Start()
        {
            properties = new MaterialPropertyBlock();
            rig = GetComponent<ElyriaCamera>();
            surface = rig.planet.GetComponent<MeshRenderer>();
            edges = !rig.planet.Atlas;
            SetMode(rig.planet.Atlas ? 3 : 0);
        }

        public void SetMode(int index)
        {
            mode = index % (rig.planet.Atlas ? Modes.Length : 3);
            lastCells = rig.planet.CellsPerEdge;
            properties.SetFloat("_Cells", lastCells);
            properties.SetFloat("_View", mode);
            surface.SetPropertyBlock(properties);
            rig.planet.Chunks?.Diagnostics(mode, edges, colours);
        }

        public void SetOverlay(bool borders, bool tint)
        {
            edges = borders;
            colours = tint;
            rig.planet.Chunks?.Diagnostics(mode, edges, colours);
        }

        void ControlChunks(Keyboard keys, ChunkManager chunks)
        {
            int level = keys.digit5Key.wasPressedThisFrame ? 0 : keys.digit6Key.wasPressedThisFrame ? 1 :
                        keys.digit7Key.wasPressedThisFrame ? 2 : keys.digit8Key.wasPressedThisFrame ? 3 : -1;
            if (level >= 0) rig.planet.SetChunks(level, 64 >> level);
            else if (keys.digit9Key.wasPressedThisFrame || keys.f1Key.wasPressedThisFrame ||
                     keys.f2Key.wasPressedThisFrame || keys.f3Key.wasPressedThisFrame)
            {
                var preset = keys.f1Key.wasPressedThisFrame ? LODPreset.Low :
                             keys.f3Key.wasPressedThisFrame ? LODPreset.High : LODPreset.Balanced;
                rig.planet.SetAutomatic(keys.digit9Key.wasPressedThisFrame ?
                    rig.planet.Settings : LODSettings.Preset(preset));
            }
            else if (!chunks.Automatic && keys.leftBracketKey.wasPressedThisFrame && chunks.Cells > 1)
                rig.planet.SetChunks(chunks.Level, chunks.Cells / 2);
            else if (!chunks.Automatic && keys.rightBracketKey.wasPressedThisFrame && chunks.Cells < 64)
                rig.planet.SetChunks(chunks.Level, Mathf.Min(64, chunks.Cells * 2));

            if (rig.planet.Atlas && (keys.vKey.wasPressedThisFrame || keys.minusKey.wasPressedThisFrame ||
                keys.equalsKey.wasPressedThisFrame || keys.kKey.wasPressedThisFrame || keys.pKey.wasPressedThisFrame))
            {
                var planet=rig.planet;
                double clearance=rig.Altitude;
                var dir=math.normalize(rig.Eye.Global-rig.Body.Global);
                var next=keys.vKey.wasPressedThisFrame ? (DetailMode)(((int)planet.Mode+1)%3) : planet.Mode;
                planet.SetDetail(next,math.clamp(planet.Intensity+(keys.minusKey.wasPressedThisFrame?-.25:
                    keys.equalsKey.wasPressedThisFrame?.25:0),0,1),
                    keys.kKey.wasPressedThisFrame ? (planet.Ruggedness+.25)%1.25 : planet.Ruggedness,
                    keys.pKey.wasPressedThisFrame ? (TerrainStyle)(((int)planet.Style+1)%5) : planet.Style);
                rig.Eye.Global+=dir*(clearance-rig.Altitude);
                rig.Space.Synchronize();
                SetMode(mode);
                return;
            }

            if (keys.bKey.wasPressedThisFrame) SetOverlay(!edges, colours);
            if (keys.cKey.wasPressedThisFrame) SetOverlay(edges, !colours);
            if (keys.jKey.wasPressedThisFrame) queue = !queue;
            if (chunks.Automatic)
            {
                var scheduler = rig.planet.Scheduler;
                if (keys.lKey.wasPressedThisFrame) scheduler.Hold = !scheduler.Hold;
                return;
            }
            var key = chunks.Selected;
            if (keys.leftArrowKey.wasPressedThisFrame) key = key.Neighbour(ChunkEdge.West);
            if (keys.rightArrowKey.wasPressedThisFrame) key = key.Neighbour(ChunkEdge.East);
            if (keys.downArrowKey.wasPressedThisFrame) key = key.Neighbour(ChunkEdge.South);
            if (keys.upArrowKey.wasPressedThisFrame) key = key.Neighbour(ChunkEdge.North);
            if (chunks.Find(key) == null) return;
            if (!key.Equals(chunks.Selected))
            {
                chunks.Select(key);
                if (!edges && !colours) SetOverlay(true, false);
            }
            if (keys.enterKey.wasPressedThisFrame) chunks.Rebuild(key);
        }

        void LateUpdate()
        {
            var keys = Keyboard.current;
            var chunks = rig.planet.Chunks;
            if (keys != null && chunks != null) ControlChunks(keys, chunks);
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
            if (chunks != null)
            {
                layout = $"CHUNKS    /    {chunks.Side} × {chunks.Side}    L{chunks.Level}";
                active = chunks.Count.ToString();
                vertices = chunks.Vertices.ToString("N0");
                cells = $"{chunks.Cells} × {chunks.Cells}";
                builds = chunks.Generations.ToString("N0");
                full = $"{chunks.LastBuildMs:F3} ms";
                single = chunks.LastSingleMs > 0 ? $"{chunks.LastSingleMs:F3} ms" : "—";
                selected = chunks.Selected.ToString();
                var s = rig.planet.Scheduler;
                if (s != null)
                {
                    var config = s.Settings;
                    string name = config.Equals(LODSettings.Preset(LODPreset.Balanced)) ? "BALANCED" :
                        config.Equals(LODSettings.Preset(LODPreset.Low)) ? "LOW" :
                        config.Equals(LODSettings.Preset(LODPreset.High)) ? "HIGH" : "CUSTOM";
                    layout = $"{name}    /    L{s.Settings.maxLevel}    ·    {config.splitPixels:0.#} px";
                    time = $"{Time.unscaledDeltaTime*1000:F2} ms";
                    range = $"L{s.MinLevel} – L{s.MaxLevel}";
                    activity = $"{s.Splits}  /  {s.Merges}";
                    visible = $"{s.Visible}  /  {chunks.Count}";
                    budget = $"{s.Pending}  /  {config.maxPending}";
                    timings = $"{s.SelectionMs:F2}   {s.GenerationMs:F2}   {s.UploadMs:F2}";
                    memory = $"{s.GeometryMiB:F2} MiB";
                    calls = draws.Count < 0 ? "—" : draws.Count.ToString();
                    cause = "QUEUE    /    " + s.Reason;
                    target = s.Target?.ToString() ?? "—";
                    selected = space.ShiftCount.ToString("N0");
                }
            }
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
            bool auto = rig.planet.Scheduler != null;
            if (auto && time != null)
            {
                Panel(14,207,232,272);
                GUI.Label(new Rect(27,215,213,23),layout,heading);
                Row(27,243,"FRAME",time);
                Row(27,266,"IN / ALL",visible);
                Row(27,289,"LEVELS",range);
                Row(27,312,"+ / −",activity);
                Row(27,335,"DRAWS",calls);
                Row(27,358,"EST.",memory);
                Row(27,381,"SHIFTS",selected);
                GUI.Label(new Rect(27,413,213,22),"SELECT    BUILD    UPLOAD    / ms",label);
                GUI.Label(new Rect(27,438,213,23),timings,value);
                if (queue)
                {
                    float top = details ? 433 : 14;
                    Panel(w-270,top,256,99);
                    GUI.Label(new Rect(w-257,top+7,230,22),cause,heading);
                    Row(w-257,top+34,"PENDING",budget);
                    Row(w-257,top+59,"TARGET",target);
                }
            }
            else if (!auto && rig.planet.Chunks != null && layout != null)
            {
                Panel(14, 207, 232, 210);
                GUI.Label(new Rect(27, 215, 213, 23), layout, heading);
                Row(27, 243, "ACTIVE", active);
                Row(27, 266, "VERTS", vertices);
                Row(27, 289, "CELLS", cells);
                Row(27, 312, "BUILDS", builds);
                Row(27, 335, "FULL", full);
                Row(27, 358, "SINGLE", single);
                Row(27, 385, "PICK", selected);
            }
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
            if (rig.planet.Atlas)
            {
                Panel(14,h-88,740,22);
                GUI.Label(new Rect(27,h-87,724,22),
                    $"V   {rig.planet.Mode}    −/+   {rig.planet.Intensity:P0}   K {rig.planet.Ruggedness:P0}   P   {rig.planet.Style}   U  Region   I  Height   Y  Tour   Esc  Stop",label);
            }
            Panel(14, h - 67, 740, 66);
            GUI.Label(new Rect(27, h - 66, 720, 23), auto ? AutoKeys : SurfaceKeys, label);
            GUI.Label(new Rect(27, h - 46, 696, 23), Keys, label);
            GUI.Label(new Rect(27, h - 26, 696, 23), Motion, label);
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
