using System;
using System.Collections;
using UnityEngine;

namespace PicoWorld
{
    // The lesson's interaction vocabulary. Every prop that can be handled is built from these:
    //
    //   Hover      what a prop does when a hand comes near (lights up, leans to meet it, a soft tick).
    //              Added automatically to Grabbable / Touchable / Dial / Nudgeable, so approach feedback
    //              is the same everywhere.
    //   Grabbable  pinch to pick up; optional throw (keeps the hand's velocity), two-hand stretch / twist,
    //              and one shared "go back home" motion.
    //   Touchable  fingertip inside a box: touch, long press, and a continuous stroke.
    //   Nudgeable  a prop that gives way under a fingertip and springs back — for things that are not the
    //              point of the chapter but should still answer a curious finger.
    //   Dial       pinch and turn the wrist.
    //   Reach      where the nearest hand is.
    //   Cue / GhostHand   the wordless demonstration Lesson.WaitFor shows when a wait drags on.

    /// <summary>Where the hands are relative to a point.</summary>
    public static class Reach
    {
        /// <summary>Distance from p to the nearest tracked fingertip or pinch point (∞ when no hand is tracked).</summary>
        public static float Nearest(Vector3 p, out Hands.Hand hand, out Vector3 point)
        {
            hand = null; point = p;
            float best = float.PositiveInfinity;
            if (Hands.I == null) return best;
            foreach (var h in Hands.I.Both)
            {
                if (!h.tracked) continue;
                float a = Vector3.Distance(h.indexTip, p), b = Vector3.Distance(h.pinchPoint, p);
                float d = Mathf.Min(a, b);
                if (d < best) { best = d; hand = h; point = a <= b ? h.indexTip : h.pinchPoint; }
            }
            return best;
        }

        /// <summary>0 when no hand is within `range` of p, rising to 1 at `full` metres and closer.</summary>
        public static float Nearness(Vector3 p, float full = 0.04f, float range = 0.2f)
        {
            float d = Nearest(p, out _, out _);
            return Mathf.Clamp01(1f - (d - full) / Mathf.Max(0.001f, range - full));
        }
    }

    /// <summary>
    /// A small offset laid on top of wherever its owner puts a transform — so a prop can lean or give way
    /// without fighting chapter code that also moves it (each frame the old offset is taken off first,
    /// unless the owner has just set the position afresh).
    /// </summary>
    public struct Overlay
    {
        Vector3 _applied, _last;
        bool _has;

        public void Apply(Transform t, Vector3 localOffset)
        {
            var p = t.localPosition;
            var rest = _has && (p - _last).sqrMagnitude < 1e-10f ? p - _applied : p;
            _applied = localOffset;
            _last = rest + localOffset;
            _has = true;
            t.localPosition = _last;
        }

        /// <summary>Where the owner last put it (without the offset).</summary>
        public Vector3 Rest(Transform t)
        {
            var p = t.localPosition;
            return _has && (p - _last).sqrMagnitude < 1e-10f ? p - _applied : p;
        }
    }

    /// <summary>
    /// Approach feedback, the same for every prop: as a hand comes near the body's own light goes up, the
    /// prop may lean a little towards the fingertip, and there is one soft tick (and a tap in a controller)
    /// as the hand arrives. Nothing here says "touch me" — it only answers.
    /// </summary>
    public class Hover : MonoBehaviour
    {
        public float range = 0.18f;   // a hand closer than this starts to be felt
        public float full = 0.04f;    // nearness is 1 from here in
        public float lean = 0f;       // metres it comes to meet the hand (0 = stays put)
        public float swell = 0f;      // extra scale at full nearness (0.06 = 6 %)
        public bool glow = true;      // brighten the first renderer's emission
        public bool tick = true;      // soft sound / haptic tap on arrival
        public bool muted;            // the chapter can silence a prop that is not in play
        public float boost;           // owners add to the glow (a held object sets this to 0.5)
        public Action<float> onNear;  // 0..1 every frame, for custom responses (a preview, a ghost of the result)
        /// <summary>
        /// The material whose emission is the prop's "own light". Left empty, a Tile's body is used; any other
        /// prop only glows if this is set (or <see cref="instanceMaterial"/>), because making a private copy of a
        /// material the chapter still paints through would cut the chapter off from it.
        /// </summary>
        public Material glowMaterial;
        public bool instanceMaterial;
        public float Value { get; private set; }
        public Hands.Hand Hand { get; private set; }

