using System;
using UnityEngine;

namespace PicoWorld
{
    /// <summary>
    /// Pinch (or trigger) near it to pick it up; it follows the hand; let go to drop it.
    /// The chapter decides what a drop means (snap into a zone, return home, …) via the events.
    /// </summary>
    public class Grabbable : MonoBehaviour
    {
        public float grabRadius = 0.06f;
        public bool returnHomeOnRelease;
        public bool lockRotation = true;
        public Action<Grabbable> onGrab;
        public Action<Grabbable> onRelease;
        public bool Held => _hand != null;
        public Vector3 Home { get; set; }

        Hands.Hand _hand;
        Vector3 _offset;
        float _glow;
        bool _glowing;
        Renderer _r;
        Color _baseEmission;
        bool _hasEmission;

        void Start()
        {
            Home = transform.position;
            _r = GetComponentInChildren<Renderer>();
            if (_r != null && _r.material.HasProperty("_EmissionColor"))
            {
                _baseEmission = _r.material.GetColor("_EmissionColor");
                _hasEmission = true;
            }
        }

        void Update()
        {
            var hands = Hands.I;
            if (hands == null) return;

            if (_hand == null)
            {
                bool near = false;
                foreach (var h in hands.Both)
                {
                    if (!h.tracked) continue;
                    float d = Vector3.Distance(h.pinchPoint, transform.position);
                    if (d < grabRadius * 1.6f) near = true;
                    if (h.pinchStarted && d < grabRadius && !Busy(h))
                    {
                        _hand = h;
                        _offset = transform.position - h.pinchPoint;
                        _offset = Vector3.ClampMagnitude(_offset, 0.02f);
                        Claim(h, this);
                        onGrab?.Invoke(this);
                        break;
                    }
                }
                _glow = Mathf.MoveTowards(_glow, near ? 1 : 0, Time.deltaTime * 6);
            }
            else
            {
                if (!_hand.tracked || !_hand.pinching)
                {
                    var h = _hand;
                    _hand = null;
                    Claim(h, null);
                    onRelease?.Invoke(this);
                    if (returnHomeOnRelease) StartCoroutine(Fly(Home, 0.35f));
                }
                else
                {
                    transform.position = Vector3.Lerp(transform.position, _hand.pinchPoint + _offset, 1f - Mathf.Exp(-Time.deltaTime * 25f));
                }
                _glow = 1.5f;
            }

            // hover / held: the body's own light goes up. Only written while there is a glow, and measured
            // from whatever the body shows when the glow starts — so a chapter can tint the object at rest.
            if (_hasEmission)
            {
                if (_glow > 0.001f)
                {
                    if (!_glowing) { _baseEmission = _r.material.GetColor("_EmissionColor"); _glowing = true; }
                    _r.material.SetColor("_EmissionColor", _baseEmission * (1f + _glow));
                }
                else if (_glowing)
                {
                    _r.material.SetColor("_EmissionColor", _baseEmission);
                    _glowing = false;
                }
            }
        }

        public System.Collections.IEnumerator Fly(Vector3 to, float dur)
        {
            var from = transform.position;
            for (float t = 0; t < 1; t += Time.deltaTime / dur)
            {
                transform.position = Vector3.Lerp(from, to, WorldKit.EaseInOut(t));
                yield return null;
            }
            transform.position = to;
        }

        // one object per hand at a time
        static readonly System.Collections.Generic.Dictionary<Hands.Hand, Grabbable> s_Held = new();
        static bool Busy(Hands.Hand h) => s_Held.TryGetValue(h, out var g) && g != null;
        static void Claim(Hands.Hand h, Grabbable g) { s_Held[h] = g; }
    }

    /// <summary>Fires once when any fingertip touches inside a box around it.</summary>
    public class Touchable : MonoBehaviour
    {
        public Vector3 halfExtents = new Vector3(0.05f, 0.05f, 0.05f);
        public Action<Touchable, Vector3> onTouch;
        public float cooldown = 0.5f;
        float _next;

        void Update()
        {
            if (Hands.I == null || Time.time < _next) return;
            foreach (var h in Hands.I.Both)
            {
                if (!h.tracked) continue;
                var l = transform.InverseTransformPoint(h.indexTip);
                var s = transform.lossyScale;
                if (Mathf.Abs(l.x * s.x) < halfExtents.x && Mathf.Abs(l.y * s.y) < halfExtents.y && Mathf.Abs(l.z * s.z) < halfExtents.z)
                {
                    _next = Time.time + cooldown;
                    onTouch?.Invoke(this, h.indexTip);
                    return;
                }
            }
        }
    }

    /// <summary>
    /// A knob you pinch and turn. The angle follows the pinch point around the knob's axis
    /// (works with real wrists and with controllers). value runs 0..1 across [minAngle, maxAngle].
    /// </summary>
    public class Dial : MonoBehaviour
    {
        public float minAngle = -135, maxAngle = 135;
        public float value = 0.3f;
        public Action<float> onChange;
        public Transform pointer;

        Hands.Hand _hand;
        float _startAngle, _startValue;

        float AngleOf(Vector3 world)
        {
            var l = transform.InverseTransformPoint(world);
            return Mathf.Atan2(l.x, l.y) * Mathf.Rad2Deg;
        }

        void Update()
        {
            var hands = Hands.I;
            if (hands == null) return;
            if (_hand == null)
            {
                foreach (var h in hands.Both)
                {
                    if (h.tracked && h.pinchStarted && Vector3.Distance(h.pinchPoint, transform.position) < 0.09f)
                    {
                        _hand = h;
                        _startAngle = h.roll;
                        _startValue = value;
                    }
                }
            }
            else if (!_hand.pinching || !_hand.tracked) _hand = null;
            else
            {
                // turning the wrist is the natural motion; map ±90° of roll to the full range
                float delta = Mathf.DeltaAngle(_startAngle, _hand.roll);
                float v = Mathf.Clamp01(_startValue - delta / 180f);
                if (Mathf.Abs(v - value) > 0.001f) { value = v; onChange?.Invoke(value); }
            }
            if (pointer != null)
                pointer.localRotation = Quaternion.Euler(0, 0, -Mathf.Lerp(minAngle, maxAngle, value));
        }
    }
}
