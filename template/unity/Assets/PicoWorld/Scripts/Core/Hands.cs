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
            /// <summary>Velocity of the index fingertip (world, m/s) — what flicks and strokes are made of.</summary>
            public Vector3 tipVelocity;
            /// <summary>Whole hand closed around something (a fist), as opposed to a two-finger pinch.</summary>
            public bool grip;
            /// <summary>Index finger out, the others curled: a hand that means to poke.</summary>
            public bool pointing;
            /// <summary>How long the current pinch has lasted, in seconds (0 when not pinching).</summary>
            public float pinchTime;
            internal Vector3 lastPalm, lastTip;
            internal bool wasPinching, wasTracked;
            internal InputDevice device;
            internal bool hasDevice;
            // editor test runs: a puppet hand (see Hands.Simulate)
            internal bool sim, simPinch, simOpen;
            internal Vector3 simTip;

            /// <summary>A short tap in the controller. Bare hands have nothing to buzz, so this does nothing for them.</summary>
            public void Buzz(float amplitude = 0.3f, float seconds = 0.03f)
            {
                if (isController && hasDevice) device.SendHapticImpulse(0, Mathf.Clamp01(amplitude), seconds);
            }
        }

        /// <summary>
        /// Editor test runs: drive one hand as a puppet (fingertip position, pinching or not, open palm or not)
        /// so approach feedback and gestures can be seen without a headset. A small marker shows where it is.
        /// </summary>
        public void Simulate(bool rightHand, Vector3 tip, bool pinch = false, bool open = false)
        {
            var h = rightHand ? right : left;
            h.sim = true; h.simTip = tip; h.simPinch = pinch; h.simOpen = open;
        }

        public void StopSimulating()
        {
            left.sim = right.sim = false;
            if (_simMark != null) _simMark.gameObject.SetActive(false);
        }

        Transform _simMark;

        void LateUpdate()
        {
            var h = right.sim ? right : left.sim ? left : null;
            if (h == null) return;
            if (_simMark == null)
            {
                _simMark = Art.Prim(PrimitiveType.Sphere, transform, Vector3.zero, Vector3.one * 0.016f, Art.Flat(Art.Paper)).transform;
                var thumb = Art.Prim(PrimitiveType.Sphere, _simMark, Vector3.zero, Vector3.one * 0.8f, Art.Flat(Art.Mist)).transform;
                thumb.name = "Thumb";
            }
            _simMark.gameObject.SetActive(true);
            _simMark.position = h.indexTip;
            _simMark.GetChild(0).position = h.thumbTip;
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
            h.hasDevice = false;
            h.grip = h.pointing = false;
            bool pinchNow = false;
            if (h.sim)
            {
                var head = WorldKit.Head;
                var fwd = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
                var rightDir = Vector3.Cross(Vector3.up, fwd);
                h.tracked = true;
                h.indexTip = h.simTip;
                h.thumbTip = h.simTip + (h.simPinch ? Vector3.down * 0.008f : rightDir * -0.045f + Vector3.down * 0.03f - fwd * 0.02f);
                h.palm = h.simTip - fwd * 0.09f + Vector3.down * 0.03f;
                h.palmNormal = h.simOpen ? fwd : Vector3.down;
                h.roll = 0;
                pinchNow = h.simPinch;
                h.open = h.simOpen && !pinchNow;
                h.pointing = !h.simOpen && !pinchNow;
                h.pinchPoint = (h.indexTip + h.thumbTip) * 0.5f;
            }
            else if (_space != null && _sub != null && xr.isTracked &&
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
                bool ringIn = xr.GetJoint(XRHandJointID.RingTip).TryGetPose(out var rt) &&
                              Vector3.Distance(_space.TransformPoint(rt.position), h.palm) < 0.06f;
                float indexOut = Vector3.Distance(h.indexTip, h.palm);
                h.grip = !pinchNow && !middleOut && ringIn && indexOut < 0.075f;
                h.pointing = !pinchNow && !middleOut && indexOut > 0.09f;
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
                    h.device = dv;
                    h.hasDevice = true;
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
                    h.grip = !pinchNow && grip > 0.6f;
                    break;
                }
            }

            // no velocity on the frame a hand (re)appears: the jump from its last known place is not a motion
            bool moving = Time.deltaTime > 0 && h.tracked && h.wasTracked;
            h.velocity = moving ? (h.palm - h.lastPalm) / Time.deltaTime : Vector3.zero;
            h.tipVelocity = moving ? (h.indexTip - h.lastTip) / Time.deltaTime : Vector3.zero;
            h.lastPalm = h.palm;
            h.lastTip = h.indexTip;
            h.wasTracked = h.tracked;
            h.pinchTime = pinchNow ? h.pinchTime + Time.deltaTime : 0f;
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
