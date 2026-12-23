using System;
using System.Collections.Generic;
using Ai;
using BepInEx.Configuration;
using UnityEngine;

namespace BendyCheats
{
    /// <summary>
    /// The WORLD column: cheats that act on the level and what is in it, not on you.
    ///
    /// What these lean on in the game:
    ///  - Every enemy is a BaseAiController (Bendy, searchers, the Butcher Gang, the Projectionist...).
    ///  - Doors come in three kinds: BaseDoorController, DoorController and GenericDoorController.
    ///  - A chapter is a list of story steps (ChapterController.m_Controllers), played one after the other; each
    ///    step says when it is done, and the chapter starts the next.
    /// </summary>
    internal static class WorldCheats
    {
        public static ConfigEntry<bool> SpeedEnabled, Freeze;
        public static ConfigEntry<float> Speed;

        public const float SpeedMin = 0.1f, SpeedMax = 5f;

        public static void Init(ConfigFile config)
        {
            SpeedEnabled = config.Bind("World", "GameSpeedEnabled", false, "Run the whole game slower or faster. Always switched off again when the game starts.");
            Speed = config.Bind("World", "GameSpeed", 1f, "1 = normal, 0.5 = half speed, 2 = double.");
            Freeze = config.Bind("World", "FreezeEnemies", false, "Enemies stand still. Always switched off again when the game starts.");
            SpeedEnabled.Value = Freeze.Value = false;
        }

        public static void Update()
        {
            UpdateSpeed();
            UpdateFreeze();
        }

        private static GameManager Game()
        {
            try { return GameManager.Instance; } catch { return null; }
        }

        private static PlayerController Player()
        {
            try { var game = Game(); return game != null ? game.Player : null; } catch { return null; }
        }

        /// <summary>Every enemy that is in the level and switched on right now.</summary>
        private static IEnumerable<BaseAiController> Enemies()
        {
            foreach (var enemy in UnityEngine.Object.FindObjectsOfType<BaseAiController>())
                if (enemy != null) yield return enemy;
        }

        /// <summary>Where you are looking from, and which way: the headset in VR, the game's camera otherwise.</summary>
        private static Transform View()
        {
            if (VRBridge.Active) return VRBridge.Head;
            var game = Game();
            var camera = game != null && game.GameCamera != null ? game.GameCamera.Camera : null;
            return camera != null ? camera.transform : null;
        }

        // ------------------------------------------------------------------ game speed

        private static bool _speedOurs;

        /// <summary>Time.timeScale is Unity's clock speed for everything. The pause menu sets it itself, so not while paused.</summary>
        private static void UpdateSpeed()
        {
            var game = Game();
            bool paused = game != null && game.isPaused;
            if (SpeedEnabled.Value && !paused)
            {
                Time.timeScale = Mathf.Clamp(Speed.Value, SpeedMin, 100f);   // 100 is the most the engine takes; a typed number may pass the slider's end
                _speedOurs = true;
            }
            else if (_speedOurs)
            {
                _speedOurs = false;
                if (!paused) Time.timeScale = 1f;
            }
        }

        // ------------------------------------------------------------------ freeze enemies

        private sealed class Frozen { public BaseAiController Enemy; public Vector3 Position; public Quaternion Rotation; public float AnimatorSpeed; }
        private static readonly List<Frozen> FrozenEnemies = new List<Frozen>();
        private static float _nextFreezeSearch;

        /// <summary>A frozen enemy is put back where it stood every frame, and its animation is stopped (so no attack ever lands).</summary>
        private static void UpdateFreeze()
        {
            if (!Freeze.Value)
            {
                foreach (var frozen in FrozenEnemies)
                    try { if (frozen.Enemy != null && frozen.Enemy.m_AnimationController != null) frozen.Enemy.m_AnimationController.speed = frozen.AnimatorSpeed; }
                    catch { /* gone with its level */ }
                FrozenEnemies.Clear();
                return;
            }

            if (Time.unscaledTime >= _nextFreezeSearch)
            {
                // New enemies appear as you go: look for them twice a second.
                _nextFreezeSearch = Time.unscaledTime + 0.5f;
                FrozenEnemies.RemoveAll(f => f.Enemy == null);
                foreach (var enemy in Enemies())
                {
                    if (FrozenEnemies.Exists(f => f.Enemy.Pointer == enemy.Pointer)) continue;
                    var t = ((Component)enemy).transform;
                    var animator = enemy.m_AnimationController;
                    FrozenEnemies.Add(new Frozen { Enemy = enemy, Position = t.position, Rotation = t.rotation, AnimatorSpeed = animator != null ? animator.speed : 1f });
                }
            }

            foreach (var frozen in FrozenEnemies)
            {
                if (frozen.Enemy == null) continue;
                ((Component)frozen.Enemy).transform.SetPositionAndRotation(frozen.Position, frozen.Rotation);
                var animator = frozen.Enemy.m_AnimationController;
                if (animator != null) animator.speed = 0f;
            }
        }

