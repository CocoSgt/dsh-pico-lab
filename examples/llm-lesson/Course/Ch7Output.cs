using System.Collections;
using TMPro;
using UnityEngine;

namespace PicoWorld
{
    /// <summary>
    /// Chapter 7 — output: candidates on a balance. The line 床前明月光，疑是地上＿ hangs at reading distance.
    /// Within reach stand five slate probability columns, each topped by an azure edge of light and a token
    /// tile; the player takes one tile and drops it into the slot (slate, with a breathing amber rule), which
    /// fills the far line. Then a matte temperature dial with an amber pointer appears; turning it reshapes
    /// the columns live with softmax(logits / T).
    /// </summary>
    public class Ch7Output : Chapter
    {
        public override string Title => "输出";

        static readonly string[] Words = { "霜", "雪", "光", "水", "白" };
        static readonly float[] Probs = { 0.78f, 0.07f, 0.05f, 0.04f, 0.03f };
        const float RestOfVocab = 0.03f;          // everything else in the vocabulary, lumped together
        const float MaxH = 0.13f, BaseY = -0.16f, TMin = 0.2f, TMax = 2.0f;
        const float BarW = 0.022f, BarD = 0.012f, EdgeT = 0.0022f, CapSize = 0.036f;

        readonly Transform[] _pivots = new Transform[5], _caps = new Transform[5], _edges = new Transform[5];
        readonly Tile[] _capTiles = new Tile[5];
        readonly TextMeshPro[] _pText = new TextMeshPro[5];
        readonly Grabbable[] _grabs = new Grabbable[5];
        readonly float[] _p = new float[5], _shown = new float[5], _grow = new float[5];

        Transform _slot;
        Plate _blank;
        Material _slotMat, _slotRule;
        Renderer _slotRuleR;
        TextMeshPro _farWord, _tempText;
        Vector3 _blankLocal, _slotLocal;
        int _chosen = -1;
        bool _filled, _grown, _running = true, _sawLow, _sawHigh;
        float _barsZ, _lastTick;

        static float BarX(int i) => -0.2f + 0.08f * i;

        public override IEnumerator Play()
        {
            _barsZ = L.reach + 0.02f;
            for (int i = 0; i < 5; i++) { _p[i] = Probs[i]; _shown[i] = Probs[i]; }

            BuildPoem();
            StartCoroutine(Tick());
            yield return L.Say("c7_a", "走到最后一层，模型要回答唯一的问题：下一个词元是什么？");

            BuildBars();
            StartCoroutine(GrowBars());
            yield return L.Say("c7_b", "它给词表里的每一个词元都算了一个概率。这里是排名最高的几个。");
            while (!_grown) yield return null;

            EnableGrab();
            yield return L.WaitFor(() => _filled, "c7_hint", "选一个，把它填进句子的空位。");

            if (_chosen == 0) yield return L.Say("c7_c1", "霜。概率最高，也和原诗一样。");
            else yield return L.Say("c7_c2", "你选的不是最高的那个，也能接上，只是更少见。模型有时也会这样选。");

            StartCoroutine(BuildDial());
            yield return L.Say("c7_d", "选哪个，由一个叫温度的参数控制。");
            yield return L.WaitFor(() => _sawLow && _sawHigh, "c7_hint2", "捏住旋钮，转动手腕。");
            yield return new WaitForSeconds(0.4f);
            L.Sfx("done");
            yield return L.Say("c7_e", "温度低，分布变尖，几乎只选最稳的；温度高，分布变平，冷门的词也有机会。写代码用低温，写诗可以高一点。");
            yield return new WaitForSeconds(1f);
            _running = false;
        }

        // ---------------- build ----------------

        void BuildPoem()
        {
            float y = 0.15f, z = L.read, bx = 0.28f;
            _blankLocal = new Vector3(bx, y, z);
            var line = Art.Label("床前明月光，疑是地上", Root, new Vector3(bx - 0.04f - 2f, y, z), Art.ReadTitle, Art.Paper,
                TextAlignmentOptions.Right);
            line.alpha = 0;
            StartCoroutine(Lesson.FadeText(line, 0, 1, 0.8f));

            // the blank: a slate card whose hairline border breathes towards amber until it is filled
            _blank = Art.Plate(Root, _blankLocal, 0.055f, 0.06f, 0.007f, Art.Slate, Art.Line);
            _farWord = Art.Label("", Root, _blankLocal + new Vector3(0, 0, -0.006f), Art.ReadTitle, Art.Amber);
        }

