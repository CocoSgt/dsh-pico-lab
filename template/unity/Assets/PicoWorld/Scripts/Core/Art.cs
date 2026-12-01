using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace PicoWorld
{
    /// <summary>
    /// The lesson's one visual language (see ART.md): palette, type scale, materials and the few shared
    /// building blocks every chapter draws with. Chapters should not invent colours or materials of their own.
    ///
    /// Bloom rule (the render target is LDR): bloom only catches pixels whose brightest channel is above ~0.95.
    /// Everything built here stays at or below 0.86 unless it goes through <see cref="Lit"/> — so text never
    /// washes out, and only thin "light" elements (rules, lines, small dots) glow.
    /// </summary>
    public static class Art
    {
        // ---------------- palette ----------------

        /// <summary>Background ink. Never put large surfaces brighter than Slate on it.</summary>
        public static readonly Color Void = new Color(0.020f, 0.027f, 0.050f);
        /// <summary>The body of every token tile, panel and instrument: dark blue-grey, matte.</summary>
        public static readonly Color Slate = new Color(0.170f, 0.205f, 0.285f);
        /// <summary>A lifted / hovered slate, and the fill of secondary bars.</summary>
        public static readonly Color SlateHi = new Color(0.260f, 0.310f, 0.410f);
        /// <summary>Hairlines: borders, axes, grids, connectors that are structure rather than content.</summary>
        public static readonly Color Line = new Color(0.330f, 0.390f, 0.520f);

        /// <summary>Primary text: warm paper white (deliberately below the bloom threshold).</summary>
        public static readonly Color Paper = new Color(0.860f, 0.840f, 0.790f);
        /// <summary>Secondary text: captions, axis labels, values.</summary>
        public static readonly Color Mist = new Color(0.600f, 0.650f, 0.740f);
        /// <summary>Tertiary text: footnotes, “示意” disclaimers, inactive items.</summary>
        public static readonly Color Dim = new Color(0.400f, 0.445f, 0.540f);

        /// <summary>Lamp amber — the single focus colour: what you should look at / touch now, what was chosen.</summary>
        public static readonly Color Amber = new Color(1.000f, 0.700f, 0.330f);
        /// <summary>Azure — the model's own data: vectors, weights, probabilities, flow.</summary>
        public static readonly Color Azure = new Color(0.430f, 0.660f, 1.000f);
        /// <summary>Jade — correct, converged, lower loss; first category colour.</summary>
        public static readonly Color Jade = new Color(0.360f, 0.780f, 0.650f);
        /// <summary>Vermilion — error, loss, the wrong guess. Use sparingly.</summary>
        public static readonly Color Vermilion = new Color(0.900f, 0.400f, 0.310f);
        /// <summary>Violet — the second data series (negative values, another attention head, a third category).</summary>
        public static readonly Color Violet = new Color(0.640f, 0.560f, 0.940f);

        /// <summary>Colour as light: brightest channel pushed to 1 so bloom catches it. Thin elements only.</summary>
        public static Color Lit(Color c)
        {
            float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (m < 1e-4f) return c;
            return new Color(c.r / m, c.g / m, c.b / m, c.a);
        }

        /// <summary>Colour as pigment: brightest channel held at or under 0.86, so it never blooms. Text, fills.</summary>
        public static Color Ink(Color c)
        {
            float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (m <= 0.86f) return c;
            float k = 0.86f / m;
            return new Color(c.r * k, c.g * k, c.b * k, c.a);
        }

        /// <summary>An accent mixed into slate: the fill of a tile / bar that "is" that colour without glowing.</summary>
        public static Color Tinted(Color accent, float amount = 1f)
            => Color.Lerp(Slate, new Color(accent.r * 0.46f, accent.g * 0.46f, accent.b * 0.46f), Mathf.Clamp01(amount));

        public static Color A(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);

        // ---------------- type scale ----------------
        // TextMeshPro world text: fontSize 1 ≈ 10 cm tall glyphs. Sizes below are tuned per viewing distance.
        // Floor for Chinese on this headset: 1.3° of visual angle — use SizeAt() when in doubt.

        /// <summary>Font size that makes a glyph subtend `degrees` at `distance` metres.</summary>
        public static float SizeAt(float distance, float degrees) => 10f * distance * Mathf.Tan(degrees * Mathf.Deg2Rad);

        // within reach (≈ 0.38 m)
        public const float TileChar = 0.28f;     // the character on a token tile
        public const float ReachBody = 0.13f;    // values, percentages, short labels next to a prop
        public const float ReachSmall = 0.095f;  // smallest allowed at arm's length (ids, ticks)
        // reading distance (≈ 0.85 m)
        public const float ReadTitle = 0.42f;    // the one headline of a scene (a formula, a sentence)
        public const float ReadBody = 0.26f;     // labels of things at reading distance
        public const float ReadSmall = 0.20f;    // smallest allowed: notes, “示意”, units

        // ---------------- materials ----------------

        static Material s_Solid, s_Glass, s_Flat, s_Add, s_Plate, s_PlateTop;

        static Material Tpl(ref Material slot, string res, string shader)
        {
            if (slot == null) slot = Resources.Load<Material>(res);
            if (slot == null)
            {
                var sh = Shader.Find(shader);
                if (sh != null) slot = new Material(sh);
            }
            return slot;
        }

        /// <summary>
        /// Matte lit solid (URP Lit, no specular). `self` is how much of its own colour it emits regardless of
        /// light. At the house default a face turned to the viewer shows ≈ 85 % of the colour you pass and a
        /// face turned up to the lamp ≈ 110 % — forms read by shading, colours stay put when you turn around.
        /// The colour is capped at 0.8 so even the lit top of a solid stays under the bloom threshold.
        /// </summary>
        public static Material Solid(Color c, float self = 0.8f)
        {
            var m = new Material(Tpl(ref s_Solid, "WorldGlow", "Universal Render Pipeline/Lit"));
            Paint(m, c, self);
            return m;
        }

        /// <summary>Re-colour a Solid() material (same rule as Solid).</summary>
        public static void Paint(Material m, Color c, float self = 0.8f)
        {
            float peak = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (peak > 0.8f) { float k = 0.8f / peak; c = new Color(c.r * k, c.g * k, c.b * k, c.a); }
            m.SetColor("_BaseColor", c);
            m.SetColor("_EmissionColor", Emit(c, self));
        }

        /// <summary>
        /// An emission value that shows as `c × k` on screen. _EmissionColor is an HDR property, which Unity
        /// does NOT convert from sRGB in a linear-space project (unlike _BaseColor) — passing the palette
        /// colour straight in makes every solid two to three times lighter and greyer than the palette says.
        /// </summary>
        public static Color Emit(Color c, float k = 1f)
        {
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) c = c.linear;
            return new Color(c.r * k, c.g * k, c.b * k, 1f);
        }

        /// <summary>See-through lit surface (panes, zones). Keep alpha low and never stack more than three deep.</summary>
        public static Material Glass(Color c, float alpha = 0.16f, float self = 0.35f)
        {
            var m = new Material(Tpl(ref s_Glass, "WorldGlass", "Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", new Color(c.r, c.g, c.b, alpha));
            // URP blends a lit transparent premultiplied and adds emission on top in full, so the emission is
            // scaled by alpha here; for a flat see-through card prefer Plate (unlit, true alpha).
            m.SetColor("_EmissionColor", Emit(c, self * alpha));
            return m;
        }

        /// <summary>Unlit opaque colour: lines, rules, bars of light, anything that must look the same from all sides.</summary>
        public static Material Flat(Color c)
        {
            var m = new Material(Tpl(ref s_Flat, "WorldLine", "Universal Render Pipeline/Unlit"));
            m.SetColor("_BaseColor", c);
            return m;
        }

        /// <summary>Additive unlit (the particle material): fading lines and soft light. Fade by lowering alpha.</summary>
        public static Material Additive(Color c)
        {
            var m = new Material(Tpl(ref s_Add, "WorldSpark", "Universal Render Pipeline/Particles/Unlit"));
            m.SetColor("_BaseColor", c);
            return m;
        }

        // ---------------- meshes ----------------

        static readonly Dictionary<long, Mesh> s_Slabs = new();

        /// <summary>
        /// A box with rounded corners in its XY outline (flat front and back), centred on the origin, front
        /// facing −Z like text. Cached by size, so identical tiles share one mesh.
        /// </summary>
        public static Mesh SlabMesh(float w, float h, float d, float r)
        {
            r = Mathf.Clamp(r, 0.0005f, Mathf.Min(w, h) * 0.5f - 0.0001f);
            long key = Q(w) | (Q(h) << 15) | (Q(d) << 30) | (Q(r) << 45);
            if (s_Slabs.TryGetValue(key, out var cached) && cached != null) return cached;

            const int seg = 5;
            var ring = new List<Vector2>();
            var ringN = new List<Vector2>();
            var corner = new[] { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(-1, -1), new Vector2(1, -1) };
            for (int c = 0; c < 4; c++)
            {
                var centre = new Vector2(corner[c].x * (w * 0.5f - r), corner[c].y * (h * 0.5f - r));
                for (int s = 0; s <= seg; s++)
                {
                    float a = (c * 90f + s * 90f / seg) * Mathf.Deg2Rad;
                    var n = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    ring.Add(centre + n * r);
                    ringN.Add(n);
                }
            }
            int nR = ring.Count;
            var v = new List<Vector3>();
            var nrm = new List<Vector3>();
            var tri = new List<int>();
            float zf = -d * 0.5f, zb = d * 0.5f;

            // front and back faces (fans)
            int f0 = v.Count;
            v.Add(new Vector3(0, 0, zf)); nrm.Add(Vector3.back);
            for (int i = 0; i < nR; i++) { v.Add(new Vector3(ring[i].x, ring[i].y, zf)); nrm.Add(Vector3.back); }
            for (int i = 0; i < nR; i++) { tri.Add(f0); tri.Add(f0 + 1 + (i + 1) % nR); tri.Add(f0 + 1 + i); }
            int b0 = v.Count;
            v.Add(new Vector3(0, 0, zb)); nrm.Add(Vector3.forward);
            for (int i = 0; i < nR; i++) { v.Add(new Vector3(ring[i].x, ring[i].y, zb)); nrm.Add(Vector3.forward); }
            for (int i = 0; i < nR; i++) { tri.Add(b0); tri.Add(b0 + 1 + i); tri.Add(b0 + 1 + (i + 1) % nR); }

            // rim
            int s0 = v.Count;
            for (int i = 0; i < nR; i++)
            {
                var n3 = new Vector3(ringN[i].x, ringN[i].y, 0);
                v.Add(new Vector3(ring[i].x, ring[i].y, zf)); nrm.Add(n3);
                v.Add(new Vector3(ring[i].x, ring[i].y, zb)); nrm.Add(n3);
            }
            for (int i = 0; i < nR; i++)
            {
                int pf = s0 + i * 2, pb = pf + 1, qf = s0 + ((i + 1) % nR) * 2, qb = qf + 1;
                tri.Add(pf); tri.Add(qb); tri.Add(pb);
                tri.Add(pf); tri.Add(qf); tri.Add(qb);
            }

            var mesh = new Mesh { name = "Slab" };
            mesh.SetVertices(v);
            mesh.SetNormals(nrm);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            s_Slabs[key] = mesh;
            return mesh;
        }

        static long Q(float metres) => (long)Mathf.Clamp(Mathf.RoundToInt(metres * 10000f), 0, 32767);

        // ---------------- building blocks ----------------

        /// <summary>A rounded matte slab (the standard solid). Size in metres, in the parent's local space.</summary>
        public static Renderer Slab(Transform parent, Vector3 localPos, float w, float h, float d, Color color, float radius = -1f)
        {
            var go = new GameObject("Slab");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = SlabMesh(w, h, d, radius < 0 ? Mathf.Min(w, h) * 0.16f : radius);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Solid(color);
            NoShadows(r);
            return r;
        }

        /// <summary>Change a Slab()'s size (swaps in the cached mesh for the new size).</summary>
        public static void ResizeSlab(Renderer slab, float w, float h, float d, float radius = -1f)
        {
            var mf = slab.GetComponent<MeshFilter>();
            if (mf != null) mf.sharedMesh = SlabMesh(w, h, d, radius < 0 ? Mathf.Min(w, h) * 0.16f : radius);
        }

        /// <summary>A plain primitive without collider or shadows, scaled to size. For bars, posts, dots.</summary>
        public static Renderer Prim(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            NoShadows(r);
            return r;
        }

        public static void NoShadows(Renderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>
        /// The token tile: slate slab, paper-white character, and a thin rule of light under the character that
        /// carries the tile's state. The body is the first renderer (Grabbable brightens the first one it finds).
        /// </summary>
        public static Tile Tile(Transform parent, string text, Vector3 localPos, float w, float h, float d, float fontSize = TileChar)
        {
            var go = new GameObject("Tile " + text);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var t = go.AddComponent<Tile>();
            t.Build(text, w, h, d, fontSize);
            return t;
        }

        /// <summary>A flat rounded card (see Plate.shader). Faces −Z like text; put text 1–2 mm in front of it.</summary>
        public static Plate Plate(Transform parent, Vector3 localPos, float w, float h, float radius, Color fill, Color border, bool onTop = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Plate";
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var r = go.GetComponent<Renderer>();
            NoShadows(r);
            var m = new Material(onTop
                ? Tpl(ref s_PlateTop, "WorldPlateTop", "PicoWorld/Plate")
                : Tpl(ref s_Plate, "WorldPlate", "PicoWorld/Plate"));
            if (onTop)
            {
                m.SetFloat("_ZTest", (float)CompareFunction.Always);
                m.SetFloat("_ZWrite", 0);
                m.renderQueue = 3990;
            }
            r.sharedMaterial = m;
            var p = go.AddComponent<Plate>();
            p.Init(m, w, h, radius, fill, border);
            return p;
        }

        /// <summary>A hairline / rule: a very thin flat bar (unlit). Use Lit(colour) to make it a line of light.</summary>
        public static Renderer Rule(Transform parent, Vector3 localPos, float length, float thickness, Color c)
            => Prim(PrimitiveType.Cube, parent, localPos, new Vector3(length, thickness, thickness), Flat(c));

        /// <summary>A LineRenderer set up the house way: local space, rounded caps, unlit, no shadows.</summary>
        public static LineRenderer Stroke(Transform parent, float width, Color c, bool additive = false)
        {
            var go = new GameObject("Stroke");
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.widthMultiplier = width;
            lr.numCapVertices = 4;
            lr.numCornerVertices = 2;
            lr.alignment = LineAlignment.View;
            lr.textureMode = LineTextureMode.Stretch;
            // URP Unlit ignores vertex colours, so an opaque stroke carries its colour in the material;
            // an additive one (particle shader) is tinted — and faded — through its vertex colour.
            lr.sharedMaterial = additive ? Additive(Color.white) : Flat(c);
            lr.startColor = lr.endColor = additive ? c : Color.white;
            NoShadows(lr);
            return lr;
        }

        /// <summary>Text in the house style: paper white by default, colour held under the bloom threshold.</summary>
        public static TextMeshPro Label(string content, Transform parent, Vector3 localPos, float size, Color? color = null,
            TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var t = WorldKit.Text(content, parent, localPos, size, Ink(color ?? Paper));
            t.alignment = align;
            return t;
        }

        /// <summary>
        /// Text on its own small dark plate — for a read-out that has to stay legible over busy geometry.
        /// The plate is a child of the text and follows its alpha only if you fade through <see cref="Chip.SetAlpha"/>.
        /// </summary>
        public static Chip Chip(string content, Transform parent, Vector3 localPos, float size, Color? color = null)
        {
            var t = Label(content, parent, localPos, size, color);
            var chip = t.gameObject.AddComponent<Chip>();
            chip.Build(t);
            return chip;
        }

        // ---------------- motion ----------------
        // House rule: things arrive by fading in while settling a short distance (ease-out, no bounce),
        // and leave faster than they came. 0.35–0.6 s in, 0.25–0.4 s out.

        public static float EaseOut(float x) { x = Mathf.Clamp01(x); return 1f - (1f - x) * (1f - x) * (1f - x); }
        public static float EaseIn(float x) { x = Mathf.Clamp01(x); return x * x * x; }

        public static IEnumerator Tween(float dur, System.Action<float> step)
        {
            for (float t = 0; t < 1f; t += Time.deltaTime / Mathf.Max(dur, 1e-4f)) { step(t); yield return null; }
            step(1f);
        }

        /// <summary>Arrive: rise `rise` metres into place and grow from 92 % while the texts under it fade in.</summary>
        public static IEnumerator Arrive(Transform tr, float dur = 0.45f, float rise = 0.012f)
        {
            if (tr == null) yield break;
            var to = tr.localPosition;
            var s = tr.localScale;
            var texts = tr.GetComponentsInChildren<TextMeshPro>();
            var alphas = new float[texts.Length];
            for (int i = 0; i < texts.Length; i++) alphas[i] = texts[i].alpha;
            yield return Tween(dur, k =>
            {
                if (tr == null) return;
                float e = EaseOut(k);
                tr.localPosition = to + Vector3.down * (rise * (1f - e));
                tr.localScale = s * Mathf.Lerp(0.92f, 1f, e);
                for (int i = 0; i < texts.Length; i++) if (texts[i] != null) texts[i].alpha = alphas[i] * e;
            });
        }

        /// <summary>Leave: shrink slightly and fade the texts; the object is deactivated at the end.</summary>
        public static IEnumerator Leave(Transform tr, float dur = 0.3f)
        {
            if (tr == null) yield break;
            var s = tr.localScale;
            var texts = tr.GetComponentsInChildren<TextMeshPro>();
            var alphas = new float[texts.Length];
            for (int i = 0; i < texts.Length; i++) alphas[i] = texts[i].alpha;
            yield return Tween(dur, k =>
            {
                if (tr == null) return;
                float e = EaseIn(k);
                tr.localScale = s * (1f - e);
                for (int i = 0; i < texts.Length; i++) if (texts[i] != null) texts[i].alpha = alphas[i] * (1f - e);
            });
            if (tr != null) { tr.gameObject.SetActive(false); tr.localScale = s; }
        }

        /// <summary>The calm "look here" breath for something waiting to be touched: 0..1, about one cycle per 2.4 s.</summary>
        public static float Breath(float phase = 0f) => 0.5f + 0.5f * Mathf.Sin((Time.time + phase) * 2.6f);
    }

    /// <summary>
    /// A token tile. State is shown three ways, none of which touches the character's legibility:
    /// the body leans towards an accent (pigment, no glow), a thin rule of light appears under the character,
    /// and the whole tile can be dimmed.
    /// </summary>
    public class Tile : MonoBehaviour
    {
        public Renderer body;
        public TextMeshPro label;
        public Renderer rule;
        public float W { get; private set; }
        public float H { get; private set; }
        public float D { get; private set; }

        Material _body, _rule;
        Color _accent = Art.Amber;
        float _tint, _ruleAmount, _dim;

        internal void Build(string text, float w, float h, float d, float fontSize)
        {
            W = w; H = h; D = d;
            body = Art.Slab(transform, Vector3.zero, w, h, d, Art.Slate, Mathf.Min(w, h) * 0.14f);
            _body = body.material;
            label = Art.Label(text, transform, new Vector3(0, 0, -d * 0.5f - 0.0015f), fontSize);
            rule = Art.Prim(PrimitiveType.Cube, transform, new Vector3(0, -h * 0.5f + h * 0.11f, -d * 0.5f - 0.0006f),
                new Vector3(w * 0.5f, Mathf.Max(0.0012f, h * 0.03f), 0.0008f), Art.Flat(Art.Lit(Art.Amber)));
            _rule = rule.material;
            rule.enabled = false;
        }

        /// <summary>Emission the body has right now (for code that scales it, e.g. Grabbable's hover).</summary>
        public Color BodyEmission => _body.GetColor("_EmissionColor");

        /// <summary>Lean the body towards an accent: 0 = plain slate, 1 = fully that colour (still dark, never glows).</summary>
        public void Tint(Color accent, float amount)
        {
            _accent = accent;
            _tint = Mathf.Clamp01(amount);
            Apply();
        }

        /// <summary>The rule of light under the character: 0 hides it, 1 = full width and brightness.</summary>
        public void Rule(Color accent, float amount)
        {
            _ruleAmount = Mathf.Clamp01(amount);
            rule.enabled = _ruleAmount > 0.01f;
            if (!rule.enabled) return;
            var c = Art.Lit(accent);
            _rule.SetColor("_BaseColor", Color.Lerp(Art.Tinted(accent), c, _ruleAmount));
            var s = rule.transform.localScale;
            s.x = W * Mathf.Lerp(0.2f, 0.5f, _ruleAmount);
            rule.transform.localScale = s;
        }

        /// <summary>Focus = tint + rule together: the standard "this one" highlight.</summary>
        public void Focus(Color accent, float amount)
        {
            Tint(accent, amount * 0.85f);
            Rule(accent, amount);
        }

        /// <summary>Fade the tile into the background: 0 = normal, 1 = barely there (text 25 %, body near void).</summary>
        public void Dim(float amount)
        {
            _dim = Mathf.Clamp01(amount);
            label.alpha = Mathf.Lerp(1f, 0.25f, _dim);
            Apply();
        }

        public void SetText(string text) => label.text = text;

        void Apply()
        {
            var c = Art.Tinted(_accent, _tint);
            c = Color.Lerp(c, Color.Lerp(Art.Void, Art.Slate, 0.45f), _dim);
            Art.Paint(_body, c);
        }
    }

    /// <summary>A rounded card drawn by Plate.shader. Size in metres; alpha multiplies fill and border together.</summary>
    public class Plate : MonoBehaviour
    {
        Material _m;
        public float Width { get; private set; }
        public float Height { get; private set; }

        internal void Init(Material m, float w, float h, float radius, Color fill, Color border)
        {
            _m = m;
            m.SetFloat("_Radius", radius);
            m.SetFloat("_Border", 0.0009f);
            Fill(fill);
            Border(border);
            Size(w, h);
            Alpha(1f);
        }

        public void Size(float w, float h)
        {
            Width = w; Height = h;
            transform.localScale = new Vector3(w, h, 1f);
            _m.SetVector("_Size", new Vector4(w, h, 0, 0));
        }

        public void Fill(Color c) => _m.SetColor("_Color", c);
        public void Border(Color c) => _m.SetColor("_BorderColor", c);
        public void Border(Color c, float width) { _m.SetColor("_BorderColor", c); _m.SetFloat("_Border", width); }
        public void Radius(float r) => _m.SetFloat("_Radius", r);
        public void Alpha(float a) => _m.SetFloat("_Alpha", Mathf.Clamp01(a));
    }

    /// <summary>A label with a dark plate fitted behind it. Call Refit() after changing the text.</summary>
    public class Chip : MonoBehaviour
    {
        public TextMeshPro text;
        public Plate plate;

        internal void Build(TextMeshPro t)
        {
            text = t;
            plate = Art.Plate(t.transform, new Vector3(0, 0, 0.0015f), 0.05f, 0.02f, 0.004f,
                Art.A(Art.Void, 0.82f), Art.A(Art.Line, 0.55f));
            Refit();
        }

        public void Set(string content) { text.text = content; Refit(); }

        public void Refit()
        {
            text.ForceMeshUpdate();
            float em = text.fontSize * 0.1f;
            var b = text.textBounds;
            float w = Mathf.Max(b.size.x, em) + em * 0.9f, h = Mathf.Max(b.size.y, em) + em * 0.45f;
            plate.Size(w, h);
            plate.Radius(Mathf.Min(h * 0.3f, 0.008f));
            plate.transform.localPosition = new Vector3(b.center.x, b.center.y, 0.0015f);
        }

        public void SetAlpha(float a)
        {
            text.alpha = a;
            plate.Alpha(a);
        }
    }
}