        Renderer _r;
        Material _m;
        Color _base, _written;
        bool _hasEmission, _glowing, _arrived;
        Overlay _overlay;
        Vector3 _lean, _scale0;
        float _swelled;
        static float s_NextTick;

        public static Hover On(GameObject go)
        {
            var h = go.GetComponent<Hover>();
            return h != null ? h : go.AddComponent<Hover>();
        }

        void Start()
        {
            _m = glowMaterial;
            if (_m == null)
            {
                var tile = GetComponent<Tile>();
                if (tile != null && tile.body != null) _m = tile.body.material;
                else if (instanceMaterial)
                {
                    _r = GetComponentInChildren<Renderer>();
                    if (_r != null && !(_r is LineRenderer)) _m = _r.material;
                }
            }
            _hasEmission = _m != null && _m.HasProperty("_EmissionColor");
        }

        void LateUpdate()
        {
            float want = 0;
            Hands.Hand hand = null;
            var point = transform.position;
            if (!muted)
            {
                float d = Reach.Nearest(transform.position, out hand, out point);
                want = Mathf.Clamp01(1f - (d - full) / Mathf.Max(0.001f, range - full));
            }
            Hand = want > 0 ? hand : null;
            Value = Mathf.Lerp(Value, want, 1f - Mathf.Exp(-Time.deltaTime * 9f));
            if (Value < 0.002f) Value = 0;

            if (tick && want > 0.55f && !_arrived)
            {
                _arrived = true;
                if (Time.unscaledTime > s_NextTick && Lesson.I != null)
                {
                    s_NextTick = Time.unscaledTime + 0.12f;
                    Lesson.I.Sfx("tick", 1f, 0.16f);
                }
                hand?.Buzz(0.15f, 0.02f);
            }
            else if (want < 0.25f) _arrived = false;

            if (lean > 0 || _lean.sqrMagnitude > 1e-10f)
            {
                var to = Vector3.zero;
                if (lean > 0 && Value > 0.001f && transform.parent != null)
                    to = Vector3.ClampMagnitude(transform.parent.InverseTransformVector(point - transform.position), lean) * Value;
                else if (lean > 0 && Value > 0.001f)
                    to = Vector3.ClampMagnitude(point - transform.position, lean) * Value;
                _lean = Vector3.Lerp(_lean, to, 1f - Mathf.Exp(-Time.deltaTime * 7f));
                _overlay.Apply(transform, _lean);
            }
            if (swell > 0)
            {
                // laid over the owner's own scaling: last frame's swell is taken off first, unless the owner has
                // set the scale afresh since
                float now = 1f + swell * Value;
                var cur = transform.localScale;
                var rest = _swelled > 0 && (cur - _scale0).sqrMagnitude < 1e-12f ? cur / _swelled : cur;
                _scale0 = rest * now;
                _swelled = now;
                transform.localScale = _scale0;
            }

            float g = glow ? Value * 0.8f + boost : 0f;
            if (_hasEmission)
            {
                if (g > 0.001f)
                {
                    // measured from whatever the body shows now — the chapter may re-tint it at any time
                    var cur = _m.GetColor("_EmissionColor");
                    if (!_glowing || cur != _written) _base = cur;
                    _glowing = true;
                    _written = _base * (1f + g);
                    _m.SetColor("_EmissionColor", _written);
                }
                else if (_glowing)
                {
                    if (_m.GetColor("_EmissionColor") == _written) _m.SetColor("_EmissionColor", _base);
                    _glowing = false;
                }
            }
            onNear?.Invoke(Value);
        }
    }

