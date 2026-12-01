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

        // each column has its own body and edge, so the one under a fingertip can answer alone
        readonly Material[] _bodyMat = new Material[5];
        readonly float[] _touch = new float[5], _touchShown = new float[5], _flash = new float[5];
        // the slot previews the tile a hand is reaching for
        TextMeshPro _slotGhost;
        float _ghostA;
        // once filled, the chosen tile can be lifted out for a look; it always goes back
        Grabbable _reGrab;
        float _lifted;
        // the dial: it shows how it moves while it waits, and a fingertip can roll its rim
        Dial _dial;
        Transform _dialT;
        Touchable _dialTouch;
        bool _dialWait;
        float _dialBase, _dialClock, _wob, _strokeAngle = float.NaN;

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
            yield return L.WaitFor(() => _filled, "c7_hint", "这几个字，哪个接得上？可以拿一个放进空位试试。",
                cue: Cue.Drag(() => _caps[0].position, () => _slot.position));

            if (_chosen == 0) yield return L.Say("c7_c1", "霜。概率最高，也和原诗一样。");
            else yield return L.Say("c7_c2", "你选的不是最高的那个，也能接上，只是更少见。模型有时也会这样选。");

            StartCoroutine(BuildDial());
            yield return L.Say("c7_d", "选哪个，由一个叫温度的参数控制。");
            _dialWait = true;
            yield return L.WaitFor(() => _sawLow && _sawHigh, "c7_hint2", "旋钮可以捏着转一转，看看这些柱子会怎样。",
                cue: Cue.Twist(() => _dialT != null ? _dialT.position : Root.TransformPoint(new Vector3(0.22f, -0.12f, L.reach))));
            _dialWait = false;
            if (_dial != null && !_dial.Held && Mathf.Abs(_wob) > 1e-4f)
            {
                // the wait ended in the middle of a wobble: put the pointer and the columns back where the reader left them
                _wob = 0;
                _dial.value = _dialBase;
                ApplyTemperature(_dialBase, false);
            }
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
            var edge = Art.Flat(Art.Lit(Art.Azure));         // one material for the five edges of light
            for (int i = 0; i < 5; i++)
            {
                var body = Art.Solid(Art.Slate);             // one each: the column under a fingertip lifts alone
                _bodyMat[i] = body;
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
            // what the slot would read if the tile under your hand were dropped in: a faint preview, never amber
            _slotGhost = Art.Label("", Root, _slotLocal + new Vector3(0, 0.002f, -0.004f), 0.24f, Art.Mist);
            _slotGhost.alpha = 0;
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
                // the tile comes a little way to meet the hand
                var hover = Hover.On(_caps[i].gameObject);
                hover.lean = 0.008f;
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
            else g.ReturnHome();
        }

        IEnumerator Fill(int i)
        {
            for (int j = 0; j < 5; j++)
            {
                if (_grabs[j] != null) Destroy(_grabs[j]);
                _grabs[j] = null;
                var hv = _caps[j].GetComponent<Hover>();
                if (hv != null) { hv.lean = 0; hv.muted = true; }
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
            AfterFill(i);
        }

        /// <summary>
        /// The choice is made, but the pieces stay alive. The chosen tile can be pinched out of the slot for a
        /// look — the far line loses its word while it is out — and it always returns: held over another
        /// candidate, that candidate answers (its column lifts, its number sharpens) to show what the other
        /// choice would have weighed. The four that were not chosen give way under a fingertip.
        /// </summary>
        void AfterFill(int chosen)
        {
            for (int j = 0; j < 5; j++)
            {
                if (j == chosen) continue;
                int idx = j;
                var n = Nudgeable.On(_caps[j].gameObject, 0.026f, 0.018f);
                n.onPoke = (_, __) => { _flash[idx] = 1f; L.Sfx("tick", 1f, 0.3f); };
                var hv = _caps[j].GetComponent<Hover>();
                if (hv != null) hv.muted = false;
            }
            var cap = _caps[chosen];
            var chv = cap.GetComponent<Hover>();
            if (chv != null) chv.muted = false;
            _reGrab = cap.gameObject.AddComponent<Grabbable>();
            _reGrab.grabRadius = 0.045f;
            _reGrab.Home = cap.position;
            _reGrab.onGrab = g => L.Sfx("pop", 1.1f, 0.4f);
            _reGrab.onRelease = g =>
            {
                for (int j = 0; j < 5; j++)
                    if (j != chosen && Vector3.Distance(g.transform.position, _caps[j].position) < 0.06f) _flash[j] = 1f;
                g.ReturnHome(0.3f);
                L.Sfx("snap", 1f, 0.4f);
            };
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
            var faceMat = Art.Solid(Art.Slate);
            var face = Art.Prim(PrimitiveType.Cylinder, d, Vector3.zero, new Vector3(0.05f, 0.004f, 0.05f), faceMat).transform;
            face.localRotation = Quaternion.Euler(90, 0, 0);
            var hub = Art.Prim(PrimitiveType.Cylinder, d, new Vector3(0, 0, -0.004f), new Vector3(0.03f, 0.0012f, 0.03f), Art.Solid(Art.SlateHi)).transform;
            hub.localRotation = Quaternion.Euler(90, 0, 0);

            var pointer = new GameObject("Pointer").transform;
            pointer.SetParent(d, false);
            pointer.localPosition = new Vector3(0, 0, -0.007f);
            Art.Prim(PrimitiveType.Cube, pointer, new Vector3(0, 0.013f, 0), new Vector3(0.003f, 0.022f, 0.002f), Art.Flat(Art.Lit(Art.Amber)));
            // a grip on the rim, in line with the pointer: a small raised stud that says "take me here and turn"
            var stud = Art.Prim(PrimitiveType.Cylinder, pointer, new Vector3(0, 0.0215f, -0.002f), new Vector3(0.0085f, 0.0035f, 0.0085f), Art.Solid(Art.SlateHi)).transform;
            stud.localRotation = Quaternion.Euler(90, 0, 0);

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
            _dial = dial;
            _dialT = d;
            _dialBase = dial.value;
            // approach: the disc's own light comes up (it is this chapter's only knob)
            var hover = Hover.On(d.gameObject);
            hover.glowMaterial = faceMat;
            // a fingertip rolling along the rim turns it too, a little at a time
            _dialTouch = d.gameObject.AddComponent<Touchable>();
            _dialTouch.halfExtents = new Vector3(0.047f, 0.047f, 0.018f);
            _dialTouch.cooldown = 0.05f;
            _dialTouch.onStroke = OnDialStroke;

            L.Sfx("pop", 0.8f, 0.6f);
            yield return Art.Arrive(d, 0.5f);
        }

        void OnDialStroke(Touchable t, Vector3 tip, Vector3 velocity)
        {
            if (_dial == null || _dial.Held) { _strokeAngle = float.NaN; return; }
            var l = _dialT.InverseTransformPoint(tip);
            // only the rim: a finger resting on the hub does not turn it
            if (new Vector2(l.x, l.y).magnitude < 0.014f) { _strokeAngle = float.NaN; return; }
            float angle = Mathf.Atan2(l.x, l.y) * Mathf.Rad2Deg;   // clockwise from straight up, like the pointer
            if (!float.IsNaN(_strokeAngle))
            {
                float delta = Mathf.Clamp(Mathf.DeltaAngle(_strokeAngle, angle), -25f, 25f);
                float v = Mathf.Clamp01(_dial.value - _wob + delta / (_dial.maxAngle - _dial.minAngle));
                _wob = 0;
                if (Mathf.Abs(v - _dial.value) > 0.0005f) { _dial.value = v; OnTemperature(v); }
            }
            _strokeAngle = angle;
        }

        void OnTemperature(float v)
        {
            _dialBase = v;
            _dialClock = 0;
            ApplyTemperature(v, true);
        }

        /// <summary>Reshape the columns for a dial position. `mark` = the reader did it (counts towards the step).</summary>
        void ApplyTemperature(float v, bool mark)
        {
            float T = Mathf.Lerp(TMin, TMax, v);
            if (mark && T < 0.5f) _sawLow = true;
            if (mark && T > 1.4f) _sawHigh = true;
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

            if (mark && Mathf.Abs(T - _lastTick) >= 0.1f)
            {
                _lastTick = T;
                L.Sfx("snap", 1.6f, 0.12f);
            }
        }

        // ---------------- per frame ----------------

        /// <summary>Is a fingertip on column i (from the floor to just above its top)? h = its current height.</summary>
        bool TipOnColumn(int i, float h)
        {
            if (Hands.I == null || !_grown) return false;
            var at = _pivots[i].localPosition;
            foreach (var hand in Hands.I.Both)
            {
                if (!hand.tracked || hand.pinching) continue;
                var l = Root.InverseTransformPoint(hand.indexTip) - at;
                if (Mathf.Abs(l.x) < BarW * 0.5f + 0.008f && l.y > -0.006f && l.y < h + 0.008f && Mathf.Abs(l.z) < 0.022f) return true;
            }
            return false;
        }

        /// <summary>
        /// Before the choice: the slot faintly shows the character of the tile a hand is closest to (clearer
        /// once that tile is in the hand) — the result is previewed before anything is dropped.
        /// </summary>
        void SlotPreview()
        {
            if (_slotGhost == null) return;
            float best = 0;
            int who = -1;
            if (_chosen < 0 && _grown)
                for (int i = 0; i < 5; i++)
                {
                    if (_grabs[i] == null) continue;
                    float n = _grabs[i].Held ? 1.6f : Reach.Nearness(_caps[i].position, 0.03f, 0.13f);
                    if (n > best) { best = n; who = i; }
                }
            if (who >= 0 && best > 0.02f && _slotGhost.text != Words[who]) _slotGhost.text = Words[who];
            _ghostA = Mathf.MoveTowards(_ghostA, who >= 0 ? Mathf.Min(best, 1.6f) * 0.3f : 0f, Time.deltaTime * 2.5f);
            _slotGhost.alpha = _ghostA;
        }

        /// <summary>While the chosen tile is out of the slot the far line has its gap back; it closes when the tile returns.</summary>
        void AfterFillTick()
        {
            if (_reGrab == null || _chosen < 0) return;
            float want = _reGrab.Held ? 1f : 0f;
            if (_lifted == want) return;
            _lifted = Mathf.MoveTowards(_lifted, want, Time.deltaTime * 5f);
            _farWord.alpha = Mathf.Lerp(1f, 0.2f, _lifted);
            _slotRuleR.enabled = _lifted > 0.5f;
            if (_slotRuleR.enabled) _slotRule.SetColor("_BaseColor", Art.Tinted(Art.Amber));
        }

        /// <summary>
        /// While the dial waits to be turned it shows the motion itself: every few seconds the pointer swings
        /// a little to one side, then the other, and settles — and the columns stir with it, so the link
        /// between the two is seen before it is tried. Larger when the wait drags on; still while a hand is near.
        /// </summary>
        void DialTick()
        {
            if (_dialTouch != null && !_dialTouch.Pressed) _strokeAngle = float.NaN;
            if (_dial == null || !_dialWait || _dial.Held || (_dialTouch != null && _dialTouch.Pressed)) { _dialClock = 0; return; }
            _dialClock += Time.deltaTime;
            const float period = 3.6f, dur = 1.3f;
            float ph = _dialClock % period;
            bool handNear = Reach.Nearness(_dialT.position, 0.05f, 0.14f) > 0.3f;
            float want = _dialClock > 1.5f && ph < dur && !handNear
                ? Mathf.Sin(ph / dur * Mathf.PI * 2f) * Mathf.Sin(ph / dur * Mathf.PI) * 0.075f * (1f + L.Urge)
                : 0f;
            float wob = Mathf.Lerp(_wob, want, 1f - Mathf.Exp(-Time.deltaTime * 14f));
            if (Mathf.Abs(wob) < 1e-4f && want == 0f) wob = 0f;
            if (wob == _wob) return;
            _wob = wob;
            _dial.value = Mathf.Clamp01(_dialBase + _wob);
            ApplyTemperature(_dial.value, false);
        }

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
                        // a fingertip on the column (or its tile held over another): the body lifts a shade, the edge
                        // of light thickens, and the number is given to a tenth of a per cent
                        _flash[i] = Mathf.MoveTowards(_flash[i], 0f, Time.deltaTime * 1.2f);
                        float touched = Mathf.Max(TipOnColumn(i, h) ? 1f : 0f, _flash[i]);
                        if (touched > 0.99f && _touch[i] < 0.2f && _flash[i] <= 0f) L.Sfx("tick", 0.9f + 0.05f * i, 0.3f);
                        _touch[i] = Mathf.MoveTowards(_touch[i], touched, Time.deltaTime * 7f);
                        if (Mathf.Abs(_touch[i] - _touchShown[i]) > 0.004f)
                        {
                            _touchShown[i] = _touch[i];
                            Art.Paint(_bodyMat[i], Color.Lerp(Art.Slate, Art.SlateHi, _touch[i]));
                            _pText[i].color = Art.A(Color.Lerp(Art.Mist, Art.Paper, _touch[i]), _pText[i].color.a);
                        }
                        _edges[i].localScale = new Vector3(BarW + 0.003f + 0.004f * _touch[i], EdgeT * (1f + 1.3f * _touch[i]), BarD + 0.001f);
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
                        _pText[i].text = _touch[i] > 0.5f ? (_shown[i] * 100f).ToString("0.0") + "%" : _shown[i].ToString("0.00");
                        _pText[i].alpha = _grow[i];
                    }
                    SlotPreview();
                    AfterFillTick();
                }
                DialTick();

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