        // ------------------------------------------------------------------ buttons: enemies

        /// <summary>Kills every enemy that can be killed. (Those the game marks invincible, like Bendy, are left alone.)</summary>
        public static void KillEnemies()
        {
            int killed = 0;
            foreach (var enemy in Enemies())
            {
                try
                {
                    if (enemy.m_IsInvincible || enemy.m_CurrentHealth <= 0) continue;
                    enemy.ForceDeath(((Component)enemy).transform.position);
                    killed++;
                }
                catch (Exception e) { Plugin.Logger.LogWarning($"Kill {((Component)enemy).name}: {e.Message}"); }
            }
            Plugin.Logger.LogMessage($"Kill Enemies: {killed}.");
        }

        /// <summary>Puts every enemy in a row two metres in front of you.</summary>
        public static void BringEnemies()
        {
            var player = Player();
            if (player == null) return;
            var me = ((Component)player).transform;
            Vector3 forward = me.forward, right = me.right;
            if (VRBridge.Active)
            {
                // In VR the body does not turn with your head: use where the head faces, kept level.
                forward = VRBridge.Head.forward; forward.y = 0f;
                if (forward.sqrMagnitude < 1e-4f) forward = me.forward;
                forward.Normalize();
                right = new Vector3(forward.z, 0f, -forward.x);
            }

            int count = 0;
            foreach (var enemy in Enemies())
            {
                try
                {
                    // 0, +1, -1, +2, -2 ... steps to the side, so they don't all stand in one spot.
                    int side = (count + 1) / 2 * (count % 2 == 0 ? -1 : 1);
                    Vector3 to = me.position + forward * 2f + right * (side * 1.2f);
                    var body = enemy.m_CharacterController;
                    bool wasOn = body != null && body.enabled;
                    if (wasOn) body.enabled = false;        // or the body refuses to pass through walls on the way
                    ((Component)enemy).transform.position = to;
                    if (wasOn) body.enabled = true;
                    count++;
                }
                catch (Exception e) { Plugin.Logger.LogWarning($"Bring {((Component)enemy).name}: {e.Message}"); }
            }
            // A frozen enemy is frozen in its new place, not sent back.
            foreach (var frozen in FrozenEnemies)
                if (frozen.Enemy != null) frozen.Position = ((Component)frozen.Enemy).transform.position;
            Plugin.Logger.LogMessage($"Bring Enemies: {count}.");
        }

        // ------------------------------------------------------------------ list: summon

        private static readonly List<string> Summonable = new List<string>();   // object names, in the order the list shows them

        /// <summary>
        /// The game's character blueprints: files in its Resources/GamePlay/Characters folder, which it can load in
        /// any chapter. A fresh copy of one of these can be made anywhere, also in a chapter that never has it.
        /// </summary>
        private static readonly string[] Blueprints =
        {
            "Ai_Bendy", "Ai_Bendy_CH1", "Ai_Bendy_CH2", "BeastBendy_Ai", "Ai_Projectionist", "Ai_ProjectionistScare",
            "Ai_AliceA", "Ai_Tom", "Ai_SammyLawrence", "Ai_Piper", "Ai_PiperSpecial", "Ai_Fisher", "Ai_Striker",
            "Ai_Searcher", "Ai_Searcher_Pool", "Ai_Searcher_Initial", "Ai_Searcher_LostHarbor", "Ai_Searcher_MiniBoss",
            "Ai_Searcher_MiniBoss2", "Ai_Searcher_Boss", "Ai_SwollenSearcher", "Ai_LostOneFighter", "Ai_LostOneFighter_Weapon",
        };
        private const string BlueprintFolder = "GamePlay/Characters/";

        private static string ShownName(string objectName)
        {
            string name = objectName.Replace("(Clone)", "").Replace("Ai_", "").Replace("_Ai", "").Replace("_", " ").Trim();
            return name.Length > 22 ? name.Substring(0, 22) : name;
        }