    /// <summary>
    /// Pinch (or trigger) near it to pick it up; it follows the hand; let go to drop it.
    /// The chapter decides what a drop means (snap into a zone, return home, …) via the events.
    /// With <see cref="throwable"/> it leaves the hand with the hand's velocity and coasts to rest.
    /// While one hand holds it, a second hand pinching next to it stretches and twists it.
    /// </summary>
    public class Grabbable : MonoBehaviour
    {
        public float grabRadius = 0.06f;
        public bool returnHomeOnRelease;
        public bool lockRotation = true;
        public bool allowGrip;            // closing the whole hand around it picks it up too
        public bool throwable;            // keeps the hand's velocity on release and coasts
        public float drag = 3f;           // how fast a thrown object slows (1/s)
        public float leash = 0.5f;        // a thrown object never gets further than this from Home (m)
        public Action<Grabbable> onGrab;
        public Action<Grabbable> onRelease;
        /// <summary>A thrown object has come to rest (before any return home).</summary>
        public Action<Grabbable> onLand;
        /// <summary>Called every frame while a second hand pinches beside the held object: (stretch ratio, twist in degrees).</summary>
        public Action<Grabbable, float, float> onTwoHands;
        public bool Held => _hand != null;
        public bool TwoHanded => _second != null;
        public bool Flying { get; private set; }
        public float HeldTime { get; private set; }
        /// <summary>While held: the hand's smoothed velocity. After a throw: the object's own.</summary>
        public Vector3 Velocity { get; private set; }
        public Hands.Hand Hand => _hand;
        public Vector3 Home { get => _home; set { _home = value; _homeSet = true; } }

        Vector3 _home;
        bool _homeSet;
        Hands.Hand _hand, _second;
        Vector3 _offset;
        float _twoDist, _twoAngle;
        Hover _hover;
        Coroutine _fly;

        void Start()
        {
            if (!_homeSet) _home = transform.position;
            _hover = Hover.On(gameObject);
            _hover.instanceMaterial = true;
            _hover.range = Mathf.Max(_hover.range, grabRadius * 2.2f);
        }

        bool Grabbing(Hands.Hand h) => h.pinchStarted || (allowGrip && h.grip && h.velocity.magnitude < 1.5f);

        void Update()
        {
            var hands = Hands.I;
            if (hands == null) return;

            if (_hand == null)
            {
                foreach (var h in hands.Both)
                {
                    if (!h.tracked) continue;
                    float d = Vector3.Distance(h.pinchPoint, transform.position);
                    if (Grabbing(h) && d < grabRadius && !Busy(h))
                    {
                        _hand = h;
                        _offset = Vector3.ClampMagnitude(transform.position - h.pinchPoint, 0.02f);
                        Claim(h, this);
                        StopFly();
                        Flying = false;
                        HeldTime = 0;
                        Velocity = Vector3.zero;
                        h.Buzz(0.4f, 0.04f);
                        onGrab?.Invoke(this);
                        break;
                    }
                }
                if (Flying) Coast();
            }
            else
            {
                bool holding = _hand.tracked && (_hand.pinching || (allowGrip && _hand.grip));
                if (!holding)
                {
                    var h = _hand;
                    _hand = null;
                    _second = null;
                    Claim(h, null);
                    h.Buzz(0.2f, 0.02f);
                    onRelease?.Invoke(this);
                    if (throwable && Velocity.magnitude > 0.25f) Flying = true;
                    else if (returnHomeOnRelease) ReturnHome();
                }
                else
                {
                    HeldTime += Time.deltaTime;
                    transform.position = Vector3.Lerp(transform.position, _hand.pinchPoint + _offset, 1f - Mathf.Exp(-Time.deltaTime * 25f));
                    // a short running average, so the release velocity is the motion of the throw and not of one noisy frame
                    Velocity = Vector3.Lerp(Velocity, Vector3.ClampMagnitude(_hand.velocity, 4f), 1f - Mathf.Exp(-Time.deltaTime * 18f));
                    TwoHands(hands);
                }
            }
            if (_hover != null) _hover.boost = _hand != null ? 0.5f : 0f;
        }

        void TwoHands(Hands hands)
        {
            if (onTwoHands == null) return;
            if (_second == null)
            {
                foreach (var h in hands.Both)
                    if (h != _hand && h.tracked && h.pinchStarted && !Busy(h) &&
                        Vector3.Distance(h.pinchPoint, transform.position) < grabRadius * 3f)
                    {
                        _second = h;
                        var v = h.pinchPoint - _hand.pinchPoint;
                        _twoDist = Mathf.Max(0.01f, v.magnitude);
                        _twoAngle = Mathf.Atan2(v.y, Vector3.Dot(v, transform.right)) * Mathf.Rad2Deg;
                        h.Buzz(0.3f, 0.03f);
                    }
            }
            else if (!_second.tracked || !_second.pinching) _second = null;
            else
            {
                var v = _second.pinchPoint - _hand.pinchPoint;
                float angle = Mathf.Atan2(v.y, Vector3.Dot(v, transform.right)) * Mathf.Rad2Deg;
                onTwoHands(this, v.magnitude / _twoDist, Mathf.DeltaAngle(_twoAngle, angle));
            }
        }

