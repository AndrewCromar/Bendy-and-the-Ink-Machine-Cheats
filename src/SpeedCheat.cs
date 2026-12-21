using System;
using UnityEngine;

namespace BendyCheats
{
    /// <summary>
    /// Walk and run speed, as the game's own numbers.
    ///
    /// The player (PlayerController) keeps its current walking speed in m_MoveSpeed and running speed in m_RunSpeed,
    /// and what they normally are in m_OriginWalkSpeed and m_OriginRunSpeed (the game uses those to put the speed back
    /// after ink has slowed you). While a cheat is ticked, its value is written over the current speed every frame;
    /// when it is unticked, the normal value is put back.
    /// </summary>
    internal static class SpeedCheat
    {
        public const float WalkMax = 50f, RunMax = 80f;   // the sliders go from 0 to these

        private static IntPtr _player;                  // the player the flags below belong to (a new one each chapter)
        private static bool _walkApplied, _runApplied;

        public static void Update()
        {
            PlayerController player;
            try { var game = GameManager.Instance; player = game != null ? game.Player : null; }
            catch { return; }                           // not in a chapter yet
            if (player == null) return;

            if (player.Pointer != _player) { _player = player.Pointer; _walkApplied = _runApplied = false; }

            // First time in a chapter: the menu starts from the game's real speeds.
            if (Plugin.WalkSpeed.Value < 0f) Plugin.WalkSpeed.Value = Positive(player.m_OriginWalkSpeed, player.m_MoveSpeed);
            if (Plugin.RunSpeed.Value < 0f) Plugin.RunSpeed.Value = Positive(player.m_OriginRunSpeed, player.m_RunSpeed);

            if (Plugin.WalkEnabled.Value && Plugin.WalkSpeed.Value >= 0f) { player.m_MoveSpeed = Plugin.WalkSpeed.Value; _walkApplied = true; }
            else if (_walkApplied) { player.m_MoveSpeed = Positive(player.m_OriginWalkSpeed, player.m_MoveSpeed); _walkApplied = false; }

            if (Plugin.RunEnabled.Value && Plugin.RunSpeed.Value >= 0f) { player.m_RunSpeed = Plugin.RunSpeed.Value; _runApplied = true; }
            else if (_runApplied) { player.m_RunSpeed = Positive(player.m_OriginRunSpeed, player.m_RunSpeed); _runApplied = false; }
        }

        private static float Positive(float preferred, float otherwise) => preferred > 0f ? preferred : otherwise;
    }
}
