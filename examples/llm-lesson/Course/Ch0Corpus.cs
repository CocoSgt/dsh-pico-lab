using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PicoWorld
{
    /// <summary>
    /// Chapter 0 — 语料. Sentences of every kind stream past on both sides. One line, 床前明月光，疑是地上霜,
    /// drifts in within reach and waits; the player pinches it and pulls it toward themselves.
    /// </summary>
    public class Ch0Corpus : Chapter
    {
        public override string Title => "语料";

        // Fragments in many genres: news, fiction, papers, chat, reference, manuals, notices, reviews, classics.
        internal static readonly string[] Lines =   // also the far sentences of the background (Backdrop)
        {
            "受冷空气影响，北方大部地区气温将下降六到八摄氏度",
            "他推开门，雨已经停了，巷子里只剩下积水的光",
            "实验结果表明，该方法在三个基准数据集上均优于基线",
            "我到楼下了，你下来吧",
            "长江全长约六千三百公里，是中国第一长河",
            "将面粉和水揉成面团，盖上湿布醒二十分钟",
            "本协议自双方签字之日起生效",
            "The quick brown fox jumps over the lazy dog.",
            "那年冬天，祖母把最后一罐腌菜留给了我",
            "本文提出一种基于对比学习的表征方法",
            "明天几点的会？我可能晚到十分钟",
            "这家店的牛肉面汤头很浓，就是排队太久",
            "学而时习之，不亦说乎",
            "本届论坛吸引了来自四十多个国家和地区的代表",
            "Results are averaged over five random seeds.",
            "她没有回头，只是把伞往他那边偏了一点",
            "如表二所示，两组之间的差异具有统计学意义",
            "晚饭吃什么，面还是饺子",
            "光在真空中的速度约为每秒三十万公里",
            "长按电源键三秒即可开机",
            "请勿在车厢内饮食",
            "火车开出很远，站台上的人还在挥手",
            "see you at 7?",
            "求推荐一本入门的经济学读物",
            "大漠孤烟直，长河落日圆",
            "地铁新线今起试运营，沿线共设十座车站",
            "样本共一千二百人，置信水平为百分之九十五",
            "收到，辛苦了",
            "def add(a, b): return a + b",
            "水在一个标准大气压下的沸点是一百摄氏度",
            "我们都以为那只是一场普通的雨",
            "Call me Ishmael.",
            "哈哈哈哈这个太好笑了",
            "该药物的常见不良反应包括头痛和恶心",
        };

        // A few that drift across within reach before the chosen line arrives.
        static readonly string[] NearLines =
        {
            "今天降温了，记得多穿点",
            "第三章　归乡",
            "数据来源：国家统计局",
            "Thanks, see you tomorrow.",
        };

        const string TargetLine = "床前明月光，疑是地上霜";
        const float FarZ = 3.2f, EndZ = -0.8f;

        // The river has three depths of ink (ART.md §9): the nearest lines paper white, then mist, then dim.
        // One size for all of them — distance alone makes the far ones small.
        const float NearLaneX = 0.75f, MidLaneX = 1.0f;

        class Frag
        {
            public TextMeshPro text;
            public Vector3 pos, vel;
            public float baseAlpha, phase;
            public bool near;
            // a fingertip can brush a line aside; it lights a little and drifts back into the stream
            public Vector3 push, pushVel;
            public float half, lit;
        }

        readonly List<Frag> _frags = new();
        bool _spawnSide = true, _spawnNear = true;
        float _flowFade = 1f, _flowSpeed = 1f;

        Transform _target;
        TextMeshPro _targetText;
        Plate _plate;
        Renderer _rule;
        float _plateW, _hover;
        Grabbable _grab;
        Vector3 _rest, _lean, _pullSize;
        Transform _pull;
        float _readyAt;
        bool _ready, _pulled, _returning, _taken;

        public override IEnumerator Play()
        {
            StartCoroutine(Flow());
            yield return new WaitForSeconds(1.2f);
            yield return L.Say("c0_a", "你此刻身边流过的，是人类写下的文字：新闻、小说、论文、聊天记录。");

            StartCoroutine(TargetArrive());
            StartCoroutine(TargetLoop());
            yield return L.Say("c0_b", "一个大模型在训练时，要读几万亿个这样的词。它知道的一切，都来自这里。");

            // the wordless hint: pinch the line and draw it towards yourself
            yield return L.WaitFor(() => _pulled, "c0_hint", "这一句话，可以朝自己这边带出来。", 25f,
                Cue.Drag(() => Root.TransformPoint(_rest), () => Root.TransformPoint(_rest + new Vector3(0, -0.01f, -0.15f))));

            // the line is out of the stream: let go of the hand, settle it, and let the stream recede
            if (_grab != null) Destroy(_grab);
            _grab = null;
            _taken = true;   // ends TargetLoop even when the wait was skipped
            if (_pull != null) StartCoroutine(Tween(0.3f, k => { if (_pull != null) _pull.localScale = _pullSize * (1f - k); }));
            L.Sfx("whoosh");
            Burst.Spawn(_target.position, Art.Amber, 50);
            _spawnSide = false;
            StartCoroutine(Tween(1.6f, k =>
            {
                _flowFade = Mathf.Lerp(1f, 0.22f, k);
                _flowSpeed = Mathf.Lerp(1f, 0.3f, k);
            }));
            var from = _target.localPosition;
            var to = new Vector3(0, -0.07f, 0.33f);
            float focusFrom = _focus;
            yield return Tween(0.8f, k =>
            {
                _target.localPosition = Vector3.Lerp(from, to, WorldKit.EaseInOut(k));
                // chosen: the amber border comes fully on and a rule of light draws itself under the line
                SetFocus(Mathf.Lerp(focusFrom, 1f, k));
                SetRule(Art.EaseOut(k));
            });

            yield return L.Say("c0_c", "就从这一句开始。我们跟着它，走一遍模型内部。");
            yield return Tween(0.8f, k => _flowFade = Mathf.Lerp(0.22f, 0f, k));
        }

        // ---------------- the stream ----------------

        IEnumerator Flow()
        {
            int li = Random.Range(0, Lines.Length), ni = 0;
            for (int i = 0; i < 22; i++) SpawnSide(Lines[li++ % Lines.Length], Random.Range(-0.3f, FarZ - 0.2f));
            float nextSide = 0.3f, nextNear = 2.0f;
            while (true)
            {
                float dt = Time.deltaTime;
                nextSide -= dt * _flowSpeed;
                nextNear -= dt;
                if (_spawnSide && nextSide <= 0)
                {
                    SpawnSide(Lines[li++ % Lines.Length], FarZ);
                    nextSide = Random.Range(0.28f, 0.55f);
                }
                if (_spawnNear && nextNear <= 0)
                {
                    SpawnNear(NearLines[ni % NearLines.Length], ni % 2 == 0 ? 0.0f : -0.21f);
                    ni++;
                    nextNear = Random.Range(4.5f, 6.5f);
                }

                // fingertips in the stream (at most two)
                int tips = 0;
                if (Hands.I != null)
                    foreach (var h in Hands.I.Both)
                        if (h.tracked && tips < 2) { _tipPos[tips] = h.indexTip; _tipVel[tips] = Root.InverseTransformVector(h.tipVelocity); tips++; }

                for (int i = _frags.Count - 1; i >= 0; i--)
                {
                    var f = _frags[i];
                    f.pos += f.vel * (dt * _flowSpeed);
                    Brush(f, tips, dt);
                    float a;
                    if (f.near)
                    {
                        if (f.pos.x < -0.62f) { Kill(i); continue; }
                        a = Mathf.Clamp01((0.62f - Mathf.Abs(f.pos.x)) / 0.18f);
                    }
                    else
                    {
                        if (f.pos.z < EndZ) { Kill(i); continue; }
                        a = Mathf.Clamp01((FarZ - f.pos.z) / 0.8f) * Mathf.Clamp01((f.pos.z - EndZ) / 0.8f);
                        // turn to keep facing the reader as it passes alongside
                        var flat = new Vector3(f.pos.x, 0, f.pos.z);
                        if (flat.sqrMagnitude > 0.0001f)
                            f.text.transform.localRotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
                    }
                    var p = f.pos + f.push;
                    p.y += Mathf.Sin(Time.time * 0.6f + f.phase) * 0.006f;
                    f.text.transform.localPosition = p;
                    f.text.alpha = Mathf.Min(1f, f.baseAlpha * (1f + 0.7f * f.lit)) * a * _flowFade;
                }
                yield return null;
            }
        }

        readonly Vector3[] _tipPos = new Vector3[2], _tipVel = new Vector3[2];
        float _nextBrushTick;

        /// <summary>
        /// A fingertip in a passing line carries it along a little and lights it; let go and it drifts back.
        /// It cannot be taken out of the stream — there is always more text than a hand can hold.
        /// </summary>
        void Brush(Frag f, int tips, float dt)
        {
            bool touched = false;
            if (f.pos.z < 0.9f)   // only lines an arm can reach
                for (int t = 0; t < tips; t++)
                {
                    var l = f.text.transform.InverseTransformPoint(_tipPos[t]);
                    if (Mathf.Abs(l.x) > f.half + 0.02f || Mathf.Abs(l.y) > 0.03f || Mathf.Abs(l.z) > 0.05f) continue;
                    touched = true;
                    f.pushVel = Vector3.Lerp(f.pushVel, Vector3.ClampMagnitude(_tipVel[t], 0.8f) * 0.7f, 0.3f);
                    if (f.lit < 0.2f && Time.time > _nextBrushTick)
                    {
                        _nextBrushTick = Time.time + 0.15f;
                        L.Sfx("tick", 0.8f + 0.3f * Mathf.Abs(Mathf.Sin(f.phase)), 0.14f);
                    }
                }
            f.lit = Mathf.MoveTowards(f.lit, touched ? 1f : 0f, dt * (touched ? 8f : 1.5f));
            if (!touched) f.pushVel += (-22f * f.push - 5f * f.pushVel) * dt;
            f.push = Vector3.ClampMagnitude(f.push + f.pushVel * dt, 0.09f);
        }

        void SpawnSide(string s, float z)
        {
            float side = Random.value < 0.5f ? -1f : 1f;
            float x = Random.Range(0.5f, 1.25f);
            int lane = x < NearLaneX ? 0 : x < MidLaneX ? 1 : 2;
            var f = new Frag
            {
                pos = new Vector3(side * x, Random.Range(-0.45f, 0.55f), z),
                // the near lane drifts a little faster than the far one, like a current
                vel = new Vector3(0, 0, -(lane == 0 ? 0.31f : lane == 1 ? 0.26f : 0.22f) * Random.Range(0.92f, 1.08f)),
                baseAlpha = lane == 0 ? 0.6f : lane == 1 ? 0.62f : 0.7f,
                phase = Random.value * 6.28f,
            };
            f.text = Art.Label(s, Root, f.pos, Art.ReadBody, lane == 0 ? Art.Paper : lane == 1 ? Art.Mist : Art.Dim);
            f.text.alpha = 0;
            f.half = f.text.GetPreferredValues().x * 0.5f;
            _frags.Add(f);
        }

        void SpawnNear(string s, float y)
        {
            var f = new Frag
            {
                near = true,
                pos = new Vector3(0.62f, y, L.reach + 0.08f),
                vel = new Vector3(-0.07f, 0, 0),
                baseAlpha = 0.6f,
                phase = Random.value * 6.28f,
            };
            f.text = Art.Label(s, Root, f.pos, Art.ReadSmall, Art.Mist);
            f.text.alpha = 0;
            f.half = f.text.GetPreferredValues().x * 0.5f;
            _frags.Add(f);
        }

        void Kill(int i)
        {
            if (_frags[i].text != null) Destroy(_frags[i].text.gameObject);
            _frags.RemoveAt(i);
        }

        // ---------------- the chosen line ----------------

        IEnumerator TargetArrive()
        {
            _spawnNear = false;
            var go = new GameObject("Sentence");
            _target = go.transform;
            _target.SetParent(Root, false);
            _rest = new Vector3(0, -0.1f, L.reach);
            var start = new Vector3(0.62f, -0.1f, L.reach + 0.04f);
            _target.localPosition = start;

            // A slate card with a hairline border; the border (and later a rule under the text) is the only
            // amber in the scene. The card has no emission, so the hover response is driven in TargetLoop.
            _targetText = Art.Label(TargetLine, _target, new Vector3(0, 0, -0.002f), 0.26f, Art.Paper);
            _targetText.ForceMeshUpdate();
            _plateW = _targetText.preferredWidth + 0.04f;
            float plateH = _targetText.preferredHeight + 0.025f;
            _plate = Art.Plate(_target, Vector3.zero, _plateW, plateH, plateH * 0.22f, Art.A(Art.Slate, 0.94f), Art.Line);
            _rule = Art.Rule(_target, new Vector3(0, -plateH * 0.5f + 0.0065f, -0.0012f), 1f, 0.0012f, Art.Lit(Art.Amber));
            SetRule(0f);
            SetFocus(0.3f);
            _plate.Alpha(0f);
            _targetText.alpha = 0;
            // a small lip standing proud of the card's lower edge, on the reader's side: something to take hold
            // of, and it points the way the line wants to go — towards you
            _pullSize = Vector3.one;
            _pull = Art.Slab(_target, new Vector3(0, -plateH * 0.5f - 0.001f, -0.008f), 0.05f, 0.007f, 0.014f, Art.SlateHi, 0.003f).transform;
            _pull.localScale = Vector3.zero;

            yield return Tween(4.5f, t =>
            {
                float k = 1f - Mathf.Pow(1f - t, 3f);
                _target.localPosition = Vector3.Lerp(start, _rest, k);
                float a = Mathf.Clamp01(t * 2f);
                _targetText.alpha = a;
                _plate.Alpha(a);
            });

            StartCoroutine(Tween(0.4f, k => { if (_pull != null && !_taken) _pull.localScale = _pullSize * Art.EaseOut(k); }));
            _grab = go.AddComponent<Grabbable>();
            _grab.grabRadius = 0.13f;   // the whole line is the handle, not just its centre
            _grab.onGrab = g => L.Sfx("pop");
            _grab.onRelease = g => { if (!_pulled) StartCoroutine(ReturnToRest()); };
            _readyAt = Time.time - 2.4f;   // the first probe comes soon after the line has settled
            _ready = true;
        }

        IEnumerator TargetLoop()
        {
            while (!_ready) yield return null;
            while (!_pulled && !_taken)
            {
                if (_grab != null && _grab.Held)
                {
                    // pulled toward the reader by ~11 cm: it has left the stream
                    var local = Root.InverseTransformPoint(_target.position);
                    if (local.z < L.reach - 0.11f) _pulled = true;
                    _hover = 1f;
                    SetFocus(1f);
                }
                else
                {
                    // Waiting, it shows what it wants without a word: every few seconds the line eases out of the
                    // stream towards the reader and settles back (further, the longer the wait); and it comes to
                    // meet a hand that approaches.
                    float cycle = Mathf.Repeat(Time.time - _readyAt, 3.6f);
                    float probe = cycle < 1.3f ? Mathf.Pow(Mathf.Sin(cycle / 1.3f * Mathf.PI), 2f) : 0f;
                    var want = new Vector3(0, 0, -0.018f * (1f + L.Urge) * probe);
                    float d = Reach.Nearest(Root.TransformPoint(_rest), out _, out var tip);
                    float near = Mathf.Clamp01(1f - (d - 0.06f) / 0.2f);
                    if (near > 0) want += Vector3.ClampMagnitude(Root.InverseTransformPoint(tip) - _rest, 0.022f) * near;
                    _lean = Vector3.Lerp(_lean, want, 1f - Mathf.Exp(-Time.deltaTime * 7f));
                    if (!_returning) _target.localPosition = _rest + _lean;
                    // the border breathes towards amber; a hand coming near brings it fully on
                    _hover = Mathf.MoveTowards(_hover, HandNear() ? 1f : 0f, Time.deltaTime * 6f);
                    SetFocus(Mathf.Max(_hover, Mathf.Max(near * 0.8f, 0.3f + 0.4f * Art.Breath())));
                }
                yield return null;
            }
        }

        IEnumerator ReturnToRest()
        {
            _returning = true;
            var from = _target.localPosition;
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.5f)
            {
                if (_pulled || (_grab != null && _grab.Held)) { _returning = false; yield break; }
                _target.localPosition = Vector3.Lerp(from, _rest, WorldKit.EaseInOut(t));
                yield return null;
            }
            _returning = false;
        }

        // ---------------- helpers ----------------

        static IEnumerator Tween(float dur, System.Action<float> step)
        {
            for (float t = 0; t < 1f; t += Time.deltaTime / dur) { step(t); yield return null; }
            step(1f);
        }

        float _focus;

        /// <summary>0 = a plain line-grey border, 1 = a border of amber light (thin, so it may glow).</summary>
        void SetFocus(float f)
        {
            _focus = Mathf.Clamp01(f);
            if (_plate == null) return;
            _plate.Border(Color.Lerp(Art.Line, Art.Lit(Art.Amber), _focus), Mathf.Lerp(0.0009f, 0.0013f, _focus));
        }

        /// <summary>The rule of light under the chosen line: grows from its centre to 30 % of the card's width.</summary>
        void SetRule(float k)
        {
            if (_rule == null) return;
            _rule.enabled = k > 0.01f;
            var s = _rule.transform.localScale;
            s.x = _plateW * 0.3f * k;
            _rule.transform.localScale = s;
        }

        bool HandNear()
        {
            if (Hands.I == null || _grab == null) return false;
            foreach (var h in Hands.I.Both)
                if (h.tracked && Vector3.Distance(h.pinchPoint, _target.position) < _grab.grabRadius * 1.6f) return true;
            return false;
        }
    }
}