        void Coast()
        {
            float dt = Time.deltaTime;
            var p = transform.position + Velocity * dt;
            var from = p - Home;
            if (from.magnitude > leash)
            {
                // the end of the leash: lose the outward part of the motion
                var n = from.normalized;
                p = Home + n * leash;
                Velocity -= n * Mathf.Max(0, Vector3.Dot(Velocity, n));
            }
            transform.position = p;
            Velocity *= Mathf.Exp(-drag * dt);
            if (Velocity.magnitude < 0.04f)
            {
                Flying = false;
                Velocity = Vector3.zero;
                onLand?.Invoke(this);
                if (returnHomeOnRelease) ReturnHome();
            }
        }

        /// <summary>Let go of whatever holds it (the chapter takes over).</summary>
        public void Drop()
        {
            if (_hand != null) Claim(_hand, null);
            _hand = _second = null;
            Flying = false;
        }

        /// <summary>The one shared way home: an eased glide, cancelled by the next grab.</summary>
        public void ReturnHome(float dur = 0.35f)
        {
            StopFly();
            _fly = StartCoroutine(Fly(Home, dur));
        }

        void StopFly() { if (_fly != null) StopCoroutine(_fly); _fly = null; }

        public IEnumerator Fly(Vector3 to, float dur)
        {
            var from = transform.position;
            for (float t = 0; t < 1; t += Time.deltaTime / dur)
            {
                if (_hand != null) yield break;
                transform.position = Vector3.Lerp(from, to, WorldKit.EaseInOut(t));
                yield return null;
            }
            transform.position = to;
        }

        void OnDestroy() { if (_hand != null) Claim(_hand, null); }

        // one object per hand at a time
        static readonly System.Collections.Generic.Dictionary<Hands.Hand, Grabbable> s_Held = new();
        static bool Busy(Hands.Hand h) => s_Held.TryGetValue(h, out var g) && g != null;
        static void Claim(Hands.Hand h, Grabbable g) { s_Held[h] = g; }
    }

    /// <summary>
    /// A fingertip inside a box around it. Fires once on entry (<see cref="onTouch"/>), again if the finger
    /// stays (<see cref="onLongPress"/>), and every frame while it is inside (<see cref="onStroke"/>, with
    /// the fingertip's velocity — for things you brush or flick rather than tap).
    /// </summary>
    public class Touchable : MonoBehaviour
    {
        public Vector3 halfExtents = new Vector3(0.05f, 0.05f, 0.05f);
        public Action<Touchable, Vector3> onTouch;
        public Action<Touchable, Vector3> onLongPress;
        /// <summary>(this, fingertip position, fingertip velocity) every frame a fingertip is inside.</summary>
        public Action<Touchable, Vector3, Vector3> onStroke;
        public float cooldown = 0.5f;
        public float holdTime = 0.7f;
        public bool Pressed { get; private set; }
        public float PressedFor { get; private set; }
        float _next;
        bool _longFired;

        void Start() => Hover.On(gameObject);

        void Update()
        {
            if (Hands.I == null) return;
            Hands.Hand inside = null;
            foreach (var h in Hands.I.Both)
            {
                if (!h.tracked) continue;
                var l = transform.InverseTransformPoint(h.indexTip);
                var s = transform.lossyScale;
                if (Mathf.Abs(l.x * s.x) < halfExtents.x && Mathf.Abs(l.y * s.y) < halfExtents.y && Mathf.Abs(l.z * s.z) < halfExtents.z)
                {
                    inside = h;
                    break;
                }
            }
            if (inside == null) { Pressed = false; PressedFor = 0; _longFired = false; return; }

            if (!Pressed && Time.time >= _next)
            {
                Pressed = true;
                _next = Time.time + cooldown;
                inside.Buzz(0.35f, 0.03f);
                onTouch?.Invoke(this, inside.indexTip);
            }
            if (!Pressed) return;
            PressedFor += Time.deltaTime;
            onStroke?.Invoke(this, inside.indexTip, inside.tipVelocity);
            if (!_longFired && PressedFor >= holdTime)
            {
                _longFired = true;
                inside.Buzz(0.5f, 0.05f);
                onLongPress?.Invoke(this, inside.indexTip);
            }
        }
    }

