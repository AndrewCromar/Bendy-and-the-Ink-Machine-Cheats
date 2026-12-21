using System;
using System.Reflection;
using UnityEngine;

namespace BendyCheats
{
    /// <summary>
    /// Talks to the VR mod (BendyVR), if it is installed and a headset is in use: where the head and hands are, and
    /// whether a controller button was just pressed.
    ///
    /// BendyVR's classes are internal, so they are reached by name through reflection instead of being referenced at
    /// build time. That also means this mod builds and runs without the VR mod; everything here then says "no VR".
    /// If a VR mod update renames something, Active turns false and the menu falls back to keyboard and mouse.
    /// </summary>
    internal static class VRBridge
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

        private static bool _looked, _found;
        private static PropertyInfo _active, _worldScale, _dominant;
        private static FieldInfo _head, _left, _right, _trigger, _triggerDown, _grip, _primaryDown, _poseValid, _move;
        private static MethodInfo _getPointer, _fadeColor;
        private static FieldInfo _fadeAlpha, _fadePending;   // optional: only Never Fade Out needs them

        private static bool Find()
        {
            if (_looked) return _found;
            _looked = true;
            try
            {
                Assembly vr = null;
                foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                    if (a.GetName().Name == "BendyVR") { vr = a; break; }
                if (vr == null) { Plugin.Logger.LogMessage("VR mod not found: keyboard and mouse only."); return false; }

                var system = vr.GetType("BendyVR.VR.VRSystem", true);
                var rig = vr.GetType("BendyVR.VR.VRRig", true);
                var hands = vr.GetType("BendyVR.VR.VRHands", true);
                var input = vr.GetType("BendyVR.VR.VRInput", true);
                var hand = vr.GetType("BendyVR.VR.HandState", true);

                _active = Need(system.GetProperty("Active", Any), "VRSystem.Active");
                _worldScale = Need(rig.GetProperty("WorldScale", Any), "VRRig.WorldScale");
                _dominant = Need(rig.GetProperty("Dominant", Any), "VRRig.Dominant");
                _head = Need(rig.GetField("Head", Any), "VRRig.Head");
                _getPointer = Need(hands.GetMethod("GetPointer", Any), "VRHands.GetPointer");
                _left = Need(input.GetField("Left", Any), "VRInput.Left");
                _right = Need(input.GetField("Right", Any), "VRInput.Right");
                _trigger = Need(hand.GetField("Trigger", Any), "HandState.Trigger");
                _triggerDown = Need(hand.GetField("TriggerDown", Any), "HandState.TriggerDown");
                _grip = Need(hand.GetField("Grip", Any), "HandState.Grip");
                _move = Need(input.GetField("Move", Any), "VRInput.Move");
                _primaryDown = Need(hand.GetField("PrimaryDown", Any), "HandState.PrimaryDown");
                _poseValid = Need(hand.GetField("PoseValid", Any), "HandState.PoseValid");
                _fadeColor = system.GetMethod("FadeColor", Any);
                _fadeAlpha = system.GetField("_fadeAlpha", Any);
                _fadePending = system.GetField("_pending", Any);
                _found = true;
                Plugin.Logger.LogMessage("VR mod found: the cheat menu also opens with X on the left controller.");
            }
            catch (Exception e) { Plugin.Logger.LogWarning($"VR mod found but not understood (keyboard and mouse only): {e.Message}"); }
            return _found;
        }

        private static T Need<T>(T member, string name) where T : class =>
            member ?? throw new MissingMemberException("BendyVR no longer has " + name);

        /// <summary>A headset is in use right now.</summary>
        public static bool Active
        {
            get
            {
                try { return Find() && (bool)_active.GetValue(null) && Head != null; }
                catch { return false; }
            }
        }

        public static Transform Head => (Transform)_head.GetValue(null);

        /// <summary>The VR mod scales the player against the world; sizes and distances are multiplied by this.</summary>
        public static float WorldScale => (float)_worldScale.GetValue(null);

        /// <summary>X on the left controller ("Primary" on the left hand in the VR mod's bindings), on the frame it goes down.</summary>
        public static bool MenuButtonDown => (bool)_primaryDown.GetValue(_left.GetValue(null));

        /// <summary>The VR mod's jump button (A or X on the main hand), on the frame it goes down.</summary>
        public static bool JumpDown
        {
            get
            {
                object hand = _dominant.GetValue(null);
                return (bool)_primaryDown.GetValue((Convert.ToInt32(hand) == 0 ? _left : _right).GetValue(null));
            }
        }

        /// <summary>
        /// In VR the game's fades to black and white are done by the headset itself, on the VR mod's orders. This
        /// cancels whatever fade is up or on its way. Does nothing when there is none.
        /// </summary>
        public static void ClearFade()
        {
            if (!Find() || _fadeColor == null || _fadeAlpha == null || _fadePending == null) return;
            if ((float)_fadeAlpha.GetValue(null) <= 0f && !(bool)_fadePending.GetValue(null)) return;
            _fadeColor.Invoke(null, new object[] { 0f, 0f, 0f, 0f, 0f });   // (seconds, red, green, blue, alpha)
        }

        /// <summary>The left thumbstick: x is right, y is forward, each from -1 to 1.</summary>
        public static Vector2 MoveStick => (Vector2)_move.GetValue(null);

        /// <summary>The left controller's two triggers: the one under the index finger, and the grip under the middle finger.</summary>
        public static bool LeftTrigger => (bool)_trigger.GetValue(_left.GetValue(null));
        public static bool LeftGrip => (bool)_grip.GetValue(_left.GetValue(null));

        /// <summary>Where the main hand points from and in which direction, whether its trigger was just pulled, and whether it is held.</summary>
        public static bool Pointer(out Vector3 from, out Vector3 direction, out bool clicked, out bool held)
        {
            from = direction = default; clicked = held = false;
            object hand = _dominant.GetValue(null);                               // the VR mod's Hand enum: Left = 0, Right = 1
            object state = (Convert.ToInt32(hand) == 0 ? _left : _right).GetValue(null);
            if (!(bool)_poseValid.GetValue(state)) return false;                  // controller asleep or out of sight

            var args = new object[] { hand, null, null };                          // GetPointer(hand, out position, out rotation)
            _getPointer.Invoke(null, args);
            from = (Vector3)args[1];
            direction = (Quaternion)args[2] * Vector3.forward;
            clicked = (bool)_triggerDown.GetValue(state);
            held = (bool)_trigger.GetValue(state);
            return true;
        }
    }
}
