using System;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace BendyCheats
{
    /// <summary>
    /// The RENDER column: cheats about what you see.
    ///
    /// Each one overrides something the game set, every frame while it is on, and puts the game's own value back
    /// when it goes off. "The game's own value" is whatever was there the last time it wasn't ours: so if a chapter
    /// loads and sets a new one while the cheat is on, that new one is what comes back.
    /// </summary>
    internal static class RenderCheats
    {
        public static ConfigEntry<bool> NoFade, SeeingTool, NoCulling, FullBright, FovEnabled, HideHud, NoFog, NoEffects;
        public static ConfigEntry<float> Brightness, Fov;

        public const float FovMin = 30f, FovMax = 140f, BrightnessMax = 3f;

        public static void Init(ConfigFile config)
        {
            NoFade = config.Bind("Render", "NeverFadeOut", false, "The screen never fades to black or white.");
            SeeingTool = config.Bind("Render", "SeeingTool", false, "Have the seeing tool in every chapter. In the normal game it is held up for you (your weapon is put away meanwhile); in VR it is in your shirt pocket.");
            NoCulling = config.Bind("Render", "NoCulling", false, "Draw everything, also what the game hides because it is behind a wall or far away.");
            FullBright = config.Bind("Render", "FullBright", false, "Light everything evenly, and no fog.");
            Brightness = config.Bind("Render", "Brightness", 1f, "How bright Full Bright is. 1 = plain white light.");
            FovEnabled = config.Bind("Render", "FovEnabled", false, "Use Fov instead of the game's field of view. Not in VR.");
            Fov = config.Bind("Render", "Fov", -1f, "Field of view in degrees. Below 0 = not set yet: filled in with the game's.");
            NoFog = config.Bind("Render", "NoFog", false, "No fog, neither the level's nor the camera's.");
            NoEffects = config.Bind("Render", "NoEffects", false, "A clean picture: no film grain, blur, depth of field, dust or light shafts.");
            HideHud = config.Bind("Render", "HideHud", false, "No crosshair, objectives, subtitles or tutorial pop-ups.");
        }

        /// <summary>Called after the game has done its frame, so ours is the last word.</summary>
        public static void LateUpdate()
        {
            GameManager game;
            try { game = GameManager.Instance; } catch { return; }
            if (game == null) return;

            UpdateFade(game);
            UpdateFullBright();
            UpdateHud(game);

            PlayerController player = null;
            Camera camera = null;
            try { player = game.Player; var gameCamera = game.GameCamera; if (gameCamera != null) camera = gameCamera.Camera; }
            catch { /* not in a chapter yet */ }
            if (player != null) UpdateSeeingTool(player);
            UpdateCulling(camera);
            UpdateFov(camera);
            UpdateCameraEffects(game);
        }

        // ------------------------------------------------------------------ never fade out

        /// <summary>
        /// The game's fades are two full-screen sheets, a black and a white, whose see-through-ness is turned up and
        /// down. The fades still run (things in the game wait for them to finish); the sheets are just kept clear.
        /// </summary>
        private static void UpdateFade(GameManager game)
        {
            if (!NoFade.Value) return;
            Clear(game.m_ScreenBlockerController);
            Clear(game.m_ScreenWhiteBlockerController);
            if (VRBridge.Active) VRBridge.ClearFade();
        }

        private static void Clear(ScreenBlockerController sheet)
        {
            if (sheet == null) return;
            var group = sheet.m_Blocker;
            if (group != null && group.alpha > 0f) group.alpha = 0f;
        }

        // ------------------------------------------------------------------ seeing tool

        private static float _nextToolCheck;
        private static IntPtr _toolPlayer;
        private static bool _toolAllowed, _toolEnabled;   // what this cheat switched on, to switch off again
        private static bool _toolRaised;                  // this cheat has held it up

        /// <summary>
        /// The seeing tool is the glass that shows hidden writing. Normally only chapter 5 lets you have it; this
        /// lets you have it anywhere. In the normal game it is also held up for you (once: asking again every
        /// second restarts the raising and it never finishes). While it is up the game puts your weapon and the
        /// crosshair away, so switching the cheat off lowers it again, which brings them back. In VR the VR mod keeps
        /// the tool in your shirt pocket, so there the cheat only makes it allowed.
        /// </summary>
        private static void UpdateSeeingTool(PlayerController player)
        {
            // A player that was only just made is left alone for a few seconds: calling into it that early can crash the game.
            if (player.Pointer != _toolPlayer)
            {
                _toolPlayer = player.Pointer; _nextToolCheck = Time.unscaledTime + 5f;
                _toolAllowed = _toolEnabled = _toolRaised = false;
            }
            if (Time.unscaledTime < _nextToolCheck) return;
            _nextToolCheck = Time.unscaledTime + 1f;
            try
            {
                if (SeeingTool.Value)
                {
                    if (!player.m_CanHaveSeeingTool) { player.AllowSeeingTool(true); _toolAllowed = true; }
                    if (!player.m_IsSeeingToolEnabled) { player.EnableSeeingTool(true); _toolEnabled = true; }
                    if (!_toolRaised && !VRBridge.Active && !player.isLocked && !player.m_IsPaused)
                    {
                        player.UseSeeingTool(true);
                        _toolRaised = true;
                    }
                }
                else if (_toolAllowed || _toolEnabled || _toolRaised)
                {
                    player.UseSeeingTool(false);      // also when it is only half raised: this is what gives the weapon back
                    if (_toolEnabled) player.EnableSeeingTool(false);
                    if (_toolAllowed) player.AllowSeeingTool(false);
                    _toolAllowed = _toolEnabled = _toolRaised = false;
                }
            }
            catch (Exception e) { Plugin.Logger.LogWarning($"Seeing tool: {e.Message}"); _nextToolCheck = Time.unscaledTime + 10f; }
        }

        // ------------------------------------------------------------------ no culling

        private const float Far = 5000f;
        private static Camera _cullCamera;      // the camera whose settings we changed
        private static bool _hadOcclusion;
        private static float _gameFar;
        private static float _nextCullSearch;

        /// <summary>
        /// Three ways the game skips drawing: occlusion culling (things behind walls), the camera's far distance,
        /// and its own SimpleCull, which switches off lights, particles and decals that are far from you.
        /// (In VR the VR mod's camera already has the first off and looks after the second itself.)
        /// </summary>
        private static void UpdateCulling(Camera camera)
        {
            if (!NoCulling.Value || camera == null || camera != _cullCamera)
            {
                // Off, or the game has a new camera: put the old one back as it was.
                if (_cullCamera != null)
                {
                    _cullCamera.useOcclusionCulling = _hadOcclusion;
                    if (_cullCamera.farClipPlane >= Far * 0.5f) _cullCamera.farClipPlane = _gameFar;
                }
                _cullCamera = null;
                if (!NoCulling.Value || camera == null) return;
                _cullCamera = camera;
                _hadOcclusion = camera.useOcclusionCulling;
                _gameFar = camera.farClipPlane;
                _nextCullSearch = 0f;
            }

            FarAway(camera);

            if (Time.unscaledTime < _nextCullSearch) return;
            _nextCullSearch = Time.unscaledTime + 2f;
            // Every camera, not only the game's: the weapon has its own, and so has the VR mod. (Looked up with
            // FindObjectsOfType: Unity's own list, Camera.allCameras, crashes in this game.)
            foreach (var other in UnityEngine.Object.FindObjectsOfType<Camera>())
                if (other != null && other.useOcclusionCulling) other.useOcclusionCulling = false;
            foreach (var cull in UnityEngine.Object.FindObjectsOfType<SimpleCull>())
            {
                if (cull == null) continue;
                cull.overrideCullingDistance = true;
                cull.cullingDistance = Far;      // stays until the chapter is loaded again
            }
        }

        /// <summary>
        /// The far distance: nothing further from the camera than this is drawn. Pushed right out.
        /// (The VR mod also sets it, from what it finds there, so in VR the number that sticks may be its own
        /// version of ours; only what is not already far is touched.)
        /// </summary>
        private static void FarAway(Camera camera)
        {
            float far = camera.farClipPlane;
            if (far >= Far * 0.5f) return;               // ours, or the VR mod's version of ours
            _gameFar = far;                              // the game set a new one
            camera.farClipPlane = Far;
        }

        // ------------------------------------------------------------------ no fog, no effects

        // The game camera's own switches (the ones its options menu uses), as they were before we touched them.
        private static IntPtr _effectsCamera;
        private static float _effectsReadyAt;
        private static bool _fogOurs, _effectsOurs;
        private static bool _gameCameraFog, _gameLevelFog, _gameGrain, _gameBlur, _gameDof, _gameDust, _gameShafts;

        private static void UpdateCameraEffects(GameManager game)
        {
            // The level's fog is a plain setting: off every frame, since chapter 5 switches it on and off as you walk.
            if (NoFog.Value)
            {
                if (RenderSettings.fog) { _gameLevelFog = true; RenderSettings.fog = false; }
            }
            else if (_gameLevelFog) { _gameLevelFog = false; if (!FullBright.Value) RenderSettings.fog = true; }

            GameCamera rig;
            try { rig = game.GameCamera; } catch { return; }
            if (rig == null) return;
            // A camera that was only just made is left alone for a few seconds: calling into it that early can crash the game.
            if (rig.Pointer != _effectsCamera) { _effectsCamera = rig.Pointer; _effectsReadyAt = Time.unscaledTime + 5f; _fogOurs = _effectsOurs = false; }
            if (Time.unscaledTime < _effectsReadyAt) return;

            // Each of these is set once when the cheat changes, not every frame: they are game functions, not plain numbers.
            try
            {
                if (NoFog.Value != _fogOurs)
                {
                    _fogOurs = NoFog.Value;
                    if (_fogOurs) { _gameCameraFog = rig.Fog; rig.Fog = false; }
                    else rig.Fog = _gameCameraFog;
                }
                if (NoEffects.Value != _effectsOurs)
                {
                    _effectsOurs = NoEffects.Value;
                    if (_effectsOurs)
                    {
                        _gameGrain = rig.Grain; _gameBlur = rig.MotionBlur; _gameDof = rig.DoF; _gameDust = rig.Dust; _gameShafts = rig.VolumetricLighting;
                        rig.Grain = rig.MotionBlur = rig.DoF = rig.Dust = rig.VolumetricLighting = false;
                    }
                    else { rig.Grain = _gameGrain; rig.MotionBlur = _gameBlur; rig.DoF = _gameDof; rig.Dust = _gameDust; rig.VolumetricLighting = _gameShafts; }
                }
            }
            catch (Exception e) { Plugin.Logger.LogWarning($"Camera effects: {e.Message}"); }
        }

        // ------------------------------------------------------------------ full bright

        private static bool _bright;
        private static AmbientMode _gameMode;
        private static Color _gameLight, _ourLight;
        private static bool _gameFog;

        /// <summary>Ambient light is the light that falls on everything from everywhere. Turned up to white, nothing is dark.</summary>
        private static void UpdateFullBright()
        {
            if (!FullBright.Value)
            {
                if (!_bright) return;
                _bright = false;
                RenderSettings.ambientMode = _gameMode;
                RenderSettings.ambientLight = _gameLight;
                RenderSettings.fog = _gameFog;
                return;
            }

            // Not ours (first frame, or the game changed it): remember it as the game's.
            if (!_bright || RenderSettings.ambientLight != _ourLight || RenderSettings.ambientMode != AmbientMode.Flat)
            {
                _gameMode = RenderSettings.ambientMode;
                _gameLight = RenderSettings.ambientLight;
            }
            if (!_bright || RenderSettings.fog) _gameFog = RenderSettings.fog;
            _bright = true;

            float b = Brightness.Value;
            _ourLight = new Color(b, b, b, 1f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = _ourLight;
            RenderSettings.fog = false;
        }

        // ------------------------------------------------------------------ field of view (not in VR: the headset decides)

        private static Camera _fovCamera;
        private static float _gameFov;

        private static void UpdateFov(Camera camera)
        {
            if (camera != null && Fov.Value < 0f) Fov.Value = camera.fieldOfView;
            bool on = FovEnabled.Value && camera != null && !VRBridge.Active && Fov.Value >= FovMin;
            if (!on || camera != _fovCamera)
            {
                if (_fovCamera != null) _fovCamera.fieldOfView = _gameFov;
                _fovCamera = null;
                if (!on) return;
                _fovCamera = camera;
                _gameFov = camera.fieldOfView;
            }
            camera.fieldOfView = Mathf.Min(Fov.Value, 179f);   // a typed number may pass the slider's end; 180 and up is no picture at all
        }

        // ------------------------------------------------------------------ hide HUD

        private static bool _hudHidden;
        private static float _nextHudPass;

        /// <summary>
        /// Every picture and text of the HUD is told not to draw ("cull"). The HUD itself keeps running, so the game
        /// never waits for an objective that was never shown. New texts appear all the time, hence the repeat.
        /// </summary>
        private static void UpdateHud(GameManager game)
        {
            bool hide = HideHud.Value;
            if (!hide && !_hudHidden) return;
            if (hide && Time.unscaledTime < _nextHudPass) return;
            _nextHudPass = Time.unscaledTime + 0.2f;
            _hudHidden = hide;
            SetCull(game.m_MainCrosshairController, hide);
            SetCull(game.m_ObjectiveController, hide);
            SetCull(game.m_MainSubtitlesController, hide);
            SetCull(game.m_TutorialPopupController, hide);
        }

        private static void SetCull(Component part, bool cull)
        {
            if (part == null) return;
            foreach (var graphic in part.GetComponentsInChildren<Graphic>(true))
                if (graphic != null) graphic.canvasRenderer.cull = cull;
        }
    }

    /// <summary>
    /// The VR mod switches the game camera's occlusion culling on and off itself, every frame, after us. With
    /// No Culling on, anybody's attempt to switch it on (the VR mod's, through this same C# property) is turned into "off".
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(Camera), nameof(Camera.useOcclusionCulling), HarmonyLib.MethodType.Setter)]
    internal static class KeepCullingOffPatch
    {
        private static void Prefix(ref bool value)
        {
            if (RenderCheats.NoCulling.Value) value = false;
        }
    }
}