    /// <summary>
    /// A prop that gives way under a fingertip and springs back. It is pushed out of the finger's way (up to
    /// <see cref="give"/> metres), picks up some of the finger's speed, and settles back where its owner
    /// keeps it. The offset is laid over the owner's own positioning, so chapters can go on animating it.
    /// Use it for everything that looks touchable but is not the step that moves the lesson on.
    /// </summary>
    public class Nudgeable : MonoBehaviour
    {
        public float radius = 0.03f;     // the fingertip touches inside this distance of the centre
        public float give = 0.025f;      // how far it can be pushed from rest
        public float spring = 60f, damping = 9f;
        public bool planar;              // only moves in its parent's XY plane (a tile in a row)
        public bool muted;
        /// <summary>First contact of a touch.</summary>
        public Action<Nudgeable, Hands.Hand> onPoke;
        /// <summary>Every frame while touched: the fingertip's velocity (world).</summary>
        public Action<Nudgeable, Vector3> onNudge;
        public bool Touched { get; private set; }
        public Vector3 Offset => _offset;

        Overlay _overlay;
        Vector3 _offset, _vel;

        public static Nudgeable On(GameObject go, float radius = 0.03f, float give = 0.025f)
        {
            var n = go.GetComponent<Nudgeable>();
            if (n == null) n = go.AddComponent<Nudgeable>();
            n.radius = radius; n.give = give;
            return n;
        }

        void Start() => Hover.On(gameObject);

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.033f);
            var parent = transform.parent;
            bool touched = false;
            if (!muted && Hands.I != null)
            {
                var rest = _overlay.Rest(transform);
                var centre = parent != null ? parent.TransformPoint(rest + _offset) : rest + _offset;
                foreach (var h in Hands.I.Both)
                {
                    if (!h.tracked) continue;
                    var away = centre - h.indexTip;
                    float d = away.magnitude;
                    if (d >= radius) continue;
                    touched = true;
                    // out of the finger's way, and carried along by it
                    var push = (d > 1e-4f ? away / d : Vector3.forward) * (radius - d);
                    var local = parent != null ? parent.InverseTransformVector(push) : push;
                    var tipV = parent != null ? parent.InverseTransformVector(h.tipVelocity) : h.tipVelocity;
                    _offset += local;
                    _vel = Vector3.Lerp(_vel, Vector3.ClampMagnitude(tipV, 1.5f), 0.35f);
                    if (!Touched) { h.Buzz(0.25f, 0.02f); onPoke?.Invoke(this, h); }
                    onNudge?.Invoke(this, h.tipVelocity);
                    break;
                }
            }
            Touched = touched;
            if (!touched)
            {
                _vel += (-spring * _offset - damping * _vel) * dt;
                _offset += _vel * dt;
            }
            if (planar) { _offset.z = 0; _vel.z = 0; }
            _offset = Vector3.ClampMagnitude(_offset, give);
            if (_offset.sqrMagnitude < 1e-9f && _vel.sqrMagnitude < 1e-7f && !touched) { _offset = Vector3.zero; _vel = Vector3.zero; }
            _overlay.Apply(transform, _offset);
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
        public bool Held => _hand != null;

        Hands.Hand _hand;
        float _startAngle, _startValue, _lastClick;

