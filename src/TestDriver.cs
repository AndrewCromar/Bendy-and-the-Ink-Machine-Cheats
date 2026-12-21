using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BendyCheats
{
    /// <summary>
    /// For whoever is developing the mod: drives the cheats without a keyboard or headset, so they can be tested
    /// from outside the game. Write commands, one per line, into BepInEx/config/bendycheats.cmd; the running game
    /// picks the file up within half a second, deletes it, runs each line and writes what happened to the log
    /// (every line it writes starts with "TEST").
    ///
    ///   state                       where the game is: scene, player, position, enemies, game speed
    ///   list                        every cheat and whether it is on
    ///   on NAME / off NAME          switch a cheat
    ///   value NAME NUMBER           set a cheat's number
    ///   click NAME                  press a button
    ///   options NAME                show what a list offers
    ///   pick NAME NUMBER            choose from a list, counting from 0
    ///   shot NAME                   save a picture of the screen as BepInEx/config/NAME.png
    ///   menu                        open or close the cheat menu
    ///   soup NUMBER                 throw so many soup cans, as the Soup Cannon would
    ///   backdrop                    a black screen behind the menu, for a clean picture of it; again to remove
    ///   turn DEGREES                turn the player
    ///   weapons                     every weapon in the level and its state
    ///   player METHOD [ARGUMENTS]   call a method of the player, e.g. "player EquipWeapon", "player UseSeeingTool true"
    ///   weapon OBJECT METHOD        call a method of a weapon
    ///   title METHOD [ARGUMENT]     call a method of the title screen, e.g. "title SelectSlot 0", "title Continue"
    ///
    /// NAME is the cheat's name as the menu shows it, e.g. "on No Clip".
    /// </summary>
    internal static class TestDriver
    {
        private static readonly string CommandFile = Path.Combine(BepInEx.Paths.ConfigPath, "bendycheats.cmd");
        private static float _nextCheck;
        private static GameObject _backdrop;

        public static void Update()
        {
            if (Time.unscaledTime < _nextCheck) return;
            _nextCheck = Time.unscaledTime + 0.5f;
            if (!File.Exists(CommandFile)) return;
            string[] lines = File.ReadAllLines(CommandFile);
            File.Delete(CommandFile);
            foreach (string line in lines)
            {
                string command = line.Trim();
                if (command.Length == 0) continue;
                try { Say($"> {command}: {Run(command)}"); }
                catch (Exception e) { Say($"> {command}: FAILED {e}"); }
            }
        }

        private static void Say(string text) => Plugin.Logger.LogMessage("TEST " + text);

        private static string Run(string command)
        {
            string verb = command.Split(' ')[0];
            string rest = command.Substring(verb.Length).Trim();
            switch (verb)
            {
                case "state": return State();
                case "list":
                    return string.Join(", ", CheatMenu.AllCheats().Select(c =>
                        c.Enabled != null ? $"{c.Name}={(c.Enabled.Value ? "ON" : "off")}{(c.Value != null ? $"({c.Value.Value})" : "")}" : c.Name));
                case "on":
                case "off":
                {
                    Cheat cheat = Find(rest);
                    if (cheat.Enabled == null) return "not a switch";
                    cheat.Enabled.Value = verb == "on";
                    return "ok";
                }
                case "value":
                {
                    int cut = rest.LastIndexOf(' ');
                    Cheat cheat = Find(rest.Substring(0, cut));
                    if (cheat.Value == null) return "has no number";
                    cheat.Value.Value = float.Parse(rest.Substring(cut + 1), System.Globalization.CultureInfo.InvariantCulture);
                    return "ok";
                }
                case "click":
                {
                    Cheat cheat = Find(rest);
                    if (cheat.Click == null) return "not a button";
                    cheat.Click();
                    return "clicked";
                }
                case "options":
                {
                    Cheat cheat = Find(rest);
                    if (cheat.Options == null) return "not a list";
                    string[] names = cheat.Options();
                    return names.Length + ": " + string.Join(" | ", names.Select((n, i) => $"{i}={n}"));
                }
                case "pick":
                {
                    int cut = rest.LastIndexOf(' ');
                    Cheat cheat = Find(rest.Substring(0, cut));
                    if (cheat.Pick == null) return "not a list";
                    cheat.Options();   // the menu always asks for the names before a pick, and the cheats rely on that
                    cheat.Pick(int.Parse(rest.Substring(cut + 1)));
                    return "picked";
                }
                case "weapons":
                {
                    string text = "";
                    foreach (var weapon in Resources.FindObjectsOfTypeAll<BaseWeapon>())
                    {
                        if (weapon == null) continue;
                        GameObject go = weapon.gameObject;
                        text += $"\n   {go.name} inLevel={go.scene.IsValid()} self={go.activeSelf} shown={go.activeInHierarchy} equipped={weapon.m_IsEquipped} canAttack={weapon.m_CanAttack}" +
                                $" parent={(go.transform.parent != null ? go.transform.parent.name : "-")}" +
                                $" model={(weapon.m_WeaponModel != null ? weapon.m_WeaponModel.name + "/" + weapon.m_WeaponModel.activeInHierarchy : "-")}" +
                                $" interaction={(weapon.m_Interaction != null ? weapon.m_Interaction.gameObject.activeInHierarchy.ToString() : "-")}" +
                                $" at={go.transform.localPosition} turn={go.transform.localEulerAngles} size={go.transform.lossyScale} layer={go.layer}";
                    }
                    var hand = GameManager.Instance.Player != null ? GameManager.Instance.Player.m_WeaponParent : null;
                    return text + "\n   hand=" + (hand != null ? hand.name : "none");
                }
                case "player":
                {
                    var player = GameManager.Instance.Player;
                    string[] parts = rest.Split(' ');
                    var method = typeof(PlayerController).GetMethods().First(m => m.Name == parts[0] && m.GetParameters().Length == parts.Length - 1);
                    method.Invoke(player, method.GetParameters().Select((p, i) => Convert.ChangeType(parts[i + 1], p.ParameterType, System.Globalization.CultureInfo.InvariantCulture)).ToArray());
                    return "called; seeing tool: can=" + player.m_CanHaveSeeingTool + " enabled=" + player.m_IsSeeingToolEnabled + " up=" + player.isSeeingToolActive +
                           " object=" + (player.m_SeeingTool != null ? player.m_SeeingTool.name + "/" + player.m_SeeingTool.gameObject.activeInHierarchy : "none");
                }
                case "weapon":
                {
                    string[] parts = rest.Split(' ');
                    var weapon = Resources.FindObjectsOfTypeAll<BaseWeapon>().First(w => w.gameObject.name == parts[0] && w.gameObject.scene.IsValid());
                    typeof(BaseWeapon).GetMethods().First(m => m.Name == parts[1] && m.GetParameters().Length == 0).Invoke(weapon, null);
                    return "called";
                }
                case "shot":      // a picture of what the game shows, saved next to the command file as NAME.png
                    ScreenCapture.CaptureScreenshot(Path.Combine(BepInEx.Paths.ConfigPath, rest + ".png"));
                    return "taken";
                case "backdrop":  // a black screen behind the menu, for taking a clean picture of it; again to remove
                {
                    if (_backdrop != null) { UnityEngine.Object.Destroy(_backdrop); _backdrop = null; return "removed"; }
                    _backdrop = new GameObject("BendyCheatsBackdrop");
                    UnityEngine.Object.DontDestroyOnLoad(_backdrop);
                    var canvas = _backdrop.AddComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.sortingOrder = 29999;      // just under the menu's 30000
                    var black = new GameObject("Black");
                    black.transform.SetParent(_backdrop.transform, false);
                    var image = black.AddComponent<UnityEngine.UI.Image>();
                    image.color = Color.black;
                    var rect = black.GetComponent<RectTransform>();
                    rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                    rect.offsetMin = rect.offsetMax = Vector2.zero;
                    return "shown";
                }
                case "soup":      // throw so many soup cans from the camera; 0 just counts them
                    return SoupCheats.TestFire(int.Parse(rest));
                case "menu":
                    CheatMenu.ToggleForTest();
                    return CheatMenu.Open ? "open" : "closed";
                case "turn":      // turn the player by so many degrees
                {
                    var player = GameManager.Instance.Player;
                    player.transform.Rotate(0f, float.Parse(rest, System.Globalization.CultureInfo.InvariantCulture), 0f);
                    return "turned";
                }
                case "savechapter":   // set the chapter number the save file says you are in
                {
                    var file = GameManager.Instance.GameData.CurrentSaveFile;
                    int was = file.CurrentChapter;
                    if (rest.Length > 0) file.CurrentChapter = int.Parse(rest);
                    return $"was {was}, now {file.CurrentChapter}; id={file.ID} died={file.HasDied} ch3data={(file.CH3Data != null)} continue={GameManager.Instance.GameData.ContinueIndex}";
                }
                case "ais":       // every character in memory, also blueprints that are in no level
                {
                    string text = "";
                    foreach (var ai in Resources.FindObjectsOfTypeAll<Ai.BaseAiController>())
                        if (ai != null) text += $"\n   {ai.gameObject.name} inLevel={ai.gameObject.scene.IsValid()} shown={ai.gameObject.activeInHierarchy}";
                    return text;
                }
                case "tool":
                {
                    var player = GameManager.Instance.Player;
                    return "can=" + player.m_CanHaveSeeingTool + " enabled=" + player.m_IsSeeingToolEnabled + " up=" + player.isSeeingToolActive +
                           " object=" + (player.m_SeeingTool != null ? player.m_SeeingTool.name + "/self=" + player.m_SeeingTool.gameObject.activeSelf + "/shown=" + player.m_SeeingTool.gameObject.activeInHierarchy + "/parent=" + (player.m_SeeingTool.parent != null ? player.m_SeeingTool.parent.name + ":" + player.m_SeeingTool.parent.gameObject.activeInHierarchy : "-") : "none");
                }
                case "title":
                {
                    string[] parts = rest.Split(' ');
                    var title = UnityEngine.Object.FindObjectOfType<TitleScreenController>();
                    if (title == null) return "no title screen here";
                    var method = typeof(TitleScreenController).GetMethods().First(m => m.Name == parts[0] && m.GetParameters().Length == parts.Length - 1);
                    object[] arguments = method.GetParameters()
                        .Select((p, i) => p.ParameterType == typeof(int) ? (object)int.Parse(parts[i + 1]) : parts[i + 1]).ToArray();
                    method.Invoke(title, arguments);
                    return "called";
                }
            }
            return "unknown command";
        }

        private static Cheat Find(string name)
        {
            Cheat cheat = CheatMenu.AllCheats().FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
            if (cheat == null) throw new Exception($"no cheat called \"{name}\"");
            return cheat;
        }

        private static string State()
        {
            string text = $"scene={SceneManager.GetActiveScene().name} timeScale={Time.timeScale}";
            GameManager game = GameManager.Instance;
            if (game == null) return text + " no GameManager";
            text += $" paused={game.isPaused} title={(UnityEngine.Object.FindObjectOfType<TitleScreenController>() != null)}";
            PlayerController player = game.Player;
            if (player == null) return text + " no player";
            Vector3 p = player.transform.position;
            text += $" player=({p.x:F1},{p.y:F1},{p.z:F1}) walk={player.m_MoveSpeed} run={player.m_RunSpeed} jump={player.m_JumpSpeed}" +
                    $" inkWalk={player.m_InkWalkSpeed} locked={player.isLocked} body={(player.m_CharacterController != null && player.m_CharacterController.enabled)}" +
                    $" weapon={(player.WeaponGameObject != null ? player.WeaponGameObject.name + (player.WeaponGameObject.activeInHierarchy ? "(shown)" : "(hidden)") : "none")}" +
                    $" spare={(player.InactiveWeapon != null ? player.InactiveWeapon.name : "none")}";
            var chapter = game.CurrentChapter;
            if (chapter != null && chapter.m_Controllers != null) text += $" step={chapter.m_CurrentController + 1}/{chapter.m_Controllers.Length}";
            var data = game.GameData;
            if (data != null) text += $" chapters={data.HasChapter02},{data.HasChapter03},{data.HasChapter04},{data.HasChapter05} save={(data.CurrentSaveFile != null)}";
            var enemies = UnityEngine.Object.FindObjectsOfType<Ai.BaseAiController>();
            text += $" enemies={enemies.Length}";
            if (enemies.Length > 0)
            {
                Vector3 e = enemies[0].transform.position;
                text += $" first={enemies[0].name}@({e.x:F1},{e.y:F1},{e.z:F1}) hp={enemies[0].m_CurrentHealth} passive={enemies[0].m_PassiveAi}";
            }
            Camera camera = game.GameCamera != null ? game.GameCamera.Camera : null;
            if (camera != null)
                text += $" cam: far={camera.farClipPlane} fov={camera.fieldOfView} occlusion={camera.useOcclusionCulling} fog={RenderSettings.fog} ambient={RenderSettings.ambientLight}";
            return text;
        }
    }
}
