using System;
using System.Collections.Generic;
using UnityEngine;

namespace BendyCheats
{
    /// <summary>
    /// Give Weapon: a list of every kind of weapon the chapter you are in knows (the axe, the pipe, the tommy gun...);
    /// click one and it is in your hand. Drop Weapon empties your hands.
    ///
    /// The game has no "give" of its own, and running a weapon's "picked up" code by hand does not put it in your
    /// hand: the story script that owns the weapon does that. So this does what the game does when it loads a save
    /// in which you carry a weapon: it makes a copy of the weapon inside the player's hand and tells the player to
    /// equip it. The weapon lying in the level is left where it is.
    ///
    /// A copy is made from a blueprint when the chapter has one loaded, otherwise from the weapon lying in the
    /// level. A weapon the chapter knows nothing about is not in memory at all, so it cannot be on the list.
    /// </summary>
    internal static class WeaponCheats
    {
        private static readonly List<BaseWeapon> Found = new List<BaseWeapon>();   // in the order the list shows them

        private static GameObject _made;        // the copy this cheat put in the hand, if any
        private static GameObject _pending;     // a copy made a moment ago, waiting to be equipped
        private static int _pendingFrames;

        private static PlayerController Player()
        {
            try { var game = GameManager.Instance; return game != null ? game.Player : null; }
            catch { return null; }
        }

        /// <summary>
        /// The game's weapon blueprints: files in its Resources/GamePlay/Weapons folder, which it can load in any
        /// chapter (chapter 3's weapon station does just that). So these are on the list everywhere.
        /// </summary>
        private static readonly string[] Blueprints = { "Weapon_Axe", "Weapon_Gent", "Weapon_TommyGun", "Weapon_Plunger", "Weapon_Wrench", "Weapon_InkTool" };
        private const string BlueprintFolder = "GamePlay/Weapons/";

        private static readonly List<string> FoundNames = new List<string>();      // object names, in the order the list shows them

        private static string ShownName(string objectName)
        {
            string name = objectName.Replace("(Clone)", "").Replace("Weapon_", "").Replace("_", " ").Trim();
            return name.Length > 22 ? name.Substring(0, 22) : name;
        }

        /// <summary>
        /// The names for the list: the game's blueprints first, the same in every chapter, then any other kind of
        /// weapon that lies in the chapter you are in (chapter 4's bacon soup, say).
        /// </summary>
        public static string[] Names()
        {
            Found.Clear();
            FoundNames.Clear();
            var names = new List<string>();
            var player = Player();
            if (player == null) return names.ToArray();
            var mine = ((Component)player).transform;

            foreach (string blueprint in Blueprints) { names.Add(ShownName(blueprint)); FoundNames.Add(blueprint); Found.Add(null); }

            // FindObjectsOfTypeAll also returns switched-off objects and blueprints (those are in no scene).
            foreach (var weapon in Resources.FindObjectsOfTypeAll<BaseWeapon>())
            {
                if (weapon == null) continue;
                var go = ((Component)weapon).gameObject;
                if (go.transform.IsChildOf(mine)) continue;       // the one in your hand
                string name = ShownName(go.name);
                if (names.Contains(name)) continue;
                names.Add(name); FoundNames.Add(go.name); Found.Add(weapon);
            }
            return names.ToArray();
        }

        public static void Give(int index)
        {
            if (index < 0 || index >= Found.Count) return;
            var player = Player();
            if (player == null) return;
            try
            {
                // A blueprint is loaded from the game's files now; anything else is copied from the one in the level.
                GameObject source = Found[index] != null ? ((Component)Found[index]).gameObject : null;
                if (source == null && index < Blueprints.Length)
                {
                    var loaded = Resources.Load(BlueprintFolder + FoundNames[index]);
                    if (loaded != null) source = loaded.Cast<GameObject>();
                }
                if (source == null) { Plugin.Logger.LogMessage($"Give Weapon: {FoundNames[index]} is not there any more."); return; }

                Transform hand = player.m_WeaponParent;
                if (hand == null) { Plugin.Logger.LogMessage("Give Weapon: the player has no hand to put it in here."); return; }
                PutAway(player);
                var copy = UnityEngine.Object.Instantiate(source, hand).Cast<GameObject>();
                copy.name = source.name.Replace("(Clone)", "");
                copy.transform.localPosition = Vector3.zero;
                copy.transform.localRotation = Quaternion.identity;
                copy.SetActive(true);
                // The copy sets itself up over the next frame or two; it is equipped after that, in Update.
                _made = _pending = copy;
                _pendingFrames = 3;
                Plugin.Logger.LogMessage($"Give Weapon: {copy.name}.");
            }
            catch (Exception e) { Plugin.Logger.LogWarning($"Give Weapon: {e.Message}"); }
        }

        /// <summary>Puts a copy of this weapon in the hand, as Give does. For other cheats.</summary>
        public static void GiveCopyOf(GameObject source, string name)
        {
            var player = Player();
            if (player == null || source == null || _pending != null) return;
            try
            {
                Transform hand = player.m_WeaponParent;
                if (hand == null) return;
                PutAway(player);
                var copy = UnityEngine.Object.Instantiate(source, hand).Cast<GameObject>();
                copy.name = name;
                copy.transform.localPosition = Vector3.zero;
                copy.transform.localRotation = Quaternion.identity;
                copy.SetActive(true);
                _made = _pending = copy;
                _pendingFrames = 3;
            }
            catch (Exception e) { Plugin.Logger.LogWarning($"Give Weapon: {e.Message}"); }
        }

        public static void Update()
        {
            if (_pending == null || --_pendingFrames > 0) return;
            GameObject copy = _pending;
            _pending = null;
            var player = Player();
            if (player == null) return;
            try
            {
                var weapon = copy.GetComponent<BaseWeapon>();
                if (weapon.m_Interaction != null) weapon.KillInteraction();   // it is not something to pick up any more
                player.WeaponGameObject = copy;
                player.EquipWeapon();
                if (!weapon.m_IsEquipped) weapon.Equip();
            }
            catch (Exception e) { Plugin.Logger.LogWarning($"Give Weapon: {e.Message}"); }
        }

        /// <summary>Empties the hand: the game's own weapon is unequipped and hidden, a copy this cheat made is removed.</summary>
        private static void PutAway(PlayerController player)
        {
            _pending = null;
            GameObject held = player.WeaponGameObject;
            if (held == null) return;
            try { player.UnEquipWeapon(); } catch { }
            if (_made != null && held.Pointer == _made.Pointer)
            {
                player.WeaponGameObject = null;
                UnityEngine.Object.Destroy(held);
                _made = null;
            }
            else held.SetActive(false);
        }

        /// <summary>Empty hands again.</summary>
        public static void Drop()
        {
            try { var player = Player(); if (player != null) PutAway(player); }
            catch (Exception e) { Plugin.Logger.LogWarning($"Drop Weapon: {e.Message}"); }
        }
    }
}
