using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PicoWorld
{
    /// <summary>
    /// The opening, before chapter 0 — the whole lesson in one take, built only from things the chapters
    /// use later: a line leaves the river of text (ch0), is cut into token tiles with their ids (ch1), each id
    /// opens into a strip of numbers (ch2), the strips pass through sheets of glass while lines of attention
    /// jump between them (ch5, ch6), five probability columns rise and 霜 is taken (ch7), it lands at the end
    /// of the line behind the amber caret and the loop runs again, faster and faster, until the poem is
    /// written (ch8). The last five tokens the caret sets are the title. A tile within reach starts the lesson.
    /// </summary>
    public class ChIntro : Chapter
    {
        public override string Title => "走进大模型";
        public override bool Prelude => true;

        const string Byline = "by 赛博禅心";

        // pace: the opening is a glance at the whole machine, not a lesson — everything runs at about three times
        // the speed it was first built at (K), the title a little under twice (KT)
        const float K = 0.45f, KT = 0.52f;
        static WaitForSeconds W(float k, float s) => new WaitForSeconds(k * s);

        // the line the whole lesson follows, with its real ids (same as chapter 1), and how the poem goes on
        static readonly string[] Toks = { "床", "前", "明", "月", "光", "，", "疑", "是", "地", "上" };
        static readonly int[] Ids = { 47903, 7660, 11071, 3181, 20244, 979, 59785, 3221, 5557, 4286 };
        static readonly string[] More = { "霜", "。", "举", "头", "望", "明", "月", "，", "低", "头", "思", "故", "乡", "。" };
        static readonly string[] Cands = { "霜", "雪", "光", "水", "白" };       // chapter 7's five candidates
        static readonly float[] Probs = { 0.78f, 0.07f, 0.05f, 0.04f, 0.03f };

        // Everything plays on one stage at reading distance; nothing here is touched until the very end.
        const float StageY = 0.09f, StageZ = 1.0f, S = 1.3f;   // S: the stage is built at tile scale, then enlarged
        const float TW = 0.068f, TH = 0.076f, TD = 0.02f, TFont = 0.40f;
        const float TightScale = 1f, TightPitch = 0.042f, WidePitch = 0.086f;
        const float PoemPitch = 0.074f, PoemScale = 0.9f, Line1Y = 0.15f, Line2Y = 0.06f, PerLine = 12;
        const int Dims = 8, N = 10;
        const float ColY = 0.035f, BarPitch = 0.015f, BarThick = 0.009f, BarDepth = 0.008f, BarMax = 0.034f;
        const float ColHalf = Dims * 0.5f * BarPitch;
        const int PaneCount = 6;
        const float PaneW = 0.5f, PaneH = 0.118f, PaneY = ColY - 0.026f;
        static readonly Vector3 PaneStep = new Vector3(0, 0.012f, 0.07f);
        const float BaseY = -0.19f, ProbPitch = 0.12f, ProbMaxH = 0.15f, ProbW = 0.04f, ProbD = 0.02f;
        const float MiniY = -0.115f;
        const float TitleY = -0.045f, TitleSize = 1.2f, TitlePitch = 0.134f;

        class Pane
        {
            public Transform t;
            public Material ink;
            public Plate glass;
            public Renderer glassR;
            public float flash, alpha;
            public bool crossed;
        }

        class Frag
        {
            public TextMeshPro text;
            public Vector3 pos;
            public float speed, baseAlpha;
        }

        Transform _stage, _poem, _stack, _caret;
        readonly List<Tile> _tiles = new();
        readonly TextMeshPro[] _ids = new TextMeshPro[N];
        readonly Transform[,] _bars = new Transform[N, Dims];
        readonly Renderer[,] _barR = new Renderer[N, Dims];
        readonly Transform[] _axes = new Transform[N], _dots = new Transform[N];
        readonly float[,] _len = new float[N, Dims], _lenTo = new float[N, Dims];
        readonly float[] _grow = new float[N], _growTo = new float[N];
        Material _pos, _neg, _posLast, _negLast, _axisMat, _caretMat, _scanMat;
        float _pulse, _othersDim;
        readonly List<Pane> _panes = new(), _mini = new();
        readonly LineRenderer[] _arcs = new LineRenderer[9];
        readonly float[] _arcLife = new float[9];
        readonly Color[] _arcColor = new Color[9];
        int _arcNext;
        TextMeshPro _counter;
        readonly List<Frag> _frags = new();
        float _flowFade = 1f;
        int _caretSlot = N;
        bool _caretAuto, _caretLit = true;
        float _caretOn;
        readonly Tile[] _caps = new Tile[5];
        bool _started;

        public override IEnumerator Play()
        {
            _stage = Group("Stage", Root, new Vector3(0, StageY, StageZ));
            _stage.localScale = Vector3.one * S;
            BuildSentence();
            BuildStack();
            BuildPanes();
            BuildCaret();
            StartCoroutine(Tick());
            yield return new WaitForSeconds(0.3f);

            // the first words say what today is about; under them, the whole machine in one run of under ten
            // seconds — the line becomes numbers, the numbers become the next token, the poem writes itself —
            // then the title
            float voiceAt = Time.time;
            var voice = Resources.Load<AudioClip>("Narration/i_topic");
            StartCoroutine(L.Say("i_topic", "今天，我们一起来看看大模型的原理：一句话，怎样变成一串数字，再一个字一个字地写出来。", 0.2f));
            // two beats only, at an easy pace: the line becomes numbers; then it writes itself, a token at a time
            // (the layers and the probability columns are left to chapters 6 and 7)
            yield return CutAndEmbed();
            yield return Collapse();
            yield return AppendAndLoop();
            yield return TitleCard();
            // the title reaches the hand just as the voice ends: never earlier, and no silent wait after
            if (voice != null) while (Time.time < voiceAt + voice.length - GateFly) yield return null;
            yield return StartGate();
        }

        /// <summary>Run a stretch of motion and its narration line together; go on when both are over.</summary>
        IEnumerator Act(IEnumerator motion, string key, string line)
        {
            bool done = false;
            StartCoroutine(Then(motion, () => done = true));
            yield return L.Say(key, line, 0.2f);
            while (!done) yield return null;
        }

        static IEnumerator Then(IEnumerator a, System.Action after) { yield return a; after(); }
        static IEnumerator Seq(IEnumerator a, IEnumerator b) { yield return a; yield return b; }

        // ================= act 1: a line → tokens → ids → vectors =================

        IEnumerator CutAndEmbed()
        {
            // the line comes out of the river: far, dim and to one side, it glides to the middle and turns paper white
            var from = new Vector3(0.7f, 0.2f, 1.5f);
            var under = Art.Rule(_poem, new Vector3(0, -0.036f, 0), 1f, 0.0016f, Art.Lit(Art.Amber));
            under.enabled = false;
            yield return Art.Tween(K * 1.7f, t =>
            {
                float e = Art.EaseOut(t);
                _poem.localPosition = Vector3.Lerp(from, Vector3.zero, e);
                foreach (var tile in _tiles) tile.label.alpha = Mathf.Lerp(0f, 1f, Mathf.Clamp01(t * 1.4f)) * Mathf.Lerp(0.45f, 1f, e * e);
            });
            // chosen: the one amber rule under it (chapter 0)
            // (no underline beat here: the opening only glances at chapter 0)

            // cut: amber hairlines fall between the characters, left to right
            var cutMat = Art.Flat(Art.Lit(Art.Amber));
            var cuts = new Transform[N - 1];

            for (int i = 0; i < N - 1; i++)
            {
                var c = Art.Prim(PrimitiveType.Cube, _poem, new Vector3((TightX(i) + TightX(i + 1)) * 0.5f, 0, -0.002f),
                    new Vector3(0.0014f, 0.001f, 0.0014f), cutMat).transform;
                cuts[i] = c;
                StartCoroutine(Art.Tween(K * 0.16f, k => SetY(c, 0.05f * Art.EaseOut(k))));
                if (i % 2 == 0) L.Sfx("snap", 0.9f + 0.03f * i, 0.35f);
                yield return W(K, 0.055f);
            }
            under.enabled = false;
            yield return W(K, 0.2f);

            // the pieces move apart and each becomes a token tile (chapter 1)
            L.Sfx("whoosh", 1.1f, 0.6f);
            foreach (var tile in _tiles) { tile.body.enabled = true; tile.body.transform.localScale = Vector3.one * 0.2f; }
            yield return Art.Tween(K * 0.75f, t =>
            {
                for (int i = 0; i < N; i++)
                {
                    // the ends leave first, so no tile ever runs into its neighbour
                    float e = WorldKit.EaseInOut(Mathf.Clamp01((t - (4.5f - Mathf.Abs(i - 4.5f)) * 0.035f) / 0.8f));
                    var tr = _tiles[i].transform;
                    tr.localPosition = new Vector3(Mathf.Lerp(TightX(i), WideX(i), e), 0, 0);
                    tr.localScale = Vector3.one * Mathf.Lerp(TightScale, 1f, e);
                    _tiles[i].body.transform.localScale = Vector3.one * Mathf.Lerp(0.2f, 1f, Art.EaseOut(e));
                }
                for (int i = 0; i < N - 1; i++)
                {
                    var a = _tiles[i].transform.localPosition;
                    var b = _tiles[i + 1].transform.localPosition;
                    cuts[i].localPosition = new Vector3((a.x + b.x) * 0.5f, 0, -0.002f);
                    SetY(cuts[i], 0.05f * (1f - Mathf.Clamp01(t * 2.2f)));
                }
            });
            foreach (var c in cuts) Destroy(c.gameObject);

            // every token has a number in the vocabulary
            for (int i = 0; i < N; i++)
            {
                _ids[i].alpha = 1;
                StartCoroutine(Art.Arrive(_ids[i].transform, K * 0.3f, 0.008f));
                yield return W(K, 0.045f);
            }
            yield return W(K, 0.75f);

            // each number becomes a point, and the point opens into a strip of numbers (chapters 2 and 6)
            Retarget(0);
            for (int i = 0; i < N; i++)
            {
                StartCoroutine(ToVector(i));
                if (i % 3 == 0) L.Sfx("pop", 1f + 0.04f * i, 0.3f);
                yield return W(K, 0.07f);
            }
            yield return W(K, 0.8f);
        }

        IEnumerator ToVector(int i)
        {
            var tile = _tiles[i];
            var id = _ids[i];
            var dot = _dots[i];
            var idFrom = id.transform.localPosition;
            var centre = new Vector3(WideX(i), ColY, 0);
            var tileFrom = tile.transform.localPosition;
            var tileTo = new Vector3(WideX(i), ColY - ColHalf - 0.034f, 0);
            dot.gameObject.SetActive(true);
            yield return Art.Tween(K * 0.4f, t =>
            {
                float e = WorldKit.EaseInOut(t);
                id.transform.localPosition = Vector3.Lerp(idFrom, centre, e);
                id.alpha = 1f - Art.EaseIn(t);
                dot.localPosition = Vector3.Lerp(idFrom, centre, e);
                dot.localScale = Vector3.one * (0.013f * Art.EaseOut(t));
                // the tile gives way: its slab folds, the character stays as the label under the strip
                tile.body.transform.localScale = Vector3.one * (1f - Art.EaseIn(t));
                tile.transform.localPosition = Vector3.Lerp(tileFrom, tileTo, e);
                tile.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.66f, e);
            });
            tile.body.enabled = false;
            id.gameObject.SetActive(false);
            _growTo[i] = 1f;
            yield return Art.Tween(K * 0.35f, t => dot.localScale = Vector3.one * (0.013f * (1f - t)));
            dot.gameObject.SetActive(false);
        }

        // ================= act 2: through the layers → the probabilities =================

        IEnumerator LayersAndOutput()
        {
            // sheets of glass stand up behind the strips, one after another (chapter 6)
            for (int i = 0; i < PaneCount; i++)
            {
                var p = _panes[i];
                StartCoroutine(Art.Tween(K * 0.4f, k => p.alpha = k));
                yield return W(K, 0.06f);
            }
            StartCoroutine(Lesson.FadeText(_counter, 0, 1, 0.3f));
            yield return W(K, 0.35f);

            _poem.SetParent(_stack, false);   // the characters travel with their strips
            L.Sfx("whoosh");
            Vector3 a = Vector3.zero, b = PaneStep * PaneCount;
            int crossed = 0;
            yield return Art.Tween(K * 2.0f, t =>
            {
                _stack.localPosition = Vector3.Lerp(a, b, WorldKit.EaseInOut(t));
                while (crossed < PaneCount && _stack.localPosition.z >= _panes[crossed].t.localPosition.z) Cross(crossed++);
            });
            while (crossed < PaneCount) Cross(crossed++);
            Burst.Spawn(_stack.position, Art.Azure, 16);
            yield return W(K, 0.3f);

            // the sheets fade behind it and the result comes back to the front
            StartCoroutine(Lesson.FadeText(_counter, 1, 0, 0.4f));
            yield return Art.Tween(K * 0.85f, t =>
            {
                _stack.localPosition = Vector3.Lerp(b, a, WorldKit.EaseInOut(t));
                foreach (var p in _panes) p.alpha = 1f - Mathf.Clamp01(t * 1.8f);
            });
            _poem.SetParent(_stage, false);
            _poem.localPosition = Vector3.zero;

            // only the last position is read out: the other strips go grey and fold back into their tiles,
            // which close up into a line with one place free at its end
            yield return Art.Tween(K * 0.4f, k => _othersDim = k);
            for (int i = 0; i < N; i++) { if (i < N - 1) _growTo[i] = 0f; StartCoroutine(BackToTile(i)); }
            yield return W(K, 0.75f);

            _caretSlot = N;
            _caret.localPosition = CaretPos();
            _caret.gameObject.SetActive(true);
            _caretAuto = true;

            // the last strip closes into a point; the point drops to a floor and the candidates rise from it (chapter 7)
            var dot = _dots[N - 1];
            var from = new Vector3(WideX(N - 1), ColY, 0);
            var to = new Vector3(0, BaseY, 0);
            _growTo[N - 1] = 0f;
            dot.localPosition = from;
            dot.gameObject.SetActive(true);
            yield return Art.Tween(K * 0.3f, t => dot.localScale = Vector3.one * (0.016f * Art.EaseOut(t)));
            var trail = Art.Stroke(_stage, 0.0022f * S, Art.Lit(Art.Azure), true);
            trail.positionCount = 2;
            trail.SetPosition(0, from);
            yield return Art.Tween(K * 0.5f, t =>
            {
                dot.localPosition = Vector3.Lerp(from, to, WorldKit.EaseInOut(t));
                trail.SetPosition(1, dot.localPosition);
            });
            L.Sfx("pop", 0.8f, 0.5f);
            yield return RaiseColumns(dot, trail);
            yield return W(K, 0.5f);

            // 霜 is taken: now it is the one amber thing, and the caret steps back
            _caretLit = false;
            L.Sfx("snap", 1.1f, 0.6f);
            yield return Art.Tween(K * 0.35f, k =>
            {
                _caps[0].Focus(Art.Amber, k);
                for (int i = 1; i < 5; i++) _caps[i].Dim(0.7f * k);
            });
            yield return W(K, 0.45f);
        }

        void Cross(int i)
        {
            var p = _panes[i];
            p.crossed = true;
            p.flash = 1f;
            _pulse = 1f;
            L.Sfx("snap", 0.75f + 0.06f * i, 0.5f);
            Retarget(i + 1);
            _counter.text = "第 " + (i + 1) + " 层";
            // inside a layer the tokens look at each other: three lines of attention between the strips (chapter 5)
            for (int j = 0; j < 3; j++)
            {
                int from = (i * 3 + j * 4 + 1) % N;
                int to = (from + 2 + (i + j * 3) % 6) % N;
                Arc(from, to, j == 1 ? Art.Violet : Art.Azure);
            }
        }

        void Arc(int from, int to, Color c)
        {
            int n = _arcNext++ % _arcs.Length;
            var lr = _arcs[n];
            float x0 = WideX(from), x1 = WideX(to), top = ColY + ColHalf + 0.012f;
            float h = Mathf.Min(0.085f, 0.018f + 0.011f * Mathf.Abs(to - from));
            for (int s = 0; s < lr.positionCount; s++)
            {
                float u = s / (lr.positionCount - 1f);
                lr.SetPosition(s, new Vector3(Mathf.Lerp(x0, x1, u), top + Mathf.Sin(u * Mathf.PI) * h, -0.004f));
            }
            _arcColor[n] = Art.Lit(c);
            _arcLife[n] = 1f;
        }

        IEnumerator BackToTile(int i)
        {
            var tile = _tiles[i];
            var from = tile.transform.localPosition;
            var to = Slot(i);
            float s0 = tile.transform.localScale.x;
            yield return W(K, i * 0.025f);
            tile.body.enabled = true;
            yield return Art.Tween(K * 0.55f, t =>
            {
                float e = WorldKit.EaseInOut(t);
                tile.transform.localPosition = Vector3.Lerp(from, to, e);
                tile.transform.localScale = Vector3.one * Mathf.Lerp(s0, PoemScale, e);
                tile.body.transform.localScale = Vector3.one * Art.EaseOut(t);
            });
        }

        Transform _probRoot;
        readonly Transform[] _pivots = new Transform[5];
        readonly TextMeshPro[] _pText = new TextMeshPro[5];
        Renderer _floor;

        IEnumerator RaiseColumns(Transform dot, LineRenderer trail)
        {
            _probRoot = Group("Candidates", _stage, Vector3.zero);
            var body = Art.Solid(Art.Slate);
            var edge = Art.Flat(Art.Lit(Art.Azure));
            _floor = Art.Rule(_probRoot, new Vector3(0, BaseY - 0.001f, 0), 0.001f, 0.0016f, Art.Line);
            var edges = new Transform[5];
            for (int i = 0; i < 5; i++)
            {
                float x = (i - 2) * ProbPitch;
                var pivot = Group("Column " + Cands[i], _probRoot, new Vector3(x, BaseY, 0));
                pivot.localScale = new Vector3(1, 0.001f, 1);
                Art.Prim(PrimitiveType.Cube, pivot, new Vector3(0, 0.5f, 0), new Vector3(ProbW, 1f, ProbD), body);
                _pivots[i] = pivot;
                // the probability is read off the thin azure edge riding on top of the column
                edges[i] = Art.Prim(PrimitiveType.Cube, _probRoot, pivot.localPosition, new Vector3(ProbW + 0.005f, 0.003f, ProbD + 0.002f), edge).transform;
                var cap = Art.Tile(_probRoot, Cands[i], pivot.localPosition, TW, TH, TD, TFont);
                cap.transform.localScale = Vector3.zero;
                _caps[i] = cap;
                _pText[i] = Art.Label(Probs[i].ToString("0.00"), _probRoot, Vector3.zero, 0.2f, Art.Mist);
                _pText[i].alpha = 0;
            }
            const float capS = 0.78f;
            yield return Art.Tween(K * 0.7f, t =>
            {
                SetX(_floor.transform, 0.62f * Art.EaseOut(Mathf.Clamp01(t * 2.5f)));
                dot.localScale = Vector3.one * (0.016f * (1f - Mathf.Clamp01(t * 3f)));
                var c = Art.Lit(Art.Azure);
                c.a = 1f - t;
                trail.startColor = trail.endColor = c;
                for (int i = 0; i < 5; i++)
                {
                    float e = Art.EaseOut(Mathf.Clamp01((t - 0.06f * i) / 0.7f));
                    float h = Mathf.Max(0.001f, ProbMaxH * Probs[i] / Probs[0] * e);
                    _pivots[i].localScale = new Vector3(1, h, 1);
                    float x = (i - 2) * ProbPitch;
                    edges[i].localPosition = new Vector3(x, BaseY + h, 0);
                    _caps[i].transform.localPosition = new Vector3(x, BaseY + h + TH * capS * 0.5f + 0.008f, 0);
                    _caps[i].transform.localScale = Vector3.one * (capS * e);
                    _pText[i].transform.localPosition = new Vector3(x, BaseY + h + TH * capS + 0.03f, 0);
                    _pText[i].alpha = e;
                }
            });
            dot.gameObject.SetActive(false);
            Destroy(trail.gameObject);
            foreach (var e in edges) e.SetParent(_probRoot, true);
            _edges = edges;
        }

        Transform[] _edges;

        /// <summary>The strips fold back into their tiles; the line closes up with one place free at its end.</summary>
        IEnumerator Collapse()
        {
            for (int i = 0; i < N; i++) { _growTo[i] = 0f; StartCoroutine(BackToTile(i)); }
            yield return W(K, 0.75f);
            _caretSlot = N;
            _caret.localPosition = CaretPos();
            _caret.gameObject.SetActive(true);
            _caretAuto = true;
        }

        // ================= act 3: append, and again =================

        IEnumerator AppendAndLoop()
        {
            // 霜 leaves its column and lands at the end of the line; the columns sink back into the floor
            var win = _caps[0];
            if (win == null)
            {
                // no probability columns in the short opening: the next token simply comes out of the model below the line
                win = Art.Tile(_poem, More[0], new Vector3(0, MiniY, -0.03f), TW, TH, TD, TFont);
                win.transform.localScale = Vector3.zero;
                win.Focus(Art.Amber, 1f);
                _caps[0] = win;
            }
            win.transform.SetParent(_poem, true);
            _tiles.Add(win);
            if (_probRoot != null) StartCoroutine(SinkColumns());
            L.Sfx("whoosh", 1.2f, 0.5f);
            yield return Fly(win.transform, Slot(N), K * 0.7f, 0.05f);
            Landed(win, true);
            yield return W(K, 0.5f);

            // the model, small: three sheets under the line. From here each round is the same three beats —
            // the whole line is read (an azure rule runs along it), the sheets light in turn, a token comes out
            foreach (var p in _mini) StartCoroutine(Art.Tween(K * 0.4f, k => p.alpha = k));
            yield return W(K, 0.3f);
            float d = K * 0.55f;
            for (int n = 1; n < More.Length; n++)
            {
                StartCoroutine(Round(n, d));
                yield return W(K, d);
                d = Mathf.Max(K * 0.15f, d * 0.75f);
            }
            yield return W(K, 0.6f);
        }

        IEnumerator SinkColumns()
        {
            var h0 = new float[5];
            for (int i = 0; i < 5; i++) h0[i] = _pivots[i].localScale.y;
            yield return Art.Tween(K * 0.5f, t =>
            {
                float e = Art.EaseIn(t);
                for (int i = 0; i < 5; i++)
                {
                    float h = Mathf.Max(0.001f, h0[i] * (1 - e));
                    _pivots[i].localScale = new Vector3(1, h, 1);
                    _edges[i].localPosition = new Vector3((i - 2) * ProbPitch, BaseY + h, 0);
                    _pText[i].alpha = 1 - t;
                    if (i > 0) _caps[i].transform.localScale = Vector3.one * (0.78f * (1 - e));
                }
                SetX(_floor.transform, 0.62f * (1 - e));
            });
            _probRoot.gameObject.SetActive(false);
        }

        IEnumerator Round(int n, float d)
        {
            int k = N + n;
            float dur = Mathf.Max(d, K * 0.36f);
            bool second = k >= PerLine;
            float y = second ? Line2Y : Line1Y;
            float x0 = Slot(second ? (int)PerLine : 0).x - PoemPitch * 0.5f, x1 = Slot(k).x - PoemPitch * 0.5f;

            // 1) the line so far goes back in
            var scan = Art.Prim(PrimitiveType.Cube, _stage, new Vector3(x0, y, -TD), new Vector3(0.003f, TH * PoemScale + 0.014f, 0.003f), _scanMat).transform;
            yield return Art.Tween(K * dur * 0.42f, t => scan.localPosition = new Vector3(Mathf.Lerp(x0, x1, t), y, -TD));
            Destroy(scan.gameObject);
            // 2) through the layers
            for (int j = 0; j < _mini.Count; j++)
            {
                _mini[j].flash = 1f;
                yield return W(K, dur * 0.07f);
            }
            // 3) the next token comes out and is set at the caret
            var tile = Art.Tile(_poem, More[n], new Vector3(0, MiniY, -0.03f), TW, TH, TD, TFont);
            tile.transform.localScale = Vector3.zero;
            tile.Tint(Art.Azure, 0.7f);
            _tiles.Add(tile);
            yield return Fly(tile.transform, Slot(k), dur * 0.42f, 0.02f);
            Landed(tile, false);
        }

        /// <summary>Move a tile to its place in the line along a low arc, growing / settling to the line's scale.</summary>
        IEnumerator Fly(Transform tr, Vector3 to, float dur, float lift)
        {
            var from = tr.localPosition;
            float s0 = tr.localScale.x;
            yield return Art.Tween(K * dur, t =>
            {
                float e = WorldKit.EaseInOut(t);
                var p = Vector3.Lerp(from, to, e);
                p.y += Mathf.Sin(e * Mathf.PI) * lift;
                p.z -= Mathf.Sin(e * Mathf.PI) * 0.02f;
                tr.localPosition = p;
                tr.localScale = Vector3.one * Mathf.Lerp(s0, PoemScale, Art.EaseOut(t));
            });
        }

        void Landed(Tile tile, bool chosen)
        {
            _caretSlot++;
            _caretLit = true;
            L.Sfx("pop", 0.9f + 0.03f * (_caretSlot - N), 0.45f);
            if (chosen) Burst.Spawn(tile.transform.position, Art.Amber, 24);
            StartCoroutine(Cool(tile, chosen));
        }

        /// <summary>A token the model wrote cools to slate leaning azure (chapter 8).</summary>
        static IEnumerator Cool(Tile tile, bool fromAmber)
        {
            yield return Art.Tween(K * (fromAmber ? 0.55f : 0.3f), k =>
            {
                if (tile == null) return;
                if (fromAmber)
                {
                    tile.Tint(Color.Lerp(Art.Amber, Art.Azure, k), Mathf.Lerp(0.85f, 0.28f, k));
                    tile.Rule(Art.Amber, 1f - k);
                }
                else tile.Tint(Art.Azure, Mathf.Lerp(0.7f, 0.28f, k));
            });
        }

        // ================= the title =================

        readonly TextMeshPro[] _title = new TextMeshPro[5];
        TextMeshPro _by;

        IEnumerator TitleCard()
        {
            // the poem steps back; the caret comes down and sets five more tokens, large
            _caretAuto = false;
            var poemFrom = _poem.localPosition;
            var caretFrom = _caret.localPosition;
            var caretSize = _caret.localScale;
            var bigCaret = new Vector3(0.005f, 0.118f, 0.005f);
            float left = TitleX(0) - TitlePitch * 0.5f - 0.004f;
            yield return Art.Tween(KT * 0.8f, t =>
            {
                float e = WorldKit.EaseInOut(t);
                foreach (var tile in _tiles) tile.Dim(0.82f * e);
                _poem.localPosition = poemFrom + new Vector3(0, 0.02f * e, 0.06f * e);
                foreach (var p in _mini) p.alpha = 1f - Mathf.Clamp01(t * 2f);
                _caret.localPosition = Vector3.Lerp(caretFrom, new Vector3(left, TitleY, 0), e);
                _caret.localScale = Vector3.Lerp(caretSize, bigCaret, e);
                _flowFade = Mathf.Lerp(1f, 0.45f, e);
            });
            yield return W(KT, 0.25f);
            for (int i = 0; i < 5; i++)
            {
                var c = Art.Label(Title.Substring(i, 1), _stage, new Vector3(TitleX(i), TitleY, 0), TitleSize, Art.Paper);
                _title[i] = c;
                StartCoroutine(Art.Arrive(c.transform, KT * 0.32f, 0.014f));
                L.Sfx("snap", 0.8f + 0.05f * i, 0.5f);
                float xa = _caret.localPosition.x, xb = TitleX(i) + TitlePitch * 0.5f + 0.004f;
                yield return Art.Tween(KT * 0.16f, t => _caret.localPosition = new Vector3(Mathf.Lerp(xa, xb, Art.EaseOut(t)), TitleY, 0));
                yield return W(KT, 0.1f);
            }
            yield return W(KT, 0.45f);

            // the caret lies down and becomes the rule under the title; then the byline
            var cFrom = _caret.localPosition;
            var cTo = new Vector3(0, TitleY - 0.092f, 0);
            var ruleSize = new Vector3(0.16f, 0.0036f, 0.0036f);
            yield return Art.Tween(KT * 0.6f, t =>
            {
                float e = WorldKit.EaseInOut(t);
                _caret.localPosition = Vector3.Lerp(cFrom, cTo, e);
                // shrink to a point half way, then open sideways
                _caret.localScale = e < 0.5f
                    ? Vector3.Lerp(bigCaret, Vector3.one * 0.005f, e * 2f)
                    : Vector3.Lerp(Vector3.one * 0.005f, ruleSize, e * 2f - 1f);
            });
            L.Sfx("done", 1f, 0.6f);
            _by = Art.Label(Byline, _stage, new Vector3(0, TitleY - 0.137f, 0), 0.27f, Art.Mist);
            _by.characterSpacing = 14f;
            yield return Art.Arrive(_by.transform, KT * 0.6f, 0.008f);
            yield return W(KT, 0.5f);
        }

        // ================= the gesture that starts the lesson =================
        // Nothing says what to do. The title itself — 走进大模型 — leaves the far stage and comes to rest a hand's
        // length away, at eye height, breathing: something that close asks to be touched. As a hand comes near,
        // the characters nearest it lean back and part, as if the hand were already pressing in; a hand that goes
        // through the line (a palm, a fingertip, anything) parts it like a curtain and the lesson begins.
        // Pinching a character works too. Only after a long wait does the voice offer an invitation.

        Transform _gate;
        const float GateFly = 0.8f;

        IEnumerator StartGate()
        {
            // gather the title, its rule and the byline into one piece, in the lesson's own space
            _gate = Group("Gate", Root, Root.InverseTransformPoint(_stage.TransformPoint(new Vector3(0, TitleY, 0))));
            _gate.localScale = _stage.localScale;
            foreach (var c in _title) c.transform.SetParent(_gate, true);
            _caret.SetParent(_gate, true);
            _by.transform.SetParent(_gate, true);
            var home = new Vector3[5];
            for (int i = 0; i < 5; i++) home[i] = _title[i].transform.localPosition;

            // the poem and everything else steps back into the dark; the title comes to meet the viewer,
            // keeping its apparent size (scale with distance), a little below eye level
            var from = _gate.localPosition;
            var rest = new Vector3(0, -0.05f, L.reach + 0.04f);
            float s0 = _gate.localScale.x, s1 = s0 * rest.z / from.z;
            L.Sfx("whoosh", 1.2f, 0.4f);
            yield return Art.Tween(GateFly, t =>
            {
                float e = WorldKit.EaseInOut(t);
                _gate.localPosition = Vector3.Lerp(from, rest, e);
                _gate.localScale = Vector3.one * Mathf.Lerp(s0, s1, e);
                foreach (var tile in _tiles) if (tile != null) tile.Dim(0.82f + 0.15f * e);
                _flowFade = Mathf.Lerp(0.45f, 0.2f, e);
            });
            // (a hand already behind the line does not count: only one that comes through it from the front)
            StartCoroutine(GateLoop(home, rest));
            var fwd = Root.forward;
            // the line parts the moment a hand goes through, not when the wait has finished tidying up
            bool waitOver = false;   // a test run skips the wait without a hand ever going through
            StartCoroutine(Then(L.WaitFor(() => _started, "i_hint", "准备好了，就伸手推开它，走进去。", 25f,
                Cue.Push(() => _gate.position - fwd * 0.13f, () => _gate.position + fwd * 0.05f)), () => waitOver = true));
            while (!_started && !waitOver) yield return null;
            _started = true;
            yield return Part(home);
        }

        float _partSide;   // where the hand went through, across the title: -1 left … +1 right

        IEnumerator GateLoop(Vector3[] home, Vector3 rest)
        {
            float near = 0, hx = 0;
            var wasFront = new Dictionary<int, bool>();
            float halfW = TitlePitch * 2.5f + 0.03f;   // in the gate's own units
            while (!_started)
            {
                float best = 9f, bestX = 0;
                if (Hands.I != null)
                {
                    int hi = 0;
                    foreach (var h in Hands.I.Both)
                    {
                        hi++;
                        if (!h.tracked) continue;
                        int pi = 0;
                        foreach (var w in new[] { h.indexTip, h.palm })
                        {
                            pi++;
                            var q = _gate.InverseTransformPoint(w);            // gate units, +z away from the viewer
                            float zMetres = q.z * _gate.lossyScale.z;
                            bool across = Mathf.Abs(q.x) < halfW && q.y > -0.12f && q.y < 0.1f;
                            int id = hi * 4 + pi;
                            bool front = zMetres < -0.008f;
                            if (across && !front && wasFront.TryGetValue(id, out var wf) && wf) { _started = true; _partSide = Mathf.Clamp(q.x / halfW, -1, 1); }
                            wasFront[id] = front || !across;
                            if (across && front && -zMetres < best) { best = -zMetres; bestX = q.x; }
                        }
                        if (h.pinchStarted)
                            for (int i = 0; i < 5; i++)
                                if (Vector3.Distance(h.pinchPoint, _title[i].transform.position) < 0.045f) { _started = true; _partSide = (i - 2) / 2f; }
                    }
                }
                float dt = Time.deltaTime;
                float want = best < 9f ? Mathf.Clamp01(1f - (best - 0.05f) / 0.2f) : 0f;   // 0 beyond 25 cm, fully open from 5 cm
                near = Mathf.Lerp(near, want, 1f - Mathf.Exp(-dt * 7f));
                hx = Mathf.Lerp(hx, bestX, 1f - Mathf.Exp(-dt * 8f));

                // left alone it breathes, drifting a touch closer on each breath as the wait grows
                float breath = Art.Breath();
                _gate.localPosition = rest + Vector3.up * (0.003f * Mathf.Sin(Time.time * 1.3f)) + Vector3.back * (0.008f * L.Urge * breath);
                for (int i = 0; i < 5; i++)
                {
                    // the characters near the hand give way: back, and aside from it
                    float dx = home[i].x - hx;
                    float give = near * Mathf.Exp(-(dx * dx) / (0.16f * 0.16f));
                    // the glyph in the hand's path slides aside (about a hand's half-width) and back, so the hand
                    // meets a gap, never a character
                    _title[i].transform.localPosition = home[i] + new Vector3(Mathf.Sign(dx == 0 ? 1 : dx) * 0.11f * give, 0.006f * Mathf.Sin(Time.time * 1.6f + i * 0.7f) * (1 - near), 0.09f * give);
                }
                _by.alpha = 1f - 0.7f * near;
                yield return null;
            }
        }

        IEnumerator Part(Vector3[] home)
        {
            // the line opens where the hand went in: each character swings aside and past the viewer's shoulder
            L.Sfx("whoosh", 0.9f, 0.7f);
            L.Sfx("done", 1f, 0.6f);
            Burst.Spawn(_gate.position, Art.Amber, 30);
            var start = new Vector3[5];
            for (int i = 0; i < 5; i++) start[i] = _title[i].transform.localPosition;
            var ruleFrom = _caret.localScale;
            float centre = _partSide * TitlePitch * 2f;
            yield return Art.Tween(0.8f, t =>
            {
                float e = Art.EaseIn(t), open = Art.EaseOut(t);   // swept aside at once, then gone past the viewer
                for (int i = 0; i < 5; i++)
                {
                    float side = home[i].x >= centre ? 1f : -1f;
                    _title[i].transform.localPosition = start[i] + new Vector3(side * 0.55f * open, 0.04f * Mathf.Sin(t * Mathf.PI), -0.5f * e);
                    _title[i].alpha = 1f - Mathf.Clamp01(t * 1.4f - 0.3f);
                }
                _caret.localScale = new Vector3(ruleFrom.x * (1 - e), ruleFrom.y, ruleFrom.z);
                _by.alpha = 0.3f * (1 - t);
                foreach (var tile in _tiles) if (tile != null) tile.Dim(0.97f + 0.03f * t);
            });
        }

        // ================= build =================

        void BuildSentence()
        {
            _poem = Group("Sentence", _stage, new Vector3(0.7f, 0.2f, 1.5f));
            for (int i = 0; i < N; i++)
            {
                var t = Art.Tile(_poem, Toks[i], new Vector3(TightX(i), 0, 0), TW, TH, TD, TFont);
                t.transform.localScale = Vector3.one * TightScale;
                t.body.enabled = false;
                t.label.alpha = 0;
                _tiles.Add(t);
                _ids[i] = Art.Label(Ids[i].ToString(), _poem, new Vector3(WideX(i), -TH * 0.5f - 0.024f, 0), 0.17f, Art.Mist);
                _ids[i].alpha = 0;
            }
            _counter = Art.Label("第 1 层", _stage, new Vector3(-PaneW + 0.075f, PaneY + PaneH + 0.032f, 0), 0.26f, Art.Mist);
            _counter.alpha = 0;
        }

        void BuildStack()
        {
            _stack = Group("Vectors", _stage, Vector3.zero);
            _pos = Art.Solid(Art.Azure);
            _neg = Art.Solid(Art.Violet);
            _posLast = Art.Solid(Art.Azure);
            _negLast = Art.Solid(Art.Violet);
            _axisMat = Art.Flat(Art.Line);
            var dotMat = Art.Flat(Art.Lit(Art.Azure));
            float midD = (Dims - 1) * 0.5f;
            for (int c = 0; c < N; c++)
            {
                float x = WideX(c);
                // the zero line of this token's vector, slightly proud of the bars
                _axes[c] = Art.Prim(PrimitiveType.Cube, _stack, new Vector3(x, ColY, 0), new Vector3(0.0016f, 0.001f, BarDepth + 0.002f), _axisMat).transform;
                for (int d = 0; d < Dims; d++)
                {
                    var r = Art.Prim(PrimitiveType.Cube, _stack, new Vector3(x, ColY + (midD - d) * BarPitch, 0),
                        new Vector3(0.001f, BarThick, BarDepth), _pos);
                    r.enabled = false;
                    _bars[c, d] = r.transform;
                    _barR[c, d] = r;
                }
                _dots[c] = Art.Prim(PrimitiveType.Sphere, _stage, new Vector3(x, ColY, 0), Vector3.zero, dotMat).transform;
                _dots[c].gameObject.SetActive(false);
            }
            for (int i = 0; i < _arcs.Length; i++)
            {
                var lr = Art.Stroke(_stack, 0.0042f * S, Color.clear, true);
                lr.positionCount = 14;
                lr.enabled = false;
                _arcs[i] = lr;
            }
            _scanMat = Art.Flat(Art.Lit(Art.Azure));
        }

        void BuildPanes()
        {
            for (int i = 0; i < PaneCount; i++)
                _panes.Add(BuildPane(new Vector3(0, PaneY, 0) + PaneStep * (i + 0.7f), PaneW, PaneH));
            // the same sheets, small, for the rounds of the loop (the station of chapter 10)
            for (int i = 0; i < 3; i++)
                _mini.Add(BuildPane(new Vector3(0.014f * i, MiniY + 0.012f * i, 0.05f * i), 0.15f, 0.045f));
        }

        Pane BuildPane(Vector3 local, float w, float h)
        {
            var p = new Pane { t = Group("Layer", _stage, local) };
            // unlit card with true alpha and no depth write, so the edges of the sheets behind stay visible
            p.glass = Art.Plate(p.t, Vector3.zero, w * 2f, h * 2f, 0.004f, Art.A(Art.Line, 0.05f), Art.A(Art.Line, 0f));
            p.glassR = p.glass.GetComponent<Renderer>();
            p.glassR.sharedMaterial.SetFloat("_ZWrite", 0);
            // the edge of the sheet is what makes "one after another" readable
            // (opaque: an additive hairline in line grey all but disappears; it fades by going to the night colour)
            var frame = Art.Stroke(p.t, 0.0018f * S, Art.Line);
            frame.positionCount = 4;
            frame.SetPositions(new[] { new Vector3(-w, -h, 0), new Vector3(w, -h, 0), new Vector3(w, h, 0), new Vector3(-w, h, 0) });
            frame.loop = true;
            p.ink = frame.sharedMaterial;
            p.t.gameObject.SetActive(false);
            return p;
        }

        void BuildCaret()
        {
            _caretMat = Art.Flat(Art.Lit(Art.Amber));
            _caret = Art.Prim(PrimitiveType.Cube, _stage, Vector3.zero, new Vector3(0.0034f, TH * PoemScale * 0.82f, 0.0034f), _caretMat).transform;
            _caret.name = "Caret";
            _caret.gameObject.SetActive(false);
        }

        // ================= per frame =================

        IEnumerator Tick()
        {
            int li = Random.Range(0, Ch0Corpus.Lines.Length);
            for (int i = 0; i < 14; i++) SpawnFrag(Ch0Corpus.Lines[li++ % Ch0Corpus.Lines.Length], Random.Range(0.2f, 3.2f));
            float nextFrag = 0.5f;
            while (true)
            {
                float dt = Time.deltaTime, k = 1f - Mathf.Exp(-dt * 8f);

                // the river of text on both sides (chapter 0), kept away from the stage
                nextFrag -= dt;
                if (nextFrag <= 0 && _flowFade > 0.3f)
                {
                    SpawnFrag(Ch0Corpus.Lines[li++ % Ch0Corpus.Lines.Length], 3.4f);
                    nextFrag = Random.Range(0.5f, 0.9f);
                }
                for (int i = _frags.Count - 1; i >= 0; i--)
                {
                    var f = _frags[i];
                    f.pos.z -= f.speed * dt;
                    if (f.pos.z < -0.7f) { Destroy(f.text.gameObject); _frags.RemoveAt(i); continue; }
                    f.text.transform.localPosition = f.pos;
                    f.text.transform.localRotation = Quaternion.LookRotation(new Vector3(f.pos.x, 0, f.pos.z).normalized, Vector3.up);
                    // the river runs past on both sides: a line only shows once it is well off the stage's line of sight
                    float off = Mathf.Abs(f.pos.x) / Mathf.Max(0.3f, f.pos.z);
                    f.text.alpha = f.baseAlpha * _flowFade * Mathf.Clamp01((off - 0.62f) / 0.25f) * Mathf.Clamp01((f.pos.z + 0.7f) / 0.8f);
                }

                // vectors
                _pulse = Mathf.MoveTowards(_pulse, 0f, dt * 2.5f);
                _axisMat.SetColor("_BaseColor", Color.Lerp(Art.Line, Art.Lit(Art.Azure), _pulse));
                Art.Paint(_pos, Color.Lerp(Art.Azure, Art.Slate, 0.2f + 0.6f * _othersDim));
                Art.Paint(_neg, Color.Lerp(Art.Violet, Art.Slate, 0.2f + 0.6f * _othersDim));
                Art.Paint(_posLast, Color.Lerp(Art.Azure, Art.Slate, 0.2f * (1f - _othersDim)));
                Art.Paint(_negLast, Color.Lerp(Art.Violet, Art.Slate, 0.2f * (1f - _othersDim)));
                for (int c = 0; c < N; c++)
                {
                    float g = _grow[c] = Mathf.MoveTowards(_grow[c], _growTo[c], dt * 3.2f);
                    float ge = Art.EaseOut(g);
                    bool show = g > 0.005f;
                    _axes[c].localScale = new Vector3(0.0016f, Mathf.Max(0.001f, ColHalf * 2f * ge), BarDepth + 0.002f);
                    _axes[c].gameObject.SetActive(show);
                    bool last = c == N - 1;
                    for (int d = 0; d < Dims; d++)
                    {
                        float v = _len[c, d] = Mathf.Lerp(_len[c, d], _lenTo[c, d], k);
                        var r = _barR[c, d];
                        if (r.enabled != show) r.enabled = show;
                        if (!show) continue;
                        float w = v * ge;
                        var tr = _bars[c, d];
                        tr.localScale = new Vector3(Mathf.Max(0.0012f, Mathf.Abs(w)), BarThick, BarDepth);
                        var lp = tr.localPosition;
                        lp.x = WideX(c) + w * 0.5f;
                        tr.localPosition = lp;
                        var want = v >= 0f ? (last ? _posLast : _pos) : (last ? _negLast : _neg);
                        if (r.sharedMaterial != want) r.sharedMaterial = want;
                    }
                }

                // sheets of glass: at most the three nearest uncrossed ones carry a fill
                int rank = 0;
                foreach (var p in _panes)
                {
                    p.flash = Mathf.MoveTowards(p.flash, 0, dt * 2.2f);
                    float depth = p.crossed ? 1f : rank < 4 ? 1f - 0.24f * rank : 0.2f;
                    ApplyPane(p, depth, !p.crossed && rank < 3 ? 0.035f : 0f, 0.04f);
                    if (!p.crossed) rank++;
                }
                foreach (var p in _mini)
                {
                    p.flash = Mathf.MoveTowards(p.flash, 0, dt * 4.5f);
                    ApplyPane(p, 1f, 0.02f, 0.035f);
                }

                // lines of attention fade out
                for (int i = 0; i < _arcs.Length; i++)
                {
                    if (_arcLife[i] <= 0) { if (_arcs[i].enabled) _arcs[i].enabled = false; continue; }
                    _arcLife[i] -= dt / 1.1f;
                    var c = _arcColor[i];
                    c.a = Mathf.Clamp01(_arcLife[i] * 2f);   // full for the first half of its life, then gone
                    _arcs[i].enabled = true;
                    _arcs[i].startColor = _arcs[i].endColor = c;
                }

                // caret: an amber line of light where the next token goes
                if (_caret.gameObject.activeSelf)
                {
                    if (_caretAuto) _caret.localPosition = Vector3.Lerp(_caret.localPosition, CaretPos(), 1f - Mathf.Exp(-dt * 16f));
                    _caretOn = Mathf.MoveTowards(_caretOn, _caretLit ? 1f : 0f, dt * 3f);
                    var dim = _caretAuto ? Art.Tinted(Art.Amber, 0.5f) : Art.Line;
                    _caretMat.SetColor("_BaseColor", Color.Lerp(dim, Art.Lit(Art.Amber), _caretOn));
                }
                yield return null;
            }
        }

        static void ApplyPane(Pane p, float depth, float rest, float lit)
        {
            float a = Mathf.Clamp01(p.alpha) * depth;
            bool show = a > 0.004f;
            if (p.t.gameObject.activeSelf != show) p.t.gameObject.SetActive(show);
            if (!show) return;
            float ga = Mathf.Lerp(rest, lit, p.flash) * a;
            bool on = ga > 0.004f;
            if (p.glassR.enabled != on) p.glassR.enabled = on;
            if (on)
            {
                var g = Color.Lerp(Art.Line, Art.Azure, p.flash);
                g.a = ga;
                p.glass.Fill(g);
            }
            var ink = Color.Lerp(Art.Line, Art.Lit(Art.Azure), p.flash);
            p.ink.SetColor("_BaseColor", Color.Lerp(Art.Void, ink, a));
        }

        void SpawnFrag(string s, float z)
        {
            float side = Random.value < 0.5f ? -1f : 1f;
            float x = Random.Range(1.0f, 1.6f);
            var f = new Frag
            {
                pos = new Vector3(side * x, Random.Range(-0.4f, 0.6f), z),
                speed = Random.Range(0.13f, 0.19f),
                baseAlpha = x < 1.25f ? 0.5f : 0.6f,
            };
            f.text = Art.Label(s, Root, f.pos, Art.ReadBody, x < 1.25f ? Art.Mist : Art.Dim);
            f.text.alpha = 0;
            _frags.Add(f);
        }

        // ================= layout =================

        static float TightX(int i) => (i - (N - 1) * 0.5f) * TightPitch;
        static float WideX(int i) => (i - (N - 1) * 0.5f) * WidePitch;
        static float TitleX(int i) => (i - 2) * TitlePitch;

        /// <summary>Place k in the poem: two lines of twelve.</summary>
        static Vector3 Slot(int k)
        {
            int per = (int)PerLine;
            return new Vector3((k % per - (per - 1) * 0.5f) * PoemPitch, k < per ? Line1Y : Line2Y, 0);
        }

        Vector3 CaretPos()
        {
            int per = (int)PerLine;
            if (_caretSlot >= per * 2) return Slot(per * 2 - 1) + new Vector3(PoemPitch * 0.5f + 0.004f, 0, 0);
            return Slot(_caretSlot) + new Vector3(-PoemPitch * 0.5f + 0.006f, 0, 0);
        }

        /// <summary>The representation after a given number of layers (same rule as chapter 6).</summary>
        void Retarget(int layer)
        {
            for (int c = 0; c < N; c++)
                for (int d = 0; d < Dims; d++)
                {
                    float n = Mathf.Sin(c * 1.7f + d * 2.3f + layer * 1.13f + 1.5f * Mathf.Sin(d * 0.9f + layer * 0.61f + c));
                    _lenTo[c, d] = (n >= 0f ? 1f : -1f) * (0.007f + (BarMax - 0.007f) * Mathf.Abs(n));
                }
        }

        static Transform Group(string name, Transform parent, Vector3 local)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = local;
            return t;
        }

        static void SetX(Transform t, float x) { var s = t.localScale; s.x = Mathf.Max(x, 0.0001f); t.localScale = s; }
        static void SetY(Transform t, float y) { var s = t.localScale; s.y = Mathf.Max(y, 0.0001f); t.localScale = s; }
    }
}
