using System;
using System.Collections.Generic;
using Ai;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace BendyCheats
{
    /// <summary>
    /// The PLAYER column: cheats about staying alive and hitting hard.
    ///
    /// How the game does damage, as far as these cheats need to know:
    ///  - An enemy's hit calls GameManager.ShowHurtBorder (the dark edges on the screen). Enough of those in a row and
    ///    the game calls PlayerController.Die. Some things call Die directly (Bendy catching you, pits).
    ///  - Long drops have trigger zones watched by a FallDamangeController (the game's own spelling).
    ///  - Your weapon carries a WeaponInfo with its Damage; every enemy is a BaseAiController with a health count.
    ///  - A gun (GunWeapon) counts its bullets in m_ClipCount and its reloads in m_ReloadCount.
    /// </summary>
    internal static class PlayerCheats
    {
        public static ConfigEntry<bool> Invincible, NoFallDamage, OneHitKill, Ignored, InfiniteAmmo;

        private const int HugeDamage = 9999;

        // What we changed, so it can be put back: each weapon's own damage, and the enemies we made passive.
        private static readonly Dictionary<IntPtr, int> RealDamage = new Dictionary<IntPtr, int>();
        private static readonly List<BaseAiController> MadePassive = new List<BaseAiController>();
        private static readonly List<BaseWeapon> Weapons = new List<BaseWeapon>();
        private static float _nextEnemySearch;

        public static void Init(ConfigFile config)
        {
            Invincible = config.Bind("Player", "Invincible", false, "Nothing hurts or kills you.");
            NoFallDamage = config.Bind("Player", "NoFallDamage", false, "Long drops don't hurt.");
            OneHitKill = config.Bind("Player", "OneHitKill", false, "Your weapons kill in one hit.");
            Ignored = config.Bind("Player", "EnemiesIgnoreYou", false, "Enemies don't come after you.");
            InfiniteAmmo = config.Bind("Player", "InfiniteAmmo", false, "Guns never run out.");
        }

        public static void Update()
        {
            PlayerController player;
            try { var game = GameManager.Instance; player = game != null ? game.Player : null; }
            catch { return; }                           // not in a chapter yet
            if (player == null) return;

            FindWeapons(player);
            foreach (var weapon in Weapons)
            {
                SetDamage(weapon);
                if (InfiniteAmmo.Value) Refill(weapon);
            }
            UpdateEnemies();
        }

        /// <summary>Full health, now.</summary>
        public static void Heal()
        {
            try { var game = GameManager.Instance; if (game != null) game.Heal(); }
            catch (Exception e) { Plugin.Logger.LogWarning($"Heal: {e.Message}"); }
        }

        // ------------------------------------------------------------------ weapons

        /// <summary>The weapons the player has: the one in hand and the one put away. (The VR mod moves the one in hand onto the hand, so they are asked for by name, not searched for under the player.)</summary>
        private static void FindWeapons(PlayerController player)
        {
            Weapons.Clear();
            foreach (var holder in new[] { player.WeaponGameObject, player.InactiveWeapon })
            {
                if (holder == null) continue;
                foreach (var weapon in holder.GetComponentsInChildren<BaseWeapon>(true))
                    if (weapon != null) Weapons.Add(weapon);
            }
        }

        private static void SetDamage(BaseWeapon weapon)
        {
            var info = weapon.m_WeaponInfo;
            if (info == null) return;
            bool changed = RealDamage.TryGetValue(weapon.Pointer, out int real);
            if (OneHitKill.Value)
            {
                if (!changed) RealDamage[weapon.Pointer] = info.Damage;
                info.Damage = HugeDamage;
            }
            else if (changed)
            {
                info.Damage = real;
                RealDamage.Remove(weapon.Pointer);
            }
        }

        private static void Refill(BaseWeapon weapon)
        {
            var gun = weapon.TryCast<GunWeapon>();       // null if it is not a gun
            if (gun == null) return;
            gun.m_ClipCount = gun.m_ClipMax;
            gun.m_ReloadCount = gun.m_ReloadMax;
        }

        // ------------------------------------------------------------------ enemies

        /// <summary>
        /// "Passive" is the game's own switch for an enemy that leaves you alone. Twice a second every enemy in the
        /// level that isn't passive already is made so; when the cheat goes off, exactly those are switched back.
        /// </summary>
        private static void UpdateEnemies()
        {
            if (!Ignored.Value)
            {
                if (MadePassive.Count == 0) return;
                foreach (var enemy in MadePassive)
                    try { if (enemy != null) enemy.SetPassive(false); } catch { /* gone with its level */ }
                MadePassive.Clear();
                return;
            }

            if (Time.unscaledTime < _nextEnemySearch) return;
            _nextEnemySearch = Time.unscaledTime + 0.5f;
            MadePassive.RemoveAll(enemy => enemy == null);
            foreach (var enemy in UnityEngine.Object.FindObjectsOfType<BaseAiController>())
            {
                if (enemy == null || enemy.m_PassiveAi) continue;
                enemy.SetPassive(true);
                MadePassive.Add(enemy);
            }
        }
    }

    // Harmony patches: each stands in front of one of the game's methods. Returning false from Prefix skips that method.

    [HarmonyPatch(typeof(GameManager), nameof(GameManager.ShowHurtBorder))]
    internal static class NoHurtPatch { private static bool Prefix() => !PlayerCheats.Invincible.Value; }

    [HarmonyPatch(typeof(PlayerController), nameof(PlayerController.Die))]
    internal static class NoDeathPatch { private static bool Prefix() => !PlayerCheats.Invincible.Value; }

    [HarmonyPatch(typeof(FallDamangeController), nameof(FallDamangeController.HandleFallCheckerOnEnter))]
    internal static class NoFallCheckPatch { private static bool Prefix() => !PlayerCheats.NoFallDamage.Value; }

    [HarmonyPatch(typeof(FallDamangeController), nameof(FallDamangeController.HandleFallTriggerOnEnter))]
    internal static class NoFallHurtPatch { private static bool Prefix() => !PlayerCheats.NoFallDamage.Value; }
}
