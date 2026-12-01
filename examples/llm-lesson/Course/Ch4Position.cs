using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PicoWorld
{
    /// <summary>
    /// Ch4 位置 — 狗 咬 人 sit on three numbered slots within reach. Swap 狗 and 人 and the meaning flips;
    /// then each seat lights its own position code (a row of thin azure bars) and sends it into whatever word sits on it.
    /// </summary>
    public class Ch4Position : Chapter
    {
        public override string Title => "位置";

        static readonly string[] Words = { "狗", "咬", "人" };

        const float BlockSize = 0.072f, BlockDepth = 0.034f;
        const float SlotY = -0.07f;
        const float Spacing = 0.12f;
        const float WordSize = Art.TileChar * 1.15f;   // a 7 cm tile carries a slightly larger character

        // the seat under each tile: a low plinth whose front face carries the seat number and, later, its code
        const float BaseW = 0.1f, BaseH = 0.022f, BaseD = 0.05f;
        static readonly Vector3 BaseOff = new Vector3(0, -BlockSize * 0.5f - 0.002f - BaseH * 0.5f, 0.004f);
        static readonly float BaseFront = BaseOff.z - BaseD * 0.5f;

        readonly Vector3[] _slot = new Vector3[3];
        readonly Transform[] _block = new Transform[3];
        readonly Tile[] _tile = new Tile[3];
        Material _codeMat, _codeDimMat;
        readonly int[] _slotOf = { 0, 1, 2 };     // word → slot
        readonly int[] _occupant = { 0, 1, 2 };   // slot → word
        readonly List<Grabbable> _grabs = new();
        TextMeshPro _caption;
        bool _swapped, _waiting;

        // interaction polish: 狗 and 人 lean towards each other's seat and show where they would sit;
        // 咬 can be lifted too (it always comes home); the seats' codes answer a finger drawn across them
        readonly Overlay[] _sway = new Overlay[3];
        readonly Vector3[] _leanNow = new Vector3[3];
        readonly TextMeshPro[] _shade = new TextMeshPro[3];
        readonly Plate[] _shadePlate = new Plate[3];
        Coroutine _reading;

        class Strip
        {
            public Transform[] bars;
            public Renderer[] rend;
            public float[] lit;
            public TextMeshPro label;
            public float show;
        }
        readonly List<Strip> _strips = new();

        public override IEnumerator Play()
        {
            Build();
            yield return Appear();

            yield return L.Say("c4_a", "但向量本身不记得顺序。");

            foreach (int w in new[] { 0, 2 })
            {
                var g = _block[w].gameObject.AddComponent<Grabbable>();
                g.grabRadius = 0.06f;
                int word = w;
                g.onGrab = _ => L.Sfx("pop", 1.05f, 0.6f);
                g.onRelease = gr => OnRelease(word, gr);
                _grabs.Add(g);
            }

            // 咬 is not part of the swap, but it is a tile like the others: it can be lifted, and wherever it is
            // let go it returns to the middle seat while the sentence is read out in its current order
            {
                var g = _block[1].gameObject.AddComponent<Grabbable>();
                g.grabRadius = 0.05f;
                g.onGrab = _ => L.Sfx("pop", 0.95f, 0.5f);
                g.onRelease = _ =>
                {
                    StartCoroutine(FlyLocal(_block[1], _slot[1], 0.35f, 0.02f));
                    ReadOut();
                };
                _grabs.Add(g);
            }
            BuildShades();

            _waiting = true;
            StartCoroutine(BreatheMovable());
            StartCoroutine(SwayLoop());
            yield return L.WaitFor(() => _swapped, "c4_hint", "如果“狗”和“人”换个座位呢？", 25f,
                Cue.Drag(() => _block[0].position, () => Root.TransformPoint(_slot[_slotOf[2]])));
            _waiting = false;
            foreach (var g in _grabs) if (g != null) { g.Drop(); g.enabled = false; }
            // 咬 may still have been in a hand: it goes home with the rest
            if ((_block[1].localPosition - _slot[1]).sqrMagnitude > 1e-6f) StartCoroutine(FlyLocal(_block[1], _slot[1], 0.3f, 0f));
            // the hover glow stops with the Grabbable: repaint the tiles to plain slate
            _tile[0].Tint(Art.Amber, 0f);
            _tile[2].Tint(Art.Amber, 0f);

            yield return FlipMeaning();
            yield return L.Say("c4_b", "字一个没变，意思却完全反了。");

            StartCoroutine(PositionCodes());
            yield return L.Say("c4_c", "所以每个词元还会叠加一个位置编码，告诉模型它排在第几个。");
            yield return new WaitForSeconds(2.2f);
        }

        // ---------------------------------------------------------------- build

        void Build()
        {
            _codeMat = Art.Flat(Art.Lit(Art.Azure));
            _codeDimMat = Art.Flat(Art.Tinted(Art.Azure, 0.8f));
            var baseCol = Color.Lerp(Art.Void, Art.Slate, 0.7f);

            for (int i = 0; i < 3; i++)
            {
                _slot[i] = new Vector3((i - 1) * Spacing, SlotY, L.reach);

                // the seat: a dark plinth with a hairline along its top edge and its number; it stays put when words move
                var seat = _slot[i] + BaseOff;
                Art.Slab(Root, seat, BaseW, BaseH, BaseD, baseCol, 0.003f);
                Art.Rule(Root, seat + new Vector3(0, BaseH * 0.5f - 0.0016f, -BaseD * 0.5f - 0.0006f), BaseW * 0.88f, 0.0008f, Art.Line);
                var tag = Art.Label((i + 1).ToString(), Root, new Vector3(_slot[i].x - 0.039f, seat.y, _slot[i].z + BaseFront - 0.0015f),
                    Art.ReachBody * 1.2f, Art.Mist);
                tag.alpha = 0;
                StartCoroutine(Lesson.FadeText(tag, 0, 1f, 1.2f));

                // the word tile: plain slate, paper-white character
                _tile[i] = Art.Tile(Root, Words[i], _slot[i], BlockSize, BlockSize, BlockDepth, WordSize);
                _block[i] = _tile[i].transform;
                _block[i].gameObject.SetActive(false);
            }

            _caption = Art.Label("狗咬人", Root, new Vector3(0, 0.12f, L.read), Art.ReadTitle);
            _caption.alpha = 0;
        }

        IEnumerator Appear()
        {
            for (int i = 0; i < 3; i++)
            {
                _block[i].gameObject.SetActive(true);
                StartCoroutine(Art.Arrive(_block[i], 0.5f));
                yield return new WaitForSeconds(0.15f);
            }
            yield return Lesson.FadeText(_caption, 0, 1f, 0.6f);
            yield return new WaitForSeconds(0.4f);
        }

        /// <summary>While the swap is pending, the two movable tiles show a slowly breathing amber rule.</summary>
        IEnumerator BreatheMovable()
        {
            while (_waiting && !_swapped)
            {
                float a = 0.3f + 0.5f * Art.Breath();
                _tile[0].Rule(Art.Amber, a);
                _tile[2].Rule(Art.Amber, a);
                yield return null;
            }
            yield return Art.Tween(0.3f, k =>
            {
                _tile[0].Rule(Art.Amber, 0.5f * (1f - k));
                _tile[2].Rule(Art.Amber, 0.5f * (1f - k));
            });
        }

        // ---------------------------------------------------------------- beckoning

        /// <summary>A faint copy of each movable word, hovering over the seat it would move to.</summary>
        void BuildShades()
        {
            foreach (int w in new[] { 0, 2 })
            {
                var at = _slot[_slotOf[2 - w]] + new Vector3(0, BlockSize * 0.5f + 0.034f, 0);
                _shadePlate[w] = Art.Plate(Root, at + new Vector3(0, 0, 0.002f), 0.044f, 0.044f, 0.006f,
                    Art.A(Art.Slate, 0.55f), Art.A(Art.Line, 0.8f));
                _shadePlate[w].Alpha(0f);
                _shade[w] = Art.Label(Words[w], Root, at, WordSize * 0.62f, Art.Mist);
                _shade[w].alpha = 0;
            }
        }

        /// <summary>
        /// The swap suggests itself: every few seconds 狗 and 人 each make a short arc towards the other's seat
        /// and settle back (larger as the wait drags on). A hand near either one is met a little, and both
        /// shades come up over the opposite seats — the result, before it is done.
        /// </summary>
        IEnumerator SwayLoop()
        {
            float clock = 2.2f, shade = 0;
            while (_waiting && !_swapped)
            {
                float dt = Time.deltaTime;
                clock += dt;
                float phase = Mathf.Repeat(clock, 4.6f) / 1.2f;
                float pulse = phase < 1f ? Mathf.Sin(phase * Mathf.PI) : 0f;
                pulse *= pulse;
                float nearAny = 0;
                foreach (int w in new[] { 0, 2 })
                {
                    var g = _block[w].GetComponent<Grabbable>();
                    bool busy = g != null && (g.Held || g.Flying);
                    float near = busy ? 1f : Reach.Nearness(_block[w].position, 0.045f, 0.2f);
                    nearAny = Mathf.Max(nearAny, near);
                    if (busy) { _leanNow[w] = Vector3.zero; continue; }
                    // only a tile sitting on its seat sways (not one on its way back)
                    var rest = _sway[w].Rest(_block[w]);
                    var home = _slot[_slotOf[w]];
                    if ((rest - home).sqrMagnitude > 1e-6f) { _leanNow[w] = Vector3.zero; continue; }
                    float dirX = Mathf.Sign(_slot[_slotOf[2 - w]].x - home.x);
                    float amp = 0.02f * (1f + L.Urge) * pulse * (1f - near);
                    var arc = new Vector3(dirX * amp, 0.55f * amp, -0.3f * amp);
                    var want = Vector3.zero;
                    if (near > 0.001f)
                    {
                        Reach.Nearest(_block[w].position, out _, out var point);
                        want = Vector3.ClampMagnitude(Root.InverseTransformVector(point - _block[w].position), 0.01f) * near;
                    }
                    _leanNow[w] = Vector3.Lerp(_leanNow[w], want, 1f - Mathf.Exp(-dt * 7f));
                    _sway[w].Apply(_block[w], arc + _leanNow[w]);
                }
                shade = Mathf.MoveTowards(shade, Mathf.Max(0.6f * nearAny, 0.22f * pulse * (1f + L.Urge)), dt * 1.6f);
                SetShades(shade);
                yield return null;
            }
            float s0 = shade;
            yield return Art.Tween(0.3f, k => SetShades(s0 * (1f - k)));
            SetShades(0f);
        }

        void SetShades(float a)
        {
            foreach (int w in new[] { 0, 2 })
            {
                if (_shade[w] == null) continue;
                var at = _slot[_slotOf[2 - w]] + new Vector3(0, BlockSize * 0.5f + 0.034f, 0);
                _shade[w].transform.localPosition = at;
                _shadePlate[w].transform.localPosition = at + new Vector3(0, 0, 0.002f);
                _shade[w].alpha = a;
                _shadePlate[w].Alpha(a);
            }
        }

        /// <summary>The sentence above is read out once in the order the words sit in now, a character at a time.</summary>
        void ReadOut()
        {
            if (_swapped) return;
            if (_reading != null) StopCoroutine(_reading);
            _reading = StartCoroutine(ReadOutRun());
        }

        IEnumerator ReadOutRun()
        {
            string order = Words[_occupant[0]] + Words[_occupant[1]] + Words[_occupant[2]];
            _caption.text = order;
            for (int n = 1; n <= 3; n++)
            {
                _caption.maxVisibleCharacters = n;
                L.Sfx("tick", 0.7f + 0.08f * n, 0.5f);
                yield return new WaitForSeconds(0.16f);
            }
            _caption.maxVisibleCharacters = 99999;
            _reading = null;
        }

        // ---------------------------------------------------------------- swap

        void OnRelease(int word, Grabbable g)
        {
            if (_swapped) return;
            var local = Root.InverseTransformPoint(g.transform.position);
            int best = 0;
            float bestD = float.MaxValue;
            for (int s = 0; s < 3; s++)
            {
                float d = Vector3.Distance(local, _slot[s]);
                if (d < bestD) { bestD = d; best = s; }
            }
            int from = _slotOf[word];
            int other = _occupant[best];
            bool otherFree = other != 1 && other != word && !IsHeld(other);
            if (bestD <= 0.075f && best != from && otherFree)
            {
                _occupant[best] = word; _slotOf[word] = best;
                _occupant[from] = other; _slotOf[other] = from;
                StartCoroutine(FlyLocal(_block[word], _slot[best], 0.2f, 0f));
                StartCoroutine(FlyLocal(_block[other], _slot[from], 0.55f, 0.06f));
                L.Sfx("snap");
                L.Sfx("whoosh", 1.1f, 0.4f);
                if (_occupant[0] == 2 && _occupant[1] == 1 && _occupant[2] == 0) StartCoroutine(MarkSwapped());
            }
            else
            {
                StartCoroutine(FlyLocal(_block[word], _slot[from], 0.35f, 0.02f));
                ReadOut();   // nothing changed: the sentence still reads the same
            }
        }

        bool IsHeld(int word)
        {
            var g = _block[word].GetComponent<Grabbable>();
            return g != null && g.Held;
        }

        IEnumerator MarkSwapped()
        {
            yield return new WaitForSeconds(0.6f);
            _swapped = true;
        }

        IEnumerator FlyLocal(Transform t, Vector3 to, float dur, float lift)
        {
            var from = t.localPosition;
            for (float k = 0; k < 1; k += Time.deltaTime / dur)
            {
                float e = WorldKit.EaseInOut(k);
                t.localPosition = Vector3.Lerp(from, to, e) + new Vector3(0, Mathf.Sin(e * Mathf.PI) * lift, -Mathf.Sin(e * Mathf.PI) * lift * 0.5f);
                yield return null;
            }
            t.localPosition = to;
        }

        IEnumerator FlipMeaning()
        {
            // the sentence above is the result of your hand: it comes back in amber (pigment, it does not glow)
            if (_reading != null) { StopCoroutine(_reading); _reading = null; }
            _caption.maxVisibleCharacters = 99999;
            L.Sfx("done");
            Burst.Spawn(_caption.transform.position, Art.Amber, 40);
            yield return Lesson.FadeText(_caption, 1f, 0, 0.25f);
            _caption.text = "人咬狗";
            _caption.color = Art.Ink(Art.Amber);
            _caption.alpha = 0;
            yield return Lesson.FadeText(_caption, 0, 1, 0.3f);
            yield return new WaitForSeconds(0.7f);
        }

        // ---------------------------------------------------------------- position codes

        const int Bars = 11;
        const float BarStep = 0.0055f, BarW = 0.0032f, BarMin = 0.003f, BarMax = 0.015f;

        IEnumerator PositionCodes()
        {
            // focus moves from the sentence to the seats: the caption settles back to paper white
            var from = _caption.color;
            StartCoroutine(Art.Tween(0.5f, k => _caption.color = Art.A(Color.Lerp(from, Art.Paper, k), _caption.alpha)));
            StartCoroutine(StripLoop());
            for (int s = 0; s < 3; s++)
            {
                StartCoroutine(OneCode(s));
                yield return new WaitForSeconds(0.45f);
            }
        }

        /// <summary>
        /// The dim code a seat keeps answers a finger drawn across it: the bars under the fingertip light one
        /// by one, and the seat says which place it is — the pattern is nothing but "which position".
        /// </summary>
        void MakeStrip(GameObject seatCode, int pos)
        {
            var st = new Strip { bars = new Transform[Bars], rend = new Renderer[Bars], lit = new float[Bars] };
            for (int k = 0; k < Bars && k < seatCode.transform.childCount; k++)
            {
                st.bars[k] = seatCode.transform.GetChild(k);
                st.rend[k] = st.bars[k].GetComponent<Renderer>();
            }
            st.label = Art.Label("第 " + pos + " 位", Root, seatCode.transform.localPosition + new Vector3(0, -BaseH * 0.5f - 0.012f, 0),
                Art.ReachBody, Art.Azure);
            st.label.alpha = 0;
            var touch = seatCode.AddComponent<Touchable>();
            touch.halfExtents = new Vector3(Bars * BarStep * 0.5f + 0.006f, 0.016f, 0.022f);
            touch.cooldown = 0.15f;
            touch.onTouch = (_, __) => L.Sfx("tick", 1.1f, 0.4f);
            touch.onStroke = (t, tip, vel) =>
            {
                float x = t.transform.InverseTransformPoint(tip).x;
                for (int k = 0; k < Bars; k++)
                {
                    if (st.bars[k] == null) continue;
                    if (Mathf.Abs(st.bars[k].localPosition.x - x) < BarStep * 1.1f) st.lit[k] = 1f;
                }
                st.show = 1f;
            };
            _strips.Add(st);
        }

        IEnumerator StripLoop()
        {
            while (true)
            {
                float dt = Time.deltaTime;
                foreach (var st in _strips)
                {
                    st.show = Mathf.MoveTowards(st.show, 0f, dt * 0.7f);
                    st.label.alpha = Mathf.Clamp01(st.show * 1.6f);
                    for (int k = 0; k < Bars; k++)
                    {
                        if (st.rend[k] == null) continue;
                        st.lit[k] = Mathf.MoveTowards(st.lit[k], 0f, dt * 1.3f);
                        var want = st.lit[k] > 0.3f ? _codeMat : _codeDimMat;
                        if (st.rend[k].sharedMaterial != want) st.rend[k].sharedMaterial = want;
                    }
                }
                yield return null;
            }
        }

        static float Freq(int k) => 2.2f / Mathf.Pow(1.55f, k);

        IEnumerator OneCode(int slot)
        {
            int pos = slot + 1;
            var group = new GameObject("PosCode " + pos).transform;
            group.SetParent(Root, false);
            // on the seat's front face, to the right of its number
            group.localPosition = new Vector3(_slot[slot].x + 0.008f, _slot[slot].y + BaseOff.y, _slot[slot].z + BaseFront - 0.0012f);

            var bars = new Transform[Bars];
            for (int k = 0; k < Bars; k++)
                bars[k] = Art.Prim(PrimitiveType.Cube, group, new Vector3((k - (Bars - 1) * 0.5f) * BarStep, 0, 0),
                    new Vector3(BarW, 0.001f, 0.0012f), _codeMat).transform;

            // ripple: a wave runs across the stripe and settles on this seat's own pattern
            float dur = 1.6f;
            for (float t = 0; t < 1; t += Time.deltaTime / dur)
            {
                float settle = 1f - WorldKit.EaseInOut(t);
                for (int k = 0; k < Bars; k++)
                {
                    float v = 0.5f + 0.5f * Mathf.Sin(pos * Freq(k) + settle * (8f - k * 0.7f) + Time.time * 4f * settle);
                    SetBar(bars[k], v, Mathf.Clamp01(t * 3f));
                }
                yield return null;
            }
            for (int k = 0; k < Bars; k++) SetBar(bars[k], 0.5f + 0.5f * Mathf.Sin(pos * Freq(k)), 1f);
            L.Sfx("pop", 0.9f + 0.1f * slot, 0.5f);

            // the seat keeps a dim copy of its code; the bright one rises into the tile sitting on it
            var ghost = Instantiate(group.gameObject, Root, false);
            ghost.name = "PosCode seat " + pos;
            foreach (var r in ghost.GetComponentsInChildren<Renderer>()) r.sharedMaterial = _codeDimMat;
            MakeStrip(ghost, pos);

            int word = _occupant[slot];
            var block = _block[word];
            var end = new Vector3(0, -BlockSize * 0.34f, -BlockDepth * 0.5f - 0.003f);
            group.SetParent(block, true);
            var from = group.localPosition;
            var s0 = group.localScale;
            for (float t = 0; t < 1; t += Time.deltaTime / 0.7f)
            {
                float e = WorldKit.EaseInOut(t);
                group.localPosition = Vector3.Lerp(from, end, e);
                group.localScale = s0 * Mathf.Lerp(1f, 0.8f, e);
                yield return null;
            }
            group.localPosition = end;
            group.localScale = s0 * 0.8f;

            // absorb: the tile takes on a trace of azure (pigment only, the character stays paper white)
            L.Sfx("snap", 1.2f, 0.5f);
            var tile = _tile[word];
            yield return Art.Tween(0.6f, k => tile.Tint(Art.Azure, 0.3f * Art.EaseOut(k)));
        }

        static void SetBar(Transform bar, float v, float grow)
        {
            float h = (BarMin + (BarMax - BarMin) * v) * grow;
            var s = bar.localScale;
            bar.localScale = new Vector3(s.x, Mathf.Max(0.0005f, h), s.z);
        }
    }
}