        /// <summary>
        /// The Summon list: every kind of character the chapter you are in holds, also the ones waiting switched off
        /// for their moment in the story (a chapter can hold two dozen of the same searcher: one line, with a count).
        /// Picking one moves the real one to you.
        /// </summary>
        /// <summary>
        /// Every character in the level, switched on or off. Most are a BaseAiController; Boris and Brute Boris
        /// (chapter 4's boss) are kinds of their own, so they are looked for by name.
        /// </summary>
        private static List<GameObject> Characters()
        {
            var found = new List<GameObject>();
            void Add(Component c)
            {
                if (c == null) return;
                GameObject go = c.gameObject;
                if (go.scene.IsValid()) found.Add(go);   // not in a scene: a blueprint, not a thing in the level
            }
            foreach (var c in Resources.FindObjectsOfTypeAll<BaseAiController>()) Add(c);
            foreach (var c in Resources.FindObjectsOfTypeAll<BruteBorisAi>()) Add(c);
            foreach (var c in Resources.FindObjectsOfTypeAll<BorisAi>()) Add(c);
            return found;
        }

        public static string[] SummonNames()
        {
            Summonable.Clear();
            var counts = new List<int>();
            foreach (GameObject go in Characters())
            {
                int at = Summonable.IndexOf(go.name);
                if (at >= 0) { counts[at]++; continue; }
                if (Summonable.Count == 30) continue;    // a list longer than the screen is no use
                Summonable.Add(go.name);
                counts.Add(1);
            }
            var names = new string[Summonable.Count];
            for (int i = 0; i < names.Length; i++)
                names[i] = ShownName(Summonable[i]) + (counts[i] > 1 ? "  x" + counts[i] : "");
            return names;
        }

        /// <summary>The Spawn New list: every character the game has a blueprint of, the same in every chapter.</summary>
        public static string[] SpawnNames()
        {
            if (Player() == null) return new string[0];
            var names = new string[Blueprints.Length];
            for (int i = 0; i < names.Length; i++) names[i] = ShownName(Blueprints[i]);
            return names;
        }

        public static void SpawnNew(int index)
        {
            if (index < 0 || index >= Blueprints.Length) return;
            var player = Player();
            var view = View();
            if (player == null || view == null) return;
            try { SummonNew(Blueprints[index], player, view); }
            catch (Exception e) { Plugin.Logger.LogWarning($"Spawn New {Blueprints[index]}: {e.Message}"); }
        }

        /// <summary>Three metres in front of the player, at the player's own height.</summary>
        private static Vector3 InFront(PlayerController player, Transform view)
        {
            Vector3 forward = view.forward; forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f) forward = ((Component)player).transform.forward;
            forward.Normalize();
            return ((Component)player).transform.position + forward * 3f;
        }

        /// <summary>Makes a fresh copy of a character from the game's blueprint and stands it in front of you.</summary>
        private static void SummonNew(string blueprint, PlayerController player, Transform view)
        {
            var loaded = Resources.Load(BlueprintFolder + blueprint);
            if (loaded == null) { Plugin.Logger.LogMessage($"Spawn New: the game has no blueprint called {blueprint}."); return; }
            Vector3 spot = InFront(player, view);
            var copy = UnityEngine.Object.Instantiate(loaded, spot, Quaternion.LookRotation(((Component)player).transform.position - spot)).Cast<GameObject>();
            copy.name = blueprint;
            copy.SetActive(true);
            Plugin.Logger.LogMessage($"Spawn New: {blueprint}.");
        }

        /// <summary>
        /// Stands one of the picked kind three metres in front of you: one that is still switched off goes first,
        /// then the one farthest away, so picking again brings another. What it does then is up to its own AI.
        /// </summary>
        public static void Summon(int index)
        {
            if (index < 0 || index >= Summonable.Count) return;
            var player = Player();
            var view = View();
            if (player == null || view == null) return;
            try
            {
                Vector3 me = ((Component)player).transform.position;
                GameObject go = null;
                float best = -1f;
                foreach (GameObject candidate in Characters())
                {
                    if (candidate.name != Summonable[index]) continue;
                    float score = candidate.activeInHierarchy ? Vector3.Distance(me, candidate.transform.position) : float.MaxValue;
                    if (score > best) { best = score; go = candidate; }
                }
                if (go == null) return;                  // went with its level
                for (var t = go.transform; t != null && !go.activeInHierarchy; t = t.parent)
                    if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
                Vector3 forward = view.forward; forward.y = 0f;
                if (forward.sqrMagnitude < 1e-4f) forward = ((Component)player).transform.forward;
                forward.Normalize();
                var body = go.GetComponent<CharacterController>();
                bool wasOn = body != null && body.enabled;
                if (wasOn) body.enabled = false;
                go.transform.position = ((Component)player).transform.position + forward * 3f;
                if (wasOn) body.enabled = true;
                Plugin.Logger.LogMessage($"Summon: {go.name}.");
            }
            catch (Exception e) { Plugin.Logger.LogWarning($"Summon: {e.Message}"); }
        }

