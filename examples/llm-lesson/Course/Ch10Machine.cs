using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PicoWorld
{
    /// <summary>
    /// Chapter 10 — the whole machine, drawn as the overview of an assembly line. The props of the earlier
    /// chapters come back as five small slate stations on one hairline rail (切词 → 向量 → 注意力 × 多层 →
    /// 概率 → 采样); each comes out of the dark as the narration names it. The player pulls a lever within
    /// reach; one mote of amber light then runs the rail again and again, the rule under each station lights
    /// as it passes, and every run sets one more token of the sentence above the line.
    ///
    /// The lever is a real switch: it can be pulled, pushed back, or tapped, and the line stops and resumes
    /// with it (what has been written stays). Each station answers a fingertip by replaying its own step once.
    /// </summary>
    public class Ch10Machine : Chapter
    {
        public override string Title => "全景";

        /// <summary>One material of a station and the two colours it moves between (unnamed yet → named).</summary>
        class Part
        {
            public Material m;
            public Color off, on;
            public bool solid;
        }

        class Station
        {
            public Transform t;
            public float x;
            public readonly List<Part> parts = new();
            public readonly List<Plate> panes = new();
            public Material rule;
            public Tile tile;
            public TextMeshPro label;
            public float lit, litTarget, flash;
            // answering a hand: `touch` lights the rule azure for a replay, `hover` is how near a hand is
            public float touch, hover;
            public bool busy;
            public Hover hov;
            public readonly List<Transform> items = new(), edges = new();
            public readonly List<float> h = new();
        }

        const string FreshHex = "#DB9A48";   // Art.Ink(Art.Amber): the token that was just written

        static readonly string[] Tokens =
            { "大模型", "就是", "这样", "，", "一次", "一个", "词元", "地", "，", "写出", "了", "这句话", "。" };

        const float Span = 0.46f;          // conduit half-length
        const float LeverDrop = 0.08f;     // how far the pinch must travel down

        Transform _pipe;
        readonly List<Station> _st = new();
        Material _conduitMat, _feedMat, _slotMat;
        float _conduitLit, _onGlow;
        Transform _pulse;
        TextMeshPro _sampleLabel;
        readonly List<Transform> _panes = new();

        // lever
        Transform _lever, _pivot, _knob;
        Material _knobMat;
        float _leverFrac;          // 0 up .. 1 down
        bool _leverActive, _on;    // _on: the switch has been thrown at least once (what the lesson waits for)
        bool _running;             // the switch is on right now
        bool _leverBusy, _touchArmed = true;
        Hands.Hand _leverHand;
        float _pinchStartY, _startFrac;
        float _leverNear, _beckonNext, _beckonT = -1f, _offFor, _pulseScale;

        TextMeshPro _sentence;
        int _written;
        bool _stopPulse;
        float _master = 1f;

        public override IEnumerator Play()
        {
            Build();
            StartCoroutine(Appear());

            const string a = "现在，把你拆开过的每一步连起来：切词，变成向量，注意力，一层又一层，算出概率，选一个词元，再接着来。";
            var light = StartCoroutine(LightAlong(a));
            yield return L.Say("c10_a", a);
            yield return light;

            _leverActive = true;
            // the wordless hint: a hand takes the handle and brings it down towards you
            var cue = Cue.Drag(() => _knob.position, () => _lever.TransformPoint(new Vector3(0, 0.012f, -0.085f)));
            yield return L.WaitFor(() => _on, "c10_hint", "这条线还没接通，开关就在手边。", 25f, cue);
            if (!_on) yield return ThrowLever(true);   // the wait was skipped: the switch still goes over
            L.Sfx("snap");
            Burst.Spawn(_knob.position, Art.Amber, 30);

            StartCoroutine(Run());
            yield return new WaitUntil(() => _written >= Tokens.Length);
            yield return new WaitForSeconds(1.0f);

            yield return L.Say("c10_b", "这就是一个大模型。没有魔法，只有你刚才亲手做过的每一步，在极大的规模上一遍遍重复。");
            yield return new WaitForSeconds(0.6f);

            // slow fade: the machine dims, the sentence lingers a moment longer
            _leverActive = false;
            _leverHand = null;
            var texts = Root.GetComponentsInChildren<TextMeshPro>();
            for (float t = 0; t < 1; t += Time.deltaTime / 3f)
            {
                float e = WorldKit.EaseInOut(t);
                _master = 1f - e;
                foreach (var tx in texts)
                    if (tx != null && tx != _sentence) tx.alpha = Mathf.Min(tx.alpha, 1f - e);
                if (_sentence != null) _sentence.alpha = 1f - WorldKit.EaseInOut(Mathf.Clamp01(t * 1.6f - 0.6f));
                yield return null;
            }
            _stopPulse = true;
        }

        // ------------------------------------------------------------------ build

        const float PipeZ = 0.44f;

        void Build()
        {
            _pipe = new GameObject("Pipeline").transform;
            _pipe.SetParent(Root, false);
            // within reach (33-45 cm): the whole line is pulled in from 0.62 m and scaled by the same
            // ratio, so it covers the same angle as before and every station is a hand's reach away
            _pipe.localPosition = new Vector3(0, 0f, PipeZ);
            _pipe.localScale = Vector3.one * (PipeZ / 0.62f);

            // the rail: one hairline behind the stations
            _conduitMat = Art.Flat(Art.Slate);
            Art.Prim(PrimitiveType.Cube, _pipe, new Vector3(0, 0, 0.012f), new Vector3(Span * 2f, 0.0016f, 0.0016f), _conduitMat);

            string[] names = { "切词", "向量", "注意力 × 多层", "概率", "采样" };
            for (int i = 0; i < 5; i++)
            {
                var s = new Station { x = -0.36f + 0.18f * i };
                s.t = new GameObject("Station " + names[i]).transform;
                s.t.SetParent(_pipe, false);
                s.t.localPosition = new Vector3(s.x, 0, 0);
                // the rule under a station is what lights when the mote of light passes it
                s.rule = Art.Rule(s.t, new Vector3(0, -0.052f, 0), 0.05f, 0.0016f, Art.Slate).sharedMaterial;
                s.label = Art.Label(names[i], s.t, new Vector3(0, -0.076f, 0), 0.17f, Art.Mist);
                s.label.alpha = 0;
                _st.Add(s);

                // a fingertip on a station replays that one step; a hand coming near is met half way
                int idx = i;
                var touch = s.t.gameObject.AddComponent<Touchable>();
                touch.halfExtents = new Vector3(0.07f, 0.06f, 0.09f);
                touch.cooldown = 1.2f;
                touch.onTouch = (_, __) =>
                {
                    if (!s.busy && s.litTarget >= 1f && _master > 0.99f) StartCoroutine(Replay(idx));
                };
                var hov = Hover.On(s.t.gameObject);
                hov.range = 0.24f;
                hov.full = 0.08f;
                hov.lean = 0.012f;
                hov.onNear = v => s.hover = s.litTarget >= 1f ? v : 0f;
                hov.muted = true;   // until the narration has named the station
                s.hov = hov;
            }

            // 切词: a short row of movable type
            {
                var s = _st[0];
                var m = SolidPart(s, Art.Slate);
                for (int k = 0; k < 4; k++)
                {
                    var r = Art.Slab(s.t, new Vector3(-0.0375f + 0.025f * k, 0, 0), 0.018f, 0.027f, 0.008f, Art.Slate);
                    r.sharedMaterial = m;
                    s.items.Add(r.transform);
                }
            }

            // 向量: a string of numbers as bars above and below a baseline (azure = positive, violet = negative)
            {
                var s = _st[1];
                var pos = FlatPart(s, Art.Ink(Art.Azure));
                var neg = FlatPart(s, Art.Ink(Art.Violet));
                float[] v = { 0.6f, -0.3f, 0.9f, -0.7f, 0.2f, 0.5f, -0.45f };
                for (int k = 0; k < v.Length; k++)
                {
                    float h = Mathf.Abs(v[k]) * 0.035f + 0.003f;
                    var bar = Art.Prim(PrimitiveType.Cube, s.t, new Vector3(-0.036f + 0.012f * k, Mathf.Sign(v[k]) * h * 0.5f, 0),
                        new Vector3(0.006f, h, 0.003f), v[k] > 0 ? pos : neg);
                    s.items.Add(bar.transform);
                    s.h.Add(Mathf.Sign(v[k]) * h);
                }
            }

            // 注意力 × 多层: three faint panes, with sight lines between a row of dots on the front one
            {
                var s = _st[2];
                for (int k = 2; k >= 0; k--)
                {
                    var pane = Art.Plate(s.t, new Vector3(0.006f * k, 0.004f * k, 0.014f * k), 0.11f, 0.08f, 0.006f,
                        Art.A(Art.Slate, 0.16f), Art.A(Art.Line, 0.9f));
                    s.panes.Add(pane);
                    _panes.Add(pane.transform);
                }
                _panes.Reverse();   // index 0 = front pane, as FanPanes expects
                var dot = FlatPart(s, Art.Paper);
                var dots = new Vector3[5];
                for (int k = 0; k < 5; k++)
                {
                    dots[k] = new Vector3(-0.04f + 0.02f * k, -0.022f, -0.003f);
                    Art.Prim(PrimitiveType.Sphere, s.t, dots[k], Vector3.one * 0.006f, dot);
                }
                var arc = FlatPart(s, Art.Ink(Art.Azure));
                int[,] arcs = { { 4, 1 }, { 4, 2 }, { 3, 0 }, { 2, 0 } };
                for (int k = 0; k < arcs.GetLength(0); k++)
                {
                    var p0 = dots[arcs[k, 0]];
                    var p1 = dots[arcs[k, 1]];
                    var lr = Art.Stroke(s.t, k < 2 ? 0.0024f : 0.0012f, Art.Azure);
                    lr.sharedMaterial = arc;
                    lr.positionCount = 16;
                    float hgt = 0.012f + 0.009f * Mathf.Abs(arcs[k, 0] - arcs[k, 1]);
                    for (int q = 0; q < 16; q++)
                    {
                        float u = q / 15f;
                        lr.SetPosition(q, Vector3.Lerp(p0, p1, u) + new Vector3(0, Mathf.Sin(u * Mathf.PI) * hgt, 0));
                    }
                }
            }

            // 概率: slate columns, each with an azure edge of light on top — the bars of chapter 7
            {
                var s = _st[3];
                var body = SolidPart(s, Art.SlateHi);
                var edge = FlatPart(s, Art.Lit(Art.Azure));
                float[] h = { 0.06f, 0.034f, 0.02f, 0.012f, 0.007f };
                for (int k = 0; k < h.Length; k++)
                {
                    float x = -0.032f + 0.016f * k;
                    var col = Art.Prim(PrimitiveType.Cube, s.t, new Vector3(x, -0.03f + h[k] * 0.5f, 0), new Vector3(0.01f, h[k], 0.006f), body);
                    var top = Art.Prim(PrimitiveType.Cube, s.t, new Vector3(x, -0.03f + h[k] + 0.0008f, 0), new Vector3(0.011f, 0.0016f, 0.007f), edge);
                    s.items.Add(col.transform);
                    s.edges.Add(top.transform);
                    s.h.Add(h[k]);
                }
            }

            // 采样: one token tile; it shows whichever token was just chosen
            {
                var s = _st[4];
                s.tile = Art.Tile(s.t, "", Vector3.zero, 0.075f, 0.045f, 0.012f, 0.2f);
                _sampleLabel = s.tile.label;
                _sampleLabel.rectTransform.sizeDelta = new Vector2(0.1f, 0.06f);
            }

            // the mote of light that runs the line
            _pulse = Art.Prim(PrimitiveType.Sphere, _pipe, new Vector3(-Span, 0, 0.012f), Vector3.one * 0.011f,
                Art.Flat(Art.Lit(Art.Amber))).transform;
            _pulse.gameObject.SetActive(false);

            // sentence above the pipeline, laid out in full but invisible until written
            _sentence = Art.Label(SentenceText(0), _pipe, new Vector3(0, 0.14f, 0.05f), Art.ReadBody, Art.Paper);
            _sentence.rectTransform.sizeDelta = new Vector2(1.2f, 0.1f);

            BuildLever();
            ApplyStations();

            _pipe.gameObject.SetActive(false);
        }

        void BuildLever()
        {
            var lever = new GameObject("Lever").transform;
            _lever = lever;
            lever.SetParent(Root, false);
            lever.localPosition = new Vector3(0.19f, -0.17f, 0.34f);   // beside the subtitle card, not under it

            // base plate with a slot; the slot turns azure once the line is running
            var basePlate = Art.Slab(lever, new Vector3(0, -0.006f, 0), 0.06f, 0.05f, 0.012f, Art.Slate, 0.008f);
            basePlate.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            _slotMat = Art.Flat(Art.Line);
            Art.Prim(PrimitiveType.Cube, lever, new Vector3(0, 0.0005f, 0), new Vector3(0.005f, 0.0016f, 0.038f), _slotMat);

            _pivot = new GameObject("Pivot").transform;
            _pivot.SetParent(lever, false);
            Art.Prim(PrimitiveType.Cylinder, _pivot, new Vector3(0, 0.045f, 0), new Vector3(0.006f, 0.045f, 0.006f),
                Art.Solid(Art.SlateHi));
            _knobMat = Art.Solid(Art.SlateHi);
            _knob = Art.Prim(PrimitiveType.Sphere, _pivot, new Vector3(0, 0.09f, 0), Vector3.one * 0.026f, _knobMat).transform;
            // a short crossbar through the head: something for a thumb and a finger to close on
            var bar = Art.Prim(PrimitiveType.Cylinder, _pivot, new Vector3(0, 0.09f, 0), new Vector3(0.011f, 0.024f, 0.011f), _knobMat);
            bar.transform.localRotation = Quaternion.Euler(0, 0, 90f);
            SetLever(0);

            // a hairline feed from the lever to the start of the rail
            var from = lever.localPosition + new Vector3(-0.03f, 0, 0.02f);
            var to = _pipe.localPosition + _pipe.localScale.x * new Vector3(-Span, 0, 0.012f);
            var mid = new Vector3(to.x, from.y, (from.z + to.z) * 0.5f);   // runs low, under the station labels, then rises to the rail
            var feed = Art.Stroke(Root, 0.0014f, Art.Slate);
            _feedMat = feed.sharedMaterial;
            feed.positionCount = 20;
            for (int q = 0; q < 20; q++)
            {
                float u = q / 19f;
                feed.SetPosition(q, Vector3.Lerp(Vector3.Lerp(from, mid, u), Vector3.Lerp(mid, to, u), u));
            }
        }

        void SetLever(float frac)
        {
            _leverFrac = Mathf.Clamp01(frac);
            // from leaning slightly toward you (up) to lying toward you (down)
            _pivot.localRotation = Quaternion.Euler(Mathf.Lerp(-15f, -90f, _leverFrac), 0, 0);
        }

        /// <summary>The colour a part rests at before the narration has named its station.</summary>
        static Color Unnamed(Color c) => Color.Lerp(Art.Void, c, 0.28f);

        static Material SolidPart(Station s, Color c)
        {
            var m = Art.Solid(Unnamed(c));
            s.parts.Add(new Part { m = m, off = Unnamed(c), on = c, solid = true });
            return m;
        }

        static Material FlatPart(Station s, Color c)
        {
            var m = Art.Flat(Unnamed(c));
            s.parts.Add(new Part { m = m, off = Unnamed(c), on = c });
            return m;
        }

        static string SentenceText(int n, int fresh = -1)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < Tokens.Length; i++)
            {
                if (i == n) sb.Append("<alpha=#00>");
                if (i == fresh) sb.Append("<color=").Append(FreshHex).Append('>').Append(Tokens[i]).Append("</color>");
                else sb.Append(Tokens[i]);
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ sequence

        IEnumerator Appear()
        {
            _pipe.gameObject.SetActive(true);
            yield return Art.Arrive(_pipe, 0.6f);
        }

        /// <summary>Light each station when the narration reaches its name.</summary>
        IEnumerator LightAlong(string line)
        {
            var clip = Resources.Load<AudioClip>("Narration/c10_a");
            float dur = clip != null ? clip.length : 0.8f + line.Length * 0.2f;
            string[] cue = { "切词", "向量", "注意力", "概率", "选一个" };
            float t0 = Time.time + 0.3f;   // subtitle fade-in before the voice starts
            int layersAt = line.IndexOf("一层又一层", System.StringComparison.Ordinal);
            bool layersDone = false;
            for (int i = 0; i < cue.Length; i++)
            {
                float at = t0 + dur * Mathf.Max(0, line.IndexOf(cue[i], System.StringComparison.Ordinal)) / line.Length;
                while (Time.time < at)
                {
                    if (!layersDone && i == 3 && Time.time > t0 + dur * layersAt / line.Length)
                    {
                        layersDone = true;
                        StartCoroutine(FanPanes());
                    }
                    yield return null;
                }
                if (i == 3 && !layersDone) { layersDone = true; StartCoroutine(FanPanes()); }
                LightStation(i);
            }
        }

        void LightStation(int i)
        {
            var s = _st[i];
            s.litTarget = 1f;
            s.flash = 1f;
            _conduitLit = (i + 1) / 5f;
            StartCoroutine(Lesson.FadeText(s.label, 0, 1f, 0.5f));
            L.Sfx("pop", 0.9f + 0.08f * i, 0.5f);
        }

        /// <summary>The stacked panes fan out and close again: one layer, then another.</summary>
        IEnumerator FanPanes(bool flash = true)
        {
            var s = _st[2];
            if (flash) s.flash = 1f;
            for (float t = 0; t < 1; t += Time.deltaTime / 1.6f)
            {
                float k = Mathf.Sin(t * Mathf.PI);
                for (int p = 0; p < _panes.Count; p++)
                    _panes[p].localPosition = new Vector3(0.006f * p, 0.004f * p, 0.014f * p * (1f + 1.6f * k));
                yield return null;
            }
            for (int p = 0; p < _panes.Count; p++)
                _panes[p].localPosition = new Vector3(0.006f * p, 0.004f * p, 0.014f * p);
        }

        /// <summary>
        /// Pulse after pulse runs through the machine; each run writes one token. While the switch is off the
        /// mote stops where it is and fades; switched on again it carries on from there.
        /// </summary>
        IEnumerator Run()
        {
            _pulse.gameObject.SetActive(true);
            int k = 0;
            while (!_stopPulse)
            {
                bool writing = k < Tokens.Length;
                float dur = writing ? Mathf.Lerp(1.3f, 0.55f, k / (Tokens.Length - 1f)) : 1.6f;
                int nextStation = 0;
                float t = 0;
                while (t < 1f && !_stopPulse)
                {
                    if (_running)
                    {
                        t += Time.deltaTime / dur;
                        float x = Mathf.Lerp(-Span, Span, Mathf.Clamp01(t));
                        _pulse.localPosition = new Vector3(x, 0, 0.012f);
                        while (nextStation < _st.Count && x >= _st[nextStation].x - 0.03f)
                        {
                            _st[nextStation].flash = 1f;
                            nextStation++;
                        }
                    }
                    yield return null;
                }
                while (!_running && !_stopPulse) yield return null;
                if (_stopPulse) break;

                if (writing)
                {
                    _sampleLabel.text = Tokens[k];
                    yield return FlyToken(k);
                    _written = k + 1;
                    _sentence.text = SentenceText(k + 1, k);
                    L.Sfx(k == Tokens.Length - 1 ? "done" : "pop", 1f + 0.03f * k, 0.6f);
                    if (k == Tokens.Length - 1) _sentence.text = SentenceText(Tokens.Length);
                }
                k++;
            }
            _pulse.gameObject.SetActive(false);
        }

        /// <summary>
        /// One station plays its own step once, small, under a rule of azure light — the others stay quiet.
        /// </summary>
        IEnumerator Replay(int i)
        {
            var s = _st[i];
            s.busy = true;
            s.touch = 1f;
            L.Sfx("pop", 1f + 0.06f * i, 0.35f);
            switch (i)
            {
                case 0:   // the type comes apart and closes up again
                    yield return Art.Tween(0.7f, t =>
                    {
                        float k = Mathf.Sin(t * Mathf.PI);
                        for (int n = 0; n < s.items.Count; n++)
                            s.items[n].localPosition = new Vector3((-0.0375f + 0.025f * n) * (1f + 0.4f * k), 0, 0);
                    });
                    break;
                case 1:   // a ripple runs along the string of numbers
                    yield return Art.Tween(0.9f, t =>
                    {
                        float env = Mathf.Sin(t * Mathf.PI);
                        for (int n = 0; n < s.items.Count; n++)
                        {
                            float w = 1f + 0.45f * env * Mathf.Sin(t * Mathf.PI * 3f - n * 0.9f);
                            float hh = Mathf.Max(0.002f, Mathf.Abs(s.h[n]) * w);
                            s.items[n].localScale = new Vector3(0.006f, hh, 0.003f);
                            s.items[n].localPosition = new Vector3(-0.036f + 0.012f * n, Mathf.Sign(s.h[n]) * hh * 0.5f, 0);
                        }
                    });
                    break;
                case 2:   // the sheets fan out, and their edges light one after another, front to back
                    StartCoroutine(FanPanes(false));
                    for (int n = s.panes.Count - 1; n >= 0; n--)
                    {
                        var pane = s.panes[n];
                        pane.Border(Art.Lit(Art.Azure));
                        yield return new WaitForSeconds(0.2f);
                        pane.Border(Art.A(Art.Line, 0.9f));
                    }
                    yield return new WaitForSeconds(1.0f);
                    break;
                case 3:   // the distribution is worked out again: flat for a moment, then peaked as before
                    float mean = 0;
                    foreach (var v in s.h) mean += v;
                    mean /= Mathf.Max(1, s.h.Count);
                    yield return Art.Tween(1.0f, t =>
                    {
                        float k = Mathf.Sin(t * Mathf.PI);
                        for (int n = 0; n < s.items.Count; n++)
                        {
                            float x = -0.032f + 0.016f * n;
                            float hh = Mathf.Lerp(s.h[n], mean, 0.8f * k);
                            s.items[n].localScale = new Vector3(0.01f, hh, 0.006f);
                            s.items[n].localPosition = new Vector3(x, -0.03f + hh * 0.5f, 0);
                            s.edges[n].localPosition = new Vector3(x, -0.03f + hh + 0.0008f, 0);
                        }
                    });
                    break;
                default:  // the chosen token is lifted and set down again
                    yield return Art.Tween(0.55f, t =>
                        s.tile.transform.localPosition = new Vector3(0, 0.014f * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI), 0));
                    s.tile.transform.localPosition = Vector3.zero;
                    L.Sfx("snap", 1.1f, 0.3f);
                    break;
            }
            s.busy = false;
        }

        IEnumerator FlyToken(int k)
        {
            // where this token sits in the (fully laid out) sentence
            _sentence.ForceMeshUpdate();
            int first = 0;
            for (int i = 0; i < k; i++) first += Tokens[i].Length;
            int last = first + Tokens[k].Length - 1;
            var info = _sentence.textInfo;
            Vector3 target = _sentence.transform.position;
            if (last < info.characterCount)
            {
                var a = info.characterInfo[first];
                var b = info.characterInfo[last];
                target = _sentence.transform.TransformPoint((a.bottomLeft + b.topRight) * 0.5f);
            }

            var fly = Art.Label(Tokens[k], Root, Vector3.zero, 0.2f, Art.Amber);
            fly.transform.position = _st[4].t.position + _st[4].t.TransformVector(new Vector3(0, 0, -0.012f));
            fly.transform.rotation = _sentence.transform.rotation;
            var from = fly.transform.position;
            float dur = Mathf.Lerp(0.45f, 0.25f, k / (Tokens.Length - 1f));
            for (float t = 0; t < 1; t += Time.deltaTime / dur)
            {
                float e = WorldKit.EaseInOut(t);
                fly.transform.position = Vector3.Lerp(from, target, e) + Vector3.up * Mathf.Sin(e * Mathf.PI) * 0.03f;
                fly.fontSize = Mathf.Lerp(0.2f, Art.ReadBody, e);
                yield return null;
            }
            Destroy(fly.gameObject);
        }

        // ------------------------------------------------------------------ per frame

        void Update()
        {
            float dt = Time.deltaTime;
            foreach (var s in _st)
            {
                s.lit = Mathf.MoveTowards(s.lit, s.litTarget, dt * 1.5f);
                s.flash = Mathf.MoveTowards(s.flash, 0f, dt * 2.2f);
                s.touch = Mathf.MoveTowards(s.touch, s.busy ? 1f : 0f, dt * 1.6f);
                if (s.hov != null) s.hov.muted = s.litTarget < 1f || _master < 0.99f;
            }
            _onGlow = Mathf.MoveTowards(_onGlow, _running ? 1f : 0f, dt * 2f);
            // the mote fades where it stands while the switch is off
            _pulseScale = Mathf.MoveTowards(_pulseScale, _running ? 1f : 0f, dt * 4f);
            if (_pulse != null) _pulse.localScale = Vector3.one * (0.011f * _pulseScale);
            ApplyStations();
            UpdateLever(dt);
        }

        /// <summary>Paint every station from its state. `_master` takes the whole line down at the end.</summary>
        void ApplyStations()
        {
            foreach (var s in _st)
            {
                float k = WorldKit.EaseInOut(s.lit);
                foreach (var p in s.parts)
                {
                    var c = Color.Lerp(Art.Void, Color.Lerp(p.off, p.on, k), _master);
                    if (p.solid) Art.Paint(p.m, c); else p.m.SetColor("_BaseColor", c);
                }
                foreach (var pane in s.panes) pane.Alpha(Mathf.Lerp(0.3f, 1f, k) * _master);
                // the passing mote: the rule under the station is a line of amber light for a moment
                var rule = Color.Lerp(Color.Lerp(Art.Slate, Art.Line, k), Art.Lit(Art.Amber), s.flash);
                // a replay asked for by a finger is the model's own light (azure); a hand merely near shows faintly
                rule = Color.Lerp(rule, Art.Lit(Art.Azure), Mathf.Max(s.touch, 0.4f * s.hover) * (1f - s.flash));
                s.rule.SetColor("_BaseColor", Color.Lerp(Art.Void, rule, _master));
                if (s.tile != null)
                {
                    s.tile.Focus(Art.Amber, s.flash * k);
                    s.tile.Dim(1f - k * _master);
                }
            }
            if (_conduitMat != null)
                _conduitMat.SetColor("_BaseColor", Color.Lerp(Art.Void, Color.Lerp(Art.Slate, Art.Line, _conduitLit), _master));
            var live = Color.Lerp(Art.Line, Art.Lit(Art.Azure), _onGlow);
            if (_feedMat != null)
                _feedMat.SetColor("_BaseColor", Color.Lerp(Art.Void, Color.Lerp(Art.Slate, Art.Ink(Art.Azure), _onGlow), _master));
            if (_slotMat != null) _slotMat.SetColor("_BaseColor", Color.Lerp(Art.Void, live, _master));
        }

        /// <summary>Switch the line on or off. What has been written stays; the mote carries on from where it stopped.</summary>
        void SetRunning(bool on)
        {
            if (_running == on) return;
            _running = on;
            if (on) _on = true;
            L.Sfx("snap", on ? 1f : 0.7f, 0.5f);
        }

        void UpdateLever(float dt)
        {
            if (_knob == null) return;

            // The handle is amber only while it is the thing to reach for: before the first throw, and again
            // whenever the line has been switched off.
            bool waiting = _leverActive && !_running;
            float near = _leverActive ? Reach.Nearness(_knob.position, 0.03f, 0.16f) : 0f;
            _leverNear = Mathf.Lerp(_leverNear, near, 1f - Mathf.Exp(-dt * 9f));
            if (waiting)
                Art.Paint(_knobMat, Color.Lerp(Art.SlateHi, Art.Amber * 0.74f, Mathf.Max(_leverNear, 0.55f + 0.45f * Art.Breath())));
            else
                // thrown: the handle hands the amber over to the mote of light and goes back to slate
                Art.Paint(_knobMat, Color.Lerp(Art.Void, Color.Lerp(Art.Amber * 0.74f, Art.SlateHi, _onGlow), _master));

            if (!_leverActive || _leverBusy) return;

            // left off for a long time while there is still a sentence to write: it goes back on by itself
            _offFor = _on && !_running && _leverHand == null && _written < Tokens.Length ? _offFor + dt : 0f;
            if (_offFor > 30f) { _offFor = 0f; StartCoroutine(ThrowLever(true)); return; }

            var hs = Hands.I;
            float rest = _running ? 1f : 0f;
            if (_leverHand != null)
            {
                if (!_leverHand.tracked || !_leverHand.pinching)
                {
                    // let go part way: it falls to whichever side it is nearer
                    _leverHand = null;
                    StartCoroutine(ThrowLever(_leverFrac > 0.5f));
                    return;
                }
                float drop = _pinchStartY - _leverHand.pinchPoint.y;
                SetLever(_startFrac + drop / LeverDrop);
                if (!_running && _leverFrac >= 0.999f) { SetRunning(true); _leverHand.Buzz(0.5f, 0.05f); _leverHand = null; }
                else if (_running && _leverFrac <= 0.001f) { SetRunning(false); _leverHand.Buzz(0.5f, 0.05f); _leverHand = null; }
                return;
            }

            if (hs != null)
            {
                bool anyClose = false;
                foreach (var h in hs.Both)
                {
                    if (!h.tracked) continue;
                    float dTip = Vector3.Distance(h.indexTip, _knob.position);
                    if (dTip < 0.05f) anyClose = true;
                    if (h.pinchStarted && Vector3.Distance(h.pinchPoint, _knob.position) < 0.06f)
                    {
                        _leverHand = h;
                        _pinchStartY = h.pinchPoint.y;
                        _startFrac = _leverFrac;
                        _beckonT = -1f;
                        h.Buzz(0.4f, 0.04f);
                        L.Sfx("snap", 0.7f, 0.4f);
                        return;
                    }
                    // a plain touch on the handle also flips the switch (once per touch)
                    if (_touchArmed && !h.pinching && dTip < 0.025f)
                    {
                        _touchArmed = false;
                        h.Buzz(0.35f, 0.03f);
                        StartCoroutine(ThrowLever(!_running));
                        return;
                    }
                }
                if (!anyClose) _touchArmed = true;
            }

            // At rest. While it waits it beckons: now and then the handle tips a little the way it wants to go
            // and comes back; a hand coming near is met — it leans further that way and stays.
            float offset = 0f;
            if (waiting)
            {
                if (_beckonT < 0f)
                {
                    if (_leverNear > 0.05f) _beckonNext = Time.time + 1.5f;
                    else if (Time.time > _beckonNext) _beckonT = 0f;
                }
                if (_beckonT >= 0f)
                {
                    _beckonT += dt / 0.9f;
                    float u = Mathf.Clamp01(_beckonT);
                    float e = u < 0.35f ? Art.EaseOut(u / 0.35f) : 1f - WorldKit.EaseInOut((u - 0.35f) / 0.65f);
                    offset = 0.13f * (1f + L.Urge) * e;
                    if (_beckonT >= 1f) { _beckonT = -1f; _beckonNext = Time.time + 3.2f; }
                }
                offset = Mathf.Max(offset, 0.1f * _leverNear);
            }
            else _beckonT = -1f;
            SetLever(Mathf.MoveTowards(_leverFrac, Mathf.Clamp01(rest + offset), dt * 2f));
        }

        IEnumerator ThrowLever(bool on = true)
        {
            _leverBusy = true;
            float f0 = _leverFrac, f1 = on ? 1f : 0f;
            for (float t = 0; t < 1; t += Time.deltaTime / 0.35f)
            {
                SetLever(Mathf.Lerp(f0, f1, WorldKit.EaseInOut(t)));
                yield return null;
            }
            SetLever(f1);
            SetRunning(on);
            _leverBusy = false;
        }
    }
}
