using System;
using HarmonyLib;
using UnityEngine;

namespace BendyCheats
{
    /// <summary>
    /// Fly, and No Clip (fly through walls and floors). Same controls; the one difference is the body.
    ///
    /// The player's body is a Unity CharacterController, the thing that stops at walls and stands on floors. While
    /// either cheat is on, the game's own walking and falling is skipped (the patch at the bottom) and this moves
    /// the player itself, every frame, to where the keys or the stick say. Fly asks the body to make the move, so
    /// walls still stop you. No Clip switches the body off and moves the player straight there.
    ///
    /// Normal game: W A S D move the way the camera faces, kept level. Space goes up, Left Shift goes down.
    /// VR:          the left stick moves the way your head faces. Left trigger goes up, left grip goes down.
    ///
    /// Things that follow from the body being off in No Clip: the game's trigger zones don't notice you (story events
    /// wait until it is off). Either cheat switched off in mid-air: you fall from there.
    /// </summary>
    internal static class NoClipCheat
    {
        public const float MaxSpeed = 50f;

        private static IntPtr _player;     // the player whose body we switched off (a new one each chapter)
        private static bool _bodyOff;

        /// <summary>Either cheat is on and there is a player to fly: the game's own walking must stand aside.</summary>
        public static bool Flying { get; private set; }

        public static void Update()
        {
            Flying = false;
            PlayerController player;
            try { var game = GameManager.Instance; player = game != null ? game.Player : null; }
            catch { return; }                           // not in a chapter yet
            if (player == null) return;

            if (player.Pointer != _player) { _player = player.Pointer; _bodyOff = false; }
            var body = player.m_CharacterController;

            bool noClip = Plugin.NoClipEnabled.Value;
            if (!noClip && _bodyOff)
            {
                // No Clip just switched off: give the body back.
                if (body != null) body.enabled = true;
                _bodyOff = false;
            }
            if (!noClip && !Plugin.FlyEnabled.Value) return;   // neither: the game moves the player as usual

            Flying = true;
            // Every frame, not once: the VR mod switches the body back on in places.
            if (noClip && body != null && body.enabled) { body.enabled = false; _bodyOff = true; }
            player.m_MoveDir = Vector3.zero;            // no fall speed builds up while flying

            if (player.m_IsPaused || CheatMenu.Typing) return;

            // Which way is "forward", and what the controls say: x right, y up, z forward, each from -1 to 1.
            Transform view;
            Vector3 input;
            if (VRBridge.Active)
            {
                view = VRBridge.Head;
                Vector2 stick = VRBridge.MoveStick;
                input = new Vector3(stick.x, (VRBridge.LeftTrigger ? 1f : 0f) - (VRBridge.LeftGrip ? 1f : 0f), stick.y);
            }
            else
            {
                view = player.m_CameraContainer != null ? player.m_CameraContainer : ((Component)player).transform;
                input = new Vector3(
                    (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f),
                    (Input.GetKey(KeyCode.Space) ? 1f : 0f) - (Input.GetKey(KeyCode.LeftShift) ? 1f : 0f),
                    (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f));
            }
            if (input.sqrMagnitude < 0.0001f) return;

            // Forward and right along the ground, whatever the tilt of the view; up is always straight up.
            Vector3 forward = view.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f) return;   // looking straight up or down: no telling which way is forward
            forward.Normalize();
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);

            Vector3 direction = Vector3.ClampMagnitude(right * input.x + Vector3.up * input.y + forward * input.z, 1f);
            if (noClip) ((Component)player).transform.position += direction * (Plugin.NoClipSpeed.Value * Time.deltaTime);
            else if (body != null && body.enabled) body.Move(direction * (Plugin.FlySpeed.Value * Time.deltaTime));   // the body stops at walls
        }
    }

    /// <summary>PlayerController.Move is the game's own walking and falling, run every physics step. Not while flying.</summary>
    [HarmonyPatch(typeof(PlayerController), nameof(PlayerController.Move))]
    internal static class NoClipMovePatch
    {
        private static bool Prefix() => !NoClipCheat.Flying;   // false = skip the game's method
    }
}
