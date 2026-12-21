using System;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace BendyCheats
{
    /// <summary>
    /// More of the MOVEMENT column: jumping, ink, and teleporting. (Speed is in SpeedCheat, flying in NoClipCheat.)
    ///
    /// What these lean on in the game's PlayerController:
    ///  - m_JumpSpeed is how hard a jump pushes up. m_MoveDir is the player's current velocity; its y is up.
    ///  - m_InkWalkSpeed and m_InkRunSpeed are the speeds the game switches you to while you stand in ink.
    /// </summary>
    internal static class MovementCheats
    {
        public const float JumpMax = 50f;

        public static ConfigEntry<bool> JumpEnabled, InfiniteJump, NoInkSlow;
        public static ConfigEntry<float> JumpPower;

        private static IntPtr _player;          // the player the notes below are about (a new one each chapter)
        private static float _realJump = -1f;   // the game's own jump power, while ours is in its place

        // The saved spot.
        private static bool _hasSpot;
        private static Vector3 _spot;
        private static Quaternion _spotFacing;

        public static void Init(ConfigFile config)
        {
            JumpEnabled = config.Bind("Movement", "JumpPowerEnabled", false, "Use JumpPower instead of the game's jump.");
            JumpPower = config.Bind("Movement", "JumpPower", -1f, "How hard a jump pushes up, in the game's own units. Below 0 = not set yet: filled in with the game's.");
            InfiniteJump = config.Bind("Movement", "InfiniteJump", false, "Jump again in mid-air, as often as you like.");
            NoInkSlow = config.Bind("Movement", "NoSlowInInk", false, "Ink doesn't slow you down.");
        }

        private static PlayerController Player()
        {
            try { var game = GameManager.Instance; return game != null ? game.Player : null; }
            catch { return null; }                      // not in a chapter yet
        }

        public static void Update()
        {
            var player = Player();
            if (player == null) return;
            if (player.Pointer != _player) { _player = player.Pointer; _realJump = -1f; _realInkWalk = _realInkRun = -1f; _hasSpot = false; }

            // Jump power: ours while the cheat is on, the game's own back when it goes off.
            if (JumpPower.Value < 0f) JumpPower.Value = player.m_JumpSpeed;
            if (JumpEnabled.Value)
            {
                if (_realJump < 0f) _realJump = player.m_JumpSpeed;
                player.m_JumpSpeed = JumpPower.Value;
            }
            else if (_realJump >= 0f) { player.m_JumpSpeed = _realJump; _realJump = -1f; }

            UpdateInfiniteJump(player);

            UpdateInk(player);
        }

        // The game's own in-ink speeds, while ours are in their place; below 0 = not replaced.
        private static float _realInkWalk = -1f, _realInkRun = -1f;

        /// <summary>
        /// The player carries two extra speeds, for walking and running in ink, and the game switches to them as you
        /// step in. With the cheat on those two are simply kept equal to the normal speeds, so the switch changes nothing.
        /// (Only numbers are written here. Calling the game's SetInkSpeed, on a player that had only just been made, crashed the game.)
        /// </summary>
        private static void UpdateInk(PlayerController player)
        {
            if (!NoInkSlow.Value)
            {
                if (_realInkWalk < 0f) return;
                player.m_InkWalkSpeed = _realInkWalk;
                player.m_InkRunSpeed = _realInkRun;
                _realInkWalk = _realInkRun = -1f;
                return;
            }

            if (_realInkWalk < 0f)
            {
                _realInkWalk = player.m_InkWalkSpeed;
                _realInkRun = player.m_InkRunSpeed;
            }
            // Already slowed (you are standing in ink right now): back to normal at once.
            if (Mathf.Approximately(player.m_MoveSpeed, _realInkWalk)) player.m_MoveSpeed = player.m_OriginWalkSpeed;
            if (Mathf.Approximately(player.m_RunSpeed, _realInkRun)) player.m_RunSpeed = player.m_OriginRunSpeed;
            player.m_InkWalkSpeed = player.m_OriginWalkSpeed;
            player.m_InkRunSpeed = player.m_OriginRunSpeed;
        }

        private static float _airJump;          // upward speed left in a jump made in the air, metres a second; 0 = none
        private const float AirJumpSpeed = 7f;  // what an ordinary jump (the game's 0.27) is worth
        private const float AirJumpSlowing = 16f;

        /// <summary>
        /// Infinite jump: the game only jumps off the ground, and keeps the falling speed in numbers of its own that
        /// it overwrites every frame, so handing it an upward speed does nothing. A jump pressed in the air is
        /// therefore done here: the player is pushed up, a little less each frame, while the game's own falling
        /// speed is held at nothing. When the push is spent the game's fall starts again from a standstill.
        /// Jump Power scales it like an ordinary jump.
        /// </summary>
        private static void UpdateInfiniteJump(PlayerController player)
        {
            var body = player.m_CharacterController;
            if (!InfiniteJump.Value || NoClipCheat.Flying || player.m_IsPaused || body == null || !body.enabled) { _airJump = 0f; return; }

            if (!CheatMenu.Typing && !CheatMenu.Open && JumpPressed() && !body.isGrounded)
                _airJump = AirJumpSpeed * Mathf.Clamp(player.m_JumpSpeed / 0.27f, 0.2f, 20f);

            if (_airJump <= 0f) return;
            var falling = player.m_MoveDir;
            if (falling.y < 0f) { falling.y = 0f; player.m_MoveDir = falling; }
            player.m_GravityPower = 0f;
            var hit = body.Move(Vector3.up * (_airJump * Time.deltaTime));
            _airJump -= AirJumpSlowing * Time.deltaTime;
            if ((hit & CollisionFlags.Above) != 0) _airJump = 0f;      // head against the ceiling
        }

        private static bool JumpPressed() => VRBridge.Active ? VRBridge.JumpDown : Input.GetKeyDown(KeyCode.Space);

        // ------------------------------------------------------------------ teleport (two buttons)

        public static void SaveSpot()
        {
            var player = Player();
            if (player == null) return;
            var t = ((Component)player).transform;
            _spot = t.position;
            _spotFacing = t.rotation;
            _hasSpot = true;
            Plugin.Logger.LogMessage($"Spot saved at {_spot}.");
        }

        /// <summary>Back to the saved spot. The spot is forgotten when a chapter loads: it would be somewhere in the old level.</summary>
        public static void GoToSpot()
        {
            var player = Player();
            if (player == null || !_hasSpot) return;
            MoveTo(player, _spot);
            ((Component)player).transform.rotation = _spotFacing;
            player.m_MoveDir = Vector3.zero;   // arrive standing still, not still falling
        }

        // ------------------------------------------------------------------ teleport to a save station (a list)

        private static readonly System.Collections.Generic.List<Vector3> Stations = new System.Collections.Generic.List<Vector3>();

        /// <summary>The chapter's save stations (the punch clocks), nearest first.</summary>
        public static string[] StationNames()
        {
            Stations.Clear();
            var player = Player();
            if (player == null) return new string[0];
            Vector3 me = ((Component)player).transform.position;
            foreach (var station in UnityEngine.Object.FindObjectsOfType<SaveStation>())
            {
                if (station == null) continue;
                var t = ((Component)station).transform;
                Stations.Add(StandingSpot(t, player));
            }
            Stations.Sort((a, b) => Vector3.Distance(me, a).CompareTo(Vector3.Distance(me, b)));
            var names = new string[Mathf.Min(Stations.Count, 12)];
            for (int i = 0; i < names.Length; i++)
                names[i] = "Station " + (i + 1) + "  (" + Mathf.RoundToInt(Vector3.Distance(me, Stations[i])) + " away)";
            return names;
        }

        /// <summary>
        /// Somewhere to stand next to a thing: a step away from it, with a floor underneath and nothing solid in
        /// between. A station hangs on a wall and which way it "faces" varies, so every side is tried; a spot behind
        /// the wall has no clear line back to the station, and a spot with no floor would drop you out of the level.
        /// </summary>
        private static Vector3 StandingSpot(Transform thing, PlayerController player)
        {
            // How high the player's own position is above the floor they stand on.
            float height = 1f;
            Vector3 me = ((Component)player).transform.position;
            if (Physics.Raycast(me + Vector3.up * 0.1f, Vector3.down, out RaycastHit under, 3f, ~0, QueryTriggerInteraction.Ignore))
                height = under.distance - 0.1f;

            Vector3 centre = thing.position;
            Vector3[] sides = { thing.forward, -thing.forward, thing.right, -thing.right, thing.up, -thing.up };
            foreach (float away in new[] { 1.5f, 1f, 2.5f })
                foreach (Vector3 side in sides)
                {
                    Vector3 flat = new Vector3(side.x, 0f, side.z);
                    if (flat.sqrMagnitude < 0.25f) continue;      // points up or down: not a side
                    flat.Normalize();
                    if (Physics.Raycast(centre + flat * 0.3f, flat, away - 0.3f + 0.4f, ~0, QueryTriggerInteraction.Ignore)) continue;   // a wall in the way
                    Vector3 spot = centre + flat * away;
                    if (!Physics.Raycast(spot, Vector3.down, out RaycastHit floor, 4f, ~0, QueryTriggerInteraction.Ignore)) continue;   // no floor
                    return floor.point + Vector3.up * (height + 0.05f);
                }
            return centre;
        }

        public static void GoToStation(int index)
        {
            var player = Player();
            if (player == null || index < 0 || index >= Stations.Count) return;
            MoveTo(player, Stations[index]);
            player.m_MoveDir = Vector3.zero;
        }

        /// <summary>Puts the player somewhere. The body is switched off for the move, or it would refuse to pass through what is in between.</summary>
        public static void MoveTo(PlayerController player, Vector3 position)
        {
            var body = player.m_CharacterController;
            bool wasOn = body != null && body.enabled;
            if (wasOn) body.enabled = false;
            ((Component)player).transform.position = position;
            if (wasOn) body.enabled = true;
        }
    }
}