        void BuildBars()
        {
            var body = Art.Solid(Art.Slate);                 // one material for the five columns
            var edge = Art.Flat(Art.Lit(Art.Azure));         // … and one for their edges of light
            for (int i = 0; i < 5; i++)
            {
                var pivot = new GameObject("Bar " + Words[i]).transform;
                pivot.SetParent(Root, false);
                pivot.localPosition = new Vector3(BarX(i), BaseY, _barsZ);
                pivot.localScale = new Vector3(1, 0.001f, 1);
                Art.Prim(PrimitiveType.Cube, pivot, new Vector3(0, 0.5f, 0), new Vector3(BarW, 1f, BarD), body);
                _pivots[i] = pivot;

                // the probability is read off this thin azure line riding on top of the column
                var e = Art.Prim(PrimitiveType.Cube, Root, pivot.localPosition, new Vector3(BarW + 0.003f, EdgeT, BarD + 0.001f), edge);
                e.enabled = false;
                _edges[i] = e.transform;

                // the token tile: what you take and drop into the sentence (its slab is the first renderer,
                // which is the one Grabbable brightens on hover)
                var cap = Art.Tile(Root, Words[i], pivot.localPosition + new Vector3(0, 0.02f, -0.004f), CapSize, CapSize, 0.014f, 0.24f);
                cap.transform.localScale = Vector3.zero;
                _capTiles[i] = cap;
                _caps[i] = cap.transform;

                _pText[i] = Art.Label("", Root, Vector3.zero, Art.ReachBody, Art.Mist);
                _pText[i].alpha = 0;
            }
            // the floor the columns stand on
            Art.Rule(Root, new Vector3(BarX(2), BaseY - 0.0006f, _barsZ), 0.38f, 0.0012f, Art.Line);
            var note = Art.Label("下一个词元的概率<color=#66718A>（示意）</color>", Root, new Vector3(BarX(3) + 0.04f, -0.045f, _barsZ - 0.008f),   // above anything the short columns can reach at T = 2
                Art.ReachSmall, Art.Mist);
            note.alpha = 0;
            StartCoroutine(Lesson.FadeText(note, 0, 1, 0.6f));

            // the slot within reach: a small copy of the blank — slate, with an amber rule that breathes while it waits
            _slotLocal = new Vector3(BarX(2), 0.0f, L.reach - 0.01f);
            var slab = Art.Slab(Root, _slotLocal, 0.042f, 0.046f, 0.004f, Art.Slate);
            _slot = slab.transform;
            _slotMat = slab.sharedMaterial;
            _slotRuleR = Art.Rule(_slot, new Vector3(0, -0.016f, -0.0026f), 0.026f, 0.0016f, Art.Tinted(Art.Amber));
            _slotRule = _slotRuleR.sharedMaterial;
            Art.Label("疑是地上", Root, new Vector3(_slotLocal.x - 0.035f - 2f, _slotLocal.y, _slotLocal.z), 0.2f, Art.Mist,
                TextAlignmentOptions.Right);
        }

        IEnumerator GrowBars()
        {
            for (float t = 0; t < 1; t += Time.deltaTime / 1.4f)
            {
                for (int i = 0; i < 5; i++) _grow[i] = WorldKit.EaseInOut(Mathf.Clamp01((t * 1.4f - i * 0.08f) / 0.7f));
                yield return null;
            }
            for (int i = 0; i < 5; i++) _grow[i] = 1;
            yield return null;   // let Tick place the caps at their final height
            _grown = true;
        }

        void EnableGrab()
        {
            for (int i = 0; i < 5; i++)
            {
                var g = _caps[i].gameObject.AddComponent<Grabbable>();
                g.grabRadius = 0.05f;
                int idx = i;
                g.onRelease = gr => OnDrop(idx, gr);
                _grabs[i] = g;
            }
        }

        void OnDrop(int i, Grabbable g)
        {
            if (_chosen >= 0) return;
            if (Vector3.Distance(g.transform.position, _slot.position) < 0.07f)
            {
                _chosen = i;
                StartCoroutine(Fill(i));
            }
            else StartCoroutine(g.Fly(g.Home, 0.35f));
        }

