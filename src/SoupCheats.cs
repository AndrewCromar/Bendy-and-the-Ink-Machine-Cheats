using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace BendyCheats
{
    /// <summary>
    /// Soup Cannon: unlimited throwing soup. While it is on you hold the game's own throwable soup can (the one
    /// from chapter 4), and holding attack (the left mouse button, or the trigger of your main hand in VR) throws
    /// can after can, as many a second as the number says. The can in your hand is never used up.
    ///
    /// Every can thrown is a copy of the very can the game throws, set up and thrown by the game's own code, so it
    /// flies, lands and bursts as the game's does. The game's own single throw is switched off meanwhile: it would
    /// empty the hand.
    ///
    /// The soup can is a chapter 4 thing. The first time one is seen a copy is put aside for the rest of the
    /// session, so after a visit to chapter 4 the cannon works in every chapter.
    ///
    /// Every can costs the physics engine a little, so only the newest MaxCans exist; older ones disappear.
    /// </summary>
    internal static class SoupCheats
    {
        public static ConfigEntry<bool> Cannon;
        public static ConfigEntry<float> Rate;
        public const float RateMax = 60f;
        private const int MaxCans = 1500;
        private const string Blueprint = "GamePlay/Weapons/Weapon_BaconSoup";

        private static GameObject _shelf;                   // switched off, kept for the session: holds the pattern
        private static GameObject _patternWeapon;           // the soup as a weapon in the hand
        private static GameObject _patternCan;              // the soup as a thrown can
        // Each can thrown, with the pieces it bursts into: those leave the can when it bursts, so they are kept here
        // to be removed with it.
        private static readonly Queue<GameObject[]> Cans = new Queue<GameObject[]>();
        private static float _owed;                         // cans not yet thrown, a fraction carried from frame to frame
        private static float _nextSearch, _nextGive;

        public static void Init(ConfigFile config)
        {
            Cannon = config.Bind("World", "SoupCannon", false, "Unlimited throwing soup: hold attack (left mouse, or the main hand's trigger in VR) to throw soup cans without end. Always switched off again when the game starts.");
            Rate = config.Bind("World", "SoupCannonRate", 15f, "Cans a second while attack is held.");
            Cannon.Value = false;
        }

        public static void Update()
        {
            if (!Cannon.Value) { _owed = 0f; return; }
            GameManager game;
            try { game = GameManager.Instance; } catch { return; }
            if (game == null || game.Player == null || game.isPaused) { _owed = 0f; return; }
            if (_patternCan == null && !FindPattern()) return;
            PlayerController player = game.Player;

            try
            {
                Vector3 from, direction;
                bool held;
                if (VRBridge.Active)
                {
                    if (!VRBridge.Pointer(out from, out direction, out _, out held)) held = false;
                }
                else
                {
                    ThrowWeapon inHand = KeepInHand(player);
                    Camera camera = game.GameCamera != null ? game.GameCamera.Camera : null;
                    if (camera == null) return;
                    direction = camera.transform.forward;
                    from = inHand != null && inHand.m_HeldPosition != null
                        ? inHand.m_HeldPosition.position + direction * 0.25f
                        : camera.transform.position + direction * 0.7f - camera.transform.up * 0.15f;
                    held = Input.GetMouseButton(0);
                }
                if (!held || CheatMenu.Open) { _owed = Mathf.Min(_owed, 1f); return; }

                if (_owed < 1f && WasJustPressed()) _owed = 1f;      // a single click always throws one
                _owed += Mathf.Clamp(Rate.Value, 0f, 500f) * Time.deltaTime;
                int count = Mathf.Min((int)_owed, 25);              // never more than this in one frame, whatever was typed
                _owed -= (int)_owed;
                for (int i = 0; i < count; i++) Throw(from, direction, count > 1);
            }
            catch (Exception e) { Plugin.Logger.LogWarning($"Soup Cannon: {e.Message}"); }
        }

        private static bool WasJustPressed()
        {
            if (!VRBridge.Active) return Input.GetMouseButtonDown(0);
            return VRBridge.Pointer(out _, out _, out bool clicked, out _) && clicked;
        }

        /// <summary>Flat screen only: sees to it that a soup can is in the hand, and returns it.</summary>
        private static ThrowWeapon KeepInHand(PlayerController player)
        {
            GameObject held = player.WeaponGameObject;
            ThrowWeapon soup = held != null && held.activeInHierarchy ? held.GetComponent<ThrowWeapon>() : null;
            if (soup != null) return soup;
            if (Time.unscaledTime >= _nextGive)                     // not every frame: a new weapon takes a few frames to appear
            {
                _nextGive = Time.unscaledTime + 1f;
                WeaponCheats.GiveCopyOf(_patternWeapon, "Weapon_BaconSoup");
            }
            return null;
        }

        private static void Throw(Vector3 from, Vector3 direction, bool spread)
        {
            // In a burst the cans start a little apart and a little off line, so that no two start inside each other.
            Vector3 spot = from + (spread ? UnityEngine.Random.insideUnitSphere * 0.1f : Vector3.zero);
            Vector3 aim = (direction + (spread ? UnityEngine.Random.insideUnitSphere * 0.05f : Vector3.zero)).normalized;
            var made = UnityEngine.Object.Instantiate(_patternCan, spot, Quaternion.LookRotation(aim)).Cast<GameObject>();
            made.name = "BendyCheatsSoup";
            made.SetActive(true);
            var parts = new List<GameObject> { made };
            var soup = made.GetComponent<BaconSoupWeapon>();
            if (soup != null && soup.m_BrokenPieces != null)
                foreach (Rigidbody piece in soup.m_BrokenPieces)
                    if (piece != null) parts.Add(piece.gameObject);
            Cans.Enqueue(parts.ToArray());
            while (Cans.Count > MaxCans) Remove(Cans.Dequeue());

            // The game's own set-up and throw of a can.
            var can = made.GetComponent<ThrowableObject>();
            var weapon = _patternWeapon.GetComponent<ThrowWeapon>();
            can.Initialize(weapon.m_WeaponInfo, aim * can.m_Force, false);
            can.Throw();
        }

        /// <summary>Removes every can the cannon threw.</summary>
        public static void Clear()
        {
            int count = Cans.Count;
            while (Cans.Count > 0) Remove(Cans.Dequeue());
            Plugin.Logger.LogMessage($"Clear Cans: {count}.");
        }

        private static void Remove(GameObject[] parts)
        {
            foreach (GameObject part in parts)
                if (part != null) UnityEngine.Object.Destroy(part);         // null: it went with its chapter
        }

        /// <summary>
        /// Finds the game's soup weapon (its blueprint if the game will load it, else one in the chapter) and puts a
        /// copy on a switched-off shelf that outlives the chapter.
        /// </summary>
        private static bool FindPattern()
        {
            if (Time.unscaledTime < _nextSearch) return false;
            _nextSearch = Time.unscaledTime + 2f;
            try
            {
                GameObject source = null;
                var loaded = Resources.Load(Blueprint);
                if (loaded != null) source = loaded.TryCast<GameObject>();
                if (source == null)
                {
                    int best = 0;
                    foreach (var weapon in Resources.FindObjectsOfTypeAll<ThrowWeapon>())
                    {
                        if (weapon == null || weapon.m_ThrowObject == null) continue;
                        if (weapon.m_ThrowObject.TryCast<BaconSoupWeapon>() == null) continue;
                        GameObject go = weapon.gameObject;
                        // Best the plain blueprint, then any blueprint, then one lying in the chapter.
                        int score = !go.scene.IsValid() ? (go.name == "Weapon_BaconSoup" ? 3 : 2) : 1;
                        if (score > best) { best = score; source = go; }
                    }
                }
                if (source == null)
                {
                    Plugin.Logger.LogMessage("Soup Cannon: this chapter has no throwing soup. Visit chapter 4 once (Load Chapter) and it works everywhere after.");
                    _nextSearch = Time.unscaledTime + 10f;
                    return false;
                }

                if (_shelf == null)
                {
                    _shelf = new GameObject("BendyCheatsShelf");
                    _shelf.SetActive(false);
                    UnityEngine.Object.DontDestroyOnLoad(_shelf);
                }
                var copy = UnityEngine.Object.Instantiate(source, _shelf.transform).Cast<GameObject>();
                copy.name = "Weapon_BaconSoup";
                var soup = copy.GetComponent<ThrowWeapon>();
                if (soup == null || soup.m_ThrowObject == null) { UnityEngine.Object.Destroy(copy); return false; }
                _patternWeapon = copy;
                _patternCan = soup.m_ThrowObject.gameObject;
                Plugin.Logger.LogMessage($"Soup Cannon: soup found ({source.name}, {(source.scene.IsValid() ? "in the chapter" : "blueprint")}); can {_patternCan.name}, part of the weapon: {_patternCan.transform.IsChildOf(copy.transform)}, force {soup.m_ThrowObject.m_Force}.");
                return true;
            }
            catch (Exception e) { Plugin.Logger.LogWarning($"Soup Cannon: {e.Message}"); }
            return false;
        }

        /// <summary>For the test driver: throws so many cans from the camera, as a held attack would, and says how the cans are doing.</summary>
        internal static string TestFire(int count)
        {
            _nextSearch = 0f;
            if (_patternCan == null && !FindPattern()) return "no pattern";
            Transform view = GameManager.Instance.GameCamera.Camera.transform;
            for (int i = 0; i < count; i++) Throw(view.position + view.forward * 0.7f - view.up * 0.15f, view.forward, count > 1);
            int alive = 0, shown = 0, moving = 0; float lowest = float.MaxValue, highest = float.MinValue; string last = "";
            foreach (GameObject[] parts in Cans)
            {
                GameObject can = parts[0];
                if (can == null) continue;
                alive++;
                if (can.activeInHierarchy) shown++;
                var body = can.GetComponent<Rigidbody>();
                if (body != null && body.velocity.magnitude > 0.2f) moving++;
                lowest = Mathf.Min(lowest, can.transform.position.y); highest = Mathf.Max(highest, can.transform.position.y);
                last = $"last: at {can.transform.position} speed {(body != null ? body.velocity.magnitude : -1f):F1} kinematic={(body != null && body.isKinematic)} size {can.transform.lossyScale} bodies {can.GetComponentsInChildren<Rigidbody>(true).Length} parts {parts.Length}";
            }
            return $"cans={alive} shown={shown} moving={moving} y from {lowest:F1} to {highest:F1} (player {GameManager.Instance.Player.transform.position}) {last}";
        }
    }

    /// <summary>While the cannon is on the game's own throw is off: it would take the can out of the hand.</summary>
    [HarmonyPatch(typeof(ThrowWeapon), nameof(ThrowWeapon.OnAttack))]
    internal static class KeepSoupInHandPatch { private static bool Prefix() => !SoupCheats.Cannon.Value; }
}