        // ------------------------------------------------------------------ buttons: delete what you look at

        private static readonly List<GameObject> Deleted = new List<GameObject>();

        /// <summary>
        /// Switches off the first thing you can see in the middle of your view (up to 50 metres away). It is switched off, not destroyed,
        /// so Undo Delete can bring it back. Beware: big parts of a level can be one single object.
        /// </summary>
        public static void DeleteLookedAt()
        {
            var view = View();
            if (view == null) return;
            // The level is full of things you cannot see that a ray still hits: trigger zones, sound areas, walls
            // only the AI bumps into. Trigger zones are ignored outright; anything else with nothing to draw is
            // passed through, and the ray carries on from just behind it.
            GameObject target = null;
            Vector3 from = view.position, direction = view.forward;
            float left = 50f;
            for (int tries = 0; tries < 8 && left > 0f; tries++)
            {
                if (!Physics.Raycast(from, direction, out RaycastHit hit, left, ~0, QueryTriggerInteraction.Ignore)) break;
                var collider = hit.collider;
                if (collider == null) break;
                if (collider.gameObject.GetComponentInChildren<Renderer>() != null) { target = collider.gameObject; break; }
                float step = hit.distance + 0.05f;
                from += direction * step;
                left -= step;
            }
            if (target == null) { Plugin.Logger.LogMessage("Delete: nothing to see there."); return; }
            var player = Player();
            if (player != null && target.transform.IsChildOf(((Component)player).transform)) return;   // never yourself
            target.SetActive(false);
            Deleted.Add(target);
            Plugin.Logger.LogMessage($"Deleted {target.name}.");
        }

        /// <summary>Brings back the last thing deleted. Click again for the one before.</summary>
        public static void UndoDelete()
        {
            while (Deleted.Count > 0)
            {
                var last = Deleted[Deleted.Count - 1];
                Deleted.RemoveAt(Deleted.Count - 1);
                if (last == null) continue;             // went with its level
                last.SetActive(true);
                Plugin.Logger.LogMessage($"Brought back {last.name}.");
                return;
            }
        }

        // ------------------------------------------------------------------ buttons: doors

        public static void UnlockDoors()
        {
            int count = 0;
            foreach (var door in UnityEngine.Object.FindObjectsOfType<BaseDoorController>())
                try { if (door != null && door.IsLocked) { door.Unlock(); count++; } } catch { }
            foreach (var door in UnityEngine.Object.FindObjectsOfType<DoorController>())
                try { if (door != null && door.IsLocked) { door.Unlock(); count++; } } catch { }
            Plugin.Logger.LogMessage($"Unlock Doors: {count}.");
        }

        public static void OpenDoors()
        {
            int count = 0;
            foreach (var door in UnityEngine.Object.FindObjectsOfType<DoorController>())
                try { if (door != null && !door.IsOpen) { door.Unlock(); door.Open(); count++; } } catch { }
            foreach (var door in UnityEngine.Object.FindObjectsOfType<GenericDoorController>())
                try { if (door != null && !door.IsOpen) { door.Open(); count++; } } catch { }
            foreach (var door in UnityEngine.Object.FindObjectsOfType<BaseDoorController>())
                try { if (door != null && !door.IsOpen) { door.Unlock(); door.ForceOpen(90f); count++; } } catch { }
            Plugin.Logger.LogMessage($"Open Doors: {count}.");
        }

        // ------------------------------------------------------------------ button: skip story step

        /// <summary>
        /// Tells the chapter that its current story step is done, so it starts the next: past a cutscene, a puzzle,
        /// a fetch quest. The step's own ending (a door it would have opened, say) may not happen: that is what
        /// No Clip and Open Doors are for.
        /// </summary>
        public static void SkipStoryStep()
        {
            try
            {
                var game = Game();
                var chapter = game != null ? game.CurrentChapter : null;
                if (chapter == null) return;
                var steps = chapter.m_Controllers;
                int at = chapter.m_CurrentController;
                if (steps == null || at < 0 || at >= steps.Length || steps[at] == null) return;
                Plugin.Logger.LogMessage($"Skip Story Step: {at + 1} of {steps.Length}, {((Component)steps[at]).name}.");
                steps[at].SendOnComplete();
            }
            catch (Exception e) { Plugin.Logger.LogWarning($"Skip Story Step: {e.Message}"); }
        }
    }
}
