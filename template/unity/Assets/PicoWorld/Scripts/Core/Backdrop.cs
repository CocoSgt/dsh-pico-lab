using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PicoWorld
{
    /// <summary>
    /// The far layer of the background (ART.md §6), chosen by the course's theme (Course.Theme → Look.far):
    ///   Night      three wide rings of very faint sentences turning slowly around the viewer (the corpus, far away);
    ///   Nature     a range of low hills and, nearer, a tree line, both as dark silhouettes against the dusk;
    ///   Blueprint  huge line drawings with dimension lines standing around the viewer and a polar grid far below,
    ///              both turning very slowly;
    ///   Chalkboard a ring of blackboards with faint chalk writing (Course.BackdropLines) and chalk marks;
    ///   Ocean      broad soft shafts of light swaying from above and dark rocks and weed far off.
    /// Nothing here is meant to be read, and nothing ever gets brighter than a third of a foreground label: it is
    /// the texture of the place, not content. Every word comes from Course.BackdropLines or from strings in this
    /// file (they are in a script, so the font atlas bakes their glyphs). Geometry is a handful of static meshes
    /// with one opaque unlit material each; the only transparent things are text and the six ocean shafts.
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

        // the ground is world y = 0; the backdrop is centred on the head, so the ground sits this far below
        float _ground = -1.6f;

        readonly List<(Transform t, float speed)> _turns = new();
        readonly List<(Transform t, Material m, float alpha, float phase, Quaternion rest)> _shafts = new();
        readonly List<TextMeshPro> _lines = new();
        readonly List<float> _rest = new();
        int _glint = -1;
        float _glintT, _nextGlint = 4f;

        void Start()
        {
            var head = WorldKit.Head;
            transform.position = head != null ? head.position : new Vector3(0, 1.6f, 0);
            _ground = -Mathf.Max(0.5f, transform.position.y);
            var look = Look.Of(Course.Theme);
            switch (look.far)
            {
                case Far.Land: BuildLand(look); break;
                case Far.Drawings: BuildDrawings(look); break;
                case Far.Boards: BuildBoards(look); break;
                case Far.Deep: BuildDeep(look); break;
                default: BuildSentences(); break;
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            foreach (var (t, speed) in _turns) t.Rotate(0f, speed * dt, 0f, Space.Self);

            // ocean shafts: lean a degree or two back and forth over half a minute, and breathe
            float time = Time.time;
            foreach (var s in _shafts)
            {
                float w = Mathf.Sin(time * 0.21f + s.phase);
                s.t.localRotation = s.rest * Quaternion.Euler(0f, 0f, 1.6f * w);
                var c = s.m.GetColor(BaseColor);
                c.a = s.alpha * (0.75f + 0.25f * Mathf.Sin(time * 0.13f + s.phase * 1.7f));
                s.m.SetColor(BaseColor, c);
            }

            // one line at a time comes up and sinks back: a slow swell, never a flash
            if (_lines.Count == 0) return;
            if (_glint < 0)
            {
                _nextGlint -= dt;
                if (_nextGlint <= 0f) { _glint = Random.Range(0, _lines.Count); _glintT = 0f; }
                return;
            }
            _glintT += dt / GlintTime;
            float k = Mathf.Sin(Mathf.Clamp01(_glintT) * Mathf.PI);
            _lines[_glint].alpha = _rest[_glint] * (1f + (GlintGain - 1f) * k * k);
            if (_glintT >= 1f)
            {
                _lines[_glint].alpha = _rest[_glint];
                _glint = -1;
                _nextGlint = Random.Range(1.5f, 4f);
            }
        }

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        // ---------------- Night: the corpus, far away ----------------

        void BuildSentences()
        {
            var src = Course.BackdropLines;
            if (src == null || src.Length == 0) { enabled = false; return; }
            var rng = new System.Random(7);
            int n = 0;
            for (int k = 0; k < Rings.Length; k++)
            {
                var ring = Rings[k];
                var root = Child("Ring " + k);
                _turns.Add((root, ring.turn));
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

        // ---------------- Nature: hills and a tree line at dusk ----------------

        void BuildLand(Look look)
        {
            // The distant ranges are in the sky (Sky.shader, Ridge). Here, 40 m out: a tree line of groups of
            // round crowns and pointed firs, with open meadow between them through which the ranges show.
            var rng = new System.Random(11);
            const float R = 40f;
            var trees = new List<(float az, float half, float h, bool fir)>();
            float a = 0f;
            while (a < Mathf.PI * 2f)
            {
                int group = rng.Next(3, 16);
                for (int i = 0; i < group && a < Mathf.PI * 2f; i++)
                {
                    bool fir = rng.NextDouble() < 0.45;
                    float half = (fir ? Mathf.Lerp(0.9f, 1.6f, (float)rng.NextDouble()) : Mathf.Lerp(1.6f, 3.2f, (float)rng.NextDouble())) / R;
                    float h = fir ? Mathf.Lerp(4.5f, 8.5f, (float)rng.NextDouble()) : Mathf.Lerp(3.5f, 6.5f, (float)rng.NextDouble());
                    trees.Add((a + half, half, h, fir));
                    a += half * Mathf.Lerp(0.8f, 1.5f, (float)rng.NextDouble());
                }
                a += Mathf.Lerp(6f, 22f, (float)rng.NextDouble()) / R;   // an opening in the trees
            }
            Ring("Tree Line", R, _ground - 3f, look.farB, az =>
            {
                float top = _ground + 0.4f + 0.2f * Mathf.Sin(az * 37f) + 0.25f * Mathf.Sin(az * 9f + 1f);   // the meadow, a little uneven
                foreach (var t in trees)
                {
                    float d = Mathf.DeltaAngle(az * Mathf.Rad2Deg, t.az * Mathf.Rad2Deg) * Mathf.Deg2Rad / t.half;
                    if (d <= -1f || d >= 1f) continue;
                    float y = t.fir
                        ? t.h * (1f - Mathf.Abs(d)) * (0.9f + 0.1f * Mathf.Abs(Mathf.Sin(d * 9f)))   // layered branches
                        : t.h * (0.35f + 0.65f * Mathf.Sqrt(1f - d * d)) * (0.95f + 0.05f * Mathf.Sin(d * 23f));
                    top = Mathf.Max(top, _ground + y);
                }
                return top;
            }, 4096);
        }

        // ---------------- Blueprint: huge drawings and a polar grid ----------------

        static readonly string[] DrawingNotes = { "2400", "1200", "R 600", "600", "1:50", "SECTION A-A", "DETAIL 3", "ELEVATION", "45°", "3600" };

        void BuildDrawings(Look look)
        {
            // a polar grid 7 m below, 48 m across, turning slowly; the fog fades it into the sheet. It stops at
            // 24 m: further out its circles are thinner than a pixel and would crawl (no MSAA on the headset)
            var floor = new Strokes();
            float y = _ground - 5.5f;
            for (float r = 4f; r <= 24f; r += 4f) floor.Circle(Vector3.up * y, Vector3.right, Vector3.forward, r, 160, r % 12f == 0f ? 0.08f : 0.05f, Vector3.up);
            for (int i = 0; i < 36; i++)
            {
                float az = i * 10f * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(az), 0, Mathf.Cos(az));
                floor.Add(Vector3.up * y + dir * 4f, Vector3.up * y + dir * 24f, i % 3 == 0 ? 0.06f : 0.035f, Vector3.up);
            }
            var floorRoot = Child("Grid");
            floor.Build(floorRoot, Opaque(look.farA));
            _turns.Add((floorRoot, 0.08f));

            // five drawings standing 14 m out, turning the other way
            const float R = 14f;
            var root = Child("Drawings");
            _turns.Add((root, -0.12f));
            var s = new Strokes();
            int note = 0;
            for (int i = 0; i < 5; i++)
            {
                float az = (i / 5f + 0.05f) * Mathf.PI * 2f;
                var n = new Vector3(Mathf.Sin(az), 0, Mathf.Cos(az));
                var right = Vector3.Cross(Vector3.up, n);
                var c = n * R + Vector3.up * 1.2f;
                var inward = -n;
                Vector3 P(float x, float yy) => c + right * x + Vector3.up * yy;
                const float w = 0.045f, thin = 0.025f;
                switch (i)
                {
                    case 0:   // a disc with its centre lines and a diameter
                        s.Circle(P(0, 0.6f), right, Vector3.up, 2.6f, 96, w, inward);
                        s.Circle(P(0, 0.6f), right, Vector3.up, 0.9f, 48, thin, inward);
                        s.Add(P(-3.2f, 0.6f), P(3.2f, 0.6f), thin, inward);
                        s.Add(P(0, -2.4f), P(0, 3.6f), thin, inward);
                        Dimension(s, P(-2.6f, -2.6f), P(2.6f, -2.6f), Vector3.up, 0.5f, inward);
                        break;
                    case 1:   // a building elevation: outline, floors, windows, overall height
                        s.Rect(P(-3f, -2.4f), P(3f, 2.6f), w, inward);
                        for (int f = 1; f < 3; f++) s.Add(P(-3f, -2.4f + f * 1.67f), P(3f, -2.4f + f * 1.67f), thin, inward);
                        for (int f = 0; f < 3; f++)
                            for (int k = 0; k < 4; k++)
                                s.Rect(P(-2.5f + k * 1.4f, -2.0f + f * 1.67f), P(-1.8f + k * 1.4f, -1.1f + f * 1.67f), thin, inward);
                        s.Add(P(-3.6f, 2.6f), P(0, 4.0f), w, inward);
                        s.Add(P(0, 4.0f), P(3.6f, 2.6f), w, inward);
                        Dimension(s, P(3.6f, -2.4f), P(3.6f, 2.6f), right, 0.5f, inward);
                        break;
                    case 2:   // a gear: toothed outline, hub, keyway
                    {
                        var o = P(0, 0.4f);
                        var pts = new List<Vector3>();
                        for (int k = 0; k <= 96; k++)
                        {
                            float t = k / 96f * Mathf.PI * 2f;
                            float rr = (k / 2) % 2 == 0 ? 2.4f : 2.0f;
                            pts.Add(o + right * Mathf.Cos(t) * rr + Vector3.up * Mathf.Sin(t) * rr);
                        }
                        s.Poly(pts, w, inward);
                        s.Circle(o, right, Vector3.up, 0.7f, 40, w, inward);
                        s.Circle(o, right, Vector3.up, 1.5f, 64, thin, inward);
                        s.Add(P(-3f, 0.4f), P(3f, 0.4f), thin, inward);
                        Dimension(s, P(-2.4f, -2.5f), P(2.4f, -2.5f), Vector3.up, 0.5f, inward);
                        break;
                    }
                    case 3:   // a truss: chords, posts and diagonals
                        s.Add(P(-3.4f, -1.2f), P(3.4f, -1.2f), w, inward);
                        s.Add(P(-3.4f, -1.2f), P(0, 1.8f), w, inward);
                        s.Add(P(0, 1.8f), P(3.4f, -1.2f), w, inward);
                        for (int k = 1; k < 4; k++)
                        {
                            float x = -3.4f + k * 1.7f, top = 1.8f - Mathf.Abs(x) / 3.4f * 3f;
                            s.Add(P(x, -1.2f), P(x, top), thin, inward);
                            s.Add(P(x, -1.2f), P(x + (x < 0 ? 1.7f : -1.7f) * 0.5f, (top - 1.2f) * 0.5f + 0.3f), thin, inward);
                        }
                        Dimension(s, P(-3.4f, -2.2f), P(3.4f, -2.2f), Vector3.up, 0.5f, inward);
                        Dimension(s, P(-4.1f, -1.2f), P(-4.1f, 1.8f), right, 0.4f, inward);
                        break;
                    default:   // a section: a shaft with shoulders, centre line, hatching
                        s.Poly(new List<Vector3> { P(-3.4f, -0.5f), P(-1.2f, -0.5f), P(-1.2f, -1.1f), P(1.6f, -1.1f), P(1.6f, -0.7f), P(3.4f, -0.7f),
                            P(3.4f, 0.7f), P(1.6f, 0.7f), P(1.6f, 1.1f), P(-1.2f, 1.1f), P(-1.2f, 0.5f), P(-3.4f, 0.5f), P(-3.4f, -0.5f) }, w, inward);
                        for (float x = -1.0f; x < 1.5f; x += 0.35f) s.Add(P(x, -1.1f), P(x + 0.5f, -0.6f), thin, inward);
                        s.Add(P(-3.9f, 0f), P(3.9f, 0f), thin, inward);
                        Dimension(s, P(-1.2f, -2.0f), P(1.6f, -2.0f), Vector3.up, 0.5f, inward);
                        Dimension(s, P(-3.4f, 1.9f), P(3.4f, 1.9f), -Vector3.up, 0.5f, inward);
                        break;
                }
                // a few numbers and titles, far too small and faint to matter
                for (int k = 0; k < 2; k++)
                {
                    var pos = k == 0 ? P(0, -3.2f) : P(-2.6f, 3.6f);
                    var t = WorldKit.Text(DrawingNotes[note++ % DrawingNotes.Length], root, pos, Art.SizeAt(R, 0.9f), look.farB);
                    t.transform.localRotation = Quaternion.LookRotation(n, Vector3.up);
                    t.alpha = 0.55f;
                }
            }
            s.Build(root, Opaque(look.farA));
        }

        /// <summary>A dimension line: extension ticks, the line itself and an arrowhead at each end.</summary>
        static void Dimension(Strokes s, Vector3 a, Vector3 b, Vector3 outward, float ext, Vector3 normal)
        {
            const float w = 0.025f;
            s.Add(a - outward * 0.15f, a + outward * ext, w, normal);
            s.Add(b - outward * 0.15f, b + outward * ext, w, normal);
            var a2 = a + outward * ext * 0.6f; var b2 = b + outward * ext * 0.6f;
            s.Add(a2, b2, w, normal);
            var along = (b2 - a2).normalized;
            foreach (var (p, d) in new[] { (a2, along), (b2, -along) })
            {
                s.Add(p, p + d * 0.35f + outward * 0.12f, w, normal);
                s.Add(p, p + d * 0.35f - outward * 0.12f, w, normal);
            }
        }

        // ---------------- Chalkboard: a ring of boards ----------------

        void BuildBoards(Look look)
        {
            const float R = 10f, W = 7f, H = 3.3f;   // eight of them almost close the ring, like the walls of a room
            const int count = 8;
            var src = Course.BackdropLines;
            var rng = new System.Random(5);
            var root = Child("Boards");
            var board = Opaque(look.farA);
            var frame = Opaque(Color.Lerp(look.farA, new Color(0.07f, 0.055f, 0.04f), 0.75f));
            var chalkColor = Color.Lerp(look.farA, look.farB, 0.18f);   // chalk marks: a breath lighter than the board
            var marks = new Strokes();
            int n = 0;
            for (int i = 0; i < count; i++)
            {
                float az = (i + 0.5f) / count * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Sin(az), 0, Mathf.Cos(az));
                var right = Vector3.Cross(Vector3.up, dir);
                var c = dir * R + Vector3.up * 0.7f;
                var rot = Quaternion.LookRotation(dir, Vector3.up);
                Quad(root, "Frame", c + dir * 0.03f, rot, W + 0.24f, H + 0.24f, frame);
                Quad(root, "Board", c, rot, W, H, board);
                Quad(root, "Tray", c - Vector3.up * (H * 0.5f + 0.16f) - dir * 0.05f, rot, W + 0.1f, 0.08f, frame);
                Vector3 P(float x, float y) => c - dir * 0.01f + right * x + Vector3.up * y;

                // chalk writing: one or two lines of the course, at the top left, as if left from an earlier class
                int lines = src == null || src.Length == 0 ? 0 : 1 + rng.Next(2);
                for (int k = 0; k < lines; k++)
                {
                    var t = WorldKit.Text(src[(n * 3 + i) % src.Length], root, P(0, H * 0.28f - k * 0.62f), Art.SizeAt(R, 1.7f), look.farB);
                    t.transform.localRotation = rot;
                    t.alignment = TextAlignmentOptions.Left;
                    t.rectTransform.sizeDelta = new Vector2(W - 0.8f, 0.6f);
                    float rest = Mathf.Lerp(0.16f, 0.22f, (float)rng.NextDouble());
                    t.alpha = rest;
                    _lines.Add(t);
                    _rest.Add(rest);
                    n++;
                }
                // chalk marks: an underline, and one figure lower down
                float uy = H * 0.28f - (lines - 1) * 0.62f - 0.34f;
                if (lines > 0) marks.Wobbly(P(-W * 0.42f, uy), P(-W * 0.42f + Mathf.Lerp(1.6f, 3.2f, (float)rng.NextDouble()), uy + 0.04f), 0.03f, -dir, rng);
                float fx = Mathf.Lerp(-1.5f, 1.6f, (float)rng.NextDouble());
                switch (i % 4)
                {
                    case 0: marks.Circle(P(fx, -0.55f), right, Vector3.up, 0.45f, 36, 0.03f, -dir); break;
                    case 1:   // axes with a curve
                        marks.Add(P(fx - 0.9f, -1.05f), P(fx + 1.1f, -1.05f), 0.03f, -dir);
                        marks.Add(P(fx - 0.9f, -1.05f), P(fx - 0.9f, 0.1f), 0.03f, -dir);
                        var curve = new List<Vector3>();
                        for (int k = 0; k <= 16; k++) { float x = k / 16f; curve.Add(P(fx - 0.8f + x * 1.8f, -1.0f + x * x * 1.0f)); }
                        marks.Poly(curve, 0.028f, -dir);
                        break;
                    case 2:   // an arrow
                        marks.Wobbly(P(fx - 1f, -0.6f), P(fx + 0.9f, -0.6f), 0.03f, -dir, rng);
                        marks.Add(P(fx + 0.9f, -0.6f), P(fx + 0.65f, -0.45f), 0.03f, -dir);
                        marks.Add(P(fx + 0.9f, -0.6f), P(fx + 0.65f, -0.75f), 0.03f, -dir);
                        break;
                    default:   // a triangle
                        marks.Poly(new List<Vector3> { P(fx - 0.7f, -1.05f), P(fx + 0.8f, -1.05f), P(fx - 0.2f, -0.1f), P(fx - 0.7f, -1.05f) }, 0.03f, -dir);
                        break;
                }
            }
            marks.Build(root, Opaque(chalkColor));
        }

        // ---------------- Ocean: shafts of light, rocks and weed far off ----------------

        void BuildDeep(Look look)
        {
            var rng = new System.Random(3);
            float floor = _ground - 2.5f;   // the sea floor is a little below where the viewer floats
            Ring("Far Rocks", 34f, floor - 16f, look.farA, az =>
                floor + 3.5f + 2.5f * (Mathf.Sin(az * 3f + 0.4f) * 0.5f + Mathf.Sin(az * 7f + 2.1f) * 0.3f + Mathf.Sin(az * 19f + 0.9f) * 0.2f) + 2f);

            var rocks = new List<(float az, float half, float h, bool weed)>();
            for (int i = 0; i < 34; i++)
                rocks.Add(((float)rng.NextDouble() * Mathf.PI * 2f, Mathf.Lerp(1.5f, 4f, (float)rng.NextDouble()) / 19f, Mathf.Lerp(1f, 3.5f, (float)rng.NextDouble()), false));
            for (int i = 0; i < 26; i++)
                rocks.Add(((float)rng.NextDouble() * Mathf.PI * 2f, Mathf.Lerp(0.25f, 0.45f, (float)rng.NextDouble()) / 19f, Mathf.Lerp(2.5f, 6f, (float)rng.NextDouble()), true));
            // down to well below the eye, so the floor never shows a lighter band beneath the rocks
            Ring("Rocks", 19f, floor - 12f, look.farB, az =>
            {
                float top = floor + 0.3f;
                foreach (var r in rocks)
                {
                    float d = Mathf.DeltaAngle(az * Mathf.Rad2Deg, r.az * Mathf.Rad2Deg) * Mathf.Deg2Rad / r.half;
                    if (d <= -1f || d >= 1f) continue;
                    float y = r.weed ? r.h * (1f - d * d) : r.h * Mathf.Sqrt(1f - d * d);   // weed: a soft rounded tip
                    top = Mathf.Max(top, floor + y);
                }
                return top;
            }, 3072);

            // six broad shafts of light from the surface, 9–12 m out, all leaning the same way
            for (int i = 0; i < 6; i++)
            {
                float az = (i / 6f + (float)rng.NextDouble() * 0.08f) * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Sin(az), 0, Mathf.Cos(az));
                float r = Mathf.Lerp(9f, 12f, (float)rng.NextDouble());
                var m = Art.Additive(look.motifA * 1.6f);
                float alpha = Mathf.Lerp(0.10f, 0.16f, (float)rng.NextDouble());
                m.SetColor(BaseColor, new Color(look.motifA.r * 1.6f, look.motifA.g * 1.6f, look.motifA.b * 1.6f, alpha));
                var rest = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, 10f);
                var q = Quad(transform, "Shaft", dir * r + Vector3.up * 3.5f, rest, Mathf.Lerp(1.6f, 2.6f, (float)rng.NextDouble()), 16f, m);
                _shafts.Add((q, m, alpha, (float)rng.NextDouble() * 6.28f, rest));
            }
        }

        // ---------------- helpers ----------------

        Transform Child(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(transform, false);
            return t;
        }

        static Material Opaque(Color c)
        {
            var m = Art.Flat(c);
            m.SetFloat("_Cull", 0f);   // the meshes are seen from inside; no need to care about winding
            return m;
        }

        static Transform Quad(Transform parent, string name, Vector3 pos, Quaternion rot, float w, float h, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = new Vector3(w, h, 1f);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = m;
            Art.NoShadows(r);
            return go.transform;
        }

        /// <summary>A silhouette all the way round: a strip from `bottom` up to top(azimuth), at `radius`.</summary>
        void Ring(string name, float radius, float bottom, Color c, System.Func<float, float> top, int segments = 720)
        {
            var v = new Vector3[(segments + 1) * 2];
            var tri = new int[segments * 6];
            for (int i = 0; i <= segments; i++)
            {
                float az = i / (float)segments * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Sin(az), 0, Mathf.Cos(az)) * radius;
                v[i * 2] = d + Vector3.up * bottom;
                v[i * 2 + 1] = d + Vector3.up * top(az);
                if (i == segments) break;
                int b = i * 2, t = i * 6;
                tri[t] = b; tri[t + 1] = b + 1; tri[t + 2] = b + 2;
                tri[t + 3] = b + 1; tri[t + 4] = b + 3; tri[t + 5] = b + 2;
            }
            var mesh = new Mesh { name = name, vertices = v, triangles = tri };
            mesh.RecalculateBounds();
            MeshObject(Child(name), mesh, Opaque(c));
        }

        static void MeshObject(Transform t, Mesh mesh, Material m)
        {
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            Art.NoShadows(r);
        }

        /// <summary>Thin flat bars collected into one mesh: lines of a drawing, chalk marks, grid lines.</summary>
        class Strokes
        {
            readonly List<Vector3> _v = new();
            readonly List<int> _t = new();

            /// <summary>A bar from a to b, `width` wide, lying in the plane whose normal is `normal`.</summary>
            public void Add(Vector3 a, Vector3 b, float width, Vector3 normal)
            {
                var along = b - a;
                if (along.sqrMagnitude < 1e-8f) return;
                var side = Vector3.Cross(along, normal).normalized * (width * 0.5f);
                var ext = along.normalized * (width * 0.5f);   // overlap at the joints
                int i = _v.Count;
                _v.Add(a - ext - side); _v.Add(a - ext + side); _v.Add(b + ext + side); _v.Add(b + ext - side);
                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2); _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
            }

            public void Poly(List<Vector3> p, float width, Vector3 normal)
            {
                for (int i = 0; i + 1 < p.Count; i++) Add(p[i], p[i + 1], width, normal);
            }

            public void Circle(Vector3 c, Vector3 u, Vector3 v, float r, int n, float width, Vector3 normal)
            {
                var p = new List<Vector3>(n + 1);
                for (int i = 0; i <= n; i++)
                {
                    float a = i / (float)n * Mathf.PI * 2f;
                    p.Add(c + u * (Mathf.Cos(a) * r) + v * (Mathf.Sin(a) * r));
                }
                Poly(p, width, normal);
            }

            public void Rect(Vector3 a, Vector3 b, float width, Vector3 normal)
            {
                // a and b are opposite corners in a vertical plane: split along up
                var up = Vector3.up * (b.y - a.y);
                Poly(new List<Vector3> { a, a + up, b, b - up, a }, width, normal);
            }

            /// <summary>A hand-drawn line: a few segments that wander a centimetre or two.</summary>
            public void Wobbly(Vector3 a, Vector3 b, float width, Vector3 normal, System.Random rng)
            {
                var p = new List<Vector3>();
                for (int i = 0; i <= 6; i++)
                    p.Add(Vector3.Lerp(a, b, i / 6f) + Vector3.up * (((float)rng.NextDouble() - 0.5f) * 0.05f));
                Poly(p, width, normal);
            }

            public void Build(Transform t, Material m)
            {
                var mesh = new Mesh { name = t.name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(_v);
                mesh.SetTriangles(_t, 0);
                mesh.RecalculateBounds();
                MeshObject(t, mesh, m);
            }
        }
    }
}
