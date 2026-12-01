using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PicoWorld
{
    /// <summary>
    /// Chapter 2 — 向量. (a) Pinch the id under 床 and pull: it unspools into 16 bars, a vector (illustrative values).
    /// (b) Six words float within reach; carry each into the region it belongs to (动物 / 水果 / 城市).
    /// </summary>
    public class Ch2Embeddings : Chapter
    {
        public override string Title => "向量";

        const int TokenId = 47903;   // 床 in the GPT-4o tokenizer
        const int Dims = 16;
        const float RowY = -0.1f;
        const float BarX0 = -0.165f, BarStep = 0.026f, BarW = 0.014f, BarD = 0.008f, BarMaxH = 0.05f;

        // ART.md: positive = azure, negative = violet. Bodies are pigment; only the thin cap at each tip is light.
        static Color Sign(float v) => v >= 0 ? Art.Azure : Art.Violet;

        // sorting regions: a dark table top with a hairline border, 15 cm square (the old shells' diameter)
        const float TableW = 0.15f, TableH = 0.15f, TableZ = 0.012f;
        static readonly Color TableFill = Color.Lerp(Art.Void, Art.Slate, 0.55f);

        // ---- part (a) state ----
        Transform _vecGroup, _tok, _id;
        Renderer _idPill, _idRule;
        TextMeshPro _idText;
        Material _capPos, _capNeg;
        Grabbable _idGrab;
        Vector3 _idHome;
        float[] _values;
        readonly List<Transform> _bars = new();
        readonly List<float> _barShow = new();
        bool _unfoldReady, _idReturning, _unfolding;
        // the unfolded vector answers the hands: a fingertip run along it reads the numbers one by one, and
        // two hands can pull it longer (there are thousands more where these came from)
        readonly List<Material> _barBody = new();
        readonly List<Color> _barBase = new();
        readonly List<float> _barLit = new();
        readonly List<TextMeshPro> _vals = new();
        readonly List<Transform> _more = new();
        Transform _scale, _open, _close;
        TextMeshPro _vecNote;
        float _xc, _half, _stretch = 1f, _stretchFrom, _handsFrom, _peekFrom;
        bool _vectorLive, _stretching;

        // ---- part (b) state ----
        class Region
        {
            public string name;
            public Color col;
            public Transform tr;
            public Plate table;
            public Renderer rule;
            public TextMeshPro label;
            public int filled;
            public float hover;
        }

        class Word
        {
            public string text;
            public int region;
            public Transform tr;
            public Tile tile;
            public Grabbable grab;
            public Vector3 home;
            public bool placed, returning;
            public Vector3 slot;      // where it sits on its table once placed
            public Region at;
        }

        readonly List<Region> _regions = new();
        readonly List<Word> _words = new();
        int _placed;

        public override IEnumerator Play()
        {
            // ================= (a) id → vector =================
            _vecGroup = new GameObject("Vector").transform;
            _vecGroup.SetParent(Root, false);

            _tok = Art.Tile(_vecGroup, "床", new Vector3(0, -0.035f, L.reach), 0.045f, 0.05f, 0.022f).transform;
            _idHome = new Vector3(0, -0.092f, L.reach - 0.005f);
            _id = MakeIdLabel(_vecGroup, _idHome);
            StartCoroutine(Appear());

            yield return L.Say("c2_a", "一个编号本身没有意义。47903 和 47904，可能毫无关系。");

            _values = VectorFor(TokenId);
            for (int i = 0; i < Dims; i++)
            {
                _bars.Add(MakeBar(i));
                _barShow.Add(0f);
            }

            _idGrab = _id.gameObject.AddComponent<Grabbable>();
            _idGrab.grabRadius = 0.05f;
            _idGrab.onGrab = g => L.Sfx("pop");
            _idGrab.onRelease = g =>
            {
                if (_unfoldReady) return;
                if (PullDistance() >= 0.08f) _unfoldReady = true;
                else StartCoroutine(IdBack());
            };
            StartCoroutine(PullLoop());

            var idMeets = Hover.On(_id.gameObject);   // the number comes to meet a hand
            idMeets.lean = 0.012f;
            idMeets.instanceMaterial = true;
            _peekFrom = Time.time - 2.0f;
            yield return L.WaitFor(() => _unfoldReady, "c2_hint", "这个编号里面还有东西，可以捏住它拉开看看。", 25f,
                Cue.Drag(() => Root.TransformPoint(_idHome), () => Root.TransformPoint(_idHome + new Vector3(0.15f, 0.01f, -0.02f))));
            yield return Unfold();
            StartCoroutine(VectorLoop());

            yield return L.Say("c2_b", "所以每个编号，都会换成一长串数，叫作向量。这里只画了十六个，真实模型里有几千个。");
            yield return L.Say("c2_c", "这串数，就是这个词在一个高维空间里的坐标。训练让意思相近的词，坐标也相近。");
            yield return ClearVector();

            // ================= (b) sort words into regions =================
            yield return BuildSort();
            StartCoroutine(SortLoop());
            yield return L.WaitFor(() => _placed >= _words.Count, "c2_hint2", "这几个词，可以各自放进你觉得它属于的那一片。", 25f,
                Cue.Drag(() => NextWord(true), () => NextWord(false)));
            yield return new WaitForSeconds(0.4f);
            L.Sfx("done");
            yield return L.Say("c2_d", "你凭语感完成的归类，模型是从文本里自己学出来的：出现在相似语境里的词，会被推到一起。");
        }

        // ---------------- (a) pulling the id open ----------------

        float PullDistance() => Vector3.Distance(Root.InverseTransformPoint(_id.position), _idHome);

        IEnumerator PullLoop()
        {
            while (!_unfoldReady && !_unfolding)
            {
                bool held = _idGrab != null && _idGrab.Held;
                // Waiting, the number shows what is inside it: its right edge stands a little proud, like a
                // drawer left ajar, and every few seconds it slides out far enough to let a bar or two show,
                // then closes again (further, the longer the wait).
                float cycle = Mathf.Repeat(Time.time - _peekFrom, 3.8f);
                float peek = cycle < 1.4f ? Mathf.Pow(Mathf.Sin(cycle / 1.4f * Mathf.PI), 2f) : 0f;
                float urge = 1f + L.Urge;
                if (!held && !_idReturning) _id.localPosition = _idHome + new Vector3(0.026f * urge * peek, 0, -0.004f * peek);
                float ajar = held || _idReturning ? 0f : (5f + 3f * Art.Breath(0.7f)) * urge;
                _id.localRotation = Quaternion.Slerp(_id.localRotation, Quaternion.Euler(0, ajar, 0), 1f - Mathf.Exp(-Time.deltaTime * 8f));
                // the amber rule under the number breathes; in the hand it is fully on
                SetIdRule(held ? 1f : 0.4f + 0.6f * Art.Breath());

                // the bars spool out along the thread between the id's home and where the hand holds it
                var a = _idHome;
                var h = Root.InverseTransformPoint(_id.position);
                float d = Vector3.Distance(a, h);
                for (int i = 0; i < Dims; i++)
                {
                    float want = d > 0.012f + i * 0.009f ? 1f : 0f;
                    _barShow[i] = Mathf.MoveTowards(_barShow[i], want, Time.deltaTime * 8f);
                    _bars[i].localPosition = Vector3.Lerp(a, h, (i + 1f) / (Dims + 1f));
                    _bars[i].localScale = Vector3.one * _barShow[i];
                }
                if (held && d >= 0.18f) _unfoldReady = true;
                yield return null;
            }
        }

        IEnumerator IdBack()
        {
            _idReturning = true;
            var from = _id.localPosition;
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.4f)
            {
                if (_unfoldReady || (_idGrab != null && _idGrab.Held)) { _idReturning = false; yield break; }
                _id.localPosition = Vector3.Lerp(from, _idHome, WorldKit.EaseInOut(t));
                yield return null;
            }
            _idReturning = false;
        }

        IEnumerator Unfold()
        {
            _unfolding = true;   // ends PullLoop even when the wait was skipped
            if (_idGrab != null) Destroy(_idGrab);
            _idGrab = null;
            yield return null;   // let the Grabbable go first
            Art.Paint(_idPill.material, Art.Slate);   // undo its hover glow
            _id.localRotation = Quaternion.identity;
            var idHover = _id.GetComponent<Hover>();
            if (idHover != null) idHover.muted = true;

            L.Sfx("snap");
            Burst.Spawn(_id.position, Art.Azure, 40);

            // final layout: 床 at the left, the id beneath it, the 16 bars in a row to its right
            var tokFrom = _tok.localPosition;
            var idFrom = _id.localPosition;
            var tokTo = new Vector3(-0.228f, RowY + 0.005f, L.reach);
            var idTo = new Vector3(-0.228f, RowY - 0.052f, L.reach - 0.005f);
            var barFrom = new List<Vector3>();
            var barScale = new List<float>();
            for (int i = 0; i < Dims; i++) { barFrom.Add(_bars[i].localPosition); barScale.Add(_barShow[i]); }

            var idInk = _idText.color;
            yield return Tween(1.0f, t =>
            {
                float e = WorldKit.EaseInOut(t);
                // the number has done its job: the amber leaves it, the vector is what to look at now
                SetIdRule(1f - e);
                _idText.color = Color.Lerp(idInk, Art.Mist, e);
                _tok.localPosition = Vector3.Lerp(tokFrom, tokTo, e);
                _id.localPosition = Vector3.Lerp(idFrom, idTo, e);
                for (int i = 0; i < Dims; i++)
                {
                    float k = WorldKit.EaseInOut(Mathf.Clamp01(t * 1.5f - i * 0.03f));
                    _bars[i].localPosition = Vector3.Lerp(barFrom[i], BarHome(i), k);
                    _bars[i].localScale = Vector3.one * Mathf.Lerp(barScale[i], 1f, k);
                }
            });

            // the scale the bars sit on: a zero line with a tick under every dimension, drawn out from its centre
            float x0 = BarX0 - 0.012f, x1 = BarX0 + (Dims - 1) * BarStep + 0.012f;
            float xc = (x0 + x1) * 0.5f;
            _xc = xc;
            _half = (x1 - x0) * 0.5f + 0.006f;
            var scale = new GameObject("Scale").transform;
            _scale = scale;
            scale.SetParent(_vecGroup, false);
            scale.localPosition = new Vector3(xc, RowY, L.reach + 0.002f);
            scale.localScale = new Vector3(0f, 1f, 1f);
            var lineMat = Art.Flat(Art.Line);
            Art.Prim(PrimitiveType.Cube, scale, Vector3.zero, new Vector3(x1 - x0, 0.0012f, 0.0012f), lineMat);
            for (int i = 0; i < Dims; i++)
                Art.Prim(PrimitiveType.Cube, scale, new Vector3(BarX0 + i * BarStep - xc, 0, 0.004f), new Vector3(0.001f, 0.007f, 0.001f), lineMat);

            // square brackets drawn as hairlines (not giant glyphs); they open from the zero line
            float bh = BarMaxH + 0.004f;
            var open = Bracket(x0 - 0.006f, -1f, bh);
            var close = Bracket(x1 + 0.006f, 1f, bh);
            open.localScale = close.localScale = new Vector3(1f, 0f, 1f);
            _open = open;
            _close = close;

            var caption = Art.Label("向量", _vecGroup, new Vector3(xc, RowY + 0.094f, L.reach + 0.01f), Art.ReachBody, Art.Mist);
            var note = Art.Label("示意：16 维，数值为演示", _vecGroup, new Vector3(xc, RowY + 0.077f, L.reach + 0.01f), Art.ReachSmall, Art.Dim);
            caption.alpha = note.alpha = 0;
            _vecNote = note;

            // the dimensions that are not drawn: three slivers in every gap, flat until two hands pull the row longer
            var moreMat = Art.Solid(Color.Lerp(Art.Slate, Art.Line, 0.5f));
            for (int i = 0; i < Dims - 1; i++)
                for (int j = 0; j < 3; j++)
                {
                    float hgt = 0.006f + 0.03f * Mathf.Abs(Mathf.Sin(i * 3.1f + j * 1.7f + 0.4f));
                    float sgn = Mathf.Sin(i * 1.3f + j * 2.9f) >= 0 ? 1f : -1f;
                    var m = Art.Prim(PrimitiveType.Cube, _vecGroup, new Vector3(0, RowY + sgn * hgt * 0.5f, L.reach + 0.001f),
                        new Vector3(0.003f, hgt, 0.004f), moreMat).transform;
                    m.gameObject.SetActive(false);
                    _more.Add(m);
                }

            // one decimal, so each read-out fits its 2.6 cm column at the smallest legible size
            var vals = new List<TextMeshPro>();
            for (int i = 0; i < Dims; i++)
            {
                float r = Mathf.Round(_values[i] * 10f) / 10f;
                if (r == 0f) r = 0f;   // no "-0.0"
                var vt = Art.Label(r.ToString("0.0"), _bars[i], new Vector3(0, -BarMaxH - 0.014f, -0.006f), Art.ReachSmall, Art.Mist);
                vt.alpha = 0;
                vals.Add(vt);
                _vals.Add(vt);
            }

            yield return Tween(0.7f, t =>
            {
                float e = Art.EaseOut(t);
                scale.localScale = new Vector3(e, 1f, 1f);
                open.localScale = close.localScale = new Vector3(1f, Art.EaseOut(Mathf.Clamp01(t * 1.6f - 0.3f)), 1f);
                caption.alpha = note.alpha = t;
                for (int i = 0; i < Dims; i++) vals[i].alpha = Mathf.Clamp01(t * 2f - i * 0.06f);
            });
            _vectorLive = true;
        }

        /// <summary>
        /// The unfolded vector, while it is on show. A fingertip over a bar brings that one number forward
        /// (the bar takes its full colour, its read-out turns paper white, a tick whose pitch follows the
        /// value) — run a finger along the row and you read the vector. Two hands pinching the row and moving
        /// apart draw it longer: the sixteen spread and the dimensions that were left out show between them.
        /// Let go and it closes to sixteen again.
        /// </summary>
        IEnumerator VectorLoop()
        {
            while (!_vectorLive) yield return null;
            string noteText = _vecNote.text;
            while (_vectorLive)
            {
                float dt = Time.deltaTime;
                // ---- two hands: stretch ----
                Hands.Hand a = null, b = null;
                if (Hands.I != null)
                    foreach (var h in Hands.I.Both)
                    {
                        if (!h.tracked || !h.pinching) continue;
                        var l = Root.InverseTransformPoint(h.pinchPoint);
                        if (Mathf.Abs(l.y - RowY) > 0.1f || Mathf.Abs(l.z - L.reach) > 0.09f || Mathf.Abs(l.x - _xc) > _half * _stretch + 0.08f) continue;
                        if (a == null) a = h; else b = h;
                    }
                if (a != null && b != null)
                {
                    float d = Vector3.Distance(a.pinchPoint, b.pinchPoint);
                    if (!_stretching) { _stretching = true; _handsFrom = Mathf.Max(0.05f, d); _stretchFrom = _stretch; a.Buzz(0.3f, 0.03f); b.Buzz(0.3f, 0.03f); }
                    _stretch = Mathf.Lerp(_stretch, Mathf.Clamp(_stretchFrom * d / _handsFrom, 1f, 1.5f), 1f - Mathf.Exp(-dt * 14f));
                }
                else
                {
                    _stretching = false;
                    _stretch = Mathf.Lerp(_stretch, 1f, 1f - Mathf.Exp(-dt * 5f));
                    if (_stretch < 1.002f) _stretch = 1f;
                }
                float open = Mathf.Clamp01((_stretch - 1f) / 0.3f);
                _scale.localScale = new Vector3(_stretch, 1f, 1f);
                SetX(_open, _xc - _half * _stretch);
                SetX(_close, _xc + _half * _stretch);
                for (int i = 0; i < _more.Count; i++)
                {
                    var m = _more[i];
                    bool show = open > 0.01f;
                    if (m.gameObject.activeSelf != show) m.gameObject.SetActive(show);
                    if (!show) continue;
                    int gap = i / 3, j = i % 3;
                    float x = BarX0 + (gap + (j + 1) / 4f) * BarStep;
                    SetX(m, _xc + (x - _xc) * _stretch);
                    var sc = m.localScale;
                    sc.x = 0.003f * open;
                    m.localScale = sc;
                }
                string want = open > 0.5f ? "真实模型：几千维" : noteText;
                if (_vecNote.text != want) _vecNote.text = want;

                // ---- one fingertip: read a number ----
                for (int i = 0; i < Dims; i++)
                {
                    float bx = _xc + (BarX0 + i * BarStep - _xc) * _stretch;
                    bool on = false;
                    if (Hands.I != null && !_stretching)
                        foreach (var h in Hands.I.Both)
                        {
                            if (!h.tracked || h.pinching) continue;
                            var l = Root.InverseTransformPoint(h.indexTip);
                            if (Mathf.Abs(l.x - bx) < BarStep * 0.5f && Mathf.Abs(l.y - RowY) < BarMaxH + 0.03f && Mathf.Abs(l.z - L.reach) < 0.045f) on = true;
                        }
                    if (on && _barLit[i] < 0.15f) L.Sfx("tick", 0.75f + 0.35f * (_values[i] + 1f), 0.2f);
                    _barLit[i] = Mathf.MoveTowards(_barLit[i], on ? 1f : 0f, dt * (on ? 12f : 3f));
                    float k = _barLit[i];
                    SetX(_bars[i], bx);
                    _bars[i].localScale = new Vector3(1f + 0.12f * k, 1f, 1f);
                    Art.Paint(_barBody[i], Color.Lerp(_barBase[i], Sign(_values[i]), 0.75f * k));
                    _vals[i].color = Art.Ink(Color.Lerp(Art.Mist, Art.Paper, k));
                    _vals[i].transform.localScale = Vector3.one * (1f + 0.25f * k);
                }
                yield return null;
            }
        }

        static void SetX(Transform t, float x) { var p = t.localPosition; p.x = x; t.localPosition = p; }

        /// <summary>For the wordless hint: the first word still waiting (from = true) and the table it belongs on.</summary>
        Vector3 NextWord(bool from)
        {
            foreach (var w in _words)
                if (!w.placed && w.tr != null)
                    return from ? w.tr.position : _regions[w.region].tr.position;
            return Root.TransformPoint(new Vector3(0, RowY, L.reach));
        }

        /// <summary>One square bracket at x, as three hairlines; `dir` −1 opens to the right ("["), +1 to the left.</summary>
        Transform Bracket(float x, float dir, float halfH)
        {
            var b = new GameObject("Bracket").transform;
            b.SetParent(_vecGroup, false);
            b.localPosition = new Vector3(x, RowY, L.reach);
            var mat = Art.Flat(Art.Line);
            const float th = 0.0016f, lip = 0.007f;
            Art.Prim(PrimitiveType.Cube, b, Vector3.zero, new Vector3(th, halfH * 2f, th), mat);
            Art.Prim(PrimitiveType.Cube, b, new Vector3(-dir * (lip - th) * 0.5f, halfH - th * 0.5f, 0), new Vector3(lip, th, th), mat);
            Art.Prim(PrimitiveType.Cube, b, new Vector3(-dir * (lip - th) * 0.5f, -halfH + th * 0.5f, 0), new Vector3(lip, th, th), mat);
            return b;
        }

        IEnumerator Appear()
        {
            _id.gameObject.SetActive(false);
            StartCoroutine(Art.Arrive(_tok, 0.5f));
            yield return new WaitForSeconds(0.12f);
            _id.gameObject.SetActive(true);
            yield return Art.Arrive(_id, 0.45f);
        }

        void SetIdRule(float k)
        {
            if (_idRule == null) return;
            _idRule.enabled = k > 0.01f;
            _idRule.sharedMaterial.SetColor("_BaseColor", Color.Lerp(Art.Tinted(Art.Amber), Art.Lit(Art.Amber), k));
            var s = _idRule.transform.localScale;
            s.x = Mathf.Lerp(0.014f, 0.034f, k);
            _idRule.transform.localScale = s;
        }

        IEnumerator ClearVector()
        {
            yield return new WaitForSeconds(0.3f);
            _vectorLive = false;   // hands off: the vector is being put away
            yield return null;
            var kids = new List<Transform>();
            var scales = new List<Vector3>();
            foreach (Transform c in _vecGroup) { kids.Add(c); scales.Add(c.localScale); }
            var texts = _vecGroup.GetComponentsInChildren<TextMeshPro>();
            var alphas = new List<float>();
            foreach (var tx in texts) alphas.Add(tx.alpha);
            yield return Tween(0.7f, t =>
            {
                for (int i = 0; i < kids.Count; i++)
                {
                    float k = WorldKit.EaseInOut(Mathf.Clamp01(t * 1.4f - i * 0.015f));
                    kids[i].localScale = scales[i] * (1f - k);
                }
                for (int i = 0; i < texts.Length; i++) texts[i].alpha = alphas[i] * (1f - t);
            });
            _vecGroup.gameObject.SetActive(false);
        }

        Vector3 BarHome(int i) => new Vector3(BarX0 + i * BarStep, RowY, L.reach);

        Transform MakeBar(int i)
        {
            var v = _values[i];
            var go = new GameObject("Dim " + i);
            go.transform.SetParent(_vecGroup, false);
            go.transform.localPosition = _idHome;
            go.transform.localScale = Vector3.zero;
            float h = Mathf.Max(0.003f, Mathf.Abs(v) * BarMaxH);
            float sgn = v >= 0 ? 1f : -1f;
            // body: slate leaning to the sign colour, more the larger the value (pigment, no glow)
            var baseCol = Art.Tinted(Sign(v), 0.45f + 0.55f * Mathf.Abs(v));
            var body = Art.Slab(go.transform, new Vector3(0, sgn * h * 0.5f, 0), BarW, h, BarD, baseCol, Mathf.Min(0.002f, h * 0.3f));
            _barBody.Add(body.sharedMaterial);
            _barBase.Add(baseCol);
            _barLit.Add(0f);
            // tip: a thin cap of light in the sign colour (two shared materials for all sixteen)
            if (_capPos == null) { _capPos = Art.Flat(Art.Lit(Art.Azure)); _capNeg = Art.Flat(Art.Lit(Art.Violet)); }
            Art.Prim(PrimitiveType.Cube, go.transform, new Vector3(0, sgn * h, -BarD * 0.5f),
                new Vector3(BarW, 0.0012f, 0.0012f), v >= 0 ? _capPos : _capNeg);
            return go.transform;
        }

        Transform MakeIdLabel(Transform parent, Vector3 local)
        {
            var go = new GameObject("Id " + TokenId);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            // pill first: Grabbable brightens the first renderer it finds
            _idPill = Art.Slab(go.transform, Vector3.zero, 0.062f, 0.026f, 0.008f, Art.Slate);
            // the number is this scene's one amber: amber ink, and a rule of light under it
            _idText = Art.Label(TokenId.ToString(), go.transform, new Vector3(0, 0.0015f, -0.0055f), 0.15f, Art.Amber);
            _idRule = Art.Rule(go.transform, new Vector3(0, -0.0092f, -0.0046f), 0.03f, 0.0012f, Art.Lit(Art.Amber));
            return go.transform;
        }

        /// <summary>16 deterministic values in [-1, 1] from the id (xorshift). Illustrative, not real weights.</summary>
        static float[] VectorFor(int id)
        {
            var v = new float[Dims];
            uint s = unchecked((uint)id * 2654435761u + 0x9E3779B9u);
            if (s == 0) s = 1;
            for (int i = 0; i < Dims; i++)
            {
                s ^= s << 13;
                s ^= s >> 17;
                s ^= s << 5;
                float f = (s & 0xFFFF) / 65535f * 2f - 1f;
                v[i] = Mathf.Round(f * 100f) / 100f;
            }
            return v;
        }

        // ---------------- (b) sorting ----------------

        IEnumerator BuildSort()
        {
            var regionDefs = new (string name, Color col, float x)[]
            {
                ("动物", Art.Azure, -0.19f),
                ("水果", Art.Jade, 0f),
                ("城市", Art.Violet, 0.19f),
            };
            foreach (var d in regionDefs)
            {
                var r = new Region { name = d.name, col = d.col };
                var go = new GameObject("Region " + d.name);
                r.tr = go.transform;
                r.tr.SetParent(Root, false);
                r.tr.localPosition = new Vector3(d.x, 0f, L.reach + (d.x == 0f ? 0.02f : 0f));
                // a dark table top behind where the words will sit, a hairline border, and one short line of
                // light in the category colour on its top edge, under the label
                r.table = Art.Plate(r.tr, new Vector3(0, 0, TableZ), TableW, TableH, 0.012f, TableFill, Art.A(Art.Line, 0.8f));
                r.table.Alpha(0f);
                r.rule = Art.Rule(r.tr, new Vector3(0, TableH * 0.5f, TableZ - 0.001f), 0.05f, 0.0014f, Art.Lit(d.col));
                r.rule.transform.localScale = new Vector3(0f, 0.0014f, 0.0014f);
                r.label = Art.Label(d.name, r.tr, new Vector3(0, 0.095f, 0), 0.17f, d.col);
                r.label.alpha = 0;
                r.tr.localScale = Vector3.one * 0.94f;
                _regions.Add(r);
            }

            // shuffled so that no region sits right above its own words
            var wordDefs = new (string text, int region)[]
            {
                ("苹果", 1), ("北京", 2), ("猫", 0), ("上海", 2), ("香蕉", 1), ("狗", 0),
            };
            for (int i = 0; i < wordDefs.Length; i++)
            {
                var w = new Word { text = wordDefs[i].text, region = wordDefs[i].region };
                w.home = new Vector3(-0.2f + i * 0.08f, RowY - 0.02f, L.reach - 0.04f);   // clear of the subtitle card (ART.md §6)
                float width = 0.02f + 0.025f * w.text.Length;
                w.tile = Art.Tile(Root, w.text, w.home, width, 0.045f, 0.022f, 0.26f);
                w.tr = w.tile.transform;
                w.tr.gameObject.SetActive(false);
                _words.Add(w);
            }

            // the three tables arrive left to right, a beat apart
            yield return Tween(0.9f, t =>
            {
                for (int i = 0; i < _regions.Count; i++)
                {
                    var r = _regions[i];
                    float e = Art.EaseOut(Mathf.Clamp01(t * 1.5f - i * 0.25f));
                    r.tr.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, e);
                    r.table.Alpha(e);
                    r.rule.transform.localScale = new Vector3(0.05f * e, 0.0014f, 0.0014f);
                    r.label.alpha = e;
                }
            });
            for (int i = 0; i < _words.Count; i++)
            {
                var w = _words[i];
                L.Sfx("pop", 0.9f + i * 0.05f, 0.4f);
                w.tr.gameObject.SetActive(true);
                yield return Art.Arrive(w.tr, 0.35f);
            }

            foreach (var w in _words)
            {
                var word = w;
                word.grab = word.tr.gameObject.AddComponent<Grabbable>();
                word.grab.grabRadius = 0.045f;
                word.grab.onGrab = g => L.Sfx("pop", 1.1f, 0.6f);
                word.grab.onRelease = g => OnDrop(word);
                Hover.On(word.tr.gameObject).lean = 0.01f;   // a word comes a little way to meet the hand
            }
        }

        int NearestRegion(Vector3 world, float within)
        {
            int best = -1;
            float bd = within;
            for (int r = 0; r < _regions.Count; r++)
            {
                float d = Vector3.Distance(world, _regions[r].tr.position);
                if (d < bd) { bd = d; best = r; }
            }
            return best;
        }

        void OnDrop(Word w)
        {
            if (w.placed) return;
            int r = NearestRegion(w.tr.position, 0.1f);
            if (r == w.region)
            {
                w.placed = true;
                StartCoroutine(Snap(w, _regions[r]));
            }
            else
            {
                if (r >= 0) L.Sfx("pop", 0.6f, 0.45f);
                StartCoroutine(FloatHome(w));
            }
        }

        IEnumerator Snap(Word w, Region r)
        {
            if (w.grab != null) Destroy(w.grab);
            w.grab = null;
            yield return null;   // let the Grabbable finish its last frame

            var hover = w.tr.GetComponent<Hover>();
            if (hover != null) hover.lean = 0f;
            int slot = r.filled++;
            var to = r.tr.localPosition + new Vector3(0, slot == 0 ? 0.022f : -0.028f, -0.005f);
            w.slot = to;
            w.at = r;
            var from = w.tr.localPosition;
            L.Sfx("snap");
            Burst.Spawn(r.tr.position, r.col, 30);
            yield return Tween(0.35f, k =>
            {
                float e = WorldKit.EaseInOut(k);
                w.tr.localPosition = Vector3.Lerp(from, to, e);
                w.tr.localScale = Vector3.one * Mathf.Lerp(1f, 0.8f, e);
                // it belongs here now: a rule of light in the category's colour, the body leaning slightly to it
                // (Tint also repaints the body, undoing the Grabbable's hover glow)
                w.tile.Tint(r.col, 0.3f * e);
                w.tile.Rule(r.col, e);
            });
            _placed++;

            // It can still be picked up — and tried on another table. It will not stay there: where a word
            // sits is decided by what it means, so it goes back to its own.
            if (w.tr == null) yield break;
            w.grab = w.tr.gameObject.AddComponent<Grabbable>();
            w.grab.grabRadius = 0.04f;
            w.grab.onGrab = g => L.Sfx("pop", 1.1f, 0.5f);
            w.grab.onRelease = g =>
            {
                int over = NearestRegion(w.tr.position, 0.1f);
                if (over >= 0 && _regions[over] != w.at) L.Sfx("pop", 0.6f, 0.45f);
                StartCoroutine(BackToSlot(w));
            };
        }

        IEnumerator BackToSlot(Word w)
        {
            var from = w.tr.localPosition;
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.5f)
            {
                if (w.grab != null && w.grab.Held) yield break;
                w.tr.localPosition = Vector3.Lerp(from, w.slot, WorldKit.EaseInOut(t));
                yield return null;
            }
            w.tr.localPosition = w.slot;
            w.tile.Tint(w.at.col, 0.3f);   // repaint: undoes the hover glow it had in the hand
        }

        IEnumerator FloatHome(Word w)
        {
            w.returning = true;
            var from = w.tr.localPosition;
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.7f)
            {
                if (w.grab != null && w.grab.Held) { w.returning = false; yield break; }
                w.tr.localPosition = Vector3.Lerp(from, w.home, WorldKit.EaseInOut(t));
                yield return null;
            }
            w.tr.localPosition = w.home;
            w.returning = false;
        }

        IEnumerator SortLoop()
        {
            while (true)
            {
                // a region lights up while a held word hovers over it; filled regions stay a little brighter
                foreach (var r in _regions) r.hover = Mathf.MoveTowards(r.hover, 0f, Time.deltaTime * 3f);
                foreach (var w in _words)
                {
                    if (w.grab == null || !w.grab.Held) continue;
                    int r = NearestRegion(w.tr.position, 0.1f);
                    if (r >= 0) _regions[r].hover = Mathf.MoveTowards(_regions[r].hover, 1f, Time.deltaTime * 9f);
                }
                foreach (var r in _regions)
                {
                    // hover: the border turns to the category colour and the top leans towards it;
                    // each word it holds leaves it a little more of that colour
                    float lean = Mathf.Clamp01(0.1f * r.filled + 0.3f * r.hover);
                    r.table.Fill(Color.Lerp(TableFill, Art.Tinted(r.col), lean));
                    r.table.Border(Color.Lerp(Art.A(Art.Line, 0.8f), Art.Lit(r.col), r.hover), Mathf.Lerp(0.0009f, 0.0014f, r.hover));
                }
                yield return null;
            }
        }

        // ---------------- helpers ----------------

        static IEnumerator Tween(float dur, System.Action<float> step)
        {
            for (float t = 0; t < 1f; t += Time.deltaTime / dur) { step(t); yield return null; }
            step(1f);
        }

    }
}
