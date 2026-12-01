using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PicoWorld
{
    /// <summary>
    /// Ch5 注意力 — sight lines. The sentence 小明把伞借给了小红，因为她忘了带 is a row of slate tiles on an arc
    /// within reach; 她 is the one amber tile.
    /// First you point at who 她 is; then you pinch 她 and see its attention as glowing curves whose
    /// width follows the (illustrative) weight; finally three heads draw three different patterns.
    /// </summary>
    public class Ch5Attention : Chapter
    {
        public override string Title => "注意力";

        static readonly string[] Tokens = { "小明", "把", "伞", "借给了", "小红", "，", "因为", "她", "忘了", "带" };
        const int She = 7, XiaoHong = 4;

        // illustrative weights of 她 → each token (sum 1; 她 itself omitted)
        static readonly Dictionary<int, float> Main = new()
        {
            { 0, 0.07f }, { 1, 0.03f }, { 2, 0.08f }, { 3, 0.05f }, { 4, 0.42f },
            { 5, 0.02f }, { 6, 0.05f }, { 8, 0.16f }, { 9, 0.12f },
        };

        // three heads, three patterns: who 她 refers to, the neighbours, the verb (ART.md: amber / azure / violet)
        static readonly string[] HeadNames = { "指代", "远近", "语法" };
        static readonly Color[] HeadCols = { Art.Amber, Art.Azure, Art.Violet };
        static readonly Dictionary<int, float>[] HeadW =
        {
            new() { { 4, 0.72f }, { 0, 0.16f }, { 2, 0.05f } },
            new() { { 6, 0.34f }, { 8, 0.34f }, { 5, 0.12f }, { 9, 0.12f } },
            new() { { 3, 0.52f }, { 8, 0.22f }, { 0, 0.10f } },
        };

        const float Radius = 0.38f, RowY = -0.06f;
        const float BlockH = 0.042f, BlockD = 0.014f;
        const float PanelY = 0.23f;

        readonly Transform[] _blocks = new Transform[Tokens.Length];
        readonly Tile[] _tiles = new Tile[Tokens.Length];
        readonly float[] _dimNow = new float[Tokens.Length], _dimTo = new float[Tokens.Length];
        Material _lineMat;
        int _answer = -1;
        bool _pinched;
        bool _headsRunning;

        public override IEnumerator Play()
        {
            Build();
            yield return Appear();

            yield return L.Say("c5_a", "现在，词元们要互相交流了。读这句话：小明把伞借给了小红，因为她忘了带。");

            // ---- who is 她? point at it
            var touchables = new List<Touchable>();
            for (int i = 0; i < Tokens.Length; i++)
            {
                if (i == She) continue;
                var t = _blocks[i].gameObject.AddComponent<Touchable>();
                t.halfExtents = new Vector3(Width(i) * 0.5f + 0.006f, 0.03f, 0.035f);
                int idx = i;
                t.onTouch = (_, __) => { if (_answer < 0) _answer = idx; };
                touchables.Add(t);
            }
            var breathe = StartCoroutine(BreatheUnderline());
            yield return L.WaitFor(() => _answer >= 0, "c5_hint", "你觉得“她”指的是谁？用手指点一下。");
            if (_answer < 0) _answer = XiaoHong;   // autopilot gave up waiting
            foreach (var t in touchables) Destroy(t);

            bool right = _answer == XiaoHong;
            if (right)
            {
                L.Sfx("done");
                Burst.Spawn(_blocks[XiaoHong].position, Art.Jade, 24);
                StartCoroutine(Mark(XiaoHong));
            }
            else
            {
                L.Sfx("pop", 0.8f, 0.6f);
                StartCoroutine(Decline(_answer));
                StartCoroutine(Later(0.6f, () =>
                {
                    L.Sfx("snap");
                    StartCoroutine(Mark(XiaoHong));
                }));
            }
            if (right) yield return L.Say("c5_b1", "对，是小红。你是怎么知道的？你回头看了整句话。");
            else yield return L.Say("c5_b2", "其实是小红：忘了带伞的人，才需要借。你回头看了整句话。");

            // 小红 settles back to normal before the attention part
            StartCoroutine(Restore(XiaoHong, 0.6f));

            yield return L.Say("c5_c", "模型也这么做。每个词元都会给句子里其他所有词元打一个分，分数高的，信息就多拿一点。这叫注意力。");

            // ---- pinch 她 and see where it looks
            yield return L.WaitFor(PinchedShe, "c5_hint2", "捏住“她”，看它在看谁。");
            StopCoroutine(breathe);
            _tiles[She].Focus(Art.Amber, 1f);
            L.Sfx("pop", 1.1f);
            StartCoroutine(LiftShe());

            var panel = Art.Label("“她”的注意力权重<size=77%><color=#66718A>（示意）</color></size>", Root,
                new Vector3(0, PanelY, L.read), Art.ReadBody, Art.Mist);
            panel.alpha = 0;
            StartCoroutine(Lesson.FadeText(panel, 0, 1f, 0.6f));

            // the tiles themselves carry the weights too: the less 她 looks at one, the further it recedes
            Emphasise(Main, 0.42f);
            var fan = new Fan(this, Main, Art.Amber, 1f);
            yield return fan.Grow(1.4f, true);
            L.Sfx("done", 1.2f, 0.5f);

            yield return L.Say("c5_d", "线越粗，权重越大。在这个示意里，“她”把大部分注意力给了“小红”和“忘了带”。");

            // ---- many heads at once
            Emphasise(null, 1f);
            yield return fan.Fade(0.6f);
            yield return Lesson.FadeText(panel, panel.alpha, 0, 0.4f);
            var legend = BuildLegend();
            _headsRunning = true;
            var heads = StartCoroutine(HeadsLoop(legend));
            yield return L.Say("c5_e", "而且不止看一遍。几十组注意力同时工作，有的盯语法，有的盯指代，有的盯远近。这叫多头注意力。");
            _headsRunning = false;
            yield return heads;
            yield return new WaitForSeconds(1.5f);
        }

        // ---------------------------------------------------------------- build

        static float Width(int i) => 0.012f + 0.022f * Tokens[i].Length;

        void Build()
        {
            const float gap = 0.008f;
            float total = 0;
            for (int i = 0; i < Tokens.Length; i++) total += Width(i);
            total += gap * (Tokens.Length - 1);

            float s = -total * 0.5f;
            for (int i = 0; i < Tokens.Length; i++)
            {
                float w = Width(i);
                float centre = s + w * 0.5f;
                s += w + gap;
                float ang = centre / Radius;   // arc around the head

                var tile = Art.Tile(Root, Tokens[i], new Vector3(Mathf.Sin(ang) * Radius, RowY, Mathf.Cos(ang) * Radius),
                    w, BlockH, BlockD, 0.2f);
                var b = tile.transform;
                b.localRotation = Quaternion.Euler(0, ang * Mathf.Rad2Deg, 0);
                b.gameObject.AddComponent<Wobble>();
                b.gameObject.SetActive(false);
                _tiles[i] = tile;
                _blocks[i] = b;
            }

            // one additive material for every attention curve; each curve fades through its vertex colour
            _lineMat = Art.Additive(Color.white);
            _lineMat.SetTexture("_BaseMap", Texture2D.whiteTexture);
        }

        IEnumerator Appear()
        {
            for (int i = 0; i < Tokens.Length; i++)
            {
                _blocks[i].gameObject.SetActive(true);
                StartCoroutine(Art.Arrive(_blocks[i], 0.45f));
                yield return new WaitForSeconds(0.07f);
            }
            yield return new WaitForSeconds(0.6f);
            foreach (var b in _blocks) b.GetComponent<Wobble>().SetHome(b.localPosition);
        }

        /// <summary>她 is the one amber thing in the scene; while it waits for a hand it breathes (ART.md §5).</summary>
        IEnumerator BreatheUnderline()
        {
            while (true)
            {
                _tiles[She].Tint(Art.Amber, 0.3f + 0.3f * Art.Breath());
                _tiles[She].Rule(Art.Amber, 0.7f);
                yield return null;
            }
        }

        /// <summary>The right answer: 小红 leans to jade ("correct") and gets its rule of light.</summary>
        IEnumerator Mark(int i)
        {
            yield return Art.Tween(0.5f, k => _tiles[i].Focus(Art.Jade, Art.EaseOut(k)));
            var wob = _blocks[i].GetComponent<Wobble>();
            if (wob != null) wob.Kick();
        }

        /// <summary>A wrong pick is not punished: the tile just recedes for a moment and comes back.</summary>
        IEnumerator Decline(int i)
        {
            yield return Art.Tween(0.5f, k => { _dimTo[i] = _dimNow[i] = 0.8f * Mathf.Sin(k * Mathf.PI); _tiles[i].Dim(_dimNow[i]); });
            _dimTo[i] = _dimNow[i] = 0;
            _tiles[i].Dim(0);
        }

        IEnumerator Restore(int i, float dur)
        {
            yield return new WaitForSeconds(1.2f);
            yield return Art.Tween(dur, k => _tiles[i].Focus(Art.Jade, 1f - WorldKit.EaseInOut(k)));
        }

        /// <summary>
        /// Let the row show a set of weights: tokens 她 looks at stay, the rest recede in proportion.
        /// Pass null to bring every tile back.
        /// </summary>
        void Emphasise(Dictionary<int, float> weights, float top)
        {
            for (int i = 0; i < Tokens.Length; i++)
            {
                if (i == She || weights == null) { _dimTo[i] = 0; continue; }
                float k = weights.TryGetValue(i, out var w) ? Mathf.Sqrt(Mathf.Clamp01(w / top)) : 0f;
                _dimTo[i] = (1f - k) * 0.95f;
            }
        }

        void Update()
        {
            for (int i = 0; i < Tokens.Length; i++)
            {
                if (_tiles[i] == null || Mathf.Approximately(_dimNow[i], _dimTo[i])) continue;
                _dimNow[i] = Mathf.MoveTowards(_dimNow[i], _dimTo[i], Time.deltaTime * 2.2f);
                _tiles[i].Dim(_dimNow[i]);
            }
        }

        static IEnumerator Later(float delay, System.Action a)
        {
            yield return new WaitForSeconds(delay);
            a();
        }

        bool PinchedShe()
        {
            if (_pinched) return true;
            var hands = Hands.I;
            if (hands == null) return false;
            var p = _blocks[She].position;
            foreach (var h in hands.Both)
            {
                if (!h.tracked) continue;
                float d = Vector3.Distance(h.pinchPoint, p);
                if ((h.pinchStarted && d < 0.06f) || (h.pinching && d < 0.03f)) { _pinched = true; return true; }
            }
            return false;
        }

        IEnumerator LiftShe()
        {
            var b = _blocks[She];
            var wob = b.GetComponent<Wobble>();
            var from = b.localPosition;
            var to = from + new Vector3(0, 0.012f, 0);
            for (float t = 0; t < 1; t += Time.deltaTime / 0.4f)
            {
                var p = Vector3.Lerp(from, to, Art.EaseOut(t));
                b.localPosition = p;
                if (wob != null) wob.SetHome(p);
                yield return null;
            }
            b.localPosition = to;
            if (wob != null) wob.SetHome(to);
        }

        // ---------------------------------------------------------------- heads

        class Legend
        {
            public TextMeshPro text;
            public Material rule;
            public Color col;
            public void Set(float on)
            {
                text.alpha = Mathf.Lerp(0.4f, 1f, on);
                rule.SetColor("_BaseColor", Color.Lerp(Art.Tinted(col), Art.Lit(col), on));
            }
        }

        /// <summary>Three entries at reading distance: a short stroke of the head's colour and its name.</summary>
        Legend[] BuildLegend()
        {
            var legend = new Legend[3];
            for (int h = 0; h < 3; h++)
            {
                float x = (h - 1) * 0.26f;
                var l = new Legend { col = HeadCols[h] };
                l.text = Art.Label(HeadNames[h], Root, new Vector3(x + 0.022f, PanelY, L.read), Art.ReadBody, HeadCols[h]);
                var r = Art.Rule(Root, new Vector3(x - 0.05f, PanelY, L.read), 0.03f, 0.004f, Art.Tinted(HeadCols[h]));
                l.rule = r.sharedMaterial;
                l.text.alpha = 0;
                StartCoroutine(Lesson.FadeText(l.text, 0, 0.4f, 0.5f));
                legend[h] = l;
            }
            return legend;
        }

        IEnumerator HeadsLoop(Legend[] legend)
        {
            var fans = new Fan[3];
            for (int h = 0; h < 3; h++) fans[h] = new Fan(this, HeadW[h], HeadCols[h], 0.7f + 0.2f * h);

            int cur = 0;
            while (_headsRunning)
            {
                legend[cur].Set(1f);
                Emphasise(HeadW[cur], 0.3f);
                yield return fans[cur].Grow(0.7f, false);
                yield return new WaitForSeconds(1.1f);
                yield return fans[cur].Fade(0.4f);
                legend[cur].Set(0f);
                cur = (cur + 1) % 3;
            }

            // finally all three at once: they work at the same time
            Emphasise(null, 1f);
            for (int h = 0; h < 3; h++)
            {
                legend[h].Set(1f);
                StartCoroutine(fans[h].Grow(0.8f, false));
            }
            L.Sfx("whoosh", 1f, 0.5f);
            yield return new WaitForSeconds(2.5f);
        }

        // ---------------------------------------------------------------- attention fan

        /// <summary>Curves from 她 to the tokens it attends to; width and brightness follow the weight.</summary>
        class Fan
        {
            const int Seg = 28;
            readonly Ch5Attention _c;
            readonly List<int> _targets = new();
            readonly List<float> _w = new();
            readonly List<LineRenderer> _lines = new();
            readonly List<TextMeshPro> _pct = new();
            readonly Color _col;
            readonly float _lift;
            float _alpha = 1f;

            public Fan(Ch5Attention c, Dictionary<int, float> weights, Color col, float lift)
            {
                _c = c;
                _col = col;
                _lift = lift;
                foreach (var kv in weights) { _targets.Add(kv.Key); _w.Add(kv.Value); }
            }

            Vector3 Top(int i)
            {
                var b = _c._blocks[i];
                return b.localPosition + Vector3.up * (BlockH * 0.5f + 0.004f);
            }

            Vector3 Curve(int i, float t)
            {
                var p0 = Top(She);
                var p2 = Top(_targets[i]);
                var mid = (p0 + p2) * 0.5f;
                float chord = Vector3.Distance(p0, p2);
                var ctrl = new Vector3(mid.x * 0.92f, mid.y + (0.03f + 0.32f * chord) * _lift, mid.z * 0.92f);
                float u = 1 - t;
                return u * u * p0 + 2 * u * t * ctrl + t * t * p2;
            }

            void Ensure(bool withPercent)
            {
                if (_lines.Count > 0) return;
                for (int i = 0; i < _targets.Count; i++)
                {
                    var lr = Art.Stroke(_c.Root, 0.001f + 0.011f * _w[i], Art.Lit(_col), true);
                    lr.name = "Attn → " + Tokens[_targets[i]];
                    lr.sharedMaterial = _c._lineMat;
                    lr.positionCount = 0;
                    _lines.Add(lr);

                    if (withPercent)
                    {
                        // the weight is printed under its tile, clear of the curve that lands on top
                        var b = _c._blocks[_targets[i]];
                        var t = Art.Label(Mathf.RoundToInt(_w[i] * 100f) + "%", _c.Root,
                            b.localPosition + new Vector3(0, -BlockH * 0.5f - 0.013f, 0), Art.ReachBody,
                            _w[i] >= 0.1f ? Art.Paper : Art.Mist);
                        t.transform.localRotation = b.localRotation;
                        t.alpha = 0;
                        _pct.Add(t);
                    }
                }
            }

            Color ColFor(int i, float a)
            {
                float k = Mathf.Sqrt(_w[i] / 0.42f);
                var c = Art.Lit(_col);
                return new Color(c.r, c.g, c.b, Mathf.Clamp01(0.3f + 0.7f * k) * a);
            }

            void Draw(int i, float progress)
            {
                var lr = _lines[i];
                int n = Mathf.Max(2, Mathf.CeilToInt(Seg * progress) + 1);
                lr.positionCount = n;
                for (int j = 0; j < n; j++) lr.SetPosition(j, Curve(i, progress * j / (n - 1)));
                lr.startColor = lr.endColor = ColFor(i, _alpha);
            }

            public IEnumerator Grow(float dur, bool withPercent)
            {
                Ensure(withPercent);
                _alpha = 1f;
                foreach (var lr in _lines) lr.gameObject.SetActive(true);
                for (float t = 0; t < 1; t += Time.deltaTime / dur)
                {
                    float e = WorldKit.EaseInOut(t);
                    for (int i = 0; i < _lines.Count; i++) Draw(i, Mathf.Max(0.01f, e));
                    for (int i = 0; i < _pct.Count; i++)
                        _pct[i].alpha = Mathf.Clamp01(e * 2f - 1f) * Mathf.Clamp01(0.45f + 0.55f * Mathf.Sqrt(_w[i] / 0.42f));
                    yield return null;
                }
                for (int i = 0; i < _lines.Count; i++) Draw(i, 1f);
                for (int i = 0; i < _pct.Count; i++)
                    _pct[i].alpha = Mathf.Clamp01(0.45f + 0.55f * Mathf.Sqrt(_w[i] / 0.42f));
            }

            public IEnumerator Fade(float dur)
            {
                var pct0 = new float[_pct.Count];
                for (int i = 0; i < _pct.Count; i++) pct0[i] = _pct[i].alpha;
                for (float t = 0; t < 1; t += Time.deltaTime / dur)
                {
                    _alpha = 1f - t;
                    for (int i = 0; i < _lines.Count; i++) _lines[i].startColor = _lines[i].endColor = ColFor(i, _alpha);
                    for (int i = 0; i < _pct.Count; i++) _pct[i].alpha = pct0[i] * _alpha;
                    yield return null;
                }
                _alpha = 0;
                foreach (var lr in _lines) lr.gameObject.SetActive(false);
                foreach (var p in _pct) p.alpha = 0;
            }
        }
    }
}
