using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;

namespace BendyCheats
{
    /// <summary>
    /// The mod's entry point. BepInEx finds this class when the game starts and calls Load() once.
    /// </summary>
    [BepInPlugin(Id, "Bendy Cheats", Version)]
    public sealed class Plugin : BasePlugin
    {
        public const string Id = "andrewcromar.bendycheats";
        public const string Version = "2.0.0";

        internal static ManualLogSource Logger;

        // Saved in BepInEx/config/andrewcromar.bendycheats.cfg, so the cheats survive a restart.
        internal static ConfigEntry<bool> WalkEnabled, RunEnabled, NoClipEnabled, FlyEnabled;
        internal static ConfigEntry<float> WalkSpeed, RunSpeed, NoClipSpeed, FlySpeed;
        internal static ConfigEntry<KeyCode> MenuKey;

        /// <summary>
        /// A file that exists only while the game runs: made at the start, removed when the game quits properly.
        /// If it is already there at the start, the last run crashed. A cheat that is saved as "on" and crashes the
        /// game would then crash it on every start, so after a crash every cheat starts switched off.
        /// </summary>
        internal static readonly string RunningFile = System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "bendycheats.running");

        private void SwitchAllOffAfterCrash()
        {
            try
            {
                if (System.IO.File.Exists(RunningFile))
                {
                    int count = 0;
                    foreach (var entry in Config)
                        if (entry.Value is ConfigEntry<bool> cheat && cheat.Value) { cheat.Value = false; count++; }
                    Log.LogWarning($"The game did not quit properly last time: {count} cheats that were on have been switched off, in case one of them crashed it.");
                }
                System.IO.File.WriteAllText(RunningFile, "");
            }
            catch (Exception e) { Log.LogWarning($"Crash check: {e.Message}"); }
        }

        public override void Load()
        {
            Logger = Log;
            WalkEnabled = Config.Bind("Speed", "WalkEnabled", false, "Use WalkSpeed instead of the game's walking speed.");
            WalkSpeed = Config.Bind("Speed", "WalkSpeed", -1f, "Walking speed, in the game's own units. Below 0 = not set yet: filled in with the game's speed.");
            RunEnabled = Config.Bind("Speed", "RunEnabled", false, "Use RunSpeed instead of the game's running speed.");
            RunSpeed = Config.Bind("Speed", "RunSpeed", -1f, "Running speed, in the game's own units. Below 0 = not set yet: filled in with the game's speed.");
            NoClipEnabled = Config.Bind("NoClip", "Enabled", false, "Fly through walls. Always switched off again when the game starts.");
            NoClipSpeed = Config.Bind("NoClip", "Speed", 8f, "Flying speed, in the game's own units.");
            FlyEnabled = Config.Bind("Fly", "Enabled", false, "Fly, still stopping at walls and floors. Always switched off again when the game starts.");
            FlySpeed = Config.Bind("Fly", "Speed", 8f, "Flying speed, in the game's own units.");
            NoClipEnabled.Value = FlyEnabled.Value = false;   // never load into a chapter already flying
            MovementCheats.Init(Config);
            RenderCheats.Init(Config);
            WorldCheats.Init(Config);
            EspCheats.Init(Config);
            PlayerCheats.Init(Config);
            SoupCheats.Init(Config);
            MenuKey = Config.Bind("Menu", "Key", KeyCode.C, "Keyboard key that opens and closes the cheat menu. In VR it is X on the left controller.");
            SwitchAllOffAfterCrash();   // after every setting above exists

            // Each patch class is applied on its own, so one that fails (after a game update, say) doesn't take the rest down.
            var harmony = new Harmony(Id);
            int ok = 0, failed = 0;
            foreach (var type in typeof(Plugin).Assembly.GetTypes())
            {
                if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                try { harmony.CreateClassProcessor(type).Patch(); ok++; }
                catch (Exception e) { failed++; Log.LogError($"Patch {type.Name} failed: {e}"); }
            }

            AddComponent<CheatRunner>(); // gives the mod a per-frame Update
            Log.LogMessage($"Bendy Cheats {Version} loaded: {ok} patches applied, {failed} failed. Menu key {MenuKey.Value}.");
        }
    }

    /// <summary>BepInEx has no per-frame callback of its own, so this component (on an object that is never destroyed) provides one.</summary>
    public class CheatRunner : MonoBehaviour
    {
        public CheatRunner(IntPtr ptr) : base(ptr) { }

        /// <summary>
        /// For whoever is developing the mod: creating this (empty) file asks the running game to quit by itself,
        /// the same as choosing Quit in its menu. Killing the game from outside while in VR takes SteamVR down with it.
        ///   touch "<game folder>/BepInEx/config/bendycheats.quit"
        /// </summary>
        private static readonly string QuitFile = System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "bendycheats.quit");
        private static float _nextQuitCheck;

        private static void QuitIfAsked()
        {
            if (Time.unscaledTime < _nextQuitCheck) return;
            _nextQuitCheck = Time.unscaledTime + 0.5f;
            if (!System.IO.File.Exists(QuitFile)) return;
            System.IO.File.Delete(QuitFile);
            Plugin.Logger.LogMessage("Asked to quit (bendycheats.quit): quitting.");
            Application.Quit();
        }

        /// <summary>Unity calls this when the game quits the proper way.</summary>
        private void OnApplicationQuit()
        {
            try { System.IO.File.Delete(Plugin.RunningFile); } catch { }
        }

        private void Update()
        {
            try { QuitIfAsked(); } catch (Exception e) { Complain(e); }
            try { TestDriver.Update(); } catch (Exception e) { Complain(e); }
            try { SpeedCheat.Update(); NoClipCheat.Update(); MovementCheats.Update(); PlayerCheats.Update(); WeaponCheats.Update(); WorldCheats.Update(); SoupCheats.Update(); CheatMenu.Update(); }
            catch (Exception e) { Complain(e); }
        }

        private void LateUpdate()
        {
            try { RenderCheats.LateUpdate(); EspCheats.LateUpdate(); CheatMenu.LateUpdate(); }
            catch (Exception e) { Complain(e); }
        }

        private static float _nextComplaint;

        // An error every frame would bury the log; once every few seconds is enough to see it.
        private static void Complain(Exception e)
        {
            if (Time.unscaledTime < _nextComplaint) return;
            _nextComplaint = Time.unscaledTime + 5f;
            Plugin.Logger.LogError($"Cheat menu: {e}");
        }
    }
}
