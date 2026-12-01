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
        Transform _pivot, _knob;
        Material _knobMat;
        float _leverFrac;          // 0 up .. 1 down
        bool _leverActive, _on;
        Hands.Hand _leverHand;
        float _pinchStartY, _startFrac;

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
            yield return L.WaitFor(() => _on, "c10_hint", "握住开关，打开它。");
            _leverActive = false;
            L.Sfx("snap");
            Burst.Spawn(_knob.position, Art.Amber, 30);

            StartCoroutine(Run());
            yield return new WaitUntil(() => _written >= Tokens.Length);
            yield return new WaitForSeconds(1.0f);

            yield return L.Say("c10_b", "这就是一个大模型。没有魔法，只有你刚才亲手做过的每一步，在极大的规模上一遍遍重复。");
            yield return new WaitForSeconds(0.6f);

            // slow fade: the machine dims, the sentence lingers a moment longer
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

        void Build()
        {
            _pipe = new GameObject("Pipeline").transform;
            _pipe.SetParent(Root, false);
            _pipe.localPosition = new Vector3(0, 0f, 0.62f);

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
            }

            // 切词: a short row of movable type
            {
                var s = _st[0];
                var m = SolidPart(s, Art.Slate);
                for (int k = 0; k < 4; k++)
                {
                    var r = Art.Slab(s.t, new Vector3(-0.0375f + 0.025f * k, 0, 0), 0.018f, 0.027f, 0.008f, Art.Slate);
                    r.sharedMaterial = m;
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
                    Art.Prim(PrimitiveType.Cube, s.t, new Vector3(-0.036f + 0.012f * k, Mathf.Sign(v[k]) * h * 0.5f, 0),
                        new Vector3(0.006f, h, 0.003f), v[k] > 0 ? pos : neg);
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
                    Art.Prim(PrimitiveType.Cube, s.t, new Vector3(x, -0.03f + h[k] * 0.5f, 0), new Vector3(0.01f, h[k], 0.006f), body);
                    Art.Prim(PrimitiveType.Cube, s.t, new Vector3(x, -0.03f + h[k] + 0.0008f, 0), new Vector3(0.011f, 0.0016f, 0.007f), edge);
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
            _knob = Art.Prim(PrimitiveType.Sphere, _pivot, new Vector3(0, 0.09f, 0), Vector3.one * 0.03f, _knobMat).transform;
            SetLever(0);

            // a hairline feed from the lever to the start of the rail
            var from = lever.localPosition + new Vector3(-0.03f, 0, 0.02f);
            var to = _pipe.localPosition + new Vector3(-Span, 0, 0.012f);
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
        IEnumerator FanPanes()
        {
            var s = _st[2];
            s.flash = 1f;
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

        /// <summary>Pulse after pulse runs through the machine; each run writes one token.</summary>
        IEnumerator Run()
        {
            _pulse.gameObject.SetActive(true);
            int k = 0;
            while (!_stopPulse)
            {
                bool writing = k < Tokens.Length;
                float dur = writing ? Mathf.Lerp(1.3f, 0.55f, k / (Tokens.Length - 1f)) : 1.6f;
                int nextStation = 0;
                for (float t = 0; t < 1; t += Time.deltaTime / dur)
                {
                    float x = Mathf.Lerp(-Span, Span, t);
                    _pulse.localPosition = new Vector3(x, 0, 0.012f);
                    while (nextStation < _st.Count && x >= _st[nextStation].x - 0.03f)
                    {
                        _st[nextStation].flash = 1f;
                        nextStation++;
                    }
                    if (_stopPulse) break;
                    yield return null;
                }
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
            }
            _onGlow = Mathf.MoveTowards(_onGlow, _on ? 1f : 0f, dt * 2f);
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

        void UpdateLever(float dt)
        {
            if (_knob == null) return;

            if (_leverActive && !_on)
            {
                // the knob is the one amber thing while it waits for a hand: pigment, slowly breathing
                Art.Paint(_knobMat, Color.Lerp(Art.SlateHi, Art.Amber * 0.74f, 0.55f + 0.45f * Art.Breath()));

                var hs = Hands.I;
                if (hs != null)
                {
                    if (_leverHand == null)
                    {
                        foreach (var h in hs.Both)
                        {
                            if (!h.tracked) continue;
                            if (h.pinchStarted && Vector3.Distance(h.pinchPoint, _knob.position) < 0.06f)
                            {
                                _leverHand = h;
                                _pinchStartY = h.pinchPoint.y;
                                _startFrac = _leverFrac;
                                L.Sfx("snap", 0.7f, 0.4f);
                                break;
                            }
                            // a plain touch on the knob also throws the switch
                            if (!h.pinching && Vector3.Distance(h.indexTip, _knob.position) < 0.025f)
                            {
                                StartCoroutine(ThrowLever());
                                return;
                            }
                        }
                        // released early: spring back up
                        if (_leverHand == null) SetLever(Mathf.MoveTowards(_leverFrac, 0, dt * 2f));
                    }
                    else if (!_leverHand.tracked || !_leverHand.pinching) _leverHand = null;
                    else
                    {
                        float drop = _pinchStartY - _leverHand.pinchPoint.y;
                        SetLever(_startFrac + drop / LeverDrop);
                        if (_leverFrac >= 0.999f) { _on = true; _leverHand = null; }
                    }
                }
            }
            else if (_on)
            {
                // thrown: the knob hands the amber over to the mote of light and goes back to slate
                Art.Paint(_knobMat, Color.Lerp(Art.Void, Color.Lerp(Art.Amber * 0.74f, Art.SlateHi, _onGlow), _master));
            }
        }

        IEnumerator ThrowLever()
        {
            _leverActive = false;
            float f0 = _leverFrac;
            for (float t = 0; t < 1; t += Time.deltaTime / 0.35f)
            {
                SetLever(Mathf.Lerp(f0, 1f, WorldKit.EaseInOut(t)));
                yield return null;
            }
            SetLever(1f);
            _on = true;
        }
    }
}
