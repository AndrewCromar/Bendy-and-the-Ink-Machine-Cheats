using System;
using System.Collections.Generic;
using Ai;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;

namespace BendyCheats
{
    /// <summary>
    /// See-through-walls markers ("ESP"): a coloured block floats on every enemy (red) and every collectible
    /// (soup cans yellow, audio logs blue), drawn over everything else so walls don't hide it.
    ///
    /// The blocks are plain Unity cubes with a material that ignores depth. They are kept in a pool and moved onto
    /// their targets every frame; the level is searched for targets once a second.
    /// </summary>
    internal static class EspCheats
    {
        public static ConfigEntry<bool> Enemies, Collectibles;

        private sealed class Kind
        {
            public Color Colour;
            public float Lift;                                        // how far above the thing's own position the block floats
            public readonly List<Transform> Targets = new List<Transform>();
            public readonly List<Transform> Blocks = new List<Transform>();
            public Material Material;
        }

        private static readonly Kind EnemyKind = new Kind { Colour = new Color(1f, 0.15f, 0.15f, 0.9f), Lift = 4f };
        private static readonly Kind SoupKind = new Kind { Colour = new Color(1f, 0.85f, 0.1f, 0.9f), Lift = 0.5f };
        private static readonly Kind LogKind = new Kind { Colour = new Color(0.2f, 0.6f, 1f, 0.9f), Lift = 0.5f };
        private static float _nextSearch;

        public static void Init(ConfigFile config)
        {
            Enemies = config.Bind("Render", "EnemyEsp", false, "A red marker on every enemy, seen through walls.");
            Collectibles = config.Bind("Render", "CollectibleEsp", false, "Markers on soup cans (yellow) and audio logs (blue), seen through walls.");
        }

        public static void LateUpdate()
        {
            if (Time.unscaledTime >= _nextSearch)
            {
                _nextSearch = Time.unscaledTime + 1f;
                Search();
            }
            Transform view = View();
            Place(EnemyKind, view);
            Place(SoupKind, view);
            Place(LogKind, view);
        }

        private static Transform View()
        {
            try
            {
                if (VRBridge.Active) return VRBridge.Head;
                var game = GameManager.Instance;
                var camera = game != null && game.GameCamera != null ? game.GameCamera.Camera : null;
                return camera != null ? camera.transform : null;
            }
            catch { return null; }
        }

        private static void Search()
        {
            EnemyKind.Targets.Clear(); SoupKind.Targets.Clear(); LogKind.Targets.Clear();
            if (Enemies.Value)
                foreach (var enemy in UnityEngine.Object.FindObjectsOfType<BaseAiController>())
                    if (enemy != null) EnemyKind.Targets.Add(((Component)enemy).transform);
            if (Collectibles.Value)
            {
                foreach (var soup in UnityEngine.Object.FindObjectsOfType<CannedSoupEdible>())
                    if (soup != null) SoupKind.Targets.Add(((Component)soup).transform);
                foreach (var log in UnityEngine.Object.FindObjectsOfType<AudioLog>())
                    if (log != null) LogKind.Targets.Add(((Component)log).transform);
            }
        }

        private static void Place(Kind kind, Transform view)
        {
            int used = 0;
            if (view != null)
                foreach (var target in kind.Targets)
                {
                    if (target == null || !target.gameObject.activeInHierarchy) continue;   // gone, or switched off since the search
                    if (used == kind.Blocks.Count) kind.Blocks.Add(NewBlock(kind));
                    var block = kind.Blocks[used++];
                    Vector3 at = target.position + Vector3.up * kind.Lift;
                    block.position = at;
                    // Bigger the further away it is, so it looks the same size from anywhere.
                    block.localScale = Vector3.one * Mathf.Max(0.15f, Vector3.Distance(view.position, at) * 0.02f);
                    block.gameObject.SetActive(true);
                }
            for (int i = used; i < kind.Blocks.Count; i++)
                if (kind.Blocks[i] != null) kind.Blocks[i].gameObject.SetActive(false);
        }

        private static Transform NewBlock(Kind kind)
        {
            if (kind.Material == null)
            {
                kind.Material = new Material(Shader.Find("UI/Default")) { color = kind.Colour, renderQueue = 4000 };
                kind.Material.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);   // drawn over walls
            }
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "BendyCheatsMarker";
            UnityEngine.Object.Destroy(go.GetComponent<Collider>());   // it must not bump into the world
            UnityEngine.Object.DontDestroyOnLoad(go);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = kind.Material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go.transform;
        }
    }
}
