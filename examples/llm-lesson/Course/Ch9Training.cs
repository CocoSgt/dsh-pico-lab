using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PicoWorld
{
    /// <summary>
    /// Chapter 9 — training. A line of poetry with its last token hidden; the model guesses wrong and the
    /// miss is the loss. Then the loss becomes a small contour map within reach: the player pushes the one
    /// amber ball downhill with a fingertip or an open palm until it settles in the deepest valley, and the
    /// model's guess turns from 星 to 光 as the loss drops.
    ///
    /// The ball answers every way a hand can meet it: a fingertip flicks it, an open palm shoves it, a pinch
    /// (or a closed hand) lifts it off the surface and carries it, and letting go throws it — it drops, bounces
    /// two or three times and rolls into whichever valley is nearest. There are three: the deep one and two
    /// shallow ones, where the loss stops at a value that is not low enough (a local minimum) until the ball
    /// is helped out again. A fingertip moving over the grid reads off the loss at that spot.
    /// </summary>
    public class Ch9Training : Chapter
    {
        public override string Title => "训练";

        // landscape (local metres): width along x, depth along z, height amplitude
        const float W = 0.40f, D = 0.28f, Amp = 0.07f, BallR = 0.018f;
        const float Gravity = 1.0f, Friction = 2.0f;
        const float AirGravity = 5f;       // falling is slowed down so a drop of a few centimetres can be watched
        const float Bounce = 0.45f;        // speed kept at each bounce: two or three and it lies still
        const float GrabRadius = 0.05f;
        const float DoneLoss = 0.30f;

        const float BallVis = 0.028f;      // drawn diameter of the ball (the touch radius stays BallR)
        const int Bands = 5;               // height bands of the contour grid: jade (low) → line grey → vermilion (high)
        const float LossHi = 2.30f;

        // sentence
        Transform _sent;
        readonly List<Tile> _blocks = new();
        Tile _slot, _guess;
        bool _slotWaiting = true;
        TextMeshPro _guessPrefix, _probTop;
        Chip _lossTop;
        string _guessChar = "星";
        float _nextGuessChange;

        // landscape + ball
        Transform _land;
        float _hMin, _hStart;
        Vector2 _valley;
        Transform _ball, _ballVis;
        Material _ballMat;
        Vector2 _pos, _vel;
        LineRenderer _trail;
        readonly List<Vector3> _trailPts = new();
        Chip _lossLive;
        TextMeshPro _probLive;
        bool _physics, _reached;
        float _physStart, _nextTick;
        float _loss = 2.30f;
        readonly Vector3[] _prevTip = new Vector3[2];
        readonly bool[] _hadTip = new bool[2];

        // lifting and throwing
        Hands.Hand _holder;
        Vector3 _holdVel;
        float _air, _vy;                   // height above its resting place on the surface, and vertical speed
        // the ball's own body language (drawn ball only; the physics is untouched)
        Vector3 _visLean, _visBeckon;
        float _beckonNext, _beckonT = -1f, _near;
        Vector2 _beckonDir;
        LineRenderer _slope;
        float _slopeA;
        // reading the loss anywhere on the map
        LineRenderer _probeX, _probeZ;
        Material _probeMat;
        Chip _probe;
        float _probeA;
        string _probeText = "";
        TextMeshPro _localNote;
        float _localA;

        public override IEnumerator Play()
        {
            BuildSentence();
            StartCoroutine(SentenceAppear());
            yield return L.Say("c9_a", "那这些参数，最初是怎么调出来的？");

            var reveal = StartCoroutine(GuessAndReveal());
            yield return L.Say("c9_b", "训练时，模型读一句话，遮住下一个词元让它猜。猜错多少，就是损失。");
            yield return reveal;

            // the landscape lies low and wide, right where the subtitle card normally hangs — and its valley
            // is what you have to reach. From here on the card sits above the terrain instead.
            L.SubtitleDrop = 0.17f;
            StartCoroutine(MoveSentenceUp());
            BuildLandscape();
            var rise = StartCoroutine(RiseLandscape());
            yield return L.Say("c9_c", "损失像一片起伏的地形。模型要做的，是一步步往低处走。");
            yield return rise;

            _physics = true;
            _physStart = Time.time;
            // the wordless hint: an open hand behind the ball, pushing it the way the ground falls
            var cue = Cue.Push(
                () => _land.TransformPoint(BallLocal() - Flat3(Downhill()) * 0.05f + Vector3.up * 0.01f),
                () => _land.TransformPoint(BallLocal() + Flat3(Downhill()) * 0.03f + Vector3.up * 0.01f));
            yield return L.WaitFor(() => _reached, "c9_hint", "小球想往低处去，可以帮它一把。", 25f, cue);
            L.Sfx("done");
            Burst.Spawn(_ball.position, Art.Jade, 50);
            Art.Paint(_ballMat, Art.Amber);

            var arrows = StartCoroutine(ArrowField());
            yield return L.Say("c9_d", "每一步，几千亿个参数都朝着让误差变小的方向挪一点点。这叫梯度下降。");
            yield return arrows;

            var count = StartCoroutine(StepCounter());
            yield return L.Say("c9_e", "把这一步重复几十万次，读完几万亿个词元，它就学会了语言。");
            yield return count;
            yield return new WaitForSeconds(0.8f);
        }

        // ------------------------------------------------------------------ sentence

        void BuildSentence()
        {
            _sent = new GameObject("Sentence").transform;
            _sent.SetParent(Root, false);
            _sent.localPosition = new Vector3(-0.06f, 0.03f, 0.6f);

            const float w = 0.055f, step = 0.067f;
            string chars = "窗前明月";
            for (int i = 0; i < 4; i++)
                _blocks.Add(Block(_sent, chars[i].ToString(), new Vector3((i - 2) * step, 0, 0), w));

            // the hidden next token: a plain slate tile with a question mark; its amber rule breathes
            _slot = Block(_sent, "？", new Vector3(2 * step, 0, 0), w);
            _slot.label.color = Art.Mist;
            _slot.Rule(Art.Amber, 0.3f);
            _blocks.Add(_slot);

            // the model's guess sits under the slot (azure rule: the model's own output)
            _guess = Block(_sent, "星", new Vector3(2 * step, -0.08f, 0), 0.05f);
            _guess.Rule(Art.Azure, 0.6f);
            _guessPrefix = Art.Label("猜：", _sent, new Vector3(2 * step - 0.065f, -0.08f, 0), 0.22f, Art.Mist);
            _guessPrefix.alpha = 0;

            // the loss: this chapter's main read-out, on its own plate
            _lossTop = Art.Chip("损失 0.00", _sent, new Vector3(2 * step + 0.126f, 0.012f, 0), 0.30f, Art.Jade);
            _probTop = Art.Label("", _sent, new Vector3(2 * step + 0.126f, -0.03f, 0), 0.15f, Art.Mist);
            _lossTop.SetAlpha(0);
            _probTop.alpha = 0;
        }

        static Tile Block(Transform parent, string ch, Vector3 pos, float w)
        {
            var t = Art.Tile(parent, ch, pos, w, 0.06f, 0.02f, 0.36f);
            t.label.rectTransform.sizeDelta = new Vector2(0.1f, 0.1f);
            t.gameObject.SetActive(false);
            return t;
        }

        IEnumerator SentenceAppear()
        {
            // one after another: fade in while settling 1.2 cm into place
            foreach (var b in _blocks)
            {
                if (b == _guess) continue;
                b.gameObject.SetActive(true);
                StartCoroutine(Art.Arrive(b.transform, 0.45f));
                yield return new WaitForSeconds(0.1f);
            }
        }

        IEnumerator GuessAndReveal()
        {
            // the slot keeps breathing while the model "thinks" (driven in Update)
            yield return new WaitForSeconds(1.4f);

            // a guess appears
            L.Sfx("pop");
            StartCoroutine(Lesson.FadeText(_guessPrefix, 0, 1f, 0.4f));
            _guess.gameObject.SetActive(true);
            yield return Art.Arrive(_guess.transform, 0.45f);
            yield return new WaitForSeconds(1.4f);

            // the real next token is revealed: the answer is jade
            L.Sfx("snap");
            _slotWaiting = false;
            _slot.SetText("光");
            _slot.label.color = Art.Paper;
            _slot.Rule(Art.Jade, 1f);
            Burst.Spawn(_slot.transform.position, Art.Jade, 40);
            yield return new WaitForSeconds(0.7f);

            // the guess was wrong: its rule turns vermilion and the tile gives way once
            L.Sfx("error");
            SetGuess("星", Art.Vermilion);
            yield return Shake(_guess.transform, 0.4f);

            // loss readout counts up
            StartCoroutine(FadeChip(_lossTop, 0, 1, 0.4f));
            StartCoroutine(Lesson.FadeText(_probTop, 0, 1f, 0.4f));
            for (float t = 0; t < 1; t += Time.deltaTime / 1.2f)
            {
                SetLossTexts(Mathf.Lerp(0f, 2.30f, WorldKit.EaseInOut(t)), _lossTop, _probTop);
                yield return null;
            }
            SetLossTexts(2.30f, _lossTop, _probTop);
            _lossTop.Refit();
            yield return new WaitForSeconds(0.6f);
        }

        /// <summary>Only the thin rule under the character carries right / wrong; the tile itself stays slate.</summary>
        void SetGuess(string ch, Color c)
        {
            _guessChar = ch;
            _guess.SetText(ch);
            _guess.Rule(c, 1f);
        }

        /// <summary>Vermilion at the starting loss, jade once the ball is home.</summary>
        static Color LossColor(float loss)
            => Art.Ink(Color.Lerp(Art.Vermilion, Art.Jade, Mathf.InverseLerp(LossHi, DoneLoss, loss)));

        static void SetLossTexts(float loss, Chip lossChip, TextMeshPro probText)
        {
            if (lossChip != null)
            {
                var t = lossChip.text;
                float a = t.alpha;
                t.text = $"损失 {loss:0.00}";
                t.color = LossColor(loss);
                t.alpha = a;
            }
            if (probText != null) probText.text = $"模型给“光”的概率 {Mathf.Exp(-loss) * 100f:0}%";
        }

        static IEnumerator FadeChip(Chip c, float a, float b, float dur)
        {
            yield return Art.Tween(dur, k => { if (c != null) c.SetAlpha(Mathf.Lerp(a, b, k)); });
        }

        IEnumerator MoveSentenceUp()
        {
            var p0 = _sent.localPosition;
            var p1 = new Vector3(-0.06f, 0.2f, 0.74f);
            // the small probability line would drop under the legible size up there; the live one takes over
            StartCoroutine(Lesson.FadeText(_probTop, _probTop.alpha, 0f, 0.4f));
            for (float t = 0; t < 1; t += Time.deltaTime / 1.4f)
            {
                float e = WorldKit.EaseInOut(t);
                _sent.localPosition = Vector3.Lerp(p0, p1, e);
                _sent.localScale = Vector3.one * Mathf.Lerp(1f, 0.8f, e);
                yield return null;
            }
            _sent.localPosition = p1;
            _sent.localScale = Vector3.one * 0.8f;
        }

        // ------------------------------------------------------------------ landscape

        /// <summary>
        /// Normalised height on u,v in [-1,1]: one deep valley, two shallow ones (local minima — the ball can
        /// come to rest there with the loss still high), one hill near the player.
        /// </summary>
        static float F(float u, float v)
        {
            return 0.5f
                   - 0.60f * G(u - 0.45f, v - 0.20f, 0.30f)   // global valley
                   - 0.26f * G(u + 0.20f, v + 0.25f, 0.16f)   // shallow valley on the way: a low lip towards the deep one
                   - 0.24f * G(u - 0.55f, v + 0.60f, 0.15f)   // shallow valley, near-right: a place to drop the ball into
                   + 0.30f * G(u + 0.70f, v + 0.60f, 0.30f)   // starting hill, near-left
                   + 0.05f * Mathf.Sin(3.1f * u + 0.5f) * Mathf.Cos(2.7f * v)
                   + 0.18f * (u * u + v * v);
        }

        static float G(float dx, float dy, float s) => Mathf.Exp(-(dx * dx + dy * dy) / (2f * s * s));

        static float H(float x, float z) => Amp * F(x / (W * 0.5f), z / (D * 0.5f));
        static float H(Vector2 p) => H(p.x, p.y);

        static Vector2 Grad(Vector2 p)
        {
            const float e = 0.002f;
            return new Vector2((H(p.x + e, p.y) - H(p.x - e, p.y)) / (2 * e),
                               (H(p.x, p.y + e) - H(p.x, p.y - e)) / (2 * e));
        }

        void BuildLandscape()
        {
            _land = new GameObject("LossLandscape").transform;
            _land.SetParent(Root, false);
            _land.localPosition = new Vector3(0f, -0.2f, 0.34f);
            _land.localRotation = Quaternion.Euler(-12f, 0, 0);   // far edge tipped up so the surface faces the eye
            _land.localScale = new Vector3(1, 0.02f, 1);

            // find the lowest point and the starting hilltop
            float mx = W * 0.5f - BallR, mz = D * 0.5f - BallR;
            _hMin = float.MaxValue;
            _hStart = float.MinValue;
            var start = Vector2.zero;
            for (int i = 0; i <= 80; i++)
            for (int j = 0; j <= 80; j++)
            {
                var p = new Vector2(Mathf.Lerp(-mx, mx, i / 80f), Mathf.Lerp(-mz, mz, j / 80f));
                float h = H(p);
                if (h < _hMin) { _hMin = h; _valley = p; }
                if (p.x < -0.04f && p.y < -0.03f && h > _hStart) { _hStart = h; start = p; }
            }
            _pos = start;
            _vel = Vector2.zero;

            // grid
            const int nx = 33, nz = 24;
            var verts = new Vector3[nx * nz];
            for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                float x = Mathf.Lerp(-W * 0.5f, W * 0.5f, i / (float)(nx - 1));
                float z = Mathf.Lerp(-D * 0.5f, D * 0.5f, j / (float)(nz - 1));
                verts[j * nx + i] = new Vector3(x, H(x, z), z);
            }

            // contour grid: each segment goes into a height band, low = jade, middle = line grey, high = vermilion
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var v in verts) { lo = Mathf.Min(lo, v.y); hi = Mathf.Max(hi, v.y); }
            float range = Mathf.Max(1e-5f, hi - lo);
            var lines = new List<int>[Bands];
            for (int b = 0; b < Bands; b++) lines[b] = new List<int>();
            var tris = new List<int>();
            for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                int k = j * nx + i;
                if (i < nx - 1)
                {
                    float m = ((verts[k].y + verts[k + 1].y) * 0.5f - lo) / range;
                    var l = lines[Mathf.Clamp((int)(m * Bands), 0, Bands - 1)];
                    l.Add(k); l.Add(k + 1);
                }
                if (j < nz - 1)
                {
                    float m = ((verts[k].y + verts[k + nx].y) * 0.5f - lo) / range;
                    var l = lines[Mathf.Clamp((int)(m * Bands), 0, Bands - 1)];
                    l.Add(k); l.Add(k + nx);
                }
                if (i < nx - 1 && j < nz - 1)
                {
                    tris.Add(k); tris.Add(k + nx); tris.Add(k + 1);
                    tris.Add(k + 1); tris.Add(k + nx); tris.Add(k + nx + 1);
                }
            }

            var wire = new Mesh { name = "LossWire" };
            wire.vertices = verts;
            wire.subMeshCount = Bands;
            var wireMats = new Material[Bands];
            for (int b = 0; b < Bands; b++)
            {
                wire.SetIndices(lines[b].ToArray(), MeshTopology.Lines, b);
                float u = b / (Bands - 1f);
                var accent = u < 0.5f ? Color.Lerp(Art.Jade, Art.Line, u * 2f) : Color.Lerp(Art.Line, Art.Vermilion, u * 2f - 1f);
                wireMats[b] = Art.Flat(Color.Lerp(Art.Line, accent, 0.75f));
            }
            wire.RecalculateBounds();
            MeshObject("Wire", wire, wireMats);

            // no visible face: a sheet in near-background ink just under the grid, only to hide the lines
            // on the far side of a hill
            var under = new Vector3[verts.Length];
            for (int k = 0; k < verts.Length; k++) under[k] = verts[k] - new Vector3(0, 0.0012f, 0);
            var fill = new Mesh { name = "LossFill" };
            fill.vertices = under;
            fill.triangles = tris.ToArray();
            fill.RecalculateNormals();
            fill.RecalculateBounds();
            MeshObject("Fill", fill, Art.Flat(Color.Lerp(Art.Void, Art.Slate, 0.2f)));

            // ball: the one amber thing in the scene. The holder sits at the physical centre (radius BallR);
            // the drawn ball is smaller and rests on the surface.
            _ball = new GameObject("Ball").transform;
            _ball.SetParent(_land, false);
            _ball.localPosition = BallLocal();
            _ball.localScale = Vector3.zero;
            _ballMat = Art.Solid(Art.Amber);
            _ballVis = Art.Prim(PrimitiveType.Sphere, _ball, BallVisRest, Vector3.one * BallVis, _ballMat).transform;

            // trail
            var trailGo = new GameObject("Trail");
            trailGo.transform.SetParent(_land, false);
            _trail = trailGo.AddComponent<LineRenderer>();
            _trail.useWorldSpace = false;
            _trail.sharedMaterial = Art.Flat(Art.Tinted(Art.Amber));   // the path your hand made: amber as pigment, no glow
            _trail.widthMultiplier = 0.002f;
            _trail.numCapVertices = 2;
            _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _trail.receiveShadows = false;
            _trail.positionCount = 0;

            // the way down from where the ball stands: a faint tapering line under it (the ball's own colour,
            // as a trace of light) that comes up as a hand comes near
            _slope = Art.Stroke(_land, 0.0034f, Color.clear, true);
            _slope.widthCurve = new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0.15f));
            _slope.positionCount = 5;

            // reading the map with a fingertip: two short lines of the grid light up and a small number shows
            _probeMat = Art.Flat(Art.Mist);
            _probeX = Art.Stroke(_land, 0.0014f, Art.Mist);
            _probeZ = Art.Stroke(_land, 0.0014f, Art.Mist);
            _probeX.sharedMaterial = _probeZ.sharedMaterial = _probeMat;
            _probeX.positionCount = _probeZ.positionCount = 7;
            _probeX.enabled = _probeZ.enabled = false;
            _probe = Art.Chip("0.00", Root, Vector3.zero, Art.ReachBody, Art.Mist);
            _probe.SetAlpha(0);

            // live readout just above the far edge
            _localNote = Art.Label("局部最低点", Root, new Vector3(0.14f, -0.018f, 0.52f), 0.17f, Art.Mist);
            _localNote.alpha = 0;
            _lossLive = Art.Chip("损失 2.30", Root, new Vector3(0, -0.018f, 0.52f), 0.30f, Art.Vermilion);
            _probLive = Art.Label("", Root, new Vector3(0, -0.062f, 0.52f), 0.15f, Art.Mist);
            _lossLive.SetAlpha(0);
            _probLive.alpha = 0;
        }

        static Vector3 BallVisRest => new Vector3(0, -(BallR - BallVis * 0.5f), 0);

        void MeshObject(string name, Mesh mesh, params Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_land, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            Art.NoShadows(r);
        }

        Vector3 BallLocal() => new Vector3(_pos.x, H(_pos) + BallR + _air, _pos.y);

        bool OnGround => _holder == null && _air <= 0f && _vy == 0f;

        static Vector3 Flat3(Vector2 v) => new Vector3(v.x, 0, v.y);

        /// <summary>Unit direction the ground falls away in under the ball (towards the deep valley where it is level).</summary>
        Vector2 Downhill()
        {
            var g = Grad(_pos);
            if (g.magnitude > 0.02f) return -g.normalized;
            var to = _valley - _pos;
            return to.sqrMagnitude > 1e-6f ? to.normalized : Vector2.right;
        }

        float LossAt(Vector2 p)
        {
            float span = Mathf.Max(1e-5f, _hStart - _hMin);
            return Mathf.Clamp(0.1f + 2.2f * (H(p) - _hMin) / span, 0.1f, 3f);
        }

        /// <summary>Level ground with higher ground all around: the bottom of a valley (not a hilltop).</summary>
        bool AtMinimum()
        {
            float h = H(_pos);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                if (H(_pos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.014f) < h - 1e-5f) return false;
            }
            return true;
        }

        IEnumerator RiseLandscape()
        {
            for (float t = 0; t < 1; t += Time.deltaTime / 1.6f)
            {
                _land.localScale = new Vector3(1, Mathf.Lerp(0.02f, 1f, WorldKit.EaseInOut(t)), 1);
                yield return null;
            }
            _land.localScale = Vector3.one;

            L.Sfx("pop");
            for (float t = 0; t < 1; t += Time.deltaTime / 0.5f)
            {
                _ball.localScale = Vector3.one * Art.EaseOut(t);
                yield return null;
            }
            _ball.localScale = Vector3.one;
            UpdateLoss();
            StartCoroutine(FadeChip(_lossLive, 0, 1, 0.5f));
            StartCoroutine(Lesson.FadeText(_probLive, 0, 1f, 0.5f));
        }

        void Update()
        {
            // the hidden slot waits with a slow amber breath on its rule
            if (_slotWaiting && _slot != null) _slot.Rule(Art.Amber, 0.3f + 0.7f * Art.Breath());

            if (!_physics || _land == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.033f);

            HoldByHands(dt);
            if (_holder == null)
            {
                if (OnGround) PushByHands();
                Step(dt);
            }

            _ball.localPosition = BallLocal();
            if (OnGround)
            {
                AddTrailPoint(_ball.localPosition - new Vector3(0, BallR - 0.002f, 0));
                // in the air the read-out keeps its last value: the loss belongs to a place on the map
                UpdateLoss();
                if (!_reached && _loss < DoneLoss) _reached = true;
            }
            BodyLanguage(dt);
            Probe(dt);
        }

        /// <summary>Slide on the surface, or — after a throw or a drop — fall, bounce a few times and settle.</summary>
        void Step(float dt)
        {
            float mx = W * 0.5f - BallR, mz = D * 0.5f - BallR;
            for (int s = 0; s < 2; s++)
            {
                float h = dt * 0.5f;
                if (_air > 0f || _vy != 0f)
                {
                    _vy -= AirGravity * h;
                    _air += _vy * h;
                    _pos += _vel * h;
                    if (_air <= 0f)
                    {
                        _air = 0f;
                        if (_vy < -0.2f)
                        {
                            L.Sfx("pop", 0.7f, Mathf.Clamp01(-_vy) * 0.5f);
                            _vy = -_vy * Bounce;
                            _vel *= 0.75f;
                            _air = 0.0001f;
                        }
                        else _vy = 0f;
                    }
                }
                else
                {
                    var g = Grad(_pos);
                    if (_vel.magnitude < 0.012f && g.magnitude < 0.06f) _vel = Vector2.zero;   // rests on flat ground
                    else _vel -= g * (Gravity * h);

                    // if the player has been stuck for long, a faint pull toward the valley
                    if (!_reached && Time.time - _physStart > 45f && _vel.magnitude < 0.04f)
                        _vel += (_valley - _pos).normalized * (0.3f * h);

                    _vel *= Mathf.Exp(-Friction * h);
                    _pos += _vel * h;
                }

                // the edge of the map turns it back: it can never be lost
                if (Mathf.Abs(_pos.x) > mx) { _pos.x = Mathf.Sign(_pos.x) * mx; _vel.x *= -0.3f; }
                if (Mathf.Abs(_pos.y) > mz) { _pos.y = Mathf.Sign(_pos.y) * mz; _vel.y *= -0.3f; }
            }
        }

        /// <summary>
        /// A pinch (or a closed hand) on the ball lifts it off the map; it follows the hand, never below the
        /// surface and never past the edge. Letting go gives it the hand's velocity.
        /// </summary>
        void HoldByHands(float dt)
        {
            var hs = Hands.I;
            if (hs == null) return;
            float mx = W * 0.5f - BallR, mz = D * 0.5f - BallR;
            if (_holder != null)
            {
                if (!_holder.tracked || !(_holder.pinching || _holder.grip))
                {
                    _holder.Buzz(0.2f, 0.02f);
                    _holder = null;
                    _vel = Vector2.ClampMagnitude(new Vector2(_holdVel.x, _holdVel.z), 0.9f);
                    _vy = Mathf.Clamp(_holdVel.y, -1.5f, 1.5f);
                    if (_air < 0.003f && _vy <= 0.05f) { _air = 0f; _vy = 0f; }   // put down, not dropped
                    else if (_vy == 0f) _vy = -0.001f;
                    return;
                }
                var p = _land.InverseTransformPoint(_holder.pinchPoint);
                var want = new Vector2(Mathf.Clamp(p.x, -mx, mx), Mathf.Clamp(p.z, -mz, mz));
                float k = 1f - Mathf.Exp(-dt * 25f);
                _pos = Vector2.Lerp(_pos, want, k);
                _air = Mathf.Lerp(_air, Mathf.Max(0f, p.y - (H(_pos) + BallR)), k);
                _vel = Vector2.zero;
                _vy = 0f;
                var v = Vector3.ClampMagnitude(_land.InverseTransformVector(_holder.velocity), 2f);
                _holdVel = Vector3.Lerp(_holdVel, v, 1f - Mathf.Exp(-dt * 18f));
                return;
            }
            foreach (var h in hs.Both)
            {
                if (!h.tracked || !(h.pinchStarted || h.grip)) continue;
                if (Vector3.Distance(h.pinchPoint, _ball.position) > GrabRadius) continue;
                _holder = h;
                _holdVel = Vector3.zero;
                _trailPts.Clear();
                _trail.positionCount = 0;
                h.Buzz(0.4f, 0.04f);
                L.Sfx("pop", 1.1f, 0.4f);
                break;
            }
        }

        /// <summary>
        /// What the ball does on its own (the drawn ball only): now and then it leans the way the ground
        /// falls and is drawn back, as if it could not quite stand still; it leans a little towards a hand
        /// that comes near; and a faint line under it shows the way down, clearer when the hand is close.
        /// </summary>
        void BodyLanguage(float dt)
        {
            float d = Reach.Nearest(_ball.position, out _, out var point);
            float near = _holder != null ? 1f : Mathf.Clamp01(1f - (d - 0.03f) / 0.14f);
            _near = Mathf.Lerp(_near, near, 1f - Mathf.Exp(-dt * 9f));

            var lean = Vector3.zero;
            if (_holder == null && _near > 0.01f && !float.IsInfinity(d))
                lean = Vector3.ClampMagnitude(_ball.InverseTransformPoint(point), 0.006f) * _near;
            _visLean = Vector3.Lerp(_visLean, lean, 1f - Mathf.Exp(-dt * 7f));

            bool idle = !_reached && OnGround && _vel == Vector2.zero && _near < 0.05f;
            if (_beckonT < 0f)
            {
                if (!idle) _beckonNext = Time.time + 2.5f;
                else if (Time.time > _beckonNext) { _beckonT = 0f; _beckonDir = Downhill(); }
            }
            if (_beckonT >= 0f)
            {
                _beckonT += dt / 0.9f;
                // out quickly, back slowly — held on a string
                float u = Mathf.Clamp01(_beckonT);
                float e = u < 0.35f ? Art.EaseOut(u / 0.35f) : 1f - WorldKit.EaseInOut((u - 0.35f) / 0.65f);
                _visBeckon = Flat3(_beckonDir) * (0.008f * (1f + L.Urge) * e);
                if (_beckonT >= 1f || !idle) { _beckonT = -1f; _beckonNext = Time.time + 3.2f; _visBeckon = Vector3.zero; }
            }
            _ballVis.localPosition = BallVisRest + _visLean + _visBeckon;
            if (!_reached)
                Art.Paint(_ballMat, Color.Lerp(Art.Tinted(Art.Amber), Art.Amber, Mathf.Max(_near, 0.55f + 0.45f * Art.Breath())));

            // the way down
            var g = Grad(_pos);
            float want = !_reached && OnGround ? Mathf.Clamp01(g.magnitude / 0.12f + 0.25f) * (0.16f + 0.5f * _near) : 0f;
            _slopeA = Mathf.Lerp(_slopeA, want, 1f - Mathf.Exp(-dt * 5f));
            bool show = _slopeA > 0.01f;
            if (_slope.enabled != show) _slope.enabled = show;
            if (show)
            {
                var q = _pos;
                for (int i = 0; i < _slope.positionCount; i++)
                {
                    _slope.SetPosition(i, new Vector3(q.x, H(q) + 0.003f, q.y));
                    var gq = Grad(q);
                    q += (gq.magnitude > 0.02f ? -gq.normalized : Downhill()) * 0.011f;
                }
                var c = Art.Lit(Art.Amber);
                _slope.startColor = Art.A(c, _slopeA);
                _slope.endColor = Art.A(c, 0f);
            }

            // resting in a valley that is not the deep one
            bool local = OnGround && _vel == Vector2.zero && _loss >= DoneLoss && AtMinimum();
            _localA = Mathf.MoveTowards(_localA, local ? 1f : 0f, dt * 2f);
            _localNote.alpha = _localA * (_lossLive != null ? _lossLive.text.alpha : 1f);
        }

        /// <summary>A fingertip on the map (away from the ball) reads the loss there: every place has one.</summary>
        void Probe(float dt)
        {
            bool found = false;
            var at = Vector2.zero;
            var hs = Hands.I;
            if (hs != null)
                foreach (var h in hs.Both)
                {
                    if (!h.tracked || h == _holder || h.pinching) continue;
                    var t = _land.InverseTransformPoint(h.indexTip);
                    if (Mathf.Abs(t.x) > W * 0.5f || Mathf.Abs(t.z) > D * 0.5f) continue;
                    var p = new Vector2(t.x, t.z);
                    if (Mathf.Abs(t.y - H(p)) > 0.022f || Vector2.Distance(p, _pos) < 0.045f) continue;
                    found = true;
                    at = p;
                    break;
                }
            _probeA = Mathf.MoveTowards(_probeA, found ? 1f : 0f, dt * (found ? 6f : 3f));
            bool show = _probeA > 0.01f;
            if (_probeX.enabled != show) _probeX.enabled = _probeZ.enabled = show;
            _probe.SetAlpha(_probeA * 0.9f);
            if (!show) return;
            _probeMat.SetColor("_BaseColor", Color.Lerp(Color.Lerp(Art.Void, Art.Slate, 0.2f), Art.Mist, _probeA));
            if (!found) return;
            for (int i = 0; i < 7; i++)
            {
                float o = (i - 3) * 0.006f;
                var px = new Vector2(Mathf.Clamp(at.x + o, -W * 0.5f, W * 0.5f), at.y);
                var pz = new Vector2(at.x, Mathf.Clamp(at.y + o, -D * 0.5f, D * 0.5f));
                _probeX.SetPosition(i, new Vector3(px.x, H(px) + 0.0015f, px.y));
                _probeZ.SetPosition(i, new Vector3(pz.x, H(pz) + 0.0015f, pz.y));
            }
            string text = LossAt(at).ToString("0.00");
            if (text != _probeText) { _probeText = text; _probe.Set(text); _probe.SetAlpha(_probeA * 0.9f); }
            _probe.transform.localPosition = Root.InverseTransformPoint(_land.TransformPoint(new Vector3(at.x, H(at) + 0.03f, at.y)));
        }

        void PushByHands()
        {
            var hs = Hands.I;
            if (hs == null) return;
            int i = 0;
            foreach (var h in hs.Both)
            {
                int idx = i++;
                if (!h.tracked || h.pinching) { _hadTip[idx] = false; continue; }
                var tip = _land.InverseTransformPoint(h.indexTip);
                var tipVel = _hadTip[idx] && Time.deltaTime > 0 ? (tip - _prevTip[idx]) / Time.deltaTime : Vector3.zero;
                _prevTip[idx] = tip;
                _hadTip[idx] = true;
                // fingers closing for a pinch are about to pick the ball up, not push it away
                if (Vector3.Distance(h.indexTip, h.thumbTip) > 0.045f || h.isController) TryPush(tip, 0.012f, tipVel);
                if (h.open) TryPush(_land.InverseTransformPoint(h.palm), 0.035f, _land.InverseTransformVector(h.velocity));
            }
        }

        /// <summary>A finger or palm touching the ball shoves it along the surface in the push direction.</summary>
        void TryPush(Vector3 p, float r, Vector3 vel)
        {
            var c = BallLocal();
            var d = c - p;
            float reach = BallR + r;
            if (d.sqrMagnitude > reach * reach) return;

            var away = new Vector2(d.x, d.z);
            var hv = new Vector2(vel.x, vel.z);
            Vector2 dir;
            if (hv.magnitude > 0.04f)
                dir = hv.normalized * 0.7f + (away.sqrMagnitude > 1e-6f ? away.normalized * 0.3f : Vector2.zero);
            else if (away.sqrMagnitude > 1e-6f) dir = away;
            else return;
            if (dir.sqrMagnitude < 1e-6f) return;
            dir.Normalize();

            float speed = Mathf.Clamp(Vector2.Dot(hv, dir), 0.1f, 0.7f);   // a flick sends it further than a nudge
            float along = Vector2.Dot(_vel, dir);
            if (along < speed) _vel += dir * (speed - along);
            _pos += dir * Mathf.Min(reach - d.magnitude, 0.01f);

            if (Time.time > _nextTick)
            {
                _nextTick = Time.time + 0.25f;
                L.Sfx("pop", 0.8f, 0.3f);
            }
        }

        void AddTrailPoint(Vector3 p)
        {
            if (_trailPts.Count > 0 && Vector3.Distance(_trailPts[_trailPts.Count - 1], p) < 0.004f) return;
            _trailPts.Add(p);
            if (_trailPts.Count > 400) _trailPts.RemoveAt(0);
            _trail.positionCount = _trailPts.Count;
            _trail.SetPositions(_trailPts.ToArray());
        }

        void UpdateLoss()
        {
            _loss = LossAt(_pos);
            SetLossTexts(_loss, _lossLive, _probLive);
            SetLossTexts(_loss, _lossTop, _probTop);

            // as the loss falls, the model's guess for the hidden token changes
            string want = _loss > 1.2f ? "星" : _loss > 0.55f ? "霜" : "光";
            if (want != _guessChar && Time.time > _nextGuessChange)
            {
                _nextGuessChange = Time.time + 0.4f;
                SetGuess(want, want == "星" ? Art.Vermilion
                    : want == "霜" ? Color.Lerp(Art.Vermilion, Art.Jade, 0.5f) : Art.Jade);
                StartCoroutine(Bump(_guess.transform));
            }
        }

        // ------------------------------------------------------------------ gradient arrows

        IEnumerator ArrowField()
        {
            var arrows = new List<LineRenderer>();
            var shared = Art.Additive(Color.white);   // one material; each arrow fades through its vertex colour
            var phase = new List<float>();
            var start = new Vector2(-W * 0.5f, -D * 0.5f);
            for (int i = 0; i < 9; i++)
            for (int j = 0; j < 7; j++)
            {
                var p = new Vector2(Mathf.Lerp(-W * 0.5f + 0.025f, W * 0.5f - 0.025f, i / 8f),
                                    Mathf.Lerp(-D * 0.5f + 0.02f, D * 0.5f - 0.02f, j / 6f));
                var g = Grad(p);
                if (g.magnitude < 0.03f) continue;
                var q = p - g.normalized * 0.022f;
                var go = new GameObject("Arrow");
                go.transform.SetParent(_land, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.sharedMaterial = shared;
                lr.startColor = lr.endColor = Color.clear;
                lr.numCapVertices = 2;
                lr.widthCurve = new AnimationCurve(new Keyframe(0, 0.003f), new Keyframe(1, 0.0004f));
                lr.positionCount = 2;
                lr.SetPosition(0, new Vector3(p.x, H(p) + 0.004f, p.y));
                lr.SetPosition(1, new Vector3(q.x, H(q) + 0.004f, q.y));
                Art.NoShadows(lr);
                arrows.Add(lr);
                phase.Add(Vector2.Distance(p, start) / 0.5f);
            }

            L.Sfx("whoosh");
            // three waves of light sweep across the field, each arrow pointing downhill
            const float dur = 4.5f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float fadeOut = Mathf.Clamp01((dur - t) / 0.8f);
                for (int k = 0; k < arrows.Count; k++)
                {
                    float w = Mathf.Repeat(t * 0.7f - phase[k], 1f);
                    float flash = Mathf.Exp(-w * 7f);
                    float e = (0.22f + 0.78f * flash) * Mathf.Clamp01(t / 0.6f) * fadeOut;
                    arrows[k].startColor = arrows[k].endColor = Art.A(Art.Lit(Art.Azure), e);   // additive: alpha = strength
                }
                yield return null;
            }
            foreach (var a in arrows) if (a != null) Destroy(a.gameObject);
            Destroy(shared);
        }

        // ------------------------------------------------------------------ scale of training

        IEnumerator StepCounter()
        {
            var steps = Art.Label("", Root, new Vector3(0, 0.095f, 0.74f), Art.ReadBody, Art.Paper);
            var tokens = Art.Label("", Root, new Vector3(0, 0.058f, 0.74f), Art.ReadSmall, Art.Mist);
            steps.alpha = 0;
            tokens.alpha = 0;
            StartCoroutine(Lesson.FadeText(steps, 0, 1, 0.4f));
            StartCoroutine(Lesson.FadeText(tokens, 0, 1f, 0.4f));
            Vector3 nudge = Vector3.zero;

            const float dur = 5f;
            float tick = 0;
            for (float t = 0; t < 1; t += Time.deltaTime / dur)
            {
                double n = 1 + (300000 - 1) * Mathf.Pow(t, 3f);
                steps.text = $"训练第 {n:N0} 步";
                tokens.text = $"已读 {Zh(n * 1e7)} 个词元";
                tick += Time.deltaTime;
                if (tick > 0.12f)
                {
                    tick = 0;
                    // every step nudges the parameters a little: the ball gives a millimetre and settles
                    float a = Random.value * Mathf.PI * 2f;
                    nudge = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.0012f;
                }
                if (OnGround && _vel == Vector2.zero)   // (a ball being played with is left alone)
                    _ballVis.localPosition = BallVisRest + nudge * (1f - tick / 0.12f);
                yield return null;
            }
            steps.text = "训练第 300,000 步";
            tokens.text = $"已读 {Zh(3e12)} 个词元";
            L.Sfx("done", 0.8f, 0.6f);
            yield return new WaitForSeconds(1.2f);
        }

        static string Zh(double n)
        {
            if (n >= 1e12) return (n / 1e12).ToString("0.0") + " 万亿";
            if (n >= 1e8) return (n / 1e8).ToString("0.0") + " 亿";
            if (n >= 1e4) return (n / 1e4).ToString("0") + " 万";
            return n.ToString("0");
        }

        // ------------------------------------------------------------------ small helpers

        static IEnumerator Shake(Transform t, float dur)
        {
            var p0 = t.localPosition;
            for (float k = 0; k < 1; k += Time.deltaTime / dur)
            {
                t.localPosition = p0 + new Vector3(Mathf.Sin(k * Mathf.PI * 2f) * 0.004f * (1 - k), 0, 0);
                yield return null;
            }
            t.localPosition = p0;
        }

        static IEnumerator Bump(Transform t)
        {
            for (float k = 0; k < 1; k += Time.deltaTime / 0.35f)
            {
                t.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(k * Mathf.PI));
                yield return null;
            }
            t.localScale = Vector3.one;
        }
    }
}
