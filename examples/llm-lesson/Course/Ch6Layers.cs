using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PicoWorld
{
    /// <summary>
    /// Chapter 6 — layers: a stack of glass negatives. Token vectors (azure = positive, violet = negative)
    /// float within reach; ahead stand twelve very faint panes read by their line-grey edges, four visible
    /// at a time. An open palm pushing forward sends the vectors through three panes; each pane's edge lights
    /// as it is crossed and the bars reshape. Then a corridor of edges extends to dozens of layers and a
    /// counter rolls up to "几千亿个参数".
    /// </summary>
    public class Ch6Layers : Chapter
    {
        public override string Title => "层";

        static readonly string[] Tokens = { "床", "前", "明", "月", "光" };
        const int Dims = 8, LayerCount = 12, PerPush = 3, DeepCount = 34;
        const float ColPitch = 0.07f, BarPitch = 0.011f, BarThick = 0.0065f, BarDepth = 0.006f, BarMax = 0.024f;
        // glass stays very faint (ART.md: alpha ≤ 0.12, three fills on one line of sight); the panes read by their edges
        const float GlassRest = 0.05f, GlassFlash = 0.09f;
        // how visible the n-th pane ahead of the stack is: only four edges at a time
        static readonly float[] DepthFade = { 1f, 0.65f, 0.4f, 0.22f };

        class Pane
        {
            public Transform t;
            public Material ink;
            public Plate glass;
            public Renderer glassR;
            public TextMeshPro label, sub;
            public float flash, alpha, maxAlpha = 1f;
            public float depth = 1f, lab = 1f, subK = 1f;
            public bool crossed;
        }

        Transform _stack, _track, _deepRoot;
        Vector3 _home, _step;
        readonly List<Pane> _panes = new();
        readonly List<Pane> _deep = new();
        readonly Transform[,] _bars = new Transform[Tokens.Length, Dims];
        readonly Renderer[,] _barR = new Renderer[Tokens.Length, Dims];
        readonly float[] _colX = new float[Tokens.Length];
        // signed bar lengths: positive grows right of the column axis (azure), negative left (violet)
        readonly float[,] _len = new float[Tokens.Length, Dims], _lenTo = new float[Tokens.Length, Dims];
        Material _pos, _neg, _axis, _cue;
        Renderer _cueR;
        Chip _counter;
        int _crossed;
        bool _moving, _armed, _running = true;
        float _hover, _pulse;

        public override IEnumerator Play()
        {
            _home = new Vector3(0, -0.09f, L.reach);
            _step = new Vector3(0, 0.15f / (LayerCount - 1), (1.6f - 0.45f) / (LayerCount - 1));

            BuildStack();
            _track = new GameObject("Layers").transform;
            _track.SetParent(Root, false);
            for (int i = 0; i < LayerCount; i++)
                _panes.Add(BuildPane(_track, PaneLocal(i), "第 " + (i + 1) + " 层", true, true));

            StartCoroutine(Tick());
            StartCoroutine(Reveal());

            yield return L.Say("c6_a", "注意力之后，每个词元再各自经过一个前馈网络，把收集到的信息消化一遍。这算一层。");

            _armed = true;
            yield return L.WaitFor(() => _crossed >= LayerCount && !_moving, "c6_hint", "张开手掌，把这串向量往前推。");
            _armed = false;
            L.Sfx("done");

            StartCoroutine(ShowDeeperLayers());
            yield return L.Say("c6_b", "一层，又一层。大模型通常有几十层，每过一层，向量里装下的理解就更多一点。");

            StartCoroutine(CountParameters());
            yield return L.Say("c6_c", "这些层里的每一个可调的数，就是参数。今天的大模型，参数有几千亿个。");
            yield return new WaitForSeconds(1.2f);
            _running = false;
        }

        Vector3 PaneLocal(int i) => _home + new Vector3(0, -0.01f, 0) + _step * (i + 0.67f);

        // ---------------- build ----------------

        void BuildStack()
        {
            _stack = new GameObject("VectorStack").transform;
            _stack.SetParent(Root, false);
            _stack.localPosition = _home;

            _pos = Art.Solid(Art.Azure);
            _neg = Art.Solid(Art.Violet);
            _axis = Art.Flat(Art.Line);

            float mid = (Tokens.Length - 1) * 0.5f, midD = (Dims - 1) * 0.5f, half = Dims * 0.5f * BarPitch;
            for (int c = 0; c < Tokens.Length; c++)
            {
                float x = (c - mid) * ColPitch;
                _colX[c] = x;
                // the zero line of this token's vector; slightly proud of the bars so it is never hidden
                Art.Prim(PrimitiveType.Cube, _stack, new Vector3(x, 0, 0), new Vector3(0.0012f, half * 2f, BarDepth + 0.002f), _axis);
                for (int d = 0; d < Dims; d++)
                {
                    var r = Art.Prim(PrimitiveType.Cube, _stack, new Vector3(x, (midD - d) * BarPitch, 0),
                        new Vector3(0.01f, BarThick, BarDepth), _pos);
                    _bars[c, d] = r.transform;
                    _barR[c, d] = r;
                }
                Art.Label(Tokens[c], _stack, new Vector3(x, -half - 0.017f, -0.004f), 0.22f, Art.Paper);
            }
            Retarget(0);
            for (int c = 0; c < Tokens.Length; c++)
                for (int d = 0; d < Dims; d++) _len[c, d] = _lenTo[c, d];
            LayoutBars(1f);

            // "push me": a thin amber rule above the vectors that breathes while the stack waits for the palm
            _cueR = Art.Rule(_stack, new Vector3(0, half + 0.009f, 0), ColPitch * (Tokens.Length - 1) + 0.05f, 0.0014f, Art.Tinted(Art.Amber));
            _cue = _cueR.sharedMaterial;
            _cueR.enabled = false;

            _counter = Art.Chip("经过 0 / " + LayerCount + " 层", _stack, new Vector3(0, half + 0.03f, -0.004f), Art.ReachBody, Art.Mist);
        }

        Pane BuildPane(Transform parent, Vector3 local, string label, bool detailed, bool withGlass)
        {
            var p = new Pane { alpha = 0 };
            p.t = new GameObject(label ?? "Layer").transform;
            p.t.SetParent(parent, false);
            p.t.localPosition = local;

            if (withGlass)
            {
                // an unlit card with true alpha (a lit transparent adds its emission in full and turns the
                // stack into a grey slab); no depth write, so the edges of the sheets behind stay visible
                p.glass = Art.Plate(p.t, Vector3.zero, 0.46f, 0.2f, 0.004f, Art.A(Art.Line, GlassRest), Art.A(Art.Line, 0f));
                p.glassR = p.glass.GetComponent<Renderer>();
                p.glassR.sharedMaterial.SetFloat("_ZWrite", 0);
            }

            // the edge of the pane: this, not the fill, is what makes "one sheet after another" readable
            p.ink = Art.Additive(Art.Line);
            const float w = 0.23f, h = 0.1f;
            var frame = Line(p.t, new[]
            {
                new Vector3(-w, -h, 0), new Vector3(w, -h, 0), new Vector3(w, h, 0), new Vector3(-w, h, 0),
            }, 0.0014f, p.ink);
            frame.loop = true;

            if (label != null)
                p.label = Art.Label(label, p.t, new Vector3(-0.16f, 0.083f, -0.002f), 0.15f, Art.Paper);
            if (detailed)
                p.sub = Art.Label("注意力 + 前馈", p.t, new Vector3(0.145f, 0.083f, -0.002f), 0.12f, Art.Mist);
            ApplyPane(p);
            return p;
        }

        // ---------------- per frame ----------------

        IEnumerator Tick()
        {
            while (_running)
            {
                float dt = Time.deltaTime, k = 1f - Mathf.Exp(-dt * 7f);
                bool near = HandNear(out bool push);
                _hover = Mathf.MoveTowards(_hover, near ? 1f : 0f, dt * 5f);
                _pulse = Mathf.MoveTowards(_pulse, 0f, dt * 2.5f);
                if (push) StartCoroutine(Push());

                LayoutBars(k);
                // pigment only: a hand nearby brings the bars to full colour; crossing a layer runs a line of light down the axes
                Art.Paint(_pos, Color.Lerp(Art.Slate, Art.Azure, 0.8f + 0.2f * _hover));
                Art.Paint(_neg, Color.Lerp(Art.Slate, Art.Violet, 0.8f + 0.2f * _hover));
                _axis.SetColor("_BaseColor", Color.Lerp(Art.Line, Art.Lit(Art.Azure), _pulse));

                bool waiting = _armed && !_moving && _crossed < LayerCount;
                if (_cueR.enabled != waiting) _cueR.enabled = waiting;
                if (waiting) _cue.SetColor("_BaseColor", Color.Lerp(Art.Tinted(Art.Amber), Art.Lit(Art.Amber), 0.3f + 0.7f * Art.Breath()));

                for (int i = 0; i < _panes.Count; i++)
                {
                    var p = _panes[i];
                    int rank = i - _crossed;
                    float depth = p.crossed ? 1f : rank < DepthFade.Length ? DepthFade[Mathf.Max(rank, 0)] : 0f;
                    float lab = !p.crossed && rank <= 0 ? 1f : 0f;   // one label at a time: the sheet the stack is about to enter
                    float sub = p.crossed || rank <= 0 ? 1f : 0f;
                    p.depth = Mathf.MoveTowards(p.depth, depth, dt * 2.5f);
                    p.lab = Mathf.MoveTowards(p.lab, lab, dt * 2.5f);
                    p.subK = Mathf.MoveTowards(p.subK, sub, dt * 2.5f);
                    p.flash = Mathf.MoveTowards(p.flash, 0, dt * 1.6f);
                    ApplyPane(p);
                }
                foreach (var p in _deep) { p.flash = Mathf.MoveTowards(p.flash, 0, dt * 1.2f); ApplyPane(p); }
                yield return null;
            }
        }

        void LayoutBars(float k)
        {
            for (int c = 0; c < Tokens.Length; c++)
                for (int d = 0; d < Dims; d++)
                {
                    float v = _len[c, d] = Mathf.Lerp(_len[c, d], _lenTo[c, d], k);
                    var tr = _bars[c, d];
                    tr.localScale = new Vector3(Mathf.Max(0.0012f, Mathf.Abs(v)), BarThick, BarDepth);
                    var lp = tr.localPosition;
                    lp.x = _colX[c] + v * 0.5f;
                    tr.localPosition = lp;
                    var want = v >= 0f ? _pos : _neg;
                    if (_barR[c, d].sharedMaterial != want) _barR[c, d].sharedMaterial = want;
                }
        }

        static void ApplyPane(Pane p)
        {
            float own = Mathf.Clamp01(p.alpha) * p.maxAlpha;
            float a = own * p.depth;
            bool show = a > 0.002f;
            if (p.t.gameObject.activeSelf != show) p.t.gameObject.SetActive(show);
            if (!show) return;

            if (p.glassR != null)
            {
                // fill only on the three nearest sheets; a sheet the stack has passed keeps no fill once its flash is over
                float ga = Mathf.Lerp(p.crossed ? 0f : GlassRest, GlassFlash, p.flash) * a;
                bool fill = ga > 0.004f && (p.depth > 0.35f || p.flash > 0.01f);
                if (p.glassR.enabled != fill) p.glassR.enabled = fill;
                if (fill)
                {
                    var g = Color.Lerp(Art.Line, Art.Azure, p.flash);
                    g.a = ga;
                    p.glass.Fill(g);
                }
            }
            var ink = Color.Lerp(Art.Line, Art.Lit(Art.Azure), p.flash);
            ink.a = Mathf.Lerp(0.85f, 1f, p.flash) * a;
            p.ink.SetColor("_BaseColor", ink);
            if (p.label != null) p.label.alpha = own * p.lab;
            if (p.sub != null) p.sub.alpha = own * p.subK;
        }

        bool HandNear(out bool push)
        {
            push = false;
            bool near = false;
            var hands = Hands.I;
            if (hands == null || _stack == null) return false;
            foreach (var h in hands.Both)
            {
                if (!h.tracked) continue;
                var l = Root.InverseTransformPoint(h.palm) - _stack.localPosition;
                var o = new Vector3(Mathf.Max(0, Mathf.Abs(l.x) - 0.18f), Mathf.Max(0, Mathf.Abs(l.y) - 0.07f), Mathf.Max(0, Mathf.Abs(l.z) - 0.02f));
                if (o.magnitude > 0.12f) continue;
                if (h.open) near = true;
                float fwd = Vector3.Dot(h.velocity, Root.forward);
                // ignore tracking-jump spikes (> 5 m/s)
                if (_armed && !_moving && h.open && _crossed < LayerCount && fwd > 0.4f && h.velocity.magnitude < 5f)
                    push = true;
            }
            return near;
        }

        // ---------------- the push ----------------

        IEnumerator Push()
        {
            _moving = true;
            L.Sfx("whoosh");
            int first = _crossed;
            int last = Mathf.Min(first + PerPush, LayerCount);
            Vector3 a = _home, b = _home + _step * (last - first);

            for (float t = 0; t < 1; t += Time.deltaTime / 1.1f)
            {
                _stack.localPosition = Vector3.Lerp(a, b, WorldKit.EaseInOut(t));
                for (int i = first; i < last; i++)
                {
                    var p = _panes[i];
                    if (!p.crossed && _stack.localPosition.z >= (_track.localPosition + p.t.localPosition).z) Cross(i);
                }
                yield return null;
            }
            _stack.localPosition = b;
            for (int i = first; i < last; i++) if (!_panes[i].crossed) Cross(i);
            Burst.Spawn(_stack.position, Art.Azure, 16);
            yield return new WaitForSeconds(0.2f);

            // the corridor glides back so the stack is in reach again; the panes behind it fade away
            Vector3 ta = _track.localPosition, tb = ta - (b - a);
            for (float t = 0; t < 1; t += Time.deltaTime / 0.9f)
            {
                float e = WorldKit.EaseInOut(t);
                _stack.localPosition = Vector3.Lerp(b, a, e);
                _track.localPosition = Vector3.Lerp(ta, tb, e);
                for (int i = first; i < last; i++) _panes[i].alpha = 1f - Mathf.Clamp01(e * 1.7f);
                yield return null;
            }
            _stack.localPosition = a;
            _track.localPosition = tb;
            for (int i = first; i < last; i++) _panes[i].alpha = 0;
            _moving = false;
        }

        void Cross(int i)
        {
            var p = _panes[i];
            p.crossed = true;
            p.flash = 1f;
            _crossed++;
            _pulse = 1f;
            L.Sfx("snap", 0.75f + 0.04f * i, 0.55f);
            Retarget(i + 1);
            _counter.Set("经过 " + _crossed + " / " + LayerCount + " 层");
        }

        /// <summary>
        /// The representation after a given number of layers: every number in every token's vector moves —
        /// lengths change and some flip sign (azure = positive, violet = negative).
        /// </summary>
        void Retarget(int layer)
        {
            for (int c = 0; c < Tokens.Length; c++)
                for (int d = 0; d < Dims; d++)
                {
                    float n = Mathf.Sin(c * 1.7f + d * 2.3f + layer * 1.13f + 1.5f * Mathf.Sin(d * 0.9f + layer * 0.61f + c));
                    _lenTo[c, d] = (n >= 0f ? 1f : -1f) * (0.006f + BarMax * Mathf.Abs(n));
                }
        }

        // ---------------- staging ----------------

        IEnumerator Reveal()
        {
            yield return Art.Arrive(_stack, 0.5f);
            L.Sfx("pop", 0.9f, 0.5f);
            for (int i = 0; i < _panes.Count; i++)
            {
                StartCoroutine(FadePane(_panes[i], 0, 1, 0.5f));
                yield return new WaitForSeconds(0.12f);
            }
        }

        static IEnumerator FadePane(Pane p, float a, float b, float dur)
        {
            for (float t = 0; t < 1; t += Time.deltaTime / dur) { p.alpha = Mathf.Lerp(a, b, WorldKit.EaseInOut(t)); yield return null; }
            p.alpha = b;
        }

        /// <summary>After the twelve, a long corridor of fainter layers appears ahead: real models have dozens.</summary>
        IEnumerator ShowDeeperLayers()
        {
            _deepRoot = new GameObject("DeeperLayers").transform;
            _deepRoot.SetParent(Root, false);
            var step = new Vector3(0, 0.006f, 0.09f);
            for (int j = 0; j < DeepCount; j++)
            {
                string label = j == 0 ? "第 13 层" : null;
                // only the three nearest sheets get a fill; the rest of the corridor is edges alone
                var p = BuildPane(_deepRoot, PaneLocal(0) + step * j, label, j == 0, j < 3);
                p.maxAlpha = Mathf.Lerp(0.9f, 0.15f, j / (DeepCount - 1f));
                _deep.Add(p);
            }
            for (int j = 0; j < _deep.Count; j++)
            {
                StartCoroutine(FadePane(_deep[j], 0, 1, 0.4f));
                _deep[j].flash = 0.6f;
                yield return new WaitForSeconds(0.05f);
            }
            L.Sfx("whoosh", 0.7f, 0.5f);
        }

        IEnumerator CountParameters()
        {
            var num = Art.Label("", Root, new Vector3(0, 0.27f, L.read), Art.ReadTitle, Art.Paper);
            var sub = Art.Label("参数：层里每一个可调的数", Root, new Vector3(0, 0.205f, L.read), Art.ReadSmall, Art.Mist);
            sub.alpha = 0;
            num.alpha = 0;
            StartCoroutine(Sparkle(3.4f));
            StartCoroutine(Lesson.FadeText(num, 0, 1, 0.3f));

            const float dur = 2.6f;
            for (float t = 0; t < 1; t += Time.deltaTime / dur)
            {
                float e = t * t;
                double v = System.Math.Pow(10.0, 1.0 + 10.6 * e);
                num.text = ((long)v).ToString("N0");
                yield return null;
            }
            yield return Lesson.FadeText(num, 1, 0, 0.25f);
            num.text = "≈ 几千亿个参数";
            L.Sfx("done", 0.8f, 0.6f);
            StartCoroutine(Lesson.FadeText(sub, 0, 1, 0.6f));
            yield return Lesson.FadeText(num, 0, 1, 0.5f);
        }

        /// <summary>Tiny sparks inside the layers: the adjustable numbers.</summary>
        IEnumerator Sparkle(float dur)
        {
            var all = new List<Pane>();
            foreach (var p in _deep) if (p.maxAlpha > 0.2f) all.Add(p);
            if (all.Count == 0) yield break;
            float end = Time.time + dur;
            while (Time.time < end)
            {
                var p = all[Random.Range(0, all.Count)];
                var at = p.t.TransformPoint(new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(-0.08f, 0.08f), 0));
                Burst.Spawn(at, Art.Azure, 5);
                p.flash = Mathf.Max(p.flash, 0.35f);
                yield return new WaitForSeconds(0.07f);
            }
        }

        // ---------------- helpers ----------------

        static LineRenderer Line(Transform parent, Vector3[] pts, float width, Material m)
        {
            var go = new GameObject("Line");
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.positionCount = pts.Length;
            lr.SetPositions(pts);
            lr.widthMultiplier = width;
            lr.sharedMaterial = m;
            lr.startColor = lr.endColor = Color.white;
            lr.numCapVertices = 2;
            lr.numCornerVertices = 2;
            Art.NoShadows(lr);
            return lr;
        }
    }
}
