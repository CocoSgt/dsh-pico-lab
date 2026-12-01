using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PicoWorld
{
    /// <summary>
    /// Ch3 方向 — a small meaning space within reach: 男孩/女孩, 男人/女人, 国王/王后.
    /// Drawn as a star chart: small solid points, hairline axes with ticks. The 男人→女人 displacement is a thin amber arrow you pick up and set down on 国王; its head lands by 王后.
    /// </summary>
    public class Ch3Directions : Chapter
    {
        public override string Title => "方向";

        // space centre in Root-local coordinates (x right, y up, z forward), within arm reach
        static readonly Vector3 Centre = new Vector3(0f, -0.055f, 0.35f);
        // the "男 → 女" displacement, the same everywhere in this space
        static readonly Vector3 G = new Vector3(0.10f, 0.012f, 0.025f);

        // star-chart proportions (metres)
        const float DotSize = 0.009f, RingRadius = 0.0105f, LabelUp = 0.025f;
        const float WordSize = Art.TileChar * 0.75f;   // the words are the content here: between tile and value size

        class Point
        {
            public Transform t;
            public Renderer core;
            public LineRenderer ring;
            public TextMeshPro label;
            public Point neighbour;      // the nearest other word in this space
            public LineRenderer link;    // hairline to it, shown while a finger is on the point
            public float lit;
            public Nudgeable nudge;
        }

        readonly Dictionary<string, Point> _pts = new();
        readonly List<LineRenderer> _axes = new();
        readonly List<Vector3> _axisEnds = new();
        Vector3 _corner;
        Transform _ticks;
        Material _dotMat, _ringMat, _lineMat;
        Transform _arrow;
        LineRenderer _handle;
        Grabbable _grab;
        LineRenderer _ring;
        Material _queenDot, _queenRing;
        bool _snapped;
        bool _ringPulse;
        bool _snapping;

        // interaction polish: the arrow beckons towards 国王 and shows where it would land; the chart's
        // points answer a fingertip; a second hand can bend the arrow, which always springs back
        Transform _body;                 // everything visible of the arrow (turned / stretched by two hands)
        Overlay _beckon;                 // the arrow's own small motion, laid over wherever it rests
        Vector3 _lean;
        bool _waitOver;
        LineRenderer _previewLine, _previewLand;
        float _previewA;
        float _twist, _stretch = 1f;
        readonly List<Point> _all = new();
        Material _linkMat;

        public override IEnumerator Play()
        {
            BuildSpace();
            yield return Appear();

            // the displacement grows from 男人 to 女人 while the line is spoken
            StartCoroutine(GrowArrow());
            yield return L.Say("c3_a", "位置有意思，方向也有。从“男人”到“女人”，是空间里的一段位移。");

            _grab = _arrow.gameObject.AddComponent<Grabbable>();
            _grab.grabRadius = 0.08f;
            _grab.onGrab = _ => { _ringPulse = true; L.Sfx("pop", 1.1f, 0.6f); };
            _grab.onRelease = OnRelease;
            // a second hand can turn and stretch the arrow while it is held; let go and it is 男→女 again
            _grab.onTwoHands = (_, stretch, twist) =>
            {
                _stretch = Mathf.Clamp(stretch, 0.6f, 1.7f);
                _twist = Mathf.Clamp(twist, -150f, 150f);
            };
            StartCoroutine(RingLoop());
            StartCoroutine(HandleLoop());
            StartCoroutine(BeckonLoop());

            yield return L.WaitFor(() => _snapped, "c3_hint", "这段位移，也可以搭到“国王”身上试试。", 25f,
                Cue.Drag(() => _arrow.position, () => _pts["国王"].t.position));
            _waitOver = true;

            yield return new WaitForSeconds(0.4f);
            var formula = Art.Label("国王 − 男人 + 女人 ≈ 王后", Root, new Vector3(0f, 0.14f, L.read), Art.ReadTitle);
            formula.alpha = 0;
            StartCoroutine(Lesson.FadeText(formula, 0, 1, 0.8f));
            yield return L.Say("c3_b", "国王，减去男人，加上女人。落点离“王后”最近。");

            // 王后 goes back to being an ordinary point; the same direction also runs from 男孩 to 女孩
            StartCoroutine(QueenSettle());
            StartCoroutine(GhostParallel("男孩", "女孩"));
            yield return L.Say("c3_c", "没有人教过模型什么是性别。这个方向，是从语言的用法里自己长出来的。");
            yield return new WaitForSeconds(1.0f);
        }

        // ---------------------------------------------------------------- build

        void BuildSpace()
        {
            _dotMat = Art.Flat(Art.Paper);
            _ringMat = Art.Flat(Art.Line);
            _lineMat = Art.Flat(Art.Line);

            // the chart: three hairline axes with ticks, and a very faint grid on the back plane
            _corner = Centre + new Vector3(-0.24f, -0.09f, -0.02f);
            _axisEnds.Add(new Vector3(0.44f, 0, 0));
            _axisEnds.Add(new Vector3(0, 0.2f, 0));
            _axisEnds.Add(new Vector3(0, 0, 0.12f));
            for (int i = 0; i < _axisEnds.Count; i++) _axes.Add(Seg(Root, _lineMat, 0.0014f, _corner, _corner));

            _ticks = new GameObject("Ticks").transform;
            _ticks.SetParent(Root, false);
            const float step = 0.04f, tick = 0.005f;
            for (int i = 1; i <= 11; i++)
                Seg(_ticks, _lineMat, 0.001f, _corner + new Vector3(i * step, 0, 0), _corner + new Vector3(i * step, tick, 0));
            for (int i = 1; i <= 5; i++)
                Seg(_ticks, _lineMat, 0.001f, _corner + new Vector3(0, i * step, 0), _corner + new Vector3(tick, i * step, 0));
            for (int i = 1; i <= 3; i++)
                Seg(_ticks, _lineMat, 0.001f, _corner + new Vector3(0, 0, i * step), _corner + new Vector3(0, tick, i * step));

            var gridMat = Art.Flat(Color.Lerp(Art.Void, Art.Line, 0.38f));
            var back = _corner + new Vector3(0, 0, 0.12f);
            for (int i = 1; i <= 4; i++)
                Seg(_ticks, gridMat, 0.0008f, back + new Vector3(i * 0.11f, 0, 0), back + new Vector3(i * 0.11f, 0.2f, 0));
            for (int i = 1; i <= 2; i++)
                Seg(_ticks, gridMat, 0.0008f, back + new Vector3(0, i * 0.1f, 0), back + new Vector3(0.44f, i * 0.1f, 0));

            // a few faint background specks so the chart reads as a volume (one shared material, no glow)
            var dustMat = Art.Flat(Art.Dim);
            var rnd = new System.Random(3);
            for (int i = 0; i < 24; i++)
            {
                var p = Centre + new Vector3((float)rnd.NextDouble() * 0.46f - 0.23f, (float)rnd.NextDouble() * 0.2f - 0.09f,
                    (float)rnd.NextDouble() * 0.08f + 0.03f);
                Art.Prim(PrimitiveType.Sphere, _ticks, p, Vector3.one * 0.002f, dustMat);
            }
            _ticks.gameObject.SetActive(false);

            AddPair("男孩", "女孩", new Vector3(-0.21f, -0.07f, -0.01f), Vector3.zero);
            AddPair("男人", "女人", new Vector3(-0.14f, 0.03f, -0.03f), Vector3.zero);
            // 王后 sits close to, not exactly on, 国王 + (女人 − 男人)
            AddPair("国王", "王后", new Vector3(0.03f, -0.05f, 0.0f), new Vector3(0.008f, -0.007f, 0.004f));

            // target ring around 国王 (shown while the arrow is held): a thin paper-white circle, not a second amber
            var ringGo = new GameObject("Target").transform;
            ringGo.SetParent(Root, false);
            ringGo.localPosition = _pts["国王"].t.localPosition;
            _ring = Circle(ringGo, Art.Additive(Color.white), 0.025f, 0.0014f);
            SetRing(_ring, 0f);

            // where the arrow would lie if its tail were set on 国王: a hairline and a small landing circle,
            // paper white and very faint (never a second amber). Shown only while a hand is near the arrow.
            var king = _pts["国王"].t.localPosition;
            var previewMat = Art.Additive(Color.white);
            _previewLine = Seg(Root, previewMat, 0.0016f, king, king + G);
            var land = new GameObject("Landing").transform;
            land.SetParent(Root, false);
            land.localPosition = king + G;
            _previewLand = Circle(land, previewMat, 0.012f, 0.0012f);
            SetPreview(0f);

            // every point knows its nearest neighbour: touching a word shows what it sits next to
            _linkMat = Art.Additive(Color.white);
            foreach (var p in _all)
            {
                float best = float.MaxValue;
                foreach (var q in _all)
                {
                    if (q == p) continue;
                    float d = Vector3.Distance(p.t.localPosition, q.t.localPosition);
                    if (d < best) { best = d; p.neighbour = q; }
                }
                p.link = Seg(Root, _linkMat, 0.0012f, p.t.localPosition, p.neighbour.t.localPosition);
                p.link.startColor = p.link.endColor = Art.A(Art.Paper, 0f);
                p.link.enabled = false;
            }
            StartCoroutine(PointLoop());
        }

        void SetPreview(float a)
        {
            _previewA = a;
            bool on = a > 0.004f;
            if (_previewLine.enabled != on) { _previewLine.enabled = on; _previewLand.enabled = on; }
            if (!on) return;
            var c = Art.A(Art.Paper, Mathf.Clamp01(a));
            _previewLine.startColor = _previewLine.endColor = c;
            _previewLand.startColor = _previewLand.endColor = c;
        }

        /// <summary>
        /// The chart answers a curious finger: a touched point gives way and springs back (Nudgeable), swells
        /// a little, and a hairline shows the word it sits closest to — nearness is the meaning of this space.
        /// </summary>
        IEnumerator PointLoop()
        {
            while (true)
            {
                float dt = Time.deltaTime;
                foreach (var p in _all)
                {
                    bool touched = p.nudge != null && p.nudge.Touched;
                    p.lit = Mathf.MoveTowards(p.lit, touched ? 1f : 0f, dt * (touched ? 6f : 1.4f));
                    bool on = p.lit > 0.01f && p.t.gameObject.activeSelf;
                    if (p.link.enabled != on) p.link.enabled = on;
                    p.core.transform.localScale = Vector3.one * (DotSize * (1f + 0.5f * p.lit));
                    if (!on) continue;
                    p.link.SetPosition(0, p.t.localPosition);
                    p.link.SetPosition(1, p.neighbour.t.localPosition);
                    p.link.startColor = p.link.endColor = Art.A(Art.Paper, 0.55f * p.lit);
                }
                yield return null;
            }
        }

        void AddPair(string a, string b, Vector3 offA, Vector3 jitterB)
        {
            AddPoint(a, Centre + offA);
            AddPoint(b, Centre + offA + G + jitterB);
        }

        void AddPoint(string name, Vector3 local)
        {
            var root = new GameObject("Pt " + name).transform;
            root.SetParent(Root, false);
            root.localPosition = local;
            // a small solid point with a hairline ring, label always on the same side (above)
            var core = Art.Prim(PrimitiveType.Sphere, root, Vector3.zero, Vector3.one * DotSize, _dotMat);
            var ring = Circle(root, _ringMat, RingRadius, 0.0009f);
            var label = Art.Label(name, root, new Vector3(0, LabelUp, 0), WordSize);
            // it gives way under a fingertip and springs back; quiet on approach (the arrow is what beckons)
            var hover = Hover.On(root.gameObject);
            hover.tick = false;
            hover.glow = false;
            var nudge = Nudgeable.On(root.gameObject, 0.02f, 0.018f);
            nudge.onPoke = (_, __) => L.Sfx("tick", 0.8f, 0.3f);
            root.gameObject.SetActive(false);
            var pt = new Point { t = root, core = core, ring = ring, label = label, nudge = nudge };
            _pts[name] = pt;
            _all.Add(pt);
        }

        IEnumerator Appear()
        {
            // the axes draw themselves from the corner, then the ticks and the points settle in one by one
            yield return Art.Tween(0.4f, k =>
            {
                float e = Art.EaseOut(k);
                for (int i = 0; i < _axes.Count; i++) _axes[i].SetPosition(1, _corner + _axisEnds[i] * e);
            });
            _ticks.gameObject.SetActive(true);

            string[] order = { "男孩", "女孩", "男人", "女人", "国王", "王后" };
            for (int i = 0; i < order.Length; i++)
            {
                var p = _pts[order[i]];
                p.t.gameObject.SetActive(true);
                StartCoroutine(Art.Arrive(p.t, 0.45f));
                yield return new WaitForSeconds(0.1f);
            }
            yield return new WaitForSeconds(0.55f);
        }

        // ---------------------------------------------------------------- arrow

        IEnumerator GrowArrow()
        {
            var tail = _pts["男人"].t.localPosition;
            _arrow = new GameObject("Arrow 男→女").transform;
            _arrow.SetParent(Root, false);
            _arrow.localPosition = tail;

            var dir = G.normalized;
            float len = G.magnitude;
            var rot = Quaternion.FromToRotation(Vector3.up, dir);
            // the arrow is the one amber light of this chapter: thin, so it may glow
            var lit = Art.Flat(Art.Lit(Art.Amber));

            // everything visible hangs under one node, so two hands can turn and stretch the arrow without
            // moving the thing the Grabbable holds
            _body = new GameObject("Body").transform;
            _body.SetParent(_arrow, false);

            // first renderer = tail knob, a matte amber bead (Grabbable brightens it when the hand is near)
            var beadMat = Art.Solid(Art.Amber);
            Art.Prim(PrimitiveType.Sphere, _body, Vector3.zero, Vector3.one * 0.014f, beadMat);

            var shaft = Art.Prim(PrimitiveType.Cylinder, _body, Vector3.zero, Vector3.zero, lit).transform;
            shaft.localRotation = rot;

            // a small collar on the shaft: something for finger and thumb to close on
            var grip = Art.Prim(PrimitiveType.Cylinder, _body, dir * len * 0.4f, Vector3.zero, beadMat).transform;
            grip.localRotation = rot;
            StartCoroutine(Art.Tween(0.5f, k => { if (grip != null) grip.localScale = new Vector3(0.0105f, 0.0065f, 0.0105f) * Art.EaseOut(k); }));

            var head = new GameObject("Head").transform;
            head.SetParent(_body, false);
            head.localRotation = rot;
            head.gameObject.AddComponent<MeshFilter>().sharedMesh = ConeMesh(20);
            var headR = head.gameObject.AddComponent<MeshRenderer>();
            headR.sharedMaterial = lit;
            Art.NoShadows(headR);

            // a thin ring around the tail breathes while the arrow waits to be picked up
            _handle = Circle(_body, Art.Additive(Art.Lit(Art.Amber)), 0.013f, 0.0011f);
            _handle.startColor = _handle.endColor = new Color(1f, 1f, 1f, 0f);

            var label = Art.Label("男 → 女", _body, dir * len * 0.5f + new Vector3(0, -0.02f, 0), Art.ReachBody, Art.Amber);
            label.alpha = 0;

            const float headLen = 0.02f, headW = 0.0095f, shaftD = 0.004f;
            for (float t = 0; t < 1; t += Time.deltaTime / 1.2f)
            {
                float k = WorldKit.EaseInOut(t);
                float l = Mathf.Max(0.001f, (len - headLen) * k);
                shaft.localPosition = dir * l * 0.5f;
                shaft.localScale = new Vector3(shaftD, l * 0.5f, shaftD);
                head.localPosition = dir * l;
                head.localScale = new Vector3(headW, headLen, headW) * Mathf.Clamp01(k * 3f);
                label.alpha = Mathf.Clamp01(k * 2f - 1f);
                yield return null;
            }
            shaft.localPosition = dir * (len - headLen) * 0.5f;
            shaft.localScale = new Vector3(shaftD, (len - headLen) * 0.5f, shaftD);
            head.localPosition = dir * (len - headLen);
            head.localScale = new Vector3(headW, headLen, headW);
            label.alpha = 1;
            L.Sfx("whoosh", 1.2f, 0.5f);

            // a hairline copy stays between 男人 and 女人 once the arrow is picked up
            Seg(Root, _lineMat, 0.0014f, tail, tail + G);
        }

        IEnumerator HandleLoop()
        {
            float a = 0;
            while (!_snapped && _handle != null)
            {
                float want = _ringPulse ? 0f : 0.3f + 0.5f * Art.Breath();
                a = Mathf.MoveTowards(a, want, Time.deltaTime * 2.5f);
                _handle.startColor = _handle.endColor = new Color(1f, 1f, 1f, a);
                yield return null;
            }
            if (_handle != null) _handle.gameObject.SetActive(false);
        }

        void OnRelease(Grabbable g)
        {
            _ringPulse = false;
            if (_snapped) return;
            var king = _pts["国王"].t.position;
            if (Vector3.Distance(g.transform.position, king) <= 0.06f)
            {
                _snapped = true;
                g.enabled = false;
                StartCoroutine(Snap(g, king));
                return;
            }
            // dropped too far away from the space: bring it back
            var local = Root.InverseTransformPoint(g.transform.position);
            if ((local - Centre).magnitude > 0.3f)
            {
                g.Home = Root.TransformPoint(_pts["男人"].t.localPosition);
                g.ReturnHome(0.4f);
            }
        }

        /// <summary>
        /// The arrow asks to be moved without a word: every few seconds it slides a short way towards 国王 and
        /// comes back (further when the wait drags on); a hand coming near is met half way, and the place it
        /// would land shows faintly on 国王. A second hand's turn / stretch is applied here and eased away
        /// again when it lets go: the direction was learned, it is not yours to change.
        /// </summary>
        IEnumerator BeckonLoop()
        {
            float clock = 1.5f, twist = 0, stretch = 1f, preview = 0;
            while (_arrow != null && !_snapped && !_waitOver)
            {
                float dt = Time.deltaTime;
                bool held = _grab != null && _grab.Held;
                var king = _pts["国王"].t.localPosition;

                // two hands
                bool two = held && _grab.TwoHanded;
                float k = 1f - Mathf.Exp(-dt * (two ? 20f : 7f));
                twist = Mathf.Lerp(twist, two ? _twist : 0f, k);
                stretch = Mathf.Lerp(stretch, two ? _stretch : 1f, k);
                if (!two) { _twist = 0; _stretch = 1f; }
                _body.localRotation = Quaternion.AngleAxis(twist, Vector3.forward);
                _body.localScale = Vector3.one * stretch;

                float near = held ? 1f : Reach.Nearness(_arrow.position, 0.05f, 0.22f);
                if (!held && !_snapping)
                {
                    // the slide towards 国王: one soft out-and-back every 4.2 s
                    clock += dt;
                    float phase = Mathf.Repeat(clock, 4.2f) / 1.1f;
                    float pulse = phase < 1f ? Mathf.Sin(phase * Mathf.PI) : 0f;
                    pulse *= pulse;
                    var rest = _beckon.Rest(_arrow);
                    var to = king - rest;
                    var slide = to.sqrMagnitude > 1e-6f ? to.normalized * (0.02f * (1f + L.Urge) * pulse * (1f - near)) : Vector3.zero;
                    // meeting the hand
                    var want = Vector3.zero;
                    if (near > 0.001f)
                    {
                        Reach.Nearest(_arrow.position, out _, out var point);
                        want = Vector3.ClampMagnitude(Root.InverseTransformVector(point - _arrow.position), 0.014f) * near;
                    }
                    _lean = Vector3.Lerp(_lean, want, 1f - Mathf.Exp(-dt * 7f));
                    _beckon.Apply(_arrow, slide + _lean);
                    preview = Mathf.MoveTowards(preview, Mathf.Max(0.32f * near, 0.14f * pulse * (1f + L.Urge)), dt * 1.2f);
                }
                else
                {
                    _lean = Vector3.zero;
                    // in the hand: the landing place stays up, a little clearer as the tail nears 国王
                    float d = Vector3.Distance(Root.InverseTransformPoint(_arrow.position), king);
                    preview = Mathf.MoveTowards(preview, 0.3f + 0.3f * Mathf.Clamp01(1f - (d - 0.05f) / 0.2f), dt * 1.5f);
                }
                SetPreview(preview);
                yield return null;
            }
            // settled (or the wait was given up): the arrow is itself again and the preview goes
            float t0 = twist, s0 = stretch, a0 = _previewA;
            yield return Art.Tween(0.35f, e =>
            {
                if (_body == null) return;
                _body.localRotation = Quaternion.AngleAxis(Mathf.Lerp(t0, 0, e), Vector3.forward);
                _body.localScale = Vector3.one * Mathf.Lerp(s0, 1f, e);
                SetPreview(a0 * (1f - e));
            });
            SetPreview(0f);
        }

        IEnumerator Snap(Grabbable g, Vector3 king)
        {
            _snapping = true;
            yield return g.Fly(king, 0.18f);
            L.Sfx("snap");

            // the head lands by 王后: for this moment the landing point is amber too
            yield return new WaitForSeconds(0.25f);
            var q = _pts["王后"];
            L.Sfx("done");
            Burst.Spawn(q.t.position, Art.Amber, 24);
            _queenDot = Art.Flat(Art.Lit(Art.Amber));
            _queenRing = Art.Flat(Art.Lit(Art.Amber));
            q.core.sharedMaterial = _queenDot;
            q.ring.sharedMaterial = _queenRing;
            var paper = q.label.color;
            var amber = Art.Ink(Art.Amber);
            yield return Art.Tween(0.8f, k =>
            {
                q.t.localScale = Vector3.one * (1f + 0.12f * Art.EaseOut(k) + 0.18f * Mathf.Sin(k * Mathf.PI));
                q.label.color = Color.Lerp(paper, amber, Art.EaseOut(k));
            });
            q.t.localScale = Vector3.one * 1.12f;
            _snapping = false;
        }

        /// <summary>王后 returns to an ordinary chart point, so the arrow is again the only amber.</summary>
        IEnumerator QueenSettle()
        {
            while (_snapping) yield return null;
            if (_queenDot == null) yield break;
            var q = _pts["王后"];
            var lit = Art.Lit(Art.Amber);
            var from = q.label.color;
            var s0 = q.t.localScale;
            yield return Art.Tween(0.7f, k =>
            {
                float e = WorldKit.EaseInOut(k);
                _queenDot.SetColor("_BaseColor", Color.Lerp(lit, Art.Paper, e));
                _queenRing.SetColor("_BaseColor", Color.Lerp(lit, Art.Line, e));
                q.label.color = Color.Lerp(from, Art.Paper, e);
                q.t.localScale = Vector3.Lerp(s0, Vector3.one, e);
            });
        }

        IEnumerator RingLoop()
        {
            float a = 0;
            while (!_snapped)
            {
                float want = 0;
                if (_ringPulse && _arrow != null)
                {
                    float d = Vector3.Distance(_arrow.position, _ring.transform.position);
                    float near = Mathf.Clamp01(1f - (d - 0.05f) / 0.15f);
                    want = 0.08f + 0.06f * Art.Breath() + 0.18f * near;
                }
                a = Mathf.MoveTowards(a, want, Time.deltaTime * 0.8f);
                SetRing(_ring, a);
                yield return null;
            }
            for (; a > 0; a -= Time.deltaTime * 0.5f)
            {
                SetRing(_ring, a);
                yield return null;
            }
            _ring.gameObject.SetActive(false);
        }

        static void SetRing(LineRenderer lr, float a)
        {
            lr.startColor = lr.endColor = Art.A(Art.Paper, Mathf.Clamp01(a * 2.6f));
        }

        IEnumerator GhostParallel(string a, string b)
        {
            // the same displacement again, as a quiet mist-grey arrow (the amber one stays the only light)
            var p0 = _pts[a].t.localPosition;
            var p1 = _pts[b].t.localPosition;
            var dir = (p1 - p0).normalized;
            const float headLen = 0.014f, headW = 0.006f;
            var end = p1 - dir * (headLen + DotSize);
            var start = p0 + dir * DotSize;
            var mat = Art.Flat(Art.Mist);
            var lr = Seg(Root, mat, 0.0018f, start, start);
            var head = new GameObject("Head").transform;
            head.SetParent(Root, false);
            head.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
            head.localScale = Vector3.zero;
            head.gameObject.AddComponent<MeshFilter>().sharedMesh = ConeMesh(20);
            var hr = head.gameObject.AddComponent<MeshRenderer>();
            hr.sharedMaterial = mat;
            Art.NoShadows(hr);
            yield return Art.Tween(1.0f, t =>
            {
                var p = Vector3.Lerp(start, end, WorldKit.EaseInOut(t));
                lr.SetPosition(1, p);
                head.localPosition = p;
                head.localScale = new Vector3(headW, headLen, headW) * Mathf.Clamp01(t * 3f);
            });
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>A hairline with an explicit material (opaque lines take their colour from the material).</summary>
        static LineRenderer Seg(Transform parent, Material mat, float width, params Vector3[] pts)
        {
            var go = new GameObject("Line");
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.sharedMaterial = mat;
            lr.positionCount = pts.Length;
            lr.SetPositions(pts);
            lr.widthMultiplier = width;
            lr.numCapVertices = 4;
            lr.startColor = lr.endColor = Color.white;
            Art.NoShadows(lr);
            return lr;
        }

        /// <summary>A thin closed circle in the parent's XY plane (faces the viewer like text).</summary>
        static LineRenderer Circle(Transform parent, Material mat, float radius, float width)
        {
            const int n = 28;
            var pts = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                pts[i] = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0);
            }
            var lr = Seg(parent, mat, width, pts);
            lr.loop = true;
            lr.numCapVertices = 0;
            return lr;
        }

        /// <summary>Unit cone: base radius 1 at y = 0, tip at y = 1.</summary>
        static Mesh ConeMesh(int seg)
        {
            var v = new List<Vector3>();
            var tri = new List<int>();
            v.Add(new Vector3(0, 1, 0));   // 0 tip
            v.Add(Vector3.zero);           // 1 base centre
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                v.Add(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)));
            }
            for (int i = 0; i < seg; i++)
            {
                int a = 2 + i, b = 2 + (i + 1) % seg;
                tri.Add(0); tri.Add(b); tri.Add(a);
                tri.Add(1); tri.Add(a); tri.Add(b);
            }
            var m = new Mesh { name = "Cone" };
            m.SetVertices(v);
            m.SetTriangles(tri, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