        IEnumerator Fill(int i)
        {
            for (int j = 0; j < 5; j++)
            {
                if (_grabs[j] != null) Destroy(_grabs[j]);
                _grabs[j] = null;
            }
            yield return null;   // the Grabbables are gone; reset the hover glow they left, and mark the chosen one
            for (int j = 0; j < 5; j++) _capTiles[j].Focus(Art.Amber, j == i ? 1f : 0f);

            var cap = _caps[i];
            Vector3 from = cap.position, to = _slot.position - Root.forward * 0.01f;
            for (float t = 0; t < 1; t += Time.deltaTime / 0.25f)
            {
                cap.position = Vector3.Lerp(from, to, WorldKit.EaseInOut(t));
                yield return null;
            }
            cap.position = to;
            L.Sfx("snap");
            Burst.Spawn(_slot.position, Art.Amber, 30);
            _slotRuleR.enabled = false;
            Art.Paint(_slotMat, Art.Slate);

            // a small point of light carries the token to the sentence
            var spark = Art.Prim(PrimitiveType.Sphere, Root, Vector3.zero, Vector3.one * 0.008f, Art.Flat(Art.Lit(Art.Amber))).transform;
            Vector3 a = _slot.position, b = Root.TransformPoint(_blankLocal);
            spark.position = a;
            for (float t = 0; t < 1; t += Time.deltaTime / 0.55f)
            {
                float e = WorldKit.EaseInOut(t);
                spark.position = Vector3.Lerp(a, b, e) + Root.up * Mathf.Sin(e * Mathf.PI) * 0.06f;
                yield return null;
            }
            Destroy(spark.gameObject);

            _blank.Border(Art.Line);
            _farWord.text = Words[i];
            _farWord.alpha = 0;
            StartCoroutine(Lesson.FadeText(_farWord, 0, 1, 0.4f));
            L.Sfx("pop");
            _filled = true;
        }

        IEnumerator BuildDial()
        {
            // the dial's pointer takes over as the one amber thing: the chosen tile and the far word step back
            if (_chosen >= 0)
            {
                var chosen = _capTiles[_chosen];
                StartCoroutine(Art.Tween(0.4f, k =>
                {
                    chosen.Focus(Art.Amber, Mathf.Lerp(1f, 0.3f, k));
                    _farWord.color = Color.Lerp(Art.Ink(Art.Amber), Art.Paper, k);
                }));
            }

            var d = new GameObject("TemperatureDial").transform;
            d.SetParent(Root, false);
            d.localPosition = new Vector3(0.22f, -0.12f, L.reach);

            // matte disc with a slightly lighter raised centre
            var face = Art.Prim(PrimitiveType.Cylinder, d, Vector3.zero, new Vector3(0.05f, 0.004f, 0.05f), Art.Solid(Art.Slate)).transform;
            face.localRotation = Quaternion.Euler(90, 0, 0);
            var hub = Art.Prim(PrimitiveType.Cylinder, d, new Vector3(0, 0, -0.004f), new Vector3(0.03f, 0.0012f, 0.03f), Art.Solid(Art.SlateHi)).transform;
            hub.localRotation = Quaternion.Euler(90, 0, 0);

            var pointer = new GameObject("Pointer").transform;
            pointer.SetParent(d, false);
            pointer.localPosition = new Vector3(0, 0, -0.007f);
            Art.Prim(PrimitiveType.Cube, pointer, new Vector3(0, 0.013f, 0), new Vector3(0.003f, 0.022f, 0.002f), Art.Flat(Art.Lit(Art.Amber)));

            // scale: an arc from 0.2 to 2.0 with a tick every 0.3 (longer at the labelled ends and at 1.0)
            const float r = 0.036f;
            var pts = new Vector3[28];
            for (int k = 0; k < pts.Length; k++)
            {
                float ang = Mathf.Lerp(-135f, 135f, k / (pts.Length - 1f)) * Mathf.Deg2Rad;
                pts[k] = new Vector3(Mathf.Sin(ang) * r, Mathf.Cos(ang) * r, 0);
            }
            var arc = Art.Stroke(d, 0.0012f, Art.Line);
            arc.positionCount = pts.Length;
            arc.SetPositions(pts);

            var tickMat = Art.Flat(Art.Mist);
            for (int k = 0; k <= 6; k++)
            {
                float deg = Mathf.Lerp(-135f, 135f, k / 6f), ang = deg * Mathf.Deg2Rad;
                bool major = k == 0 || k == 6;
                float len = major ? 0.007f : 0.004f;
                var tick = Art.Prim(PrimitiveType.Cube, d, new Vector3(Mathf.Sin(ang), Mathf.Cos(ang), 0) * (r + len * 0.5f),
                    new Vector3(0.0012f, len, 0.0012f), tickMat).transform;
                tick.localRotation = Quaternion.Euler(0, 0, -deg);
            }

            float lo = -135f * Mathf.Deg2Rad, hi = 135f * Mathf.Deg2Rad;
            Art.Label("0.2", d, new Vector3(Mathf.Sin(lo), Mathf.Cos(lo), 0) * 0.055f + new Vector3(0, 0, -0.003f), Art.ReachSmall, Art.Mist);
            Art.Label("2.0", d, new Vector3(Mathf.Sin(hi), Mathf.Cos(hi), 0) * 0.055f + new Vector3(0, 0, -0.003f), Art.ReachSmall, Art.Mist);
            _tempText = Art.Label("温度 1.0", d, new Vector3(0, 0.064f, -0.003f), 0.18f, Art.Paper);

            var dial = d.gameObject.AddComponent<Dial>();
            dial.pointer = pointer;
            dial.value = (1f - TMin) / (TMax - TMin);   // start at T = 1: the distribution the bars already show
            dial.onChange = OnTemperature;

            L.Sfx("pop", 0.8f, 0.6f);
            yield return Art.Arrive(d, 0.5f);
        }