        void Start() => Hover.On(gameObject);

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
                        _lastClick = value;
                        h.Buzz(0.4f, 0.04f);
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
                // a detent every 5 % of the travel, felt in a controller
                if (Mathf.Abs(value - _lastClick) > 0.05f) { _lastClick = value; _hand.Buzz(0.2f, 0.015f); }
            }
            if (pointer != null)
                pointer.localRotation = Quaternion.Euler(0, 0, -Mathf.Lerp(minAngle, maxAngle, value));
        }
    }

    // ---------------------------------------------------------------------------------------------
    // The wordless hint

    public enum Gesture { Poke, Pinch, PinchDrag, Push, Twist }

    /// <summary>
    /// What a wait is waiting for, said without words: which gesture, where, and (for a drag or a push) to
    /// where. Lesson.WaitFor uses it to show a ghost hand doing it once when the wait has gone on a while.
    /// Positions are functions because props move.
    /// </summary>
    public class Cue
    {
        public Gesture gesture;
        public Func<Vector3> at, to;
        /// <summary>Seconds of waiting before the ghost hand first shows.</summary>
        public float ghostAfter = 15f;

        public static Cue Poke(Func<Vector3> at) => new Cue { gesture = Gesture.Poke, at = at };
        public static Cue Pinch(Func<Vector3> at) => new Cue { gesture = Gesture.Pinch, at = at };
        public static Cue Drag(Func<Vector3> from, Func<Vector3> to) => new Cue { gesture = Gesture.PinchDrag, at = from, to = to };
        public static Cue Push(Func<Vector3> from, Func<Vector3> to) => new Cue { gesture = Gesture.Push, at = from, to = to };
        public static Cue Twist(Func<Vector3> at) => new Cue { gesture = Gesture.Twist, at = at };
    }

    /// <summary>
    /// A faint hand that performs a gesture once: the second step of a hint, after the prop's own
    /// beckoning and before any voice. Built from a few slabs sharing one see-through material.
    /// </summary>
    public class GhostHand : MonoBehaviour
    {
        Material _mat;
        Transform _hand, _tip;
        readonly Transform[] _knuckle = new Transform[5], _mid = new Transform[5];
        float _alpha;
        public bool Busy { get; private set; }

        public static GhostHand Create()
        {
            var g = new GameObject("Ghost Hand").AddComponent<GhostHand>();
            g.Build();
            return g;
        }

        void Build()
        {
            // see-through lit material (the additive particle shader needs vertex colours, which the slab mesh has not)
            _mat = Art.Glass(Art.Paper, 0f);
            _hand = new GameObject("Hand").transform;
            _hand.SetParent(transform, false);
            // palm down, fingers along +Z; origin at the knuckle of the index finger
            Part(_hand, new Vector3(0.022f, -0.004f, -0.045f), new Vector3(0.078f, 0.018f, 0.085f));
            float[] x = { 0f, 0.021f, 0.041f, 0.059f };
            float[] len = { 0.042f, 0.046f, 0.043f, 0.034f };
            for (int f = 0; f < 4; f++) Finger(f + 1, new Vector3(x[f], 0, 0), Quaternion.identity, len[f], 0.015f);
            Finger(0, new Vector3(-0.006f, -0.006f, -0.07f), Quaternion.Euler(0, -42f, 0), 0.036f, 0.017f);
            _tip = new GameObject("Tip").transform;
            _tip.SetParent(_mid[1], false);
            _tip.localPosition = new Vector3(0, 0, 0.036f);
            gameObject.SetActive(false);
        }

        void Finger(int i, Vector3 at, Quaternion rot, float len, float w)
        {
            var k = new GameObject("Knuckle").transform;
            k.SetParent(_hand, false);
            k.localPosition = at;
            k.localRotation = rot;
            var k2 = new GameObject("Bend").transform;
            k2.SetParent(k, false);
            Part(k2, new Vector3(0, 0, len * 0.5f), new Vector3(w, w * 0.9f, len));
            var m = new GameObject("Bend").transform;
            m.SetParent(k2, false);
            m.localPosition = new Vector3(0, 0, len);
            Part(m, new Vector3(0, 0, len * 0.42f), new Vector3(w * 0.92f, w * 0.82f, len * 0.84f));
            _knuckle[i] = k2;
            _mid[i] = m;
        }

        void Part(Transform parent, Vector3 at, Vector3 size)
        {
            var go = new GameObject("Part");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.AddComponent<MeshFilter>().sharedMesh = Art.SlabMesh(size.x, size.y, size.z, Mathf.Min(size.x, size.y) * 0.45f);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _mat;
            Art.NoShadows(r);
        }

        /// <summary>pinch 0..1: index and thumb close; open 0..1: flat hand (1) or the other fingers curled (0).</summary>
        void Pose(float pinch, float open)
        {
            float rest = Mathf.Lerp(62f, 6f, open);
            for (int f = 2; f < 5; f++)
            {
                _knuckle[f].localRotation = Quaternion.Euler(rest, 0, 0);
                _mid[f].localRotation = Quaternion.Euler(rest * 0.9f, 0, 0);
            }
            float idx = Mathf.Lerp(Mathf.Lerp(8f, 4f, open), 38f, pinch);
            _knuckle[1].localRotation = Quaternion.Euler(idx, 0, 0);
            _mid[1].localRotation = Quaternion.Euler(idx * 0.9f, 0, 0);
            _knuckle[0].localRotation = Quaternion.Euler(Mathf.Lerp(10f, 2f, pinch), Mathf.Lerp(-8f, 34f, pinch), 0);
            _mid[0].localRotation = Quaternion.Euler(Mathf.Lerp(6f, 22f, pinch), 0, 0);
        }

        /// <summary>Put the index fingertip (or, for a push, the palm) at a world point.</summary>
        void Place(Vector3 world, Quaternion rot)
        {
            transform.rotation = rot;
            transform.position += world - _tip.position;
        }

        void Alpha(float a)
        {
            _alpha = a;
            var c = Color.Lerp(Art.Paper, Art.Mist, 0.5f);
            float k = 0.2f * a;
            _mat.SetColor("_BaseColor", Art.A(c, k));
            _mat.SetColor("_EmissionColor", Art.Emit(c, 0.6f * k));
        }

        public void Hide()
        {
            StopAllCoroutines();
            Busy = false;
            gameObject.SetActive(false);
        }

        /// <summary>Perform the cue once. `facing` is the chapter's facing (z away from the viewer).</summary>
        public void Show(Cue cue, Quaternion facing)
        {
            if (cue == null || cue.at == null) return;
            gameObject.SetActive(true);
            StopAllCoroutines();
            StartCoroutine(Play(cue, facing));
        }

        IEnumerator Play(Cue cue, Quaternion facing)
        {
            Busy = true;
            bool push = cue.gesture == Gesture.Push;
            // a right hand coming in from below and to the right; for a push the palm faces away from the viewer
            var rot = facing * (push ? Quaternion.Euler(-72f, -8f, 0) : Quaternion.Euler(-24f, -20f, 0));
            var back = facing * new Vector3(0.05f, -0.06f, -0.11f);
            Vector3 At() => cue.at();
            Vector3 To() => cue.to != null ? cue.to() : cue.at();
            float pinch = 0, open = push ? 1f : cue.gesture == Gesture.Poke ? 0f : 0.55f;
            Pose(pinch, open);
            Place(At() + back, rot);
            Alpha(0);

            // arrive
            yield return Art.Tween(0.7f, t =>
            {
                Alpha(Mathf.Clamp01(t * 2f));
                Place(At() + back * (1f - WorldKit.EaseInOut(t)) + (push ? facing * Vector3.back * 0.02f : Vector3.zero), rot);
            });

            switch (cue.gesture)
            {
                case Gesture.Poke:
                    yield return Art.Tween(0.2f, t => Place(At() + facing * Vector3.forward * (0.012f * Mathf.Sin(t * Mathf.PI)), rot));
                    yield return new WaitForSeconds(0.3f);
                    break;
                case Gesture.Pinch:
                    yield return Art.Tween(0.3f, t => { Pose(t, open); Place(At(), rot); });
                    yield return new WaitForSeconds(0.6f);
                    yield return Art.Tween(0.25f, t => { Pose(1 - t, open); Place(At(), rot); });
                    break;
                case Gesture.PinchDrag:
                    yield return Art.Tween(0.3f, t => { Pose(t, open); Place(At(), rot); });
                    yield return new WaitForSeconds(0.15f);
                    var a = At();
                    yield return Art.Tween(0.95f, t => Place(Vector3.Lerp(a, To(), WorldKit.EaseInOut(t)), rot));
                    yield return new WaitForSeconds(0.15f);
                    yield return Art.Tween(0.25f, t => { Pose(1 - t, open); Place(To(), rot); });
                    break;
                case Gesture.Push:
                    var p0 = At();
                    yield return Art.Tween(0.5f, t => Place(Vector3.Lerp(p0, To(), Art.EaseOut(t)), rot));
                    yield return new WaitForSeconds(0.2f);
                    break;
                case Gesture.Twist:
                    yield return Art.Tween(0.3f, t => { Pose(t, open); Place(At(), rot); });
                    yield return Art.Tween(1.1f, t =>
                        Place(At(), rot * Quaternion.Euler(0, 0, -55f * Mathf.Sin(t * Mathf.PI * 2f) * (1f - 0.3f * t))));
                    yield return Art.Tween(0.25f, t => { Pose(1 - t, open); Place(At(), rot); });
                    break;
            }

            // leave the way it came
            var end = _tip.position;
            yield return Art.Tween(0.5f, t =>
            {
                Alpha(1f - t);
                Place(end + back * (0.5f * Art.EaseIn(t)), rot);
            });
            Busy = false;
            gameObject.SetActive(false);
        }
    }
}
