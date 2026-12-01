using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Hands;

namespace PicoWorld
{
    /// <summary>
    /// One place that reads both hands (hand tracking first, controllers as fallback) every frame and
    /// exposes simple, world-space facts the lesson needs: fingertips, pinch, open palm, palm velocity.
    /// </summary>
    public class Hands : MonoBehaviour
    {
        public class Hand
        {
            public bool tracked;
            public bool isController;
            public Vector3 indexTip, thumbTip, palm, palmNormal, velocity;
            public bool pinching, pinchStarted, pinchEnded;
            public Vector3 pinchPoint;
            public bool open;           // fingers extended, not pinching: a pushing hand
            public float roll;          // wrist roll in degrees (for dials)
            internal Vector3 lastPalm;
            internal bool wasPinching;
        }

        public static Hands I { get; private set; }
        public readonly Hand left = new(), right = new();
        public IEnumerable<Hand> Both { get { yield return left; yield return right; } }

        XRHandSubsystem _sub;
        readonly List<XRHandSubsystem> _subs = new();
        readonly List<InputDevice> _devs = new();
        Transform _space;

        void Awake() => I = this;

        void Update()
        {
            if (_space == null)
            {
                var o = FindFirstObjectByType<XROrigin>();
                if (o != null) _space = o.CameraFloorOffsetObject != null ? o.CameraFloorOffsetObject.transform : o.transform;
            }
            if (_sub == null || !_sub.running)
            {
                _subs.Clear();
                SubsystemManager.GetSubsystems(_subs);
                _sub = null;
                foreach (var s in _subs) if (s.running) { _sub = s; break; }
            }
            Read(_sub != null ? _sub.leftHand : default, left, InputDeviceCharacteristics.Left);
            Read(_sub != null ? _sub.rightHand : default, right, InputDeviceCharacteristics.Right);
        }

        void Read(XRHand xr, Hand h, InputDeviceCharacteristics side)
        {
            h.tracked = false;
            h.isController = false;
            bool pinchNow = false;
            if (_space != null && _sub != null && xr.isTracked &&
                xr.GetJoint(XRHandJointID.IndexTip).TryGetPose(out var it) &&
                xr.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out var tt) &&
                xr.GetJoint(XRHandJointID.Palm).TryGetPose(out var pp))
            {
                h.tracked = true;
                h.indexTip = _space.TransformPoint(it.position);
                h.thumbTip = _space.TransformPoint(tt.position);
                h.palm = _space.TransformPoint(pp.position);
                var rot = _space.rotation * pp.rotation;
                h.palmNormal = rot * Vector3.down;
                h.roll = (rot.eulerAngles.z + 540f) % 360f - 180f;
                float d = Vector3.Distance(h.indexTip, h.thumbTip);
                pinchNow = h.wasPinching ? d < 0.035f : d < 0.018f;   // hysteresis
                bool middleOut = xr.GetJoint(XRHandJointID.MiddleTip).TryGetPose(out var mt) &&
                                 Vector3.Distance(_space.TransformPoint(mt.position), h.palm) > 0.07f;
                h.open = !pinchNow && middleOut && d > 0.05f;
                h.pinchPoint = (h.indexTip + h.thumbTip) * 0.5f;
            }
            else if (_space != null)
            {
                _devs.Clear();
                InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller | side, _devs);
                foreach (var dv in _devs)
                {
                    if (!dv.TryGetFeatureValue(CommonUsages.devicePosition, out var p)) continue;
                    dv.TryGetFeatureValue(CommonUsages.deviceRotation, out var r);
                    h.tracked = true;
                    h.isController = true;
                    var wp = _space.TransformPoint(p);
                    var wr = _space.rotation * r;
                    h.indexTip = h.thumbTip = h.pinchPoint = wp + wr * new Vector3(0, -0.02f, 0.05f);
                    h.palm = wp;
                    h.palmNormal = wr * Vector3.forward;
                    h.roll = (wr.eulerAngles.z + 540f) % 360f - 180f;
                    dv.TryGetFeatureValue(CommonUsages.trigger, out var trig);
                    dv.TryGetFeatureValue(CommonUsages.grip, out var grip);
                    pinchNow = trig > (h.wasPinching ? 0.3f : 0.6f);
                    h.open = !pinchNow && grip < 0.3f;
                    break;
                }
            }

            h.velocity = Time.deltaTime > 0 && h.tracked ? (h.palm - h.lastPalm) / Time.deltaTime : Vector3.zero;
            h.lastPalm = h.palm;
            h.pinchStarted = pinchNow && !h.wasPinching;
            h.pinchEnded = !pinchNow && h.wasPinching;
            h.pinching = pinchNow;
            h.wasPinching = pinchNow;
        }

        /// <summary>Closest tracked fingertip to a point (and its distance).</summary>
        public bool NearestTip(Vector3 p, out Vector3 tip, out float dist)
        {
            tip = default; dist = float.MaxValue;
            foreach (var h in Both)
            {
                if (!h.tracked) continue;
                float d = Vector3.Distance(h.indexTip, p);
                if (d < dist) { dist = d; tip = h.indexTip; }
            }
            return dist < float.MaxValue;
        }
    }
}
