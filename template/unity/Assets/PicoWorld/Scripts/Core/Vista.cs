using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PicoWorld
{
    /// <summary>
    /// Building blocks for a lesson's own background (ART.md §6.1). A course's <c>Scenery.Build(root)</c> uses these
    /// to put together the far layer of its subject — hills and a big tree, a skyline, a sun on its arc, boards,
    /// shafts of light, drifting motes — without writing any mesh code; <c>Scenery.OnChapter(index)</c> can then
    /// change it as the lesson goes (the field turns white in winter) with <see cref="Tint"/>, <see cref="SkyColor"/>,
    /// <see cref="Restyle"/> and friends.
    ///
    /// Placement: everything is around the viewer. <see cref="Root"/> sits at the head when the lesson starts;
    /// azimuth is in degrees clockwise from the starting forward direction (0 = ahead, 90 = right, 180 = behind),
    /// elevation in degrees above the horizon, heights in metres above the ground (<see cref="Ground"/> is where the
    /// ground is in Root's space, about 1.6 m below the eyes). Put things 8–80 m away: nearer than that they compete
    /// with the lesson, which lives within 1.1 m.
    ///
    /// House rules (ART.md §6): dark and low-contrast — keep colours of large shapes under about sRGB 0.3 and
    /// small far lights under about 0.5, never amber, nothing brighter than a third of a foreground label;
    /// motion only turns, drifts and breathes, slowly. Everything here is opaque unlit and static unless said
    /// otherwise; the transparent pieces (Disc glow, Shaft, Words, Motes) are few and small.
    /// </summary>
    public static class Vista
    {
        static Transform s_Root;
        static VistaClock s_Clock;
        static Material s_Sky;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        /// <summary>The far layer's root, centred on the head at the start of the lesson (set by Backdrop).</summary>
        public static Transform Root
        {
            get
            {
                if (s_Root == null)
                {
                    var head = WorldKit.Head;
                    s_Root = new GameObject("Vista").transform;
                    s_Root.position = head != null ? head.position : new Vector3(0, 1.6f, 0);
                    Ground = -Mathf.Max(0.5f, s_Root.position.y);
                }
                return s_Root;
            }
            internal set { s_Root = value; s_Clock = null; }
        }

        /// <summary>The ground, as a height in Root's space (negative: below the eyes).</summary>
        public static float Ground { get; internal set; } = -1.6f;

        // ---------------- where ----------------

        /// <summary>A unit direction: azimuth clockwise from ahead, elevation above the horizon (degrees).</summary>
        public static Vector3 Dir(float azimuth, float elevation = 0f)
        {
            float a = azimuth * Mathf.Deg2Rad, e = elevation * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e));
        }

        /// <summary>A point on the ground plane, `distance` away at `azimuth`, `height` metres above the ground.</summary>
        public static Vector3 At(float azimuth, float distance, float height = 0f)
            => Dir(azimuth) * distance + Vector3.up * (Ground + height);

        /// <summary>A flat vertical sheet facing the viewer, `distance` away at `azimuth`, origin on the ground.
        /// Use board.P(x, y) for a point on it: x metres to the right, y metres above the ground.</summary>
        public static Board BoardAt(float azimuth, float distance, float height = 0f) => new Board(azimuth, distance, height);

        public readonly struct Board
        {
            public readonly Vector3 origin, right, normal;   // normal points at the viewer
            public readonly Quaternion facing;               // for quads and text: their front faces the viewer
            public Board(float azimuth, float distance, float height)
            {
                var d = Dir(azimuth);
                origin = d * distance + Vector3.up * (Ground + height);
                right = Vector3.Cross(Vector3.up, d);
                normal = -d;
                facing = Quaternion.LookRotation(d, Vector3.up);
            }
            public Vector3 P(float x, float y, float towardViewer = 0f) => origin + right * x + Vector3.up * y + normal * towardViewer;
        }

        // ---------------- materials ----------------

        /// <summary>Opaque unlit colour, seen from both sides. One per call: shapes that change colour need their own.</summary>
        public static Material Paint(Color c)
        {
            var m = Art.Flat(c);
            m.SetFloat("_Cull", 0f);
            return m;
        }

        static Renderer Show(string name, Mesh mesh, Material m, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : Root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            Art.NoShadows(r);
            return r;
        }

        // ---------------- silhouettes: hills, tree lines, skylines, rocks ----------------

        /// <summary>
        /// A silhouette all the way round, `distance` away: its top is height(azimuth) metres above the ground
        /// (azimuth in degrees, 0–360), and it reaches `depth` metres below the ground. With a sky that has a ground
        /// of its own (the Ridge motif) keep depth small, so that ground shows beneath; with a sky whose lower half is
        /// just dark, a deep silhouette (10–15 m) closes the view below the horizon.
        /// Combine profiles with <see cref="Max"/>, keep one to a sector with <see cref="Only"/>.
        /// </summary>
        public static Renderer Silhouette(float distance, Func<float, float> height, Color color, int segments = 1024, float depth = 0.5f, Transform parent = null)
        {
            var v = new Vector3[(segments + 1) * 2];
            var tri = new int[segments * 6];
            for (int i = 0; i <= segments; i++)
            {
                float az = i * 360f / segments;
                var d = Dir(az) * distance;
                v[i * 2] = d + Vector3.up * (Ground - depth);
                v[i * 2 + 1] = d + Vector3.up * (Ground + height(az % 360f));
                if (i == segments) break;
                int b = i * 2, t = i * 6;
                tri[t] = b; tri[t + 1] = b + 1; tri[t + 2] = b + 2;
                tri[t + 3] = b + 1; tri[t + 4] = b + 3; tri[t + 5] = b + 2;
            }
            var mesh = new Mesh { name = "Silhouette", vertices = v, triangles = tri };
            mesh.RecalculateBounds();
            return Show("Silhouette", mesh, Paint(color), parent);
        }

        /// <summary>Rolling hills between `low` and `high` metres.</summary>
        public static Func<float, float> Hills(float low, float high, int seed = 1)
        {
            var rng = new System.Random(seed);
            var ph = new float[4];
            for (int i = 0; i < 4; i++) ph[i] = (float)rng.NextDouble() * 6.283f;
            return az =>
            {
                float a = az * Mathf.Deg2Rad;
                float n = Mathf.Sin(a * 2f + ph[0]) * 0.45f + Mathf.Sin(a * 5f + ph[1]) * 0.3f + Mathf.Sin(a * 11f + ph[2]) * 0.17f + Mathf.Sin(a * 23f + ph[3]) * 0.08f;
                return Mathf.Lerp(low, high, 0.5f + 0.5f * n);
            };
        }

        /// <summary>Jagged mountains between `low` and `high` metres.</summary>
        public static Func<float, float> Mountains(float low, float high, int seed = 2)
        {
            var hills = Hills(0f, 1f, seed);
            return az =>
            {
                float a = az * Mathf.Deg2Rad;
                float ridge = 1f - Mathf.Abs(Mathf.Sin(a * 7f + seed)) * 0.35f - Mathf.Abs(Mathf.Sin(a * 17f + seed * 2f)) * 0.15f;
                return Mathf.Lerp(low, high, hills(az) * ridge);
            };
        }

        /// <summary>A tree line: clumps of round crowns and pointed firs, `low`–`high` metres tall, with open
        /// ground between the clumps. `cover` 0–1: how much of the ring is trees.</summary>
        public static Func<float, float> Trees(float distance, float low = 3.5f, float high = 8f, float cover = 0.6f, int seed = 11)
        {
            var rng = new System.Random(seed);
            var trees = new List<(float az, float half, float h, bool fir)>();
            float gapScale = Mathf.Lerp(4f, 0.2f, Mathf.Clamp01(cover));
            float a = 0f;
            while (a < 360f)
            {
                int group = rng.Next(3, 16);
                for (int i = 0; i < group && a < 360f; i++)
                {
                    bool fir = rng.NextDouble() < 0.45;
                    float half = (fir ? Mathf.Lerp(0.9f, 1.6f, (float)rng.NextDouble()) : Mathf.Lerp(1.6f, 3.2f, (float)rng.NextDouble())) / distance * Mathf.Rad2Deg;
                    float h = Mathf.Lerp(low, high, fir ? Mathf.Lerp(0.4f, 1f, (float)rng.NextDouble()) : Mathf.Lerp(0f, 0.7f, (float)rng.NextDouble()));
                    trees.Add((a + half, half, h, fir));
                    a += half * Mathf.Lerp(0.8f, 1.5f, (float)rng.NextDouble());
                }
                a += Mathf.Lerp(6f, 22f, (float)rng.NextDouble()) * gapScale / distance * Mathf.Rad2Deg;
            }
            return az =>
            {
                float top = 0.4f + 0.2f * Mathf.Sin(az * 0.65f) + 0.25f * Mathf.Sin(az * 0.157f + 1f);   // the ground, a little uneven
                foreach (var t in trees)
                {
                    float d = Mathf.DeltaAngle(az, t.az) / t.half;
                    if (d <= -1f || d >= 1f) continue;
                    float y = t.fir
                        ? t.h * (1f - Mathf.Abs(d)) * (0.9f + 0.1f * Mathf.Abs(Mathf.Sin(d * 9f)))
                        : t.h * (0.35f + 0.65f * Mathf.Sqrt(1f - d * d)) * (0.95f + 0.05f * Mathf.Sin(d * 23f));
                    top = Mathf.Max(top, y);
                }
                return top;
            };
        }

        /// <summary>A city skyline: flat-topped blocks `low`–`high` metres tall, some with a step or a mast.</summary>
        public static Func<float, float> Skyline(float distance, float low = 6f, float high = 30f, float cover = 0.8f, int seed = 3)
        {
            var rng = new System.Random(seed);
            var blocks = new List<(float from, float to, float h, float step)>();
            float a = 0f;
            while (a < 360f)
            {
                float w = Mathf.Lerp(4f, 14f, (float)rng.NextDouble()) / distance * Mathf.Rad2Deg;
                float h = Mathf.Lerp(low, high, Mathf.Pow((float)rng.NextDouble(), 1.6f));
                blocks.Add((a, a + w, h, rng.NextDouble() < 0.3 ? h * 1.15f : h));
                a += w;
                if (rng.NextDouble() > cover) a += Mathf.Lerp(3f, 12f, (float)rng.NextDouble()) / distance * Mathf.Rad2Deg;
            }
            return az =>
            {
                foreach (var b in blocks)
                    if (az >= b.from && az < b.to)
                    {
                        float k = (az - b.from) / (b.to - b.from);
                        return k > 0.4f && k < 0.6f ? b.step : b.h;
                    }
                return 0.3f;
            };
        }

        /// <summary>The higher of several profiles at each azimuth.</summary>
        public static Func<float, float> Max(params Func<float, float>[] profiles)
            => az => { float m = float.MinValue; foreach (var p in profiles) m = Mathf.Max(m, p(az)); return m; };

        /// <summary>A profile only between two azimuths (degrees, clockwise), `floor` elsewhere, eased at the ends.</summary>
        public static Func<float, float> Only(float fromAzimuth, float toAzimuth, Func<float, float> profile, float floor = 0f)
        {
            float span = Mathf.Repeat(toAzimuth - fromAzimuth, 360f);
            return az =>
            {
                float k = Mathf.Repeat(az - fromAzimuth, 360f);
                if (k > span) return floor;
                float edge = Mathf.Min(k, span - k) / Mathf.Max(1f, span * 0.1f);
                return Mathf.Lerp(floor, profile(az), Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge)));
            };
        }

        // ---------------- flat shapes: panels, boards, cut-outs, a tree ----------------

        /// <summary>A flat rectangle facing the viewer (a board, a wall, a screen, a banner): its bottom edge
        /// `bottom` metres above the ground. Returns its renderer (recolour with <see cref="Tint"/>).</summary>
        public static Renderer Panel(float azimuth, float distance, float width, float height, Color color, float bottom = 0f, Transform parent = null)
        {
            var board = BoardAt(azimuth, distance, bottom);
            return Quad("Panel", board.P(0, height * 0.5f), board.facing, width, height, Paint(color), parent);
        }

        /// <summary>A quad at a local position and rotation in Root (or `parent`) space.</summary>
        public static Renderer Quad(string name, Vector3 localPos, Quaternion localRot, float width, float height, Material m, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            go.transform.SetParent(parent != null ? parent : Root, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = new Vector3(width, height, 1f);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = m;
            Art.NoShadows(r);
            return r;
        }

        /// <summary>
        /// Filled flat shapes on a <see cref="Board"/> (all facing the viewer), collected into one mesh: circles,
        /// rectangles, convex polygons, in metres (x right, y up from the board's origin on the ground).
        /// </summary>
        public class Cutout
        {
            readonly Board _b;
            readonly List<Vector3> _v = new();
            readonly List<int> _t = new();
            public Cutout(Board board) { _b = board; }

            public Cutout Circle(float x, float y, float r, int sides = 28)
            {
                int c = _v.Count;
                _v.Add(_b.P(x, y));
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    _v.Add(_b.P(x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r));
                    _t.Add(c); _t.Add(c + 1 + i); _t.Add(c + 1 + (i + 1) % sides);
                }
                return this;
            }

            public Cutout Rect(float x0, float y0, float x1, float y1)
                => Polygon(new Vector2(x0, y0), new Vector2(x0, y1), new Vector2(x1, y1), new Vector2(x1, y0));

            /// <summary>A convex polygon, corners in order.</summary>
            public Cutout Polygon(params Vector2[] corners)
            {
                int c = _v.Count;
                foreach (var p in corners) _v.Add(_b.P(p.x, p.y));
                for (int i = 1; i + 1 < corners.Length; i++) { _t.Add(c); _t.Add(c + i); _t.Add(c + i + 1); }
                return this;
            }

            public Renderer Build(Color color, Transform parent = null)
            {
                var mesh = new Mesh { name = "Cutout" };
                mesh.SetVertices(_v);
                mesh.SetTriangles(_t, 0);
                mesh.RecalculateBounds();
                return Show("Cutout", mesh, Paint(color), parent);
            }
        }

        /// <summary>A lone tree, `height` metres tall, as two flat cut-outs: a crown of overlapping round masses and
        /// a trunk with two limbs. Recolour the crown with <see cref="Tint"/> as the seasons turn.</summary>
        public static (Renderer crown, Renderer trunk) Tree(float azimuth, float distance, float height, Color crown, Color trunk, int seed = 4, Transform parent = null)
        {
            var rng = new System.Random(seed);
            var b = BoardAt(azimuth, distance);
            float h = height, w = height * 0.055f;
            var t = new Cutout(b)
                .Polygon(new Vector2(-w * 1.4f, 0), new Vector2(-w * 0.7f, h * 0.55f), new Vector2(w * 0.7f, h * 0.55f), new Vector2(w * 1.4f, 0))
                .Polygon(new Vector2(-w * 0.5f, h * 0.38f), new Vector2(-h * 0.22f, h * 0.62f), new Vector2(-h * 0.2f, h * 0.65f), new Vector2(w * 0.3f, h * 0.45f))
                .Polygon(new Vector2(w * 0.4f, h * 0.42f), new Vector2(-w * 0.2f, h * 0.48f), new Vector2(h * 0.19f, h * 0.70f), new Vector2(h * 0.21f, h * 0.67f));
            var c = new Cutout(new Board(azimuth, distance - 0.05f, 0f)).Circle(0, h * 0.70f, h * 0.24f, 36);
            for (int i = 0; i < 11; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, k = Mathf.Sqrt((float)rng.NextDouble());
                c.Circle(Mathf.Cos(a) * k * h * 0.30f, h * 0.70f + Mathf.Sin(a) * k * h * 0.17f, h * Mathf.Lerp(0.10f, 0.17f, (float)rng.NextDouble()), 24);
            }
            return (c.Build(crown, parent), t.Build(trunk, parent));
        }

        // ---------------- line drawings ----------------

        /// <summary>
        /// Thin flat bars collected into one mesh: blueprint lines, dimension lines, chalk marks, grids, an arc of
        /// the sky. Points are in Root (or the parent's) space; bars face the viewer unless given a plane normal.
        /// Keep bars at least ~0.15° wide (0.03 m at 10 m): thinner ones crawl, the headset has no MSAA.
        /// </summary>
        public class Drawing
        {
            readonly List<Vector3> _v = new();
            readonly List<int> _t = new();

            /// <summary>A bar from a to b, lying in the plane whose normal is `normal` (default: facing the viewer).</summary>
            public Drawing Add(Vector3 a, Vector3 b, float width, Vector3? normal = null)
            {
                var along = b - a;
                if (along.sqrMagnitude < 1e-8f) return this;
                var n = normal ?? -(a + b);
                var side = Vector3.Cross(along, n).normalized * (width * 0.5f);
                var ext = along.normalized * (width * 0.5f);
                int i = _v.Count;
                _v.Add(a - ext - side); _v.Add(a - ext + side); _v.Add(b + ext + side); _v.Add(b + ext - side);
                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2); _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
                return this;
            }

            public Drawing Poly(IList<Vector3> p, float width, Vector3? normal = null)
            {
                for (int i = 0; i + 1 < p.Count; i++) Add(p[i], p[i + 1], width, normal);
                return this;
            }

            /// <summary>An arc of a circle centred at c in the plane of u, v (unit vectors), from one angle to another (degrees).</summary>
            public Drawing Arc(Vector3 c, Vector3 u, Vector3 v, float r, float fromDeg, float toDeg, float width, int segments = 48, Vector3? normal = null)
            {
                var p = new List<Vector3>(segments + 1);
                for (int i = 0; i <= segments; i++)
                {
                    float a = Mathf.Lerp(fromDeg, toDeg, i / (float)segments) * Mathf.Deg2Rad;
                    p.Add(c + u * (Mathf.Cos(a) * r) + v * (Mathf.Sin(a) * r));
                }
                return Poly(p, width, normal);
            }

            public Drawing Circle(Vector3 c, Vector3 u, Vector3 v, float r, float width, int segments = 64, Vector3? normal = null)
                => Arc(c, u, v, r, 0f, 360f, width, segments, normal);

            /// <summary>A rectangle in a vertical plane: a and b are opposite corners.</summary>
            public Drawing Rect(Vector3 a, Vector3 b, float width, Vector3? normal = null)
            {
                var up = Vector3.up * (b.y - a.y);
                return Poly(new[] { a, a + up, b, b - up, a }, width, normal);
            }

            /// <summary>A hand-drawn line (chalk): a few segments that wander a centimetre or two.</summary>
            public Drawing Wobbly(Vector3 a, Vector3 b, float width, int seed = 1, Vector3? normal = null)
            {
                var rng = new System.Random(seed);
                var p = new List<Vector3>();
                for (int i = 0; i <= 6; i++) p.Add(Vector3.Lerp(a, b, i / 6f) + Vector3.up * (((float)rng.NextDouble() - 0.5f) * 0.05f));
                return Poly(p, width, normal);
            }

            /// <summary>A dimension line between a and b, drawn `offset` metres out along `outward`: extension
            /// lines, the line and an arrowhead at each end.</summary>
            public Drawing Dimension(Vector3 a, Vector3 b, Vector3 outward, float offset, float width = 0.025f, Vector3? normal = null)
            {
                Add(a - outward * 0.15f, a + outward * offset, width, normal);
                Add(b - outward * 0.15f, b + outward * offset, width, normal);
                var a2 = a + outward * offset * 0.6f; var b2 = b + outward * offset * 0.6f;
                Add(a2, b2, width, normal);
                var along = (b2 - a2).normalized;
                foreach (var (p, d) in new[] { (a2, along), (b2, -along) })
                {
                    Add(p, p + d * 0.35f + outward * 0.12f, width, normal);
                    Add(p, p + d * 0.35f - outward * 0.12f, width, normal);
                }
                return this;
            }

            public Renderer Build(Color color, Transform parent = null)
            {
                var mesh = new Mesh { name = "Drawing", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(_v);
                mesh.SetTriangles(_t, 0);
                mesh.RecalculateBounds();
                return Show("Drawing", mesh, Paint(color), parent);
            }
        }

        // ---------------- far words ----------------

        /// <summary>Faint far text (chalk words, a sign, a dimension). Only characters that appear in a script get
        /// into the font atlas, so write the words as string literals in the course.</summary>
        public static TextMeshPro Words(string text, Board board, float x, float y, float degrees, Color color, float alpha, float distance, bool left = false, Transform parent = null)
        {
            var t = WorldKit.Text(text, parent != null ? parent : Root, board.P(x, y, 0.02f), Art.SizeAt(distance, degrees), color);
            t.transform.localRotation = board.facing;
            if (left) t.alignment = TextAlignmentOptions.Left;
            t.alpha = alpha;
            return t;
        }

        // ---------------- light: discs, shafts, an arc across the sky ----------------

        /// <summary>
        /// A disc in the sky (a sun, a moon, a planet), `degrees` across, with a soft halo around it (`glow` =
        /// halo alpha, 0 = none). Not fogged. Keep it muted: it is far, not a lamp; never brighter than ~0.6.
        /// </summary>
        public static Transform Disc(float azimuth, float elevation, float distance, float degrees, Color color, float glow = 0.12f, Transform parent = null)
            => DiscAt(Dir(azimuth, elevation) * distance, degrees, color, glow, parent);

        static Transform DiscAt(Vector3 localPos, float degrees, Color color, float glow, Transform parent)
        {
            var root = new GameObject("Disc").transform;
            root.SetParent(parent != null ? parent : Root, false);
            root.localPosition = localPos;
            root.localRotation = Quaternion.LookRotation(localPos.normalized, Vector3.up);
            float size = 2f * localPos.magnitude * Mathf.Tan(degrees * 0.5f * Mathf.Deg2Rad);
            Art.Plate(root, Vector3.zero, size, size, size * 0.5f, color, color);
            if (glow > 0f)
            {
                var m = Art.Additive(new Color(color.r, color.g, color.b, glow));
                Quad("Glow", new Vector3(0, 0, 0.5f), Quaternion.identity, size * 5f, size * 5f, m, root);
            }
            return root;
        }

        /// <summary>
        /// The path of something across the sky — the sun's day arc: rising at `facing` − 90°, highest (`peak`
        /// degrees up) at `facing`, setting at `facing` + 90°, `distance` away, drawn as a faint line (width 0 =
        /// no line). Put a disc on it with <see cref="DiscOnPath"/>; raise or lower the whole arc with
        /// <see cref="SetPeak"/> (summer sun high, winter sun low).
        /// </summary>
        public static Transform SkyPath(float facing, float peak, float distance, Color color, float width = 0.06f, Transform parent = null)
        {
            var pivot = new GameObject("Sky Path").transform;
            pivot.SetParent(parent != null ? parent : Root, false);
            pivot.localRotation = Quaternion.Euler(0f, facing, 0f) * Quaternion.Euler(-peak, 0f, 0f);
            var info = pivot.gameObject.AddComponent<VistaPath>();
            info.facing = facing; info.peak = peak; info.distance = distance;
            if (width > 0f) new Drawing().Arc(Vector3.zero, Vector3.left, Vector3.forward, distance, 0f, 180f, width, 96).Build(color, pivot);
            return pivot;
        }

        /// <summary>A disc on a sky path: t = 0 rising, 0.5 at the top, 1 setting.</summary>
        public static Transform DiscOnPath(Transform path, float t, float degrees, Color color, float glow = 0.12f)
        {
            var info = path.GetComponent<VistaPath>();
            return DiscAt(PathPoint(info.distance, t), degrees, color, glow, path);
        }

        /// <summary>Move a disc along its path to t (0 rising, 0.5 top, 1 setting) over `seconds`.</summary>
        public static void MoveOnPath(Transform disc, float t, float seconds = 2f)
        {
            var info = disc.parent.GetComponent<VistaPath>();
            var from = disc.localPosition;
            var to = PathPoint(info.distance, t);
            Tween(seconds, k =>
            {
                var p = Vector3.Slerp(from, to, k);
                disc.localPosition = p;
                disc.localRotation = Quaternion.LookRotation(p.normalized, Vector3.up);
            });
        }

        static Vector3 PathPoint(float distance, float t)
        {
            float a = Mathf.Clamp01(t) * Mathf.PI;
            return new Vector3(-Mathf.Cos(a), 0f, Mathf.Sin(a)) * distance;
        }

        /// <summary>Tilt a sky path so its top is `peak` degrees up, over `seconds`.</summary>
        public static void SetPeak(Transform path, float peak, float seconds = 2f)
        {
            var info = path.GetComponent<VistaPath>();
            float from = info.peak;
            info.peak = peak;
            Tween(seconds, k => path.localRotation = Quaternion.Euler(0f, info.facing, 0f) * Quaternion.Euler(-Mathf.Lerp(from, peak, k), 0f, 0f));
        }

        /// <summary>A broad soft shaft of light (through water, a window, a canopy), `distance` away, leaning
        /// `lean` degrees; it sways a degree or two and breathes on its own. Use at most a handful (transparent).</summary>
        public static Transform Shaft(float azimuth, float distance, float width, float height, Color color, float alpha = 0.12f, float lean = 10f, float centre = 5f, Transform parent = null)
        {
            var d = Dir(azimuth);
            var rot = Quaternion.LookRotation(d, Vector3.up) * Quaternion.Euler(0f, 0f, lean);
            var m = Art.Additive(new Color(color.r, color.g, color.b, alpha));
            var r = Quad("Shaft", d * distance + Vector3.up * (Ground + centre), rot, width, height, m, parent);
            Sway(r.transform, 1.6f, 30f);
            Breathe(r, 48f, 0.75f, 1f);
            return r.transform;
        }

        // ---------------- motes ----------------

        /// <summary>A field of motes around the viewer (dust, pollen, fireflies, snow, leaves, sea snow).</summary>
        public static ParticleSystem Motes(MoteStyle style, float height = 1.5f, Transform parent = null)
        {
            var go = new GameObject("Motes");
            go.transform.SetParent(parent != null ? parent : Root, false);
            go.transform.localPosition = Vector3.up * (Ground + height);
            var ps = go.AddComponent<ParticleSystem>();
            Configure(ps, style);
            ps.Play();
            return ps;
        }

        /// <summary>Set a particle system up as a mote field (WorldSetup uses this for the theme's middle layer).</summary>
        public static void Configure(ParticleSystem ps, MoteStyle s)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.duration = 30f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(s.life.x, s.life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.006f, 0.03f);
            main.maxParticles = s.max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = s.rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = s.radius;
            shape.radiusThickness = 0.72f;
            shape.randomDirectionAmount = 1f;
            shape.scale = new Vector3(1f, s.flatten, 1f);
            Restyle(ps, s);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Resources.Load<Material>("WorldSpark");
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>Change a running mote field's colours, size, rise, wander and blinking (not its count or reach).</summary>
        public static void Restyle(ParticleSystem ps, MoteStyle s)
        {
            var main = ps.main;
            main.startSize = new ParticleSystem.MinMaxCurve(s.size.x, s.size.y);
            main.startColor = new ParticleSystem.MinMaxGradient(s.a, s.b);
            var vel = ps.velocityOverLifetime;
            vel.enabled = s.rise != 0f;
            vel.space = ParticleSystemSimulationSpace.World;
            // all three axes in the same mode (two constants), or Unity rejects the curves
            vel.x = new ParticleSystem.MinMaxCurve(-0.004f, 0.004f);
            vel.y = new ParticleSystem.MinMaxCurve(s.rise * 0.6f, s.rise * 1.4f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.004f, 0.004f);
            var noise = ps.noise;
            noise.enabled = s.wander > 0f;
            noise.strength = s.wander;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.04f;
            noise.octaveCount = 1;
            noise.quality = ParticleSystemNoiseQuality.Low;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                s.blink
                    ? new[]   // glow up and down a few times in a life, slowly (fireflies)
                    {
                        new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.15f, 0.32f),
                        new GradientAlphaKey(0.9f, 0.5f), new GradientAlphaKey(0.1f, 0.68f), new GradientAlphaKey(1f, 0.84f), new GradientAlphaKey(0f, 1f),
                    }
                    : new[]
                    {
                        new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0.45f, 0.5f),
                        new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f),
                    });
            col.color = g;
        }

        // ---------------- slow loops ----------------

        static VistaClock Clock
        {
            get
            {
                if (s_Clock == null)
                {
                    var host = Root.gameObject;
                    s_Clock = host.GetComponent<VistaClock>();
                    if (s_Clock == null) s_Clock = host.AddComponent<VistaClock>();
                }
                return s_Clock;
            }
        }

        /// <summary>Turn around the vertical axis forever (degrees per second; keep under ~0.5).</summary>
        public static void Turn(Transform t, float degreesPerSecond) => Clock.turns.Add((t, degreesPerSecond));

        /// <summary>Lean back and forth by ± `degrees` about the forward axis, once every `period` seconds.</summary>
        public static void Sway(Transform t, float degrees, float period)
            => Clock.sways.Add((t, t.localRotation, degrees, period, UnityEngine.Random.value * 6.283f));

        /// <summary>Brighten and dim between `low` and `high` × its colour, once every `period` seconds.</summary>
        public static void Breathe(Renderer r, float period, float low = 0.7f, float high = 1f)
        {
            var m = r.sharedMaterial;
            Clock.breaths.Add((m, period, low, high, UnityEngine.Random.value * 6.283f));
            Clock.bases[m] = ColorOf(m);
        }

        /// <summary>Run step(0 → 1) over `seconds` (eased), on the far layer's clock.</summary>
        public static Coroutine Tween(float seconds, Action<float> step) => Clock.StartCoroutine(Run(seconds, step));

        static IEnumerator Run(float seconds, Action<float> step)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                step(Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }
            step(1f);
        }

        /// <summary>Fade everything under `target` (its own and its children's materials) to colour `to` over
        /// `seconds`; alpha is kept. Discs, panels, cut-outs, silhouettes, drawings, words.</summary>
        public static Coroutine Tint(Component target, Color to, float seconds = 2.5f)
        {
            var mats = new List<Material>();
            foreach (var r in target.GetComponentsInChildren<Renderer>(true)) mats.Add(r.sharedMaterial);
            var texts = target.GetComponentsInChildren<TextMeshPro>(true);
            var from = new List<Color>();
            foreach (var m in mats) from.Add(Clock.bases.TryGetValue(m, out var b) ? b : ColorOf(m));
            var textFrom = new List<Color>();
            foreach (var t in texts) textFrom.Add(t.color);
            return Tween(seconds, k =>
            {
                for (int i = 0; i < mats.Count; i++)
                {
                    if (mats[i] == null) continue;
                    var c = Color.Lerp(from[i], to, k);
                    c.a = from[i].a;
                    if (Clock.bases.ContainsKey(mats[i])) Clock.bases[mats[i]] = c;
                    else SetColorOf(mats[i], c);
                }
                for (int i = 0; i < texts.Length; i++)
                {
                    var c = Color.Lerp(textFrom[i], to, k);
                    c.a = textFrom[i].a;
                    texts[i].color = c;
                }
            });
        }

        static Color ColorOf(Material m) => m.HasProperty(BaseColor) ? m.GetColor(BaseColor) : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
        static void SetColorOf(Material m, Color c)
        {
            if (m.HasProperty(BaseColor)) m.SetColor(BaseColor, c);
            else if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        // ---------------- the sky, ambient light and fog at run time ----------------

        static Material SkyMaterial
        {
            get
            {
                if (s_Sky == null && RenderSettings.skybox != null)
                {
                    s_Sky = new Material(RenderSettings.skybox) { name = "Sky (lesson)" };   // a copy: never edit the asset
                    RenderSettings.skybox = s_Sky;
                }
                return s_Sky;
            }
        }

        /// <summary>Fade a sky colour (Sky.shader: "_Zenith", "_Horizon", "_Nadir", "_Cool", "_Warm", "_MotifA",
        /// "_MotifB") to `to` over `seconds`. For a Ridge sky, _MotifB is the near ground and _MotifA the far range.</summary>
        public static void SkyColor(string property, Color to, float seconds = 2.5f)
        {
            var m = SkyMaterial;
            if (m == null || !m.HasProperty(property)) return;
            var from = m.GetColor(property);
            Tween(seconds, k => m.SetColor(property, Color.Lerp(from, to, k)));
        }

        /// <summary>Fade a sky number ("_HazeAmount", "_StarAmount", "_MotifAmount", "_Exponent") over `seconds`.</summary>
        public static void SkyFloat(string property, float to, float seconds = 2.5f)
        {
            var m = SkyMaterial;
            if (m == null || !m.HasProperty(property)) return;
            float from = m.GetFloat(property);
            Tween(seconds, k => m.SetFloat(property, Mathf.Lerp(from, to, k)));
        }

        /// <summary>Fade the three ambient colours (and the fog colour, if given) over `seconds`.</summary>
        public static void Ambient(Color sky, Color equator, Color ground, Color? fog = null, float seconds = 2.5f)
        {
            Color s0 = RenderSettings.ambientSkyColor, e0 = RenderSettings.ambientEquatorColor, g0 = RenderSettings.ambientGroundColor, f0 = RenderSettings.fogColor;
            Tween(seconds, k =>
            {
                RenderSettings.ambientSkyColor = Color.Lerp(s0, sky, k);
                RenderSettings.ambientEquatorColor = Color.Lerp(e0, equator, k);
                RenderSettings.ambientGroundColor = Color.Lerp(g0, ground, k);
                if (fog.HasValue) RenderSettings.fogColor = Color.Lerp(f0, fog.Value, k);
            });
        }
    }

    /// <summary>How a field of motes looks and moves (Vista.Motes, Look.motes).</summary>
    public sealed class MoteStyle
    {
        public Color a = new Color(0.55f, 0.66f, 0.90f, 0.60f), b = new Color(0.84f, 0.76f, 0.62f, 0.34f);
        public int max = 200;                                       // alive at once (keep the whole scene ≤ 300)
        public float rate = 8f;                                     // born per second
        public float radius = 11f;                                  // how far out they reach (stay beyond ~3 m)
        public float flatten = 1f;                                  // <1: a low layer (fireflies over grass)
        public Vector2 size = new Vector2(0.010f, 0.030f);          // metres
        public Vector2 life = new Vector2(18f, 32f);                // seconds
        public float rise;                                          // metres per second, + up / − down (snow ≈ −0.05)
        public float wander;                                        // noise strength (fireflies ≈ 0.05)
        public bool blink;                                          // glow up and down a few times in a life

        public MoteStyle With(Action<MoteStyle> change)
        {
            var s = (MoteStyle)MemberwiseClone();
            change(s);
            return s;
        }
    }

    /// <summary>Bookkeeping for a sky path (Vista.SkyPath).</summary>
    public class VistaPath : MonoBehaviour
    {
        public float facing, peak, distance;
    }

    /// <summary>Runs the far layer's slow loops and tweens (Vista.Turn / Sway / Breathe / Tween / Tint).</summary>
    public class VistaClock : MonoBehaviour
    {
        internal readonly List<(Transform t, float speed)> turns = new();
        internal readonly List<(Transform t, Quaternion rest, float degrees, float period, float phase)> sways = new();
        internal readonly List<(Material m, float period, float low, float high, float phase)> breaths = new();
        internal readonly Dictionary<Material, Color> bases = new();

        void Update()
        {
            float dt = Time.deltaTime, time = Time.time;
            foreach (var (t, speed) in turns) if (t != null) t.Rotate(0f, speed * dt, 0f, Space.Self);
            foreach (var s in sways)
                if (s.t != null) s.t.localRotation = s.rest * Quaternion.Euler(0f, 0f, s.degrees * Mathf.Sin(time * 6.283f / s.period + s.phase));
            foreach (var b in breaths)
            {
                if (b.m == null || !bases.TryGetValue(b.m, out var c)) continue;
                float k = Mathf.Lerp(b.low, b.high, 0.5f + 0.5f * Mathf.Sin(time * 6.283f / b.period + b.phase));
                var col = b.m.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";
                b.m.SetColor(col, new Color(c.r * k, c.g * k, c.b * k, c.a));
            }
        }
    }
}
