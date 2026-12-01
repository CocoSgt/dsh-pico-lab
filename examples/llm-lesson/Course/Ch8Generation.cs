using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PicoWorld
{
    /// <summary>
    /// Chapter 8 — generation: typesetting one sort at a time. "举头望" is a row of slate tiles within reach,
    /// with an amber caret standing at its end. Each pinch near the row runs one step: an azure rule runs
    /// along the row (the sentence goes back into the model), three candidates with small azure bars settle
    /// above the caret, the chosen one turns amber, drops into place and cools down to slate (leaning
    /// azure: the model wrote it). After four pinches the rest of the line sets itself.
    /// </summary>
    public class Ch8Generation : Chapter
    {
        public override string Title => "生成";

        static readonly string[] Prompt = { "举", "头", "望" };
        static readonly string[] Next = { "明", "月", "，", "低", "头", "思", "故", "乡" };
        // candidates per step; the first is the one that gets picked (illustrative probabilities)
        static readonly string[][] Cands =
        {
            new[] { "明", "青", "天" }, new[] { "月", "星", "山" }, new[] { "，", "。", "光" }, new[] { "低", "思", "望" },
            new[] { "头", "首", "眉" }, new[] { "思", "望", "念" }, new[] { "故", "家", "远" }, new[] { "乡", "人", "园" },
        };
        static readonly float[][] CandP =
        {
            new[] { 0.62f, 0.14f, 0.09f }, new[] { 0.81f, 0.07f, 0.04f }, new[] { 0.74f, 0.15f, 0.03f }, new[] { 0.58f, 0.17f, 0.11f },
            new[] { 0.88f, 0.05f, 0.03f }, new[] { 0.66f, 0.12f, 0.10f }, new[] { 0.71f, 0.13f, 0.06f }, new[] { 0.92f, 0.03f, 0.02f },
        };
        const float Pitch = 0.042f;
        static readonly Vector3 BlockSize = new Vector3(0.036f, 0.042f, 0.014f);
        const float CaretH = 0.036f, CaretW = 0.0024f;

        Vector3 _rowCenter;
        readonly List<Transform> _blocks = new();
        readonly List<Tile> _tiles = new();
        Transform _caret;
        Material _caretMat, _barMat;
        float _caretOn;
        int _gen, _pinches;
        bool _busy, _listen, _autoDone, _running = true;

        // the next token, about to come out: a faint character that surfaces behind the caret and sinks again
        TextMeshPro _peek;
        float _peekA, _peekClock, _caretNear, _caretKick, _nextFar;
        // tokens already set can be pushed aside or lifted for a look; they always go back to their place
        readonly Dictionary<Transform, Grabbable> _lift = new();
        readonly HashSet<Transform> _returning = new();
        int _layoutCount;

        public override IEnumerator Play()
        {
            _rowCenter = new Vector3(0, -0.08f, L.reach);
            for (int i = 0; i < Prompt.Length; i++)
            {
                var b = MakeBlock(Prompt[i], RowPos(i, Prompt.Length));
                b.gameObject.SetActive(false);
                _blocks.Add(b);
                Live(b);
            }
            _layoutCount = Prompt.Length;
            BuildCaret();
            StartCoroutine(PopIn());

            yield return L.Say("c8_a", "选出的词元接到句尾，整句再送回模型，预测下一个。生成，就是这样一次一个往外长。");

            StartCoroutine(Listen());
            _listen = true;
            yield return L.WaitFor(() => _pinches >= 1, "c8_hint", "在句尾捏一下，看它接着写出什么。", cue: Cue.Pinch(CaretTop));
            yield return L.WaitFor(() => _pinches >= 4 || _gen >= Next.Length, "c8_hint", "在句尾捏一下，看它接着写出什么。", cue: Cue.Pinch(CaretTop));
            _listen = false;
            while (_busy) yield return null;

            StartCoroutine(AutoRest());
            yield return L.Say("c8_b", "你看到聊天机器人一个字一个字地吐出回答，原因就在这里。");
            while (!_autoDone) yield return null;

            L.Sfx("done");
            for (int i = 0; i < _tiles.Count; i++) StartCoroutine(Bump(_tiles[i], i * 0.05f));
            yield return new WaitForSeconds(2f);
            _running = false;
        }

        Vector3 RowPos(int i, int count) => _rowCenter + new Vector3((i - (count - 1) * 0.5f) * Pitch, 0, 0);

        // ---------------- input ----------------

        IEnumerator Listen()
        {
            while (_running)
            {
                if (_listen && !_busy && _gen < Next.Length && Hands.I != null)
                {
                    foreach (var h in Hands.I.Both)
                    {
                        if (!h.tracked || !h.pinchStarted) continue;
                        if (OnToken(h.pinchPoint)) continue;   // that pinch picks a token up; it does not ask for a new one
                        if (NearRow(h.pinchPoint))
                        {
                            _pinches++;
                            StartCoroutine(Step(false));   // sets _busy synchronously
                            break;
                        }
                        // a pinch out in the air is heard, but nothing is written: a faint reading line runs
                        // along the row and stops at the caret, which answers — the place to pinch is there
                        if (Time.time >= _nextFar)
                        {
                            _nextFar = Time.time + 0.9f;
                            StartCoroutine(FarPinch());
                        }
                    }
                }
                yield return null;
            }
        }

        /// <summary>World point just above the caret's top: where its stud is, and where the pinch goes.</summary>
        Vector3 CaretTop() => _caret != null ? _caret.position + Root.up * (CaretH * 0.5f + 0.006f) : Root.TransformPoint(_rowCenter);

        bool OnToken(Vector3 world)
        {
            foreach (var kv in _lift)
                if (kv.Key != null && Vector3.Distance(world, kv.Key.position) < kv.Value.grabRadius) return true;
            return false;
        }

        IEnumerator FarPinch()
        {
            L.Sfx("whoosh", 1.5f, 0.12f);
            int n = _blocks.Count;
            for (int i = 0; i < n && i < _tiles.Count; i++) StartCoroutine(Bump(_tiles[i], i * 0.03f, 0.3f));
            yield return new WaitForSeconds(n * 0.03f + 0.2f);
            _caretKick = 1f;
        }

        /// <summary>
        /// A token that has been set stays where it is — but it is a thing, not a picture: a fingertip pushes
        /// it aside and it springs back, a pinch lifts it out for a look and on release it returns to its
        /// place in the line. (What has been written is fixed; only the end of the line is open.)
        /// </summary>
        void Live(Transform block)
        {
            var nudge = Nudgeable.On(block.gameObject, 0.022f, 0.014f);
            nudge.planar = true;
            var g = block.gameObject.AddComponent<Grabbable>();
            g.grabRadius = 0.02f;
            g.onGrab = gr => L.Sfx("pop", 1.2f, 0.3f);
            g.onRelease = gr => StartCoroutine(BackToRow(block));
            _lift[block] = g;
        }

        IEnumerator BackToRow(Transform block)
        {
            _returning.Add(block);
            var from = block.localPosition;
            for (float t = 0; t < 1; t += Time.deltaTime / 0.28f)
            {
                if (block == null) yield break;
                if (_lift.TryGetValue(block, out var g) && g.Held) { _returning.Remove(block); yield break; }
                int i = _blocks.IndexOf(block);
                if (i < 0) break;
                block.localPosition = Vector3.Lerp(from, RowPos(i, _layoutCount), WorldKit.EaseInOut(t));
                yield return null;
            }
            int idx = _blocks.IndexOf(block);
            if (block != null && idx >= 0) block.localPosition = RowPos(idx, _layoutCount);
            _returning.Remove(block);
            L.Sfx("snap", 1.3f, 0.2f);
        }

        /// <summary>Is the chapter moving this block itself right now? (Not while a hand holds it or it is flying back.)</summary>
        bool Free(Transform block) => !_returning.Contains(block) && !(_lift.TryGetValue(block, out var g) && g.Held);

        bool NearRow(Vector3 world)
        {
            var l = Root.InverseTransformPoint(world) - _rowCenter;
            float dx = Mathf.Max(0, Mathf.Abs(l.x) - 0.25f);
            return Mathf.Sqrt(dx * dx + l.y * l.y + l.z * l.z) <= 0.3f;
        }

        IEnumerator AutoRest()
        {
            while (_gen < Next.Length)
            {
                yield return Step(true);
                yield return new WaitForSeconds(0.08f);
            }
            _autoDone = true;
        }

        // ---------------- one generation step ----------------

        IEnumerator Step(bool fast)
        {
            _busy = true;
            int k = _gen;
            float sp = fast ? 0.5f : 1f;
            int n = _blocks.Count;

            // 1) the whole sentence goes back in: a wave runs along the row
            for (int i = 0; i < n; i++) StartCoroutine(Bump(_tiles[i], i * 0.035f * sp));
            L.Sfx("whoosh", 1.2f, 0.35f);
            yield return new WaitForSeconds((n * 0.035f + 0.12f) * sp);

            // 2) make room at the end
            StartCoroutine(Relayout(n + 1, 0.35f * sp));
            var slot = RowPos(n, n + 1);

            // 3) three candidates flicker above the end of the row
            var words = Cands[k];
            var target = CandP[k];
            int winnerAt = k % 3;                       // where the winner stands among the three
            float cx = Mathf.Clamp(slot.x, -0.17f, 0.17f);
            float chipY = _rowCenter.y + 0.105f, barBase = _rowCenter.y + 0.04f;
            var chips = new Transform[3];
            var bars = new Transform[3];
            var cands = new Tile[3];
            var order = new int[3];
            for (int j = 0, o = 1; j < 3; j++) order[j] = j == winnerAt ? 0 : o++;
            for (int j = 0; j < 3; j++)
            {
                int c = order[j];
                float x = cx + (j - 1) * 0.048f;
                cands[j] = Art.Tile(Root, words[c], new Vector3(x, chipY, _rowCenter.z), 0.03f, 0.034f, 0.012f, 0.21f);
                cands[j].name = "Candidate " + words[c];
                var chip = cands[j].transform;
                chip.localScale = Vector3.zero;
                chips[j] = chip;

                var pivot = new GameObject("p").transform;
                pivot.SetParent(Root, false);
                pivot.localPosition = new Vector3(x, barBase, _rowCenter.z);
                pivot.localScale = new Vector3(1, 0.001f, 1);
                Art.Prim(PrimitiveType.Cube, pivot, new Vector3(0, 0.5f, 0), new Vector3(0.005f, 1f, 0.003f), _barMat);
                bars[j] = pivot;
            }
            TextMeshPro note = null;
            if (k == 0)
            {
                note = Art.Label("候选<color=#66718A>（示意）</color>", Root, new Vector3(cx + 0.1f, chipY, _rowCenter.z), Art.ReachSmall, Art.Mist);
            }

            var pointed = new bool[3];
            float flicker = 0.65f * sp, nextJitter = 0;
            var shown = new float[3];
            var jitter = new float[3];
            for (float t = 0; t < 1; t += Time.deltaTime / flicker)
            {
                if (Time.time >= nextJitter)
                {
                    nextJitter = Time.time + 0.07f;
                    for (int j = 0; j < 3; j++) jitter[j] = Random.Range(0.05f, 0.6f);
                }
                float settle = WorldKit.EaseInOut(t);
                for (int j = 0; j < 3; j++)
                {
                    chips[j].localScale = Vector3.one * Art.EaseOut(Mathf.Clamp01(t * 4f));
                    float want = Mathf.Lerp(jitter[j], target[order[j]], settle);
                    shown[j] = Mathf.Lerp(shown[j], want, 1f - Mathf.Exp(-Time.deltaTime * 18f));
                    bars[j].localScale = new Vector3(1, Mathf.Max(0.001f, shown[j] * 0.05f), 1);
                }
                PointAt(chips, cands, pointed);
                yield return null;
            }
            // A finger among the candidates holds the moment open (a second at most), and the one it points at
            // answers with a line of light and its number. The draw is still the model's: the weights decide.
            if (!fast)
                for (float hold = 0; hold < 1.1f && FingerAmong(chips); hold += Time.deltaTime)
                {
                    PointAt(chips, cands, pointed);
                    yield return null;
                }
            for (int j = 0; j < 3; j++) if (pointed[j] && j != winnerAt) cands[j].Rule(Art.Azure, 0f);

            // 4) the winner becomes the one amber thing (the caret steps back), the others fold away
            cands[winnerAt].Focus(Art.Amber, 1f);
            L.Sfx("pop", 1.1f, 0.5f);
            float fold = 0.2f * sp;
            for (float t = 0; t < 1; t += Time.deltaTime / fold)
            {
                float s = 1f - WorldKit.EaseInOut(t);
                for (int j = 0; j < 3; j++)
                {
                    if (j != winnerAt) chips[j].localScale = Vector3.one * s;
                    bars[j].localScale = new Vector3(s, bars[j].localScale.y, s);
                }
                if (note != null) note.alpha = s;
                yield return null;
            }
            for (int j = 0; j < 3; j++)
            {
                Destroy(bars[j].gameObject);
                if (j != winnerAt) Destroy(chips[j].gameObject);
            }
            if (note != null) Destroy(note.gameObject);

            // 5) the winner drops into the slot and becomes a block of the sentence
            var winner = chips[winnerAt];
            var block = MakeBlock(Next[k], winner.localPosition);
            var tile = _tiles[_tiles.Count - 1];
            tile.Focus(Art.Amber, 1f);
            block.localScale = Vector3.one * (0.03f / BlockSize.x);
            Destroy(winner.gameObject);
            Vector3 from = block.localPosition;
            float drop = 0.3f * sp;
            for (float t = 0; t < 1; t += Time.deltaTime / drop)
            {
                float e = WorldKit.EaseInOut(t);
                block.localPosition = Vector3.Lerp(from, slot, e) + new Vector3(0, Mathf.Sin(e * Mathf.PI) * 0.015f, 0);
                block.localScale = Vector3.one * Mathf.Lerp(0.03f / BlockSize.x, 1f, e);
                yield return null;
            }
            block.localPosition = slot;
            block.localScale = Vector3.one;
            Live(block);
            if (!fast) Burst.Spawn(block.position, Art.Amber, 16);
            L.Sfx("snap", 1f + k * 0.03f, fast ? 0.45f : 0.8f);
            StartCoroutine(Cool(tile, fast ? 0.35f : 0.8f));

            _blocks.Add(block);
            _gen++;
            _busy = false;
        }

        /// <summary>A fingertip on a candidate: it lights (once) with a soft tick.</summary>
        void PointAt(Transform[] chips, Tile[] cands, bool[] pointed)
        {
            if (Hands.I == null) return;
            foreach (var h in Hands.I.Both)
            {
                if (!h.tracked) continue;
                for (int j = 0; j < chips.Length; j++)
                {
                    if (pointed[j] || chips[j] == null || Vector3.Distance(h.indexTip, chips[j].position) > 0.024f) continue;
                    pointed[j] = true;
                    cands[j].Rule(Art.Azure, 1f);
                    L.Sfx("tick", 1.1f, 0.35f);
                    h.Buzz(0.3f, 0.02f);
                }
            }
        }

        static bool FingerAmong(Transform[] chips)
        {
            if (Hands.I == null) return false;
            foreach (var h in Hands.I.Both)
            {
                if (!h.tracked) continue;
                foreach (var c in chips)
                    if (c != null && Vector3.Distance(h.indexTip, c.position) < 0.07f) return true;
            }
            return false;
        }

        // ---------------- visuals ----------------

        Transform MakeBlock(string s, Vector3 local)
        {
            var t = Art.Tile(Root, s, local, BlockSize.x, BlockSize.y, BlockSize.z, 0.26f);
            t.name = "Token " + s;
            _tiles.Add(t);
            return t.transform;
        }

        /// <summary>The caret: a thin amber line of light at the end of the row — "the next one goes here".</summary>
        void BuildCaret()
        {
            _barMat = Art.Flat(Art.Ink(Art.Azure));       // one material for every candidate bar
            _caretMat = Art.Flat(Art.Tinted(Art.Amber));
            _caret = Art.Prim(PrimitiveType.Cube, Root, CaretPos(), new Vector3(CaretW, CaretH, CaretW), _caretMat).transform;
            _caret.name = "Caret";
            _caret.gameObject.SetActive(false);
            // a stud on top of the caret — something for two fingers to close on (same light as the caret:
            // still the one amber thing). The caret is a stretched cube, so the stud undoes that stretch.
            const float stud = 0.0075f;
            Art.Prim(PrimitiveType.Sphere, _caret, new Vector3(0, 0.5f + stud * 0.5f / CaretH, 0),
                new Vector3(stud / CaretW, stud / CaretH, stud / CaretW), _caretMat);

            // the next token, not yet written: it surfaces just behind the caret and sinks back
            _peek = Art.Label("", Root, CaretPos(), 0.26f, Art.Mist);
            _peek.alpha = 0;
        }

        Vector3 CaretPos()
        {
            // the caret stands after the last token's place in the line — not after the token itself while a
            // hand has lifted it out
            var lastBlock = _blocks[_blocks.Count - 1];
            var last = Free(lastBlock) ? lastBlock.localPosition : RowPos(_blocks.Count - 1, Mathf.Max(_layoutCount, _blocks.Count));
            return new Vector3(last.x + Pitch * 0.5f + 0.004f, _rowCenter.y, _rowCenter.z);
        }

        void Update()
        {
            if (_caret == null || !_caret.gameObject.activeSelf) return;
            float dt = Time.deltaTime;
            _caret.localPosition = Vector3.Lerp(_caret.localPosition, CaretPos(), 1f - Mathf.Exp(-dt * 14f));
            // bright and breathing while it waits for a pinch; steps back while a token is being chosen;
            // gone once the line is complete
            bool done = _gen >= Next.Length;
            float want = done ? 0f : _busy ? 0.25f : 0.7f + 0.3f * Art.Breath();
            // a hand coming to the caret (or a pinch heard from far off) brings it fully on
            bool waiting = _listen && !_busy && !done;
            _caretNear = Mathf.Lerp(_caretNear, waiting ? Reach.Nearness(CaretTop(), 0.04f, 0.2f) : 0f, 1f - Mathf.Exp(-dt * 8f));
            _caretKick = Mathf.MoveTowards(_caretKick, 0f, dt * 1.4f);
            if (waiting) want = Mathf.Max(want, Mathf.Max(_caretNear, _caretKick));
            Peek(dt, waiting);
            _caretOn = Mathf.MoveTowards(_caretOn, want, dt * 3f);
            _caretMat.SetColor("_BaseColor", Color.Lerp(Art.Tinted(Art.Amber, 0.5f), Art.Lit(Art.Amber), _caretOn));
            _caret.localScale = new Vector3(CaretW, CaretH * (done ? Mathf.Clamp01(_caretOn * 4f) : 1f), CaretW) * (1f + 0.25f * _caretNear + 0.2f * _caretKick);
        }

        /// <summary>
        /// The hint for "pinch here": every few seconds the character that would come next shows faintly in
        /// the empty place behind the caret, rises a few millimetres and is gone — the line wants to go on.
        /// A hand near the caret holds it there. Stronger when the wait drags on. Never amber, never a tile.
        /// </summary>
        void Peek(float dt, bool waiting)
        {
            if (_peek == null) return;
            float want = 0, rise = 0;
            if (waiting && _gen < Next.Length)
            {
                _peekClock += dt;
                const float period = 3.2f, dur = 1.1f;
                float ph = _peekClock % period;
                if (_peekClock > 1f && ph < dur)
                {
                    want = Mathf.Sin(ph / dur * Mathf.PI) * 0.3f * (1f + 0.8f * L.Urge);
                    rise = ph / dur;
                }
                if (_caretNear > 0.25f) { want = Mathf.Max(want, 0.2f + 0.35f * _caretNear); rise = 1f; }
                if (_peek.text != Next[_gen]) _peek.text = Next[_gen];
            }
            else _peekClock = 0;
            _peekA = Mathf.Lerp(_peekA, want, 1f - Mathf.Exp(-dt * 10f));
            if (_peekA < 0.004f && want == 0f) _peekA = 0f;
            _peek.alpha = _peekA;
            if (_peekA > 0f)
                _peek.transform.localPosition = _caret.localPosition + new Vector3(Pitch * 0.5f + 0.004f, -0.004f + 0.004f * rise, -BlockSize.z * 0.5f);
        }

        /// <summary>A freshly set token cools from amber to slate leaning azure: the model wrote this one.</summary>
        static IEnumerator Cool(Tile t, float dur)
        {
            yield return new WaitForSeconds(0.25f);
            yield return Art.Tween(dur, k =>
            {
                if (t == null) return;
                float e = WorldKit.EaseInOut(k);
                t.Rule(Art.Amber, 1f - e);
                if (e < 0.5f) t.Tint(Art.Amber, 0.85f * (1f - e * 2f));
                else t.Tint(Art.Azure, 0.4f * (e * 2f - 1f));
            });
        }

        IEnumerator PopIn()
        {
            for (int i = 0; i < _blocks.Count; i++)
            {
                _blocks[i].gameObject.SetActive(true);
                StartCoroutine(Art.Arrive(_blocks[i], 0.45f));
                L.Sfx("pop", 0.9f + 0.08f * i, 0.4f);
                yield return new WaitForSeconds(0.12f);
            }
            yield return new WaitForSeconds(0.35f);
            _caret.localPosition = CaretPos();
            _caret.gameObject.SetActive(true);
        }

        IEnumerator Relayout(int count, float dur)
        {
            _layoutCount = count;
            var from = new Vector3[_blocks.Count];
            var blocks = _blocks.ToArray();
            for (int i = 0; i < blocks.Length; i++) from[i] = blocks[i].localPosition;
            for (float t = 0; t < 1; t += Time.deltaTime / dur)
            {
                float e = WorldKit.EaseInOut(t);
                for (int i = 0; i < blocks.Length; i++)
                    if (Free(blocks[i])) blocks[i].localPosition = Vector3.Lerp(from[i], RowPos(i, count), e);
                yield return null;
            }
            for (int i = 0; i < blocks.Length; i++)
                if (Free(blocks[i])) blocks[i].localPosition = RowPos(i, count);
        }

        /// <summary>The tile is being read: an azure rule of light passes under its character.</summary>
        static IEnumerator Bump(Tile t, float delay, float strength = 1f)
        {
            if (delay > 0) yield return new WaitForSeconds(delay);
            for (float k = 0; k < 1; k += Time.deltaTime / 0.3f)
            {
                if (t == null) yield break;
                t.Rule(Art.Azure, Mathf.Sin(k * Mathf.PI) * strength);
                yield return null;
            }
            if (t != null) t.Rule(Art.Azure, 0f);
        }
    }
}
