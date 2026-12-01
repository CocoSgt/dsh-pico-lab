using System.Collections.Generic;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Hands;

namespace PicoWorld
{
    /// <summary>
    /// Shared helpers for every act: fingertip / controller positions, text, glowing materials.
    /// </summary>
    public static class WorldKit
    {
        static TMP_FontAsset s_Font;
        static XRHandSubsystem s_Hands;
        static readonly List<XRHandSubsystem> s_HandList = new();
        static readonly List<InputDevice> s_Devices = new();

        public static TMP_FontAsset Font
        {
            get
            {
                if (s_Font == null) s_Font = Resources.Load<TMP_FontAsset>("NotoSansSC SDF");
                return s_Font;
            }
        }

        public static Transform Head => Camera.main != null ? Camera.main.transform : null;

        static Transform TrackingSpace
        {
            get
            {
                var origin = Object.FindFirstObjectByType<XROrigin>();
                if (origin == null) return null;
                return origin.CameraFloorOffsetObject != null ? origin.CameraFloorOffsetObject.transform : origin.transform;
            }
        }

        /// <summary>World positions of index fingertips (hand tracking) and controllers, whatever is tracked.</summary>
        public static void GetPokePoints(List<Vector3> points)
        {
            points.Clear();
            var space = TrackingSpace;
            if (space == null) return;

            if (s_Hands == null || !s_Hands.running)
            {
                s_HandList.Clear();
                SubsystemManager.GetSubsystems(s_HandList);
                s_Hands = null;
                foreach (var h in s_HandList)
                    if (h.running) { s_Hands = h; break; }
            }

            if (s_Hands != null)
            {
                AddTip(s_Hands.leftHand, space, points);
                AddTip(s_Hands.rightHand, space, points);
            }

            s_Devices.Clear();
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller | InputDeviceCharacteristics.TrackedDevice, s_Devices);
            foreach (var d in s_Devices)
            {
                if (d.TryGetFeatureValue(CommonUsages.isTracked, out var tracked) && !tracked) continue;
                if (d.TryGetFeatureValue(CommonUsages.devicePosition, out var p))
                    points.Add(space.TransformPoint(p));
            }
        }

        static void AddTip(XRHand hand, Transform space, List<Vector3> points)
        {
            if (!hand.isTracked) return;
            if (hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out var pose))
                points.Add(space.TransformPoint(pose.position));
        }

        /// <summary>True while either hand pinches (thumb tip near index tip).</summary>
        public static bool AnyPinch(out Vector3 where)
        {
            where = Vector3.zero;
            var space = TrackingSpace;
            if (space == null || s_Hands == null) return false;
            foreach (var hand in new[] { s_Hands.leftHand, s_Hands.rightHand })
            {
                if (!hand.isTracked) continue;
                if (hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out var a) &&
                    hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out var b) &&
                    Vector3.Distance(a.position, b.position) < 0.02f)
                {
                    where = space.TransformPoint((a.position + b.position) * 0.5f);
                    return true;
                }
            }
            return false;
        }

        public static TextMeshPro Text(string content, Transform parent, Vector3 localPos, float size, Color color)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var t = go.AddComponent<TextMeshPro>();
            t.font = Font;
            t.text = content;
            t.fontSize = size;
            t.color = Art.Ink(color);   // text never crosses the bloom threshold (ART.md)
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(4f, 0.5f);
            return t;
        }

        static Material s_GlowTpl, s_GlassTpl;

        /// <summary>
        /// Legacy helper kept for old call sites: an opaque lit solid that emits `emission` × its colour.
        /// The result is capped so a whole surface can never cross the bloom threshold — glow is reserved for
        /// thin elements made with Art.Flat(Art.Lit(colour)). New code should use Art.Solid / Art.Flat.
        /// </summary>
        public static Material Glow(Color baseColor, float emission)
        {
            if (s_GlowTpl == null) s_GlowTpl = Resources.Load<Material>("WorldGlow");
            var m = new Material(s_GlowTpl);
            m.SetColor("_BaseColor", baseColor);
            var e = baseColor * emission;
            float peak = Mathf.Max(e.r, Mathf.Max(e.g, e.b));
            if (peak > 0.8f) e *= 0.8f / peak;
            m.SetColor("_EmissionColor", e);
            return m;
        }

        /// <summary>See-through lit material (cloned from Resources/WorldGlass). Its own light is kept low.</summary>
        public static Material Transparent(Color c)
        {
            if (s_GlassTpl == null) s_GlassTpl = Resources.Load<Material>("WorldGlass");
            var m = new Material(s_GlassTpl);
            m.SetColor("_BaseColor", c);
            m.SetColor("_EmissionColor", new Color(c.r, c.g, c.b) * 0.45f);
            return m;
        }

        /// <summary>A settle with a barely visible overshoot (the old bouncy version read as cartoonish).</summary>
        public static float EaseOutBack(float x)
        {
            const float c1 = 0.55f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }

        public static float EaseInOut(float x) => x < 0.5f ? 4f * x * x * x : 1f - Mathf.Pow(-2f * x + 2f, 3f) / 2f;
    }
}
