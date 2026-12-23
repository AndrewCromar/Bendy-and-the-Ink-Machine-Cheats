using System;
using System.Collections.Generic;
using System.Globalization;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace BendyCheats
{
    /// <summary>
    /// One row of the menu. Four kinds:
    ///   a switch            new Cheat("Name", onOffSetting)
    ///   a switch + a number new Cheat("Name", onOffSetting, numberSetting, min, max)   (the number drops down, with a slider)
    ///   a button            new Cheat("Name", () => DoIt())                             (does something once per click)
    ///   a list              new Cheat("Name", () => names, i => Picked(i))              (drops down a list; click one to pick it)
    /// </summary>
    internal sealed class Cheat
    {
        public readonly string Name;
        public readonly ConfigEntry<bool> Enabled;  // null for a button
        public readonly ConfigEntry<float> Value;   // null unless it has a number
        public readonly float Min, Max;             // the slider's ends
        public readonly Action Click;               // null unless it is a button
        public bool Open;                           // its settings are dropped down
        public float ClickedAt = -10f;              // when a button was last clicked: it lights up for a moment

        public Cheat(string name, ConfigEntry<bool> enabled) { Name = name; Enabled = enabled; }

        public Cheat(string name, Action click) { Name = name; Click = click; }

        public Func<string> NameNow;                // optional: a name that changes (a button asking "sure?"); null = always Name

        public readonly Func<string[]> Options;     // null unless it is a list: the names to show, asked for each time it opens
        public readonly Action<int> Pick;           // called with the number of the one clicked, counting from 0
        public int Picked = -1;                     // the one last clicked: it lights up for a moment

        public Cheat(string name, Func<string[]> options, Action<int> pick) { Name = name; Options = options; Pick = pick; }

        public Cheat(string name, ConfigEntry<bool> enabled, ConfigEntry<float> value, float min, float max) : this(name, enabled)
        {
            Value = value; Min = min; Max = max;
        }
    }

    /// <summary>A column of the menu.</summary>
    internal sealed class Category
    {
        public readonly string Name;
        public readonly Cheat[] Cheats;
        public Category(string name, params Cheat[] cheats) { Name = name; Cheats = cheats; }
    }

    /// <summary>
    /// The cheat menu: columns of cheats, one per category, starting in the top-left corner. It opens and closes on a
    /// key (C by default) or X on the left VR controller. The game keeps running underneath; nothing is paused.
    ///
    /// A row is one cheat. Click its name to switch it on (purple) or off; a few rows are buttons that do something
    /// once and only flash. A row with a little arrow has settings: click the arrow and they drop down underneath.
    ///
    /// Normal game: on the screen, the mouse cursor is freed, click and drag with the mouse.
    /// VR:          the columns hang in the air where you were looking, and the main hand gets a laser; the trigger is the click.
    ///
    /// The menu does its own hit-testing (is the pointer inside this rectangle?) instead of using Unity's event system,
    /// so the same code serves the mouse and the laser, and the game's own menus are left alone.
    ///
    /// To add a cheat, add it to Categories below (and make it do something, as SpeedCheat does).
    /// </summary>
    internal static class CheatMenu
    {
        private static Category[] _categories;

        private static Category[] Categories => _categories ??= new[]
        {
            new Category("MOVEMENT",
                new Cheat("Walk Speed", Plugin.WalkEnabled, Plugin.WalkSpeed, 0f, SpeedCheat.WalkMax),
                new Cheat("Run Speed", Plugin.RunEnabled, Plugin.RunSpeed, 0f, SpeedCheat.RunMax),
                new Cheat("Jump Power", MovementCheats.JumpEnabled, MovementCheats.JumpPower, 0f, MovementCheats.JumpMax),
                new Cheat("Infinite Jump", MovementCheats.InfiniteJump),
                new Cheat("No Slow In Ink", MovementCheats.NoInkSlow),
                new Cheat("Fly", Plugin.FlyEnabled, Plugin.FlySpeed, 0f, NoClipCheat.MaxSpeed),
                new Cheat("No Clip", Plugin.NoClipEnabled, Plugin.NoClipSpeed, 0f, NoClipCheat.MaxSpeed),
                new Cheat("Save Spot", MovementCheats.SaveSpot),
                new Cheat("Go To Spot", MovementCheats.GoToSpot),
                new Cheat("Go To Save Station", MovementCheats.StationNames, MovementCheats.GoToStation)),
            new Category("PLAYER",
                new Cheat("Invincible", PlayerCheats.Invincible),
                new Cheat("No Fall Damage", PlayerCheats.NoFallDamage),
                new Cheat("One-Hit Kill", PlayerCheats.OneHitKill),
                new Cheat("Enemies Ignore You", PlayerCheats.Ignored),
                new Cheat("Infinite Ammo", PlayerCheats.InfiniteAmmo),
                new Cheat("Heal", PlayerCheats.Heal),
                new Cheat("Give Weapon", WeaponCheats.Names, WeaponCheats.Give),
                new Cheat("Drop Weapon", WeaponCheats.Drop)),
            new Category("WORLD",
                new Cheat("Game Speed", WorldCheats.SpeedEnabled, WorldCheats.Speed, 0f, WorldCheats.SpeedMax),
                new Cheat("Freeze Enemies", WorldCheats.Freeze),
                new Cheat("Kill Enemies", WorldCheats.KillEnemies),
                new Cheat("Bring Enemies To Me", WorldCheats.BringEnemies),
                new Cheat("Summon", WorldCheats.SummonNames, WorldCheats.Summon),
                new Cheat("Spawn New", WorldCheats.SpawnNames, WorldCheats.SpawnNew),
                new Cheat("Delete Looked-At", WorldCheats.DeleteLookedAt),
                new Cheat("Undo Delete", WorldCheats.UndoDelete),
                new Cheat("Unlock Doors", WorldCheats.UnlockDoors),
                new Cheat("Open Doors", WorldCheats.OpenDoors),
                new Cheat("Skip Story Step", WorldCheats.SkipStoryStep),
                new Cheat("Soup Cannon", SoupCheats.Cannon, SoupCheats.Rate, 0f, SoupCheats.RateMax),
                new Cheat("Clear Cans", SoupCheats.Clear)),
            new Category("GAME",
                new Cheat("Load Chapter", GameCheats.ChapterNames, GameCheats.LoadChapter),
                new Cheat("Unlock All Chapters", GameCheats.UnlockChapters),
                new Cheat("Unlock Achievements", GameCheats.UnlockAchievements) { NameNow = GameCheats.AchievementsLabel }),
            new Category("RENDER",
                new Cheat("Never Fade Out", RenderCheats.NoFade),
                new Cheat("Seeing Tool", RenderCheats.SeeingTool),
                new Cheat("No Culling", RenderCheats.NoCulling),
                new Cheat("No Fog", RenderCheats.NoFog),
                new Cheat("No Effects", RenderCheats.NoEffects),
                new Cheat("Full Bright", RenderCheats.FullBright, RenderCheats.Brightness, 0f, RenderCheats.BrightnessMax),
                new Cheat("FOV", RenderCheats.FovEnabled, RenderCheats.Fov, RenderCheats.FovMin, RenderCheats.FovMax),
                new Cheat("Hide HUD", RenderCheats.HideHud),
                new Cheat("Enemy ESP", EspCheats.Enemies),
                new Cheat("Collectible ESP", EspCheats.Collectibles)),
        };

        /// <summary>Every cheat in the menu, column by column.</summary>
        internal static System.Collections.Generic.IEnumerable<Cheat> AllCheats()
        {
            foreach (Category category in Categories)
                foreach (Cheat cheat in category.Cheats) yield return cheat;
        }

        // Sizes are in the menu's own units: pixels on a screen 720 high (it scales with the window).
        private const float Margin = 12f, ColumnWidth = 170f, ColumnGap = 8f, RowHeight = 22f, SettingsHeight = 26f;
        private const float VrUnit = 0.0026f;     // metres per unit, in VR: a column is about 45 cm wide
        private const float VrDistance = 1.3f;    // metres in front of you, in VR
        private const int VrColumnsPerLine = 3;
        private const float VrLogo = 56f;         // the logo's size in VR, in units; it sits under the last column

        private static readonly List<Row> Rows = new List<Row>();
        private static GameObject _root;
        private static RectTransform _rootRect;
        private static Canvas _canvas;
        private static Transform _laser, _dot;
        private static bool _builtForVr;
        private static bool _rebuild;     // a row was opened or closed: lay the columns out again

        private static Cheat _dragging;   // the cheat whose slider is held
        private static Cheat _typing;     // the cheat whose number is being typed
        private static string _typed;

        /// <summary>A number is being typed into the menu: the keyboard belongs to it, not to the cheats.</summary>
        public static bool Typing => _typing != null;

        public static bool Open { get; private set; }

        /// <summary>Open in the normal game, where the mouse must be taken off the camera and given to the menu.</summary>
        public static bool OwnsMouse => Open && !_builtForVr;

        // ------------------------------------------------------------------ every frame

        public static void Update()
        {
            bool vr = VRBridge.Active;
            bool key = _typing == null && Input.GetKeyDown(Plugin.MenuKey.Value);   // not while a number is being typed
            if (key || (vr && VRBridge.MenuButtonDown)) Toggle(vr);
            if (!Open) return;

            // Where the pointer is, whether it was just pressed, and whether it is held.
            bool onMenu, pressed, held;
            Vector3 point;
            if (_builtForVr) onMenu = PointWithLaser(out point, out pressed, out held);
            else
            {
                point = Input.mousePosition;   // a screen-space canvas's "world" is the screen, in pixels
                onMenu = true;
                pressed = Input.GetMouseButtonDown(0);
                held = Input.GetMouseButton(0);
            }

            if (!held) _dragging = null;
            if (pressed)
            {
                if (_typing != null) FinishTyping(true);   // a click anywhere else keeps what was typed
                if (onMenu)
                    foreach (var row in Rows)
                    {
                        var cheat = row.Cheat;
                        if (row.ArrowArea != null && Inside(row.ArrowArea, point)) { cheat.Open = !cheat.Open; _rebuild = true; break; }
                        int option = row.OptionAt(point);
                        if (option >= 0) { cheat.Picked = option; cheat.ClickedAt = Time.unscaledTime; cheat.Pick(option); break; }
                        if (cheat.Options != null && Inside(row.NameArea, point)) { cheat.Open = !cheat.Open; _rebuild = true; break; }   // a list's name opens it too
                        if (Inside(row.NameArea, point))
                        {
                            if (cheat.Click != null) { cheat.ClickedAt = Time.unscaledTime; cheat.Click(); }   // a button
                            else cheat.Enabled.Value = !cheat.Enabled.Value;                                    // a switch
                            break;
                        }
                        if (row.SliderArea != null && Inside(row.SliderArea, point)) { _dragging = cheat; break; }
                        if (row.NumberArea != null && !_builtForVr && Inside(row.NumberArea, point)) { _typing = cheat; _typed = ""; break; }   // no keyboard in VR
                    }
            }
            if (_typing != null) Type();

            if (_rebuild) { Build(_builtForVr); _root.SetActive(true); }
            foreach (var row in Rows)
            {
                if (row.Cheat == _dragging && onMenu) row.SetFromSlider(point);
                row.Show(row.Cheat == _typing ? _typed : null);
            }
        }

        public static void LateUpdate()
        {
            // After the game has had its say this frame: the cursor stays free while the menu is up.
            if (!OwnsMouse) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private static bool Inside(RectTransform area, Vector3 worldPoint)
        {
            Vector3 local = area.InverseTransformPoint(worldPoint);
            return area.rect.Contains(new Vector2(local.x, local.y));
        }

        /// <summary>Keys typed this frame go into the number: digits and a dot, Backspace, Enter to accept, Escape to give up.</summary>
        private static void Type()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) { FinishTyping(false); return; }
            foreach (char c in Input.inputString)
            {
                if (c == '\b') { if (_typed.Length > 0) _typed = _typed.Substring(0, _typed.Length - 1); }
                else if (c == '\n' || c == '\r') { FinishTyping(true); return; }
                else if ((char.IsDigit(c) || (c == '.' && !_typed.Contains("."))) && _typed.Length < 5) _typed += c;
            }
        }

        private static void FinishTyping(bool keep)
        {
            if (keep && float.TryParse(_typed, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && value >= 0f)
                _typing.Value.Value = value;      // as typed: the slider's end is only where the slider stops, not a limit
            _typing = null;
        }

        // ------------------------------------------------------------------ opening and closing

        /// <summary>Opens or closes the menu as the keyboard key would; for the test driver.</summary>
        internal static void ToggleForTest() => Toggle(false);

        private static void Toggle(bool vr)
        {
            if (Open) { Close(); return; }

            // Built on first use, and again if the headset was put on or taken off since.
            if (_root == null || _builtForVr != vr) Build(vr);
            if (vr) PlaceInFrontOfHead();
            else _canvas.scaleFactor = Screen.height / 720f;
            _root.SetActive(true);
            Open = true;
        }

        private static void Close()
        {
            Open = false;
            _dragging = null;
            if (_typing != null) FinishTyping(true);
            if (_root != null) _root.SetActive(false);
            if (_laser != null) _laser.gameObject.SetActive(false);
            _steady = false;
            if (_dot != null) _dot.gameObject.SetActive(false);
            if (_builtForVr) return;

            // Hand the mouse back to the camera, unless the game's own pause menu is using it.
            bool paused = false;
            try { var gm = GameManager.Instance; paused = gm != null && gm.Player != null && gm.Player.m_IsPaused; } catch { }
            if (!paused) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }

        // ------------------------------------------------------------------ VR: the laser

        /// <summary>Draws the laser from the main hand and says where it meets the menu.</summary>
        private static bool PointWithLaser(out Vector3 point, out bool pressed, out bool held)
        {
            point = default;
            if (!VRBridge.Pointer(out var from, out var direction, out pressed, out held))
            {
                _laser.gameObject.SetActive(false);
                _dot.gameObject.SetActive(false);
                _steady = false;
                return false;
            }
            Steady(ref from, ref direction);

            float scale = VRBridge.WorldScale;
            var plane = _root.transform;
            float length = 3f * scale;
            bool hit = false;
            float towards = Vector3.Dot(plane.forward, direction);
            if (Mathf.Abs(towards) > 1e-5f)
            {
                // Where the ray from the hand meets the menu's plane.
                float distance = Vector3.Dot(plane.position - from, plane.forward) / towards;
                if (distance > 0f && distance < 10f * scale)
                {
                    point = from + direction * distance;
                    // A little past the edge still counts, so a slider can be dragged to its very end.
                    Vector3 local = _rootRect.InverseTransformPoint(point);
                    var r = _rootRect.rect;
                    hit = local.x > r.xMin - 60f && local.x < r.xMax + 60f && local.y > r.yMin - 60f && local.y < r.yMax + 60f;
                    if (hit) { length = distance; _dot.position = point; }
                }
            }

            _laser.gameObject.SetActive(true);
            _laser.SetPositionAndRotation(from + direction * (length * 0.5f), Quaternion.LookRotation(direction));
            _laser.localScale = new Vector3(0.0035f * scale, 0.0035f * scale, length);
            _dot.gameObject.SetActive(hit);
            _dot.localScale = Vector3.one * (0.012f * scale);
            return hit;
        }

        private static bool _steady;
        private static Vector3 _steadyFrom, _steadyDirection;

        /// <summary>
        /// Takes the tremble out of the laser. A hand is never still, and a degree of tremble is centimetres at the
        /// menu. So the laser follows the hand with a lag that depends on how fast the hand turns: nearly still, it
        /// follows slowly and the tremble is averaged away; swung on purpose, it follows at once.
        /// </summary>
        private static void Steady(ref Vector3 from, ref Vector3 direction)
        {
            if (!_steady) { _steady = true; _steadyFrom = from; _steadyDirection = direction; return; }
            float off = Vector3.Angle(_steadyDirection, direction);              // degrees between the laser and the hand
            float speed = Mathf.Lerp(6f, 60f, Mathf.Clamp01(off / 5f));           // how eagerly to catch up, per second
            float step = 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime);
            _steadyDirection = Vector3.Slerp(_steadyDirection, direction, step).normalized;
            _steadyFrom = Vector3.Lerp(_steadyFrom, from, Mathf.Max(step, 0.5f));  // the hand's place barely trembles: keep it tight
            from = _steadyFrom; direction = _steadyDirection;
        }

        private static void PlaceInFrontOfHead()
        {
            var head = VRBridge.Head;
            float scale = VRBridge.WorldScale;
            Vector3 forward = head.forward;
            forward.y = 0f;                                    // level, even if you were looking up or down
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            forward.Normalize();
            Vector3 at = head.position + forward * (VrDistance * scale);
            var facing = Quaternion.LookRotation(at - head.position);
            // The menu hangs from the middle of its top edge (so opening a row never shifts the rest): lift that
            // edge by half the menu's height and the menu is centred on your eyes.
            at += Vector3.up * (_rootRect.rect.height * 0.5f * VrUnit * scale);
            _root.transform.SetPositionAndRotation(at, facing);
            _root.transform.localScale = Vector3.one * (VrUnit * scale);
        }

        // ------------------------------------------------------------------ building the columns

        /// <summary>Makes the whole menu afresh. Also used when a row is opened or closed: everything below it moves.</summary>
        private static void Build(bool vr)
        {
            // In VR a rebuilt menu must stay where it hangs.
            bool keepPlace = vr && _root != null && _builtForVr;
            Vector3 position = default, scale = Vector3.one;
            Quaternion rotation = Quaternion.identity;
            if (keepPlace) { position = _root.transform.position; rotation = _root.transform.rotation; scale = _root.transform.localScale; }

            if (_root != null) UnityEngine.Object.Destroy(_root);
            Rows.Clear();
            _rebuild = false;
            _builtForVr = vr;

            _root = new GameObject("BendyCheatsMenu");
            _root.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(_root);        // survives chapter loads
            _rootRect = _root.AddComponent<RectTransform>();
            _canvas = _root.AddComponent<Canvas>();
            // World space in VR. (The VR mod takes over every screen-space canvas for its own panel, and leaves world ones be.)
            _canvas.renderMode = vr ? RenderMode.WorldSpace : RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 30000;
            if (!vr) _canvas.scaleFactor = Screen.height / 720f;

            // On the screen the columns start a margin in from the top-left corner. In VR the canvas is just the columns.
            float left = vr ? 0f : Margin, top = vr ? 0f : Margin;
            // In VR a long line of columns would wrap around your head: after VrColumnsPerLine a new line starts underneath.
            float x = left, tallest = 0f, lineTop = top, lineTallest = 0f, widest = 0f;
            int inLine = 0;
            foreach (var category in Categories)
            {
                if (vr && inLine == VrColumnsPerLine)
                {
                    lineTop += lineTallest + ColumnGap * 2f;
                    x = left; inLine = 0; lineTallest = 0f;
                }
                lineTallest = Mathf.Max(lineTallest, BuildColumn(category, x, lineTop));
                tallest = lineTop + lineTallest - top;
                x += ColumnWidth + ColumnGap;
                widest = Mathf.Max(widest, x);
                inLine++;
            }
            x = widest;

            if (vr)
            {
                float width = x - ColumnGap;
                _rootRect.pivot = new Vector2(0.5f, 1f);            // hangs from the middle of its top edge
                _rootRect.sizeDelta = new Vector2(width, tallest + ColumnGap + VrLogo);
                if (Ui.Logo != null) Ui.Picture("Logo", _root.transform, width - VrLogo, tallest + ColumnGap, VrLogo, VrLogo, Color.white, Ui.Logo);
                if (keepPlace) { _root.transform.SetPositionAndRotation(position, rotation); _root.transform.localScale = scale; }
                BuildLaser();
                DrawOverTheWorld();
            }
            else if (Ui.Logo != null)
            {
                // The logo: bottom-right corner of the screen.
                var logo = Ui.Picture("Logo", _root.transform, 0f, 0f, 56f, 56f, Color.white, Ui.Logo).rectTransform;
                logo.anchorMin = logo.anchorMax = logo.pivot = new Vector2(1f, 0f);
                logo.anchoredPosition = new Vector2(-16f, 16f);
            }
        }

        /// <summary>One category: a header, a row per cheat, a thin frame around the lot. Returns its height.</summary>
        private static float BuildColumn(Category category, float x, float top)
        {
            var parent = _root.transform;
            Ui.Rect(category.Name, parent, x, top, ColumnWidth, RowHeight, Ui.Header);
            Ui.Label("Title", parent, x, top, ColumnWidth, RowHeight, category.Name, 12f, left: false).Color = Color.white;
            Ui.Rect("Underline", parent, x, top + RowHeight - 2f, ColumnWidth, 2f, Ui.Accent);

            float y = top + RowHeight;
            foreach (var cheat in category.Cheats)
            {
                var row = new Row(parent, cheat, x, y);
                Rows.Add(row);
                y += row.Height;
            }

            float height = y - top;
            Ui.Rect("Frame left", parent, x, top, 1f, height, Ui.Accent);
            Ui.Rect("Frame right", parent, x + ColumnWidth - 1f, top, 1f, height, Ui.Accent);
            Ui.Rect("Frame top", parent, x, top, ColumnWidth, 1f, Ui.Accent);
            Ui.Rect("Frame bottom", parent, x, y - 1f, ColumnWidth, 1f, Ui.Accent);
            return height;
        }

        private static Material _onTop;

        /// <summary>
        /// VR only. A menu hanging in the world is, to the engine, one more thing in the world: anything nearer to
        /// you than the menu (a wall you opened it next to, a heap of soup cans) is drawn over it. Every part of the
        /// menu is therefore given a material that skips that depth test, as the laser has, so the menu is always
        /// drawn in full. (On a flat screen the menu is an overlay and has no such trouble.)
        /// </summary>
        private static void DrawOverTheWorld()
        {
            try
            {
                if (_onTop == null)
                {
                    _onTop = new Material(Shader.Find("UI/Default")) { hideFlags = HideFlags.DontUnloadUnusedAsset };
                    _onTop.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
                }
                foreach (var graphic in _root.GetComponentsInChildren<Graphic>(true)) graphic.material = _onTop;
            }
            catch (Exception e) { Plugin.Logger.LogWarning($"Menu on top: {e.Message}"); }
        }

        private static void BuildLaser()
        {
            if (_laser != null) return;
            var material = new Material(Shader.Find("UI/Default")) { color = new Color(0.75f, 0.45f, 1f, 0.85f), renderQueue = 4001 };
            material.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);   // drawn over walls, never hidden behind them
            _laser = Shape(PrimitiveType.Cube, "BendyCheatsLaser", material);
            _dot = Shape(PrimitiveType.Sphere, "BendyCheatsLaserDot", material);
        }

        private static Transform Shape(PrimitiveType type, string name, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            UnityEngine.Object.Destroy(go.GetComponent<Collider>());   // it must not bump into the world
            UnityEngine.Object.DontDestroyOnLoad(go);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = 32000;   // above the menu's 30000: the laser is drawn after the menu, so over it
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.SetActive(false);
            return go.transform;
        }

        // ------------------------------------------------------------------ one cheat's row, and its settings when open

        private sealed class Row
        {
            public readonly Cheat Cheat;
            public readonly float Height;
            public readonly RectTransform NameArea, ArrowArea, SliderArea, NumberArea;   // where a click counts; null if the row has no such part

            private const float ArrowZone = 26f, NumberWidth = 40f, OptionHeight = 20f;
            private readonly List<RectTransform> _optionAreas = new List<RectTransform>();
            private readonly List<Image> _optionBacks = new List<Image>();

            /// <summary>Which line of an open list the point is on, counting from 0; -1 if none.</summary>
            public int OptionAt(Vector3 point)
            {
                for (int i = 0; i < _optionAreas.Count; i++)
                    if (Inside(_optionAreas[i], point)) return i;
                return -1;
            }

            private readonly Image _background, _fillImage, _numberEdge;
            private readonly RawImage _arrow, _knobImage;
            private readonly RectTransform _track, _fill, _knob;
            private readonly Ui.Words _name, _number;
            private readonly float _trackX, _trackWidth;

            public Row(Transform parent, Cheat cheat, float x, float y)
            {
                Cheat = cheat;
                Height = RowHeight;
                bool hasSettings = cheat.Value != null || cheat.Options != null;

                _background = Ui.Rect(cheat.Name, parent, x, y, ColumnWidth, RowHeight, Ui.Row);
                _name = Ui.Label("Name", parent, x + 8f, y, ColumnWidth - 8f - ArrowZone, RowHeight, cheat.Name, 12f, left: true);
                NameArea = Ui.Empty("Name area", parent, x, y, ColumnWidth - (hasSettings ? ArrowZone : 0f), RowHeight);
                if (!hasSettings) return;

                ArrowArea = Ui.Empty("Arrow area", parent, x + ColumnWidth - ArrowZone, y, ArrowZone, RowHeight);
                _arrow = Ui.Picture("Arrow", parent, x + ColumnWidth - 19f, y + 5f, 12f, 12f, Ui.Dim, cheat.Open ? Ui.ArrowUp : Ui.ArrowDown);
                if (!cheat.Open) return;

                if (cheat.Options != null)
                {
                    // The list, dropped down under the row: one line per name.
                    string[] names;
                    try { names = cheat.Options() ?? new string[0]; }
                    catch (Exception e) { Plugin.Logger.LogWarning($"{cheat.Name}: {e.Message}"); names = new string[0]; }
                    float lineY = y + RowHeight;
                    if (names.Length == 0)
                    {
                        Ui.Rect("Nothing", parent, x, lineY, ColumnWidth, OptionHeight, Ui.Settings);
                        Ui.Label("Nothing text", parent, x + 14f, lineY, ColumnWidth - 18f, OptionHeight, "(none here)", 11f, left: true).Color = Ui.Dim;
                        Height += OptionHeight;
                    }
                    for (int i = 0; i < names.Length; i++, lineY += OptionHeight)
                    {
                        _optionBacks.Add(Ui.Rect("Option", parent, x, lineY, ColumnWidth, OptionHeight, Ui.Settings));
                        Ui.Label("Option text", parent, x + 14f, lineY, ColumnWidth - 18f, OptionHeight, names[i], 11f, left: true);
                        _optionAreas.Add(Ui.Empty("Option area", parent, x, lineY, ColumnWidth, OptionHeight));
                        Height += OptionHeight;
                    }
                    Ui.Rect("Settings mark", parent, x, y + RowHeight, 2f, Height - RowHeight, Ui.Accent);
                    return;
                }

                // The settings, dropped down under the row: a slider and the number.
                Height += SettingsHeight;
                float top = y + RowHeight, middle = top + SettingsHeight / 2f;
                Ui.Rect("Settings", parent, x, top, ColumnWidth, SettingsHeight, Ui.Settings);
                Ui.Rect("Settings mark", parent, x, top, 2f, SettingsHeight, Ui.Accent);

                _trackX = x + 14f;
                _trackWidth = ColumnWidth - 14f - 10f - NumberWidth - 12f;
                SliderArea = Ui.Empty("Slider area", parent, _trackX - 8f, top, _trackWidth + 16f, SettingsHeight);   // taller than the track: easier to grab
                _track = Ui.Rect("Track", parent, _trackX, middle - 2f, _trackWidth, 4f, Ui.Track).rectTransform;
                _fillImage = Ui.Rect("Fill", parent, _trackX, middle - 2f, 0f, 4f, Ui.Accent);
                _fill = _fillImage.rectTransform;
                _knobImage = Ui.Picture("Knob", parent, _trackX - 6f, middle - 6f, 12f, 12f, Ui.Accent, Ui.Circle);
                _knob = _knobImage.rectTransform;

                // Number box: a light rectangle with a dark one inside makes the border.
                float numberX = x + ColumnWidth - 10f - NumberWidth;
                _numberEdge = Ui.Rect("Number edge", parent, numberX, middle - 9f, NumberWidth, 18f, Ui.Dim);
                NumberArea = _numberEdge.rectTransform;
                Ui.Rect("Number box", parent, numberX + 1f, middle - 8f, NumberWidth - 2f, 16f, Ui.Box);
                _number = Ui.Label("Number", parent, numberX, middle - 9f, NumberWidth, 18f, "", 11f, left: false);
            }

            /// <summary>The slider follows the pointer: how far along the track it is, as a value, to the nearest quarter.</summary>
            public void SetFromSlider(Vector3 worldPoint)
            {
                if (_track == null) return;
                Vector3 local = _track.InverseTransformPoint(worldPoint);
                float along = Mathf.InverseLerp(_track.rect.xMin, _track.rect.xMax, local.x);
                Cheat.Value.Value = Mathf.Round(Mathf.Lerp(Cheat.Min, Cheat.Max, along) * 4f) / 4f;
            }

            /// <summary>Redraws the row from the settings. While its number is being typed, that text is shown instead.</summary>
            public void Show(string typing)
            {
                // A switch is lit while it is on; a button for a moment after it is clicked.
                if (Cheat.NameNow != null) _name.Text = Cheat.NameNow();
                bool flash = Time.unscaledTime - Cheat.ClickedAt < 0.25f;
                for (int i = 0; i < _optionBacks.Count; i++) _optionBacks[i].color = flash && i == Cheat.Picked ? Ui.Accent : Ui.Settings;
                bool on = Cheat.Options != null ? false : Cheat.Click != null ? flash : Cheat.Enabled.Value;
                _background.color = on ? Ui.Accent : Ui.Row;
                _name.Color = on ? Color.white : Ui.Text;
                if (_arrow != null) _arrow.color = on ? Color.white : Ui.Dim;
                if (_track == null) return;

                float value = Cheat.Value.Value;
                float along = Mathf.InverseLerp(Cheat.Min, Cheat.Max, value);
                var colour = on ? Ui.Accent : Ui.Dim;   // the slider greys out while the cheat is off
                _fill.sizeDelta = new Vector2(_trackWidth * along, 4f);
                _fillImage.color = colour;
                _knob.anchoredPosition = new Vector2(_trackX + _trackWidth * along - 6f, _knob.anchoredPosition.y);
                _knobImage.color = colour;
                _number.Text = typing ?? (value >= 0f ? value.ToString("0.##", CultureInfo.InvariantCulture) : "-");   // "-": not known yet
                _number.Color = on || typing != null ? Ui.Text : Ui.Dim;
                _numberEdge.color = typing != null ? Ui.Accent : Ui.Dim;   // a purple border while it is being typed in
            }
        }
    }

    // While the menu owns the mouse (normal game only), the game must not turn the camera with it or grab the cursor back.

    [HarmonyPatch(typeof(CharacterLook), nameof(CharacterLook.GetInput))]
    internal static class LookInputPatch
    {
        private static bool Prefix(CharacterLook __instance)
        {
            if (!CheatMenu.OwnsMouse) return true;
            __instance.m_InputX = __instance.m_InputY = 0f;
            return false;   // skip the game's own method
        }
    }

    [HarmonyPatch(typeof(CharacterLook), nameof(CharacterLook.UpdateCursorLock))]
    internal static class CursorLockPatch { private static bool Prefix() => !CheatMenu.OwnsMouse; }

    [HarmonyPatch(typeof(CharacterLook), nameof(CharacterLook.InternalLockUpdate))]
    internal static class InternalCursorLockPatch { private static bool Prefix() => !CheatMenu.OwnsMouse; }
}
