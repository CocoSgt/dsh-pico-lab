using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PicoWorld
{
    /// <summary>
    /// Chapter 1 — 切词. Touch the line and it breaks into tokens on an arc within reach; pinch 明 and bring it
    /// to 月 to see a (hypothetical) BPE merge; the pair splits back to GPT-4o's real cut and every token shows its id.
    /// </summary>
    public class Ch1Tokens : Chapter
    {
        public override string Title => "切词";

        struct Tok
        {
            public string text;
            public int id;
            public string idText;   // when one character is more than one token (霜 is two byte-level tokens)
            public Tok(string text, int id, string idText = null) { this.text = text; this.id = id; this.idText = idText; }
        }

        // Real ids from the GPT-4o tokenizer (tiktoken o200k_base).
        static readonly Tok[] Toks =
        {
            new Tok("床", 47903), new Tok("前", 7660), new Tok("明", 11071), new Tok("月", 3181), new Tok("光", 20244),
            new Tok("，", 979), new Tok("疑", 59785), new Tok("是", 3221), new Tok("地", 5557), new Tok("上", 4286),
            new Tok("霜", 3250, "3250 250"),   // a rare character: o200k_base needs two tokens for it
        };

        const float BlockH = 0.05f, BlockD = 0.022f, Gap = 0.008f, RowY = -0.1f;
        const float CutScale = 0.62f;   // a tile at this scale is about as wide as one character of the line
        const float IdDrop = 0.015f;    // id label centre, below the tile's bottom edge
        static float WidthOf(string s) => 0.017f + 0.025f * s.Length;   // 1 char 4.2 cm, 2 chars 6.7 cm

        class Blk
        {
            public string text;
            public int id;
            public string idText;
            public float w;
            public Transform tr;
            public Tile tile;
            public Wobble wob;
            public bool noPoke;
            public Grabbable grab;   // every piece of type can be picked up for a look; it goes back to its place
            public Vector3 home;
            public Quaternion homeRot = Quaternion.identity;
        }

        readonly List<Blk> _all = new();     // the ten real tokens, in order
        List<Blk> _row = new();              // what is currently on the arc
        TextMeshPro _sentence, _note;
        bool _touched, _pokeOn, _mergeReady, _flyingBack, _merging;
        Vector3 _touchPoint;
        Blk _m, _y, _mm;
        Grabbable _mGrab;
        Vector3 _lift;

        public override IEnumerator Play()
        {
            // ---- the line, within reach ----
            var sent = new GameObject("Sentence").transform;
            sent.SetParent(Root, false);
            sent.localPosition = new Vector3(0, -0.08f, L.reach - 0.02f);
            string full = "";
            foreach (var t in Toks) full += t.text;
            _sentence = Art.Label(full, sent, new Vector3(0, 0, -0.002f), 0.3f, Art.Paper);
            _sentence.ForceMeshUpdate();
            float sw = _sentence.preferredWidth + 0.04f;
            float sh = _sentence.preferredHeight + 0.025f;
            // the same slate card the line was pulled out on at the end of chapter 0
            var plate = Art.Plate(sent, Vector3.zero, sw, sh, sh * 0.22f, Art.A(Art.Slate, 0.94f), Art.Line);
            plate.Alpha(0f);
            _sentence.alpha = 0;
            StartCoroutine(Tween(1.0f, k => { _sentence.alpha = k; plate.Alpha(k); }));

            _note = Art.Label("", Root, new Vector3(0, 0.15f, L.read), Art.ReadSmall, Art.Mist);
            _note.alpha = 0;

            yield return L.Say("c1_a", "模型并不直接认字。第一步，是把句子切成小块。");

            var touch = sent.gameObject.AddComponent<Touchable>();
            touch.halfExtents = new Vector3(sw * 0.5f + 0.02f, 0.045f, 0.06f);
            touch.onTouch = (tc, p) => { if (!_touched) { _touched = true; _touchPoint = p; } };
            // the card answers a hand before it arrives: it swells a little towards the fingertip
            var lean = Hover.On(sent.gameObject);
            lean.lean = 0.012f;
            lean.range = 0.22f;
            StartCoroutine(BreathePlate(plate, BuildSeams(sent), lean));
            yield return L.WaitFor(() => _touched, "c1_hint", "这句话，碰一下就会散开。", 25f, Cue.Poke(() => sent.position));
            Destroy(touch);

            yield return Shatter(sent);
            StartCoroutine(PokeLoop());
            yield return L.Say("c1_b", "这些小块叫词元，英文是 token。");
            yield return L.Say("c1_c", "切法不是人定的。分词器统计了海量文本：总是挨在一起出现的片段，会被合并成一个词元。");

            // ---- merge: bring 明 to 月 ----
            yield return PrepareMerge();
            yield return L.WaitFor(() => _mergeReady, "c1_hint2", "“明”和“月”总是挨在一起，可以把“明”带到“月”旁边试试。", 25f,
                Cue.Drag(() => Root.TransformPoint(_lift), () => Root.TransformPoint(MergeSpot())));
            yield return Merge();
            yield return L.Say("c1_d", "如果“明月”在语料里足够常见，分词器就会把它合成一个词元。这种做法叫字节对编码。");

            // ---- back to the real cut, then the ids ----
            yield return Split();
            StartCoroutine(ShowIds());
            yield return L.Say("c1_e", "每个词元在词表里都有一个编号。从这里开始，模型看到的只有数字。");
            yield return Tween(0.4f, k => _note.alpha = 0.75f * (1 - k));
            yield return new WaitForSeconds(1.0f);
        }

        /// <summary>
        /// Hairlines where the line will come apart, one between every two tokens. Almost invisible at rest,
        /// they breathe — the card looks as if it were already scored — and open as a fingertip comes close.
        /// </summary>
        Transform[] BuildSeams(Transform sent)
        {
            _sentence.ForceMeshUpdate();
            var info = _sentence.textInfo;
            _seamMat = Art.Flat(Art.Slate);
            var seams = new List<Transform>();
            int ci = 0;
            for (int i = 0; i < Toks.Length - 1; i++)
            {
                int last = ci + Toks[i].text.Length - 1, next = last + 1;
                ci += Toks[i].text.Length;
                if (next >= info.characterCount) break;
                float x = (info.characterInfo[last].topRight.x + info.characterInfo[next].bottomLeft.x) * 0.5f;
                var at = sent.InverseTransformPoint(_sentence.transform.TransformPoint(new Vector3(x, 0, 0)));
                at.z = -0.0025f;
                seams.Add(Art.Prim(PrimitiveType.Cube, sent, at, new Vector3(0.0009f, 0.001f, 0.0006f), _seamMat).transform);
            }
            return seams.ToArray();
        }

        Material _seamMat;

        /// <summary>
        /// Waiting to be touched: the card's hairline border breathes towards amber, and the seams between the
        /// tokens breathe with it. A hand coming near makes both plainer; so does a long wait.
        /// </summary>
        IEnumerator BreathePlate(Plate p, Transform[] seams, Hover hand)
        {
            yield return new WaitForSeconds(1.0f);
            float on = 0f;
            while (!_touched && p != null && p.gameObject.activeInHierarchy)
            {
                on = Mathf.MoveTowards(on, 1f, Time.deltaTime * 2f);
                float near = hand != null ? hand.Value : 0f;
                float f = on * Mathf.Max(near, 0.3f + 0.55f * Art.Breath());
                p.Border(Color.Lerp(Art.Line, Art.Lit(Art.Amber), f), Mathf.Lerp(0.0009f, 0.0013f, f));
                // seams: pigment only (no second amber) — from the card's own slate up to paper white
                float s = on * Mathf.Clamp01((0.18f + 0.22f * Art.Breath(1.2f)) * (1f + L.Urge) + 0.6f * near);
                _seamMat.SetColor("_BaseColor", Color.Lerp(Art.Slate, Art.Paper, s));
                for (int i = 0; i < seams.Length; i++)
                {
                    var sc = seams[i].localScale;
                    sc.y = Mathf.Lerp(0.012f, 0.034f, Mathf.Clamp01(s * 1.3f));
                    seams[i].localScale = sc;
                }
                yield return null;
            }
        }

        // ---------------- shatter ----------------

        IEnumerator Shatter(Transform sent)
        {
            L.Sfx("snap");
            Burst.Spawn(_touchPoint, Art.Amber, 80);

            // each token starts where its characters were in the line
            _sentence.ForceMeshUpdate();
            var info = _sentence.textInfo;
            var starts = new List<Vector3>();
            int ci = 0;
            foreach (var tk in Toks)
            {
                Vector3 c = Vector3.zero;
                int last = ci + tk.text.Length - 1;
                if (last < info.characterCount)
                    c = (info.characterInfo[ci].bottomLeft + info.characterInfo[last].topRight) * 0.5f;
                starts.Add(Root.InverseTransformPoint(_sentence.transform.TransformPoint(c)));
                ci += tk.text.Length;
            }
            sent.gameObject.SetActive(false);

            for (int i = 0; i < Toks.Length; i++)
            {
                var b = MakeBlk(Toks[i].text, Toks[i].id, starts[i], Quaternion.identity);
                b.idText = Toks[i].idText;
                b.tr.localScale = Vector3.one * CutScale;
                _all.Add(b);
            }

            // The line is cut where it stands: each piece of type starts the size of its character, then the
            // row opens out onto the arc, one after another. No scatter, no spin.
            Layout(_all, out var pos, out var rot);
            yield return Tween(1.4f, t =>
            {
                for (int i = 0; i < _all.Count; i++)
                {
                    var b = _all[i];
                    float k = WorldKit.EaseInOut(Mathf.Clamp01(t * 1.25f - i * 0.025f));
                    b.tr.localPosition = Vector3.Lerp(starts[i], pos[i], k);
                    b.tr.localScale = Vector3.one * Mathf.Lerp(CutScale, 1f, Art.EaseOut(Mathf.Clamp01(t * 1.6f - i * 0.025f)));
                    b.tr.localRotation = Quaternion.Slerp(Quaternion.identity, rot[i], k);
                }
            });
            for (int i = 0; i < _all.Count; i++)
            {
                var b = _all[i];
                b.home = pos[i];
                b.homeRot = rot[i];
                b.tr.localPosition = pos[i];
                b.tr.localRotation = rot[i];
                b.wob.SetHome(b.home);
                MakePickable(b);
            }
            _row = new List<Blk>(_all);
            _pokeOn = true;
        }

        /// <summary>
        /// Any piece of type can be pinched out of the row for a closer look; let go and it settles back into
        /// its place (a token's place in the line is not yours to change). Its number, once shown, goes with it.
        /// </summary>
        void MakePickable(Blk b)
        {
            if (b.grab != null) return;
            b.grab = b.tr.gameObject.AddComponent<Grabbable>();
            b.grab.grabRadius = 0.04f;
            b.grab.onGrab = g => { b.wob.enabled = false; L.Sfx("pop", 1.15f, 0.4f); };
            b.grab.onRelease = g => { if (!b.noPoke) b.wob.enabled = true; };
        }

        IEnumerator PokeLoop()
        {
            while (true)
            {
                if (_pokeOn && Hands.I != null)
                {
                    foreach (var h in Hands.I.Both)
                    {
                        if (!h.tracked) continue;
                        foreach (var b in _row)
                        {
                            if (b.noPoke || !b.wob.enabled || !b.tr.gameObject.activeInHierarchy) continue;
                            if (Vector3.Distance(h.indexTip, b.tr.position) < 0.035f) b.wob.Kick();
                        }
                    }
                }
                yield return null;
            }
        }

        // ---------------- merge ----------------

        Hover _mHover;
        Plate _preview;
        float _beckonFrom;

        /// <summary>Where 明 ends up when it joins 月: right beside it, on its left.</summary>
        Vector3 MergeSpot() => _y.home + _y.homeRot * new Vector3(-(_m.w + _y.w) * 0.5f, 0, 0);

        float GapMY() => Vector3.Distance(_m.tr.position, _y.tr.position) - (_m.w + _y.w) * 0.5f;

        IEnumerator PrepareMerge()
        {
            _m = _all[2];
            _y = _all[3];
            _m.noPoke = _y.noPoke = true;
            _m.wob.enabled = false;
            _y.wob.enabled = false;
            if (_m.grab != null) { _m.grab.Drop(); _m.grab.enabled = false; }
            if (_y.grab != null) { _y.grab.Drop(); _y.grab.enabled = false; }

            // 明 lifts out of the row, up and to the left, leaving a gap beside 月
            _lift = _m.home + _m.homeRot * new Vector3(-0.05f, 0.075f, -0.03f);
            var mFrom = _m.tr.localPosition;
            var yFrom = _y.tr.localPosition;
            L.Sfx("pop", 0.9f, 0.6f);
            yield return Tween(0.6f, k =>
            {
                float e = WorldKit.EaseInOut(k);
                _m.tr.localPosition = Vector3.Lerp(mFrom, _lift, e);
                _y.tr.localPosition = Vector3.Lerp(yFrom, _y.home, e);
            });

            // 明 keeps the Grabbable it already has, now with the merge's own rules
            _mGrab = _m.grab != null ? _m.grab : _m.tr.gameObject.AddComponent<Grabbable>();
            _m.grab = null;
            _mGrab.enabled = true;
            _mGrab.grabRadius = 0.055f;
            _mHover = Hover.On(_m.tr.gameObject);
            _mHover.lean = 0.012f;
            _mHover.muted = false;
            // the outline of what the two would make: nothing but a hairline, and only while a hand is about
            var spot = MergeSpot();
            _preview = Art.Plate(Root, (spot + _y.home) * 0.5f + _y.homeRot * new Vector3(0, 0, -BlockD * 0.5f - 0.003f),
                _m.w + _y.w + 0.008f, BlockH + 0.01f, 0.009f, Art.A(Art.Paper, 0f), Art.A(Art.Paper, 0f));
            _preview.transform.localRotation = _y.homeRot;
            _preview.Border(Art.A(Art.Paper, 0f), 0.0011f);
            _beckonFrom = Time.time - 2.2f;
            _mGrab.onGrab = g => L.Sfx("pop");
            _mGrab.onRelease = g =>
            {
                if (_mergeReady) return;
                if (GapMY() < 0.06f) _mergeReady = true;
                else StartCoroutine(FlyBack());
            };
            StartCoroutine(MergeLoop());
        }

        IEnumerator MergeLoop()
        {
            // One amber at a time: while 明 waits, its rule of light breathes ("pick me up"); once it is in the
            // hand, the amber moves to 月 and grows as the two come together. (明 carries a Grabbable, which
            // owns its body's emission — so 明 is marked with the rule only.)
            while (!_mergeReady && !_merging)
            {
                bool held = _mGrab != null && _mGrab.Held;
                // Waiting, 明 says what it wants by doing a little of it: every few seconds it leans towards the
                // place beside 月 and comes back (further, the longer the wait).
                float cycle = Mathf.Repeat(Time.time - _beckonFrom, 3.4f);
                float lean = cycle < 1.1f ? Mathf.Pow(Mathf.Sin(cycle / 1.1f * Mathf.PI), 2f) : 0f;
                var toward = MergeSpot() - _lift;
                if (!held && !_flyingBack)
                    _m.tr.localPosition = _lift + toward.normalized * Mathf.Min(toward.magnitude * 0.5f, 0.02f * (1f + L.Urge) * lean);
                float near = held ? Mathf.Clamp01(1f - GapMY() / 0.12f) : 0f;
                // the merged outline: faint when a hand is near 明, plainer as 明 is carried towards 月
                float hint = held ? 0.35f + 0.65f * near : (_mHover != null ? _mHover.Value : 0f) * 0.45f + 0.12f * lean * L.Urge;
                if (_preview != null) _preview.Border(Art.A(Art.Paper, Mathf.Clamp01(hint) * 0.7f), 0.0011f);
                _m.tile.Rule(Art.Amber, held ? 0f : 0.45f + 0.55f * Art.Breath());
                _y.tile.Focus(Art.Amber, near);
                yield return null;
            }
        }

        IEnumerator FlyBack()
        {
            _flyingBack = true;
            var from = _m.tr.localPosition;
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.45f)
            {
                if (_mergeReady || (_mGrab != null && _mGrab.Held)) { _flyingBack = false; yield break; }
                _m.tr.localPosition = Vector3.Lerp(from, _lift, WorldKit.EaseInOut(t));
                yield return null;
            }
            _flyingBack = false;
        }

        IEnumerator Merge()
        {
            _merging = true;   // ends MergeLoop even when the wait was skipped
            if (_mGrab != null) Destroy(_mGrab);
            _mGrab = null;
            if (_mHover != null) _mHover.muted = true;
            if (_preview != null) Destroy(_preview.gameObject);
            _preview = null;
            yield return null;   // let the Grabbable go before we drive the block ourselves
            _m.tile.Focus(Art.Amber, 1f);   // also repaints the body, undoing the Grabbable's hover glow
            _y.tile.Focus(Art.Amber, 1f);

            var mFrom = _m.tr.localPosition;
            var rFrom = _m.tr.localRotation;
            var mTo = _y.home + _y.homeRot * new Vector3(-(_m.w + _y.w) * 0.5f, 0, 0);
            yield return Tween(0.25f, k =>
            {
                float e = WorldKit.EaseInOut(k);
                _m.tr.localPosition = Vector3.Lerp(mFrom, mTo, e);
                _m.tr.localRotation = Quaternion.Slerp(rFrom, _y.homeRot, e);
            });

            L.Sfx("snap");
            var center = (mTo + _y.home) * 0.5f;
            Burst.Spawn(Root.TransformPoint(center), Art.Amber, 50);

            // a line of amber light on the seam where the two pieces meet; it closes as they become one
            var seamAt = mTo + _y.homeRot * new Vector3(_m.w * 0.5f, 0, -BlockD * 0.5f - 0.001f);
            var seam = Art.Prim(PrimitiveType.Cube, Root, seamAt, new Vector3(0.0016f, BlockH * 0.86f, 0.0012f), Art.Flat(Art.Lit(Art.Amber)));
            seam.transform.localRotation = _y.homeRot;
            yield return new WaitForSeconds(0.12f);

            _mm = MakeBlk("明月", -1, center, _y.homeRot);
            _mm.tile.Focus(Art.Amber, 1f);
            _mm.tr.localScale = Vector3.one * 0.86f;
            yield return Tween(0.35f, k =>
            {
                float e = WorldKit.EaseInOut(k);
                _m.tr.localScale = _y.tr.localScale = Vector3.one * (1f - e);
                _mm.tr.localScale = Vector3.one * Mathf.Lerp(0.86f, 1f, Art.EaseOut(k));
                seam.transform.localScale = new Vector3(0.0016f, BlockH * 0.86f * (1f - e), 0.0012f);
            });
            Destroy(seam.gameObject);
            _m.tr.gameObject.SetActive(false);
            _y.tr.gameObject.SetActive(false);

            var row = new List<Blk>(_all);
            row.RemoveAt(3);
            row[2] = _mm;
            _note.text = "示意：假设“明月”被合成一个词元";
            StartCoroutine(Tween(0.6f, k => _note.alpha = 0.75f * k));
            yield return Reflow(row, 0.6f);
        }

        IEnumerator Split()
        {
            yield return new WaitForSeconds(0.6f);
            yield return Tween(0.3f, k => _note.alpha = 0.75f * (1 - k));
            _note.text = "实际上，“明”和“月”被切成了两个词元";
            StartCoroutine(Tween(0.5f, k => _note.alpha = 0.75f * k));

            _pokeOn = false;
            if (_mm.grab != null) { _mm.grab.Drop(); _mm.grab.enabled = false; }
            if (_mHover != null) { _mHover.muted = false; _mHover.lean = 0f; }
            var c = _mm.tr.localPosition;
            var r = _mm.tr.localRotation;
            float half = (_m.w + _y.w) * 0.25f;
            _m.tr.localPosition = c + r * new Vector3(-half, 0, 0);
            _y.tr.localPosition = c + r * new Vector3(half, 0, 0);
            _m.tr.localRotation = _y.tr.localRotation = r;
            _m.tr.localScale = _y.tr.localScale = Vector3.zero;
            _m.tile.Focus(Art.Amber, 0f);   // the hypothetical merge is over: both go back to plain slate
            _y.tile.Focus(Art.Amber, 0f);
            _m.tr.gameObject.SetActive(true);
            _y.tr.gameObject.SetActive(true);
            _m.noPoke = _y.noPoke = false;
            L.Sfx("pop", 0.85f, 0.7f);
            yield return Tween(0.4f, k =>
            {
                float e = WorldKit.EaseInOut(k);
                _mm.tr.localScale = Vector3.one * (1f - e);
                _m.tr.localScale = _y.tr.localScale = Vector3.one * e;
            });
            _mm.tr.gameObject.SetActive(false);
            yield return Reflow(new List<Blk>(_all), 0.6f);
        }

        // ---------------- ids ----------------

        IEnumerator ShowIds()
        {
            for (int i = 0; i < _all.Count; i++)
            {
                var b = _all[i];
                // the number sits under its piece of type like a sort's catalogue number
                var at = new Vector3(0, -BlockH * 0.5f - IdDrop, -BlockD * 0.5f - 0.002f);
                var id = Art.Label(b.idText ?? b.id.ToString(), b.tr, at, Art.ReachBody, Art.Mist);
                id.alpha = 0;
                StartCoroutine(Tween(0.45f, k =>
                {
                    id.alpha = k;
                    id.transform.localPosition = at + Vector3.down * (0.006f * (1f - Art.EaseOut(k)));
                }));
                L.Sfx("pop", 1f + i * 0.03f, 0.35f);
                yield return new WaitForSeconds(0.16f);
            }
        }

        // ---------------- layout ----------------

        /// <summary>Blocks side by side on an arc of radius reach around the head, facing it.</summary>
        void Layout(List<Blk> blks, out List<Vector3> pos, out List<Quaternion> rot)
        {
            pos = new List<Vector3>();
            rot = new List<Quaternion>();
            float total = -Gap;
            foreach (var b in blks) total += b.w + Gap;
            float s = -total * 0.5f, R = L.reach;
            foreach (var b in blks)
            {
                float a = (s + b.w * 0.5f) / R;
                pos.Add(new Vector3(Mathf.Sin(a) * R, RowY, Mathf.Cos(a) * R));
                rot.Add(Quaternion.Euler(0, a * Mathf.Rad2Deg, 0));
                s += b.w + Gap;
            }
        }

        IEnumerator Reflow(List<Blk> blks, float dur)
        {
            _pokeOn = false;
            Layout(blks, out var pos, out var rot);
            var fromP = new List<Vector3>();
            var fromR = new List<Quaternion>();
            foreach (var b in blks)
            {
                b.wob.enabled = false;
                if (b.grab != null) { b.grab.Drop(); b.grab.enabled = false; }   // nothing is held while the row re-sets
                fromP.Add(b.tr.localPosition);
                fromR.Add(b.tr.localRotation);
            }
            yield return Tween(dur, k =>
            {
                float e = WorldKit.EaseInOut(k);
                for (int i = 0; i < blks.Count; i++)
                {
                    blks[i].tr.localPosition = Vector3.Lerp(fromP[i], pos[i], e);
                    blks[i].tr.localRotation = Quaternion.Slerp(fromR[i], rot[i], e);
                }
            });
            for (int i = 0; i < blks.Count; i++)
            {
                var b = blks[i];
                b.home = pos[i];
                b.homeRot = rot[i];
                b.wob.SetHome(b.home);
                b.wob.enabled = true;
                if (b.grab == null) MakePickable(b);
                b.grab.enabled = true;
            }
            _row = blks;
            _pokeOn = true;
        }

        /// <summary>One piece of type: the house slate tile (its body is the first renderer, for Grabbable).</summary>
        Blk MakeBlk(string text, int id, Vector3 local, Quaternion rot)
        {
            var b = new Blk { text = text, id = id, w = WidthOf(text) };
            b.tile = Art.Tile(Root, text, local, b.w, BlockH, BlockD, Art.TileChar);
            b.tr = b.tile.transform;
            b.tr.localRotation = rot;
            b.wob = b.tr.gameObject.AddComponent<Wobble>();
            return b;
        }

        // ---------------- helpers ----------------

        static IEnumerator Tween(float dur, System.Action<float> step)
        {
            for (float t = 0; t < 1f; t += Time.deltaTime / dur) { step(t); yield return null; }
            step(1f);
        }

    }
}