        void OnTemperature(float v)
        {
            float T = Mathf.Lerp(TMin, TMax, v);
            if (T < 0.5f) _sawLow = true;
            if (T > 1.4f) _sawHigh = true;
            _tempText.text = "温度 " + T.ToString("0.0");

            // softmax(logits / T); logits fixed from the illustrative probabilities
            float max = Mathf.Log(Probs[0]) / T, sum = 0;
            var e = new float[6];
            for (int i = 0; i < 6; i++)
            {
                float logit = Mathf.Log(i < 5 ? Probs[i] : RestOfVocab);
                e[i] = Mathf.Exp(logit / T - max);
                sum += e[i];
            }
            for (int i = 0; i < 5; i++) _p[i] = e[i] / sum;

            if (Mathf.Abs(T - _lastTick) >= 0.1f)
            {
                _lastTick = T;
                L.Sfx("snap", 1.6f, 0.12f);
            }
        }

        // ---------------- per frame ----------------

        IEnumerator Tick()
        {
            while (_running)
            {
                float k = 1f - Mathf.Exp(-Time.deltaTime * 8f);
                float breathe = Art.Breath();

                if (_pivots[0] != null)
                {
                    for (int i = 0; i < 5; i++)
                    {
                        _shown[i] = Mathf.Lerp(_shown[i], _p[i], k);
                        float h = Mathf.Max(0.001f, _shown[i] * MaxH * _grow[i]);
                        _pivots[i].localScale = new Vector3(1, h, 1);
                        var top = _pivots[i].localPosition + new Vector3(0, h, 0);
                        _edges[i].localPosition = top + new Vector3(0, EdgeT * 0.5f, 0);
                        var edge = _edges[i].GetComponent<Renderer>();
                        if (edge.enabled != _grow[i] > 0.01f) edge.enabled = _grow[i] > 0.01f;
                        if (_grabs[i] == null && i != _chosen)
                        {
                            _caps[i].localPosition = top + new Vector3(0, 0.02f, -0.004f);
                            _caps[i].localScale = Vector3.one * Art.EaseOut(_grow[i]);
                        }
                        // the value sits above the tile; once the tile has been taken it drops onto the column
                        _pText[i].transform.localPosition = top + (i == _chosen ? new Vector3(0, 0.014f, -0.004f) : new Vector3(0, 0.05f, -0.004f));
                        _pText[i].text = _shown[i].ToString("0.00");
                        _pText[i].alpha = _grow[i];
                    }
                }

                if (!_filled)
                {
                    _blank.Border(Color.Lerp(Art.Line, Art.Amber, 0.25f + 0.6f * breathe));
                    if (_slot != null && _chosen < 0)
                    {
                        bool holdingNear = false;
                        for (int i = 0; i < 5; i++)
                            if (_grabs[i] != null && _grabs[i].Held && Vector3.Distance(_caps[i].position, _slot.position) < 0.12f) holdingNear = true;
                        _slotRule.SetColor("_BaseColor", Color.Lerp(Art.Tinted(Art.Amber), Art.Lit(Art.Amber), holdingNear ? 1f : 0.2f + 0.8f * breathe));
                        Art.Paint(_slotMat, Art.Tinted(Art.Amber, holdingNear ? 0.45f : 0.08f));
                    }
                }
                yield return null;
            }
        }
    }
}
