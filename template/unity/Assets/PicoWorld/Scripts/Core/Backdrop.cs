using System;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;

namespace PicoWorld
{
    /// <summary>
    /// The far layer of the background (ART.md §6). Two parts, both optional:
    ///  1. the look's own far layer (Course.Look → Look.far), one of the ready-made ones:
    ///     Sentences  three wide rings of very faint sentences turning slowly (Night: the corpus, far away);
    ///     Land       a tree line against the dusk (Nature; the ranges are in the sky);
    ///     Drawings   huge line drawings with dimension lines, and a polar grid far below (Blueprint);
    ///     Boards     a ring of blackboards with faint chalk words (Course.BackdropLines) and marks (Chalkboard);
    ///     Deep       dark rocks and weed far off, soft shafts of light from above (Ocean);
    ///     None       nothing;
    ///  2. then the course's own: if the course has a class <c>PicoWorld.Scenery</c> with
    ///     <c>public static void Build(Transform root)</c>, it is called with this layer's root (Vista.Root), and
    ///     its <c>public static void OnChapter(int index)</c>, if any, is called as each chapter starts (index in
    ///     Course.Order), so the background can follow the lesson.
    /// Nothing here is meant to be read, and nothing ever gets brighter than a third of a foreground label.
    /// The ready-made layers are built from the same Vista blocks a course uses for its own.
    /// </summary>
    public class Backdrop : MonoBehaviour
    {
        // Night: radius (m), lines, glyph size in degrees, resting alpha, turn in degrees per second
        static readonly (float radius, int count, float degrees, float alpha, float turn)[] Rings =
        {
            (6.0f, 9, 0.95f, 0.150f, 0.45f),
            (9.0f, 12, 0.78f, 0.105f, -0.30f),
            (13.0f, 15, 0.62f, 0.070f, 0.20f),
        };
        const float GlintGain = 2.4f, GlintTime = 5f;

        readonly List<TextMeshPro> _lines = new();
        readonly List<float> _rest = new();
        int _glint = -1;
        float _glintT, _nextGlint = 4f;
        MethodInfo _onChapter;

        void Start()
        {
            var head = WorldKit.Head;
            transform.position = head != null ? head.position : new Vector3(0, 1.6f, 0);
            Vista.Root = transform;
            Vista.Ground = -Mathf.Max(0.5f, transform.position.y);
            var look = Look.Current;
            switch (look.far)
            {
                case Far.Sentences: BuildSentences(); break;
                case Far.Land: BuildLand(look); break;
                case Far.Drawings: BuildDrawings(look); break;
                case Far.Boards: BuildBoards(look); break;
                case Far.Deep: BuildDeep(look); break;
            }
            BuildScenery();
        }

        // ---------------- the course's own scenery ----------------

        void BuildScenery()
        {
            var scenery = typeof(Backdrop).Assembly.GetType("PicoWorld.Scenery");
            if (scenery == null) return;
            const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            var build = scenery.GetMethod("Build", F, null, new[] { typeof(Transform) }, null);
            var root = new GameObject("Scenery").transform;
            root.SetParent(transform, false);
            if (build != null)
            {
                try { build.Invoke(null, new object[] { root }); }
                catch (Exception e) { Debug.LogException(e.InnerException ?? e); }
            }
            _onChapter = scenery.GetMethod("OnChapter", F, null, new[] { typeof(int) }, null);
            if (_onChapter != null) Lesson.ChapterStarted += OnChapter;
        }

        void OnChapter(int index, string type)
        {
            try { _onChapter.Invoke(null, new object[] { index }); }
            catch (Exception e) { Debug.LogException(e.InnerException ?? e); }
        }

        void OnDestroy() { Lesson.ChapterStarted -= OnChapter; }

