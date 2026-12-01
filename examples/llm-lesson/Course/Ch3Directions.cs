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
            StartCoroutine(RingLoop());
            StartCoroutine(HandleLoop());

            yield return L.WaitFor(() => _snapped, "c3_hint", "抓起这段位移，把它的起点搭到“国王”上。");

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
            root.gameObject.SetActive(false);
            _pts[name] = new Point { t = root, core = core, ring = ring, label = label };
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

            // first renderer = tail knob, a matte amber bead (Grabbable brightens it when the hand is near)
            Art.Prim(PrimitiveType.Sphere, _arrow, Vector3.zero, Vector3.one * 0.014f, Art.Solid(Art.Amber));

            var shaft = Art.Prim(PrimitiveType.Cylinder, _arrow, Vector3.zero, Vector3.zero, lit).transform;
            shaft.localRotation = rot;

            var head = new GameObject("Head").transform;
            head.SetParent(_arrow, false);
            head.localRotation = rot;
            head.gameObject.AddComponent<MeshFilter>().sharedMesh = ConeMesh(20);
            var headR = head.gameObject.AddComponent<MeshRenderer>();
            headR.sharedMaterial = lit;
            Art.NoShadows(headR);

            // a thin ring around the tail breathes while the arrow waits to be picked up
            _handle = Circle(_arrow, Art.Additive(Art.Lit(Art.Amber)), 0.013f, 0.0011f);
            _handle.startColor = _handle.endColor = new Color(1f, 1f, 1f, 0f);

            var label = Art.Label("男 → 女", _arrow, dir * len * 0.5f + new Vector3(0, -0.02f, 0), Art.ReachBody, Art.Amber);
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
            if ((local - Centre).magnitude > 0.3f) g.StartCoroutine(g.Fly(Root.TransformPoint(_pts["男人"].t.localPosition), 0.4f));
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