        void Update()
        {
            // one line at a time comes up and sinks back: a slow swell, never a flash
            if (_lines.Count == 0) return;
            float dt = Time.deltaTime;
            if (_glint < 0)
            {
                _nextGlint -= dt;
                if (_nextGlint <= 0f) { _glint = UnityEngine.Random.Range(0, _lines.Count); _glintT = 0f; }
                return;
            }
            _glintT += dt / GlintTime;
            float k = Mathf.Sin(Mathf.Clamp01(_glintT) * Mathf.PI);
            _lines[_glint].alpha = _rest[_glint] * (1f + (GlintGain - 1f) * k * k);
            if (_glintT >= 1f)
            {
                _lines[_glint].alpha = _rest[_glint];
                _glint = -1;
                _nextGlint = UnityEngine.Random.Range(1.5f, 4f);
            }
        }

        Transform Child(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(transform, false);
            return t;
        }

        // ---------------- Sentences (Night): the corpus, far away ----------------

        void BuildSentences()
        {
            var src = Course.BackdropLines;
            if (src == null || src.Length == 0) return;
            var rng = new System.Random(7);
            int n = 0;
            for (int k = 0; k < Rings.Length; k++)
            {
                var ring = Rings[k];
                var root = Child("Ring " + k);
                Vista.Turn(root, ring.turn);
                for (int i = 0; i < ring.count; i++)
                {
                    // spread evenly around, jittered; from a little below the horizon to well above it
                    float az = (i + (float)rng.NextDouble() * 0.7f) / ring.count * Mathf.PI * 2f;
                    float el = Mathf.Lerp(-16f, 46f, (float)rng.NextDouble()) * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el));
                    var t = WorldKit.Text(src[(n * 5 + k * 3) % src.Length], root, dir * ring.radius,
                        Art.SizeAt(ring.radius, ring.degrees), k == 0 ? Art.Mist : Art.Dim);
                    t.transform.localRotation = Quaternion.LookRotation(dir, Vector3.up);
                    t.rectTransform.sizeDelta = new Vector2(ring.radius * 2f, ring.radius * 0.2f);
                    float rest = ring.alpha * Mathf.Lerp(0.7f, 1f, (float)rng.NextDouble());
                    t.alpha = rest;
                    _lines.Add(t);
                    _rest.Add(rest);
                    n++;
                }
            }
        }

        // ---------------- Land (Nature): a tree line at dusk ----------------

        void BuildLand(Look look)
        {
            // the distant ranges are in the sky (Sky.shader, Ridge); 40 m out, clumps of trees with meadow between
            Vista.Silhouette(40f, Vista.Trees(40f, 3.5f, 8.5f), look.farB, 4096, 3f);
        }

        // ---------------- Drawings (Blueprint): huge drawings and a polar grid ----------------

        static readonly string[] DrawingNotes = { "2400", "1200", "R 600", "600", "1:50", "SECTION A-A", "DETAIL 3", "ELEVATION", "45°", "3600" };

        void BuildDrawings(Look look)
        {
            // a polar grid 7 m below, 48 m across, turning slowly. It stops at 24 m: further out its circles are
            // thinner than a pixel and would crawl (no MSAA on the headset)
            var floorRoot = Child("Grid");
            var floor = new Vista.Drawing();
            var c0 = Vector3.up * (Vista.Ground - 5.5f);
            for (float r = 4f; r <= 24f; r += 4f) floor.Circle(c0, Vector3.right, Vector3.forward, r, r % 12f == 0f ? 0.08f : 0.05f, 160, Vector3.up);
            for (int i = 0; i < 36; i++)
            {
                var dir = Vista.Dir(i * 10f);
                floor.Add(c0 + dir * 4f, c0 + dir * 24f, i % 3 == 0 ? 0.06f : 0.035f, Vector3.up);
            }
            floor.Build(look.farA, floorRoot);
            Vista.Turn(floorRoot, 0.08f);

            // five drawings standing 14 m out, turning the other way
            const float R = 14f;
            var root = Child("Drawings");
            Vista.Turn(root, -0.12f);
            var s = new Vista.Drawing();
            int note = 0;
            const float w = 0.045f, thin = 0.025f;
            for (int i = 0; i < 5; i++)
            {
                var b = Vista.BoardAt(i * 72f + 18f, R, 2.8f);
                var right = b.right;
                Vector3 P(float x, float y) => b.P(x, y);
                switch (i)
                {
                    case 0:   // a disc with its centre lines and a diameter
                        s.Circle(P(0, 0.6f), right, Vector3.up, 2.6f, w, 96);
                        s.Circle(P(0, 0.6f), right, Vector3.up, 0.9f, thin, 48);
                        s.Add(P(-3.2f, 0.6f), P(3.2f, 0.6f), thin);
                        s.Add(P(0, -2.4f), P(0, 3.6f), thin);
                        s.Dimension(P(-2.6f, -2.6f), P(2.6f, -2.6f), Vector3.up, 0.5f);
                        break;
                    case 1:   // a building elevation: outline, floors, windows, overall height
                        s.Rect(P(-3f, -2.4f), P(3f, 2.6f), w);
                        for (int f = 1; f < 3; f++) s.Add(P(-3f, -2.4f + f * 1.67f), P(3f, -2.4f + f * 1.67f), thin);
                        for (int f = 0; f < 3; f++)
                            for (int k = 0; k < 4; k++)
                                s.Rect(P(-2.5f + k * 1.4f, -2.0f + f * 1.67f), P(-1.8f + k * 1.4f, -1.1f + f * 1.67f), thin);
                        s.Add(P(-3.6f, 2.6f), P(0, 4.0f), w);
                        s.Add(P(0, 4.0f), P(3.6f, 2.6f), w);
                        s.Dimension(P(3.6f, -2.4f), P(3.6f, 2.6f), right, 0.5f);
                        break;
                    case 2:   // a gear: toothed outline, hub, centre line
                    {
                        var o = P(0, 0.4f);
                        var pts = new List<Vector3>();
                        for (int k = 0; k <= 96; k++)
                        {
                            float t = k / 96f * Mathf.PI * 2f;
                            float rr = (k / 2) % 2 == 0 ? 2.4f : 2.0f;
                            pts.Add(o + right * Mathf.Cos(t) * rr + Vector3.up * Mathf.Sin(t) * rr);
                        }
                        s.Poly(pts, w);
                        s.Circle(o, right, Vector3.up, 0.7f, w, 40);
                        s.Circle(o, right, Vector3.up, 1.5f, thin, 64);
                        s.Add(P(-3f, 0.4f), P(3f, 0.4f), thin);
                        s.Dimension(P(-2.4f, -2.5f), P(2.4f, -2.5f), Vector3.up, 0.5f);
                        break;
                    }
                    case 3:   // a truss: chords, posts and diagonals
                        s.Add(P(-3.4f, -1.2f), P(3.4f, -1.2f), w);
                        s.Add(P(-3.4f, -1.2f), P(0, 1.8f), w);
                        s.Add(P(0, 1.8f), P(3.4f, -1.2f), w);
                        for (int k = 1; k < 4; k++)
                        {
                            float x = -3.4f + k * 1.7f, top = 1.8f - Mathf.Abs(x) / 3.4f * 3f;
                            s.Add(P(x, -1.2f), P(x, top), thin);
                            s.Add(P(x, -1.2f), P(x + (x < 0 ? 1.7f : -1.7f) * 0.5f, (top - 1.2f) * 0.5f + 0.3f), thin);
                        }
                        s.Dimension(P(-3.4f, -2.2f), P(3.4f, -2.2f), Vector3.up, 0.5f);
                        s.Dimension(P(-4.1f, -1.2f), P(-4.1f, 1.8f), right, 0.4f);
                        break;
                    default:   // a section: a shaft with shoulders, centre line, hatching
                        s.Poly(new List<Vector3> { P(-3.4f, -0.5f), P(-1.2f, -0.5f), P(-1.2f, -1.1f), P(1.6f, -1.1f), P(1.6f, -0.7f), P(3.4f, -0.7f),
                            P(3.4f, 0.7f), P(1.6f, 0.7f), P(1.6f, 1.1f), P(-1.2f, 1.1f), P(-1.2f, 0.5f), P(-3.4f, 0.5f), P(-3.4f, -0.5f) }, w);
                        for (float x = -1.0f; x < 1.5f; x += 0.35f) s.Add(P(x, -1.1f), P(x + 0.5f, -0.6f), thin);
                        s.Add(P(-3.9f, 0f), P(3.9f, 0f), thin);
                        s.Dimension(P(-1.2f, -2.0f), P(1.6f, -2.0f), Vector3.up, 0.5f);
                        s.Dimension(P(-3.4f, 1.9f), P(3.4f, 1.9f), -Vector3.up, 0.5f);
                        break;
                }
                // a few numbers and titles, far too small and faint to matter
                Vista.Words(DrawingNotes[note++ % DrawingNotes.Length], b, 0, -3.2f, 0.9f, look.farB, 0.55f, R, false, root);
                Vista.Words(DrawingNotes[note++ % DrawingNotes.Length], b, -2.6f, 3.6f, 0.9f, look.farB, 0.55f, R, false, root);
            }
            s.Build(look.farA, root);
        }

        // ---------------- Boards (Chalkboard): a ring of blackboards ----------------

        void BuildBoards(Look look)
        {
            const float R = 10f, W = 7f, H = 3.3f;   // eight of them almost close the ring, like the walls of a room
            const int count = 8;
            var src = Course.BackdropLines;
            var rng = new System.Random(5);
            var root = Child("Boards");
            var frameColor = Color.Lerp(look.farA, new Color(0.07f, 0.055f, 0.04f), 0.75f);
            var chalk = Color.Lerp(look.farA, look.farB, 0.18f);   // chalk marks: a breath lighter than the board
            var marks = new Vista.Drawing();
            int n = 0;
            for (int i = 0; i < count; i++)
            {
                float az = (i + 0.5f) * 360f / count;
                const float bottom = 0.65f;   // above the ground; the board's middle is a little above the eyes
                Vista.Panel(az, R + 0.03f, W + 0.24f, H + 0.24f, frameColor, bottom - 0.12f, root);
                Vista.Panel(az, R, W, H, look.farA, bottom, root);
                Vista.Panel(az, R - 0.05f, W + 0.1f, 0.08f, frameColor, bottom - 0.2f, root);   // the chalk tray
                var b = Vista.BoardAt(az, R - 0.01f, bottom + H * 0.5f);
                Vector3 P(float x, float y) => b.P(x, y);

                // chalk writing: one or two lines of the course, at the top left, as if left from an earlier class
                int lines = src == null || src.Length == 0 ? 0 : 1 + rng.Next(2);
                for (int k = 0; k < lines; k++)
                {
                    var t = Vista.Words(src[(n * 3 + i) % src.Length], b, 0, H * 0.28f - k * 0.62f, 1.7f, look.farB, 0f, R, true, root);
                    t.rectTransform.sizeDelta = new Vector2(W - 0.8f, 0.6f);
                    float rest = Mathf.Lerp(0.16f, 0.22f, (float)rng.NextDouble());
                    t.alpha = rest;
                    _lines.Add(t);
                    _rest.Add(rest);
                    n++;
                }
                // chalk marks: an underline, and one figure lower down
                float uy = H * 0.28f - (lines - 1) * 0.62f - 0.34f;
                if (lines > 0) marks.Wobbly(P(-W * 0.42f, uy), P(-W * 0.42f + Mathf.Lerp(1.6f, 3.2f, (float)rng.NextDouble()), uy + 0.04f), 0.03f, i);
                float fx = Mathf.Lerp(-1.5f, 1.6f, (float)rng.NextDouble());
                switch (i % 4)
                {
                    case 0: marks.Circle(P(fx, -0.55f), b.right, Vector3.up, 0.45f, 0.03f, 36); break;
                    case 1:   // axes with a curve
                        marks.Add(P(fx - 0.9f, -1.05f), P(fx + 1.1f, -1.05f), 0.03f);
                        marks.Add(P(fx - 0.9f, -1.05f), P(fx - 0.9f, 0.1f), 0.03f);
                        var curve = new List<Vector3>();
                        for (int k = 0; k <= 16; k++) { float x = k / 16f; curve.Add(P(fx - 0.8f + x * 1.8f, -1.0f + x * x * 1.0f)); }
                        marks.Poly(curve, 0.028f);
                        break;
                    case 2:   // an arrow
                        marks.Wobbly(P(fx - 1f, -0.6f), P(fx + 0.9f, -0.6f), 0.03f, i + 20);
                        marks.Add(P(fx + 0.9f, -0.6f), P(fx + 0.65f, -0.45f), 0.03f);
                        marks.Add(P(fx + 0.9f, -0.6f), P(fx + 0.65f, -0.75f), 0.03f);
                        break;
                    default:   // a triangle
                        marks.Poly(new List<Vector3> { P(fx - 0.7f, -1.05f), P(fx + 0.8f, -1.05f), P(fx - 0.2f, -0.1f), P(fx - 0.7f, -1.05f) }, 0.03f);
                        break;
                }
            }
            marks.Build(chalk, root);
        }

        // ---------------- Deep (Ocean): rocks and weed far off, shafts of light ----------------

        void BuildDeep(Look look)
        {
            var rng = new System.Random(3);
            const float floor = -2.5f;   // the sea floor is a little below where the viewer floats
            var far = Vista.Hills(1.5f, 7.5f, 5);
            Vista.Silhouette(34f, az => floor + far(az), look.farA, 1024, 16f);

            var rocks = new List<(float az, float half, float h, bool weed)>();
            for (int i = 0; i < 34; i++)
                rocks.Add(((float)rng.NextDouble() * 360f, Mathf.Lerp(1.5f, 4f, (float)rng.NextDouble()) / 19f * Mathf.Rad2Deg, Mathf.Lerp(1f, 3.5f, (float)rng.NextDouble()), false));
            for (int i = 0; i < 26; i++)
                rocks.Add(((float)rng.NextDouble() * 360f, Mathf.Lerp(0.25f, 0.45f, (float)rng.NextDouble()) / 19f * Mathf.Rad2Deg, Mathf.Lerp(2.5f, 6f, (float)rng.NextDouble()), true));
            // down to well below the eye, so the floor never shows a lighter band beneath the rocks
            Vista.Silhouette(19f, az =>
            {
                float top = floor + 0.3f;
                foreach (var r in rocks)
                {
                    float d = Mathf.DeltaAngle(az, r.az) / r.half;
                    if (d <= -1f || d >= 1f) continue;
                    float y = r.weed ? r.h * (1f - d * d) : r.h * Mathf.Sqrt(1f - d * d);   // weed: a soft rounded tip
                    top = Mathf.Max(top, floor + y);
                }
                return top;
            }, look.farB, 3072, 12f);

            // six broad shafts of light from the surface, 9–12 m out, all leaning the same way
            for (int i = 0; i < 6; i++)
            {
                float az = (i / 6f + (float)rng.NextDouble() * 0.08f) * 360f;
                Vista.Shaft(az, Mathf.Lerp(9f, 12f, (float)rng.NextDouble()), Mathf.Lerp(1.6f, 2.6f, (float)rng.NextDouble()), 16f,
                    look.motifA * 1.6f, Mathf.Lerp(0.10f, 0.16f, (float)rng.NextDouble()), 10f, 5.1f);
            }
        }
    }
}
