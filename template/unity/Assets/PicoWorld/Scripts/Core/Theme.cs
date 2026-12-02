using System;
using System.Reflection;
using UnityEngine;

namespace PicoWorld
{
    /// <summary>
    /// Five ready-made looks for the space around the viewer (ART.md §6.1). They are starting points: a lesson
    /// designs its own background — <c>Look.Of(Theme.Nature).With(l => …)</c> in Course.cs, plus its own far layer
    /// in a Scenery class (Vista.cs).
    /// </summary>
    public enum Theme
    {
        /// <summary>Night sky of far sentences. The default; 《走进大模型》.</summary>
        Night,
        /// <summary>Dusk over open country: distant ranges, a tree line, drifting seeds and fireflies. Seasons, plants, geography.</summary>
        Nature,
        /// <summary>An engineering drawing: deep blue, a fine grid, huge slow-turning drawings with dimension lines. Machines, physics, buildings.</summary>
        Blueprint,
        /// <summary>A classroom of blackboards with faint chalk writing and chalk dust. Maths, language, history.</summary>
        Chalkboard,
        /// <summary>The deep sea: blue-green shafts of light from above, rising specks, dark rocks far off. Oceans, life, water.</summary>
        Ocean,
    }

    /// <summary>What the sky shader draws on top of its gradient, haze and far points.</summary>
    public enum SkyMotif { None, Ridge, Grid, Shafts }

    /// <summary>The middle layer (3–11 m): what drifts between the viewer and the far layer.</summary>
    public enum Motes { None, Dust, Fireflies, Chalk, Snow }

    /// <summary>The theme's own far layer (Backdrop.cs). None: only what the course's Scenery builds.</summary>
    public enum Far { Sentences, Land, Drawings, Boards, Deep, None }

    /// <summary>
    /// Every number of a background, in one place. A course sets its own in Course.cs:
    /// <code>public static readonly Look Look = Look.Nature.With(l => { l.horizon = …; l.motes = Motes.None; });</code>
    /// or <c>new Look { … }</c>. WorldSetup reads it when it builds the scene (sky material, ambient light, fog,
    /// mid-layer particles), so a change needs the scene rebuilt; Backdrop reads it at run time (far layer).
    /// All themes stay dark and mid-to-low in brightness, so Paper text, Amber highlights and Slate tiles read
    /// the same on every one of them: nothing in the background ever gets above a third of a foreground label.
    /// Colours are sRGB.
    /// </summary>
    public sealed class Look
    {
        // sky (Shaders/Sky.shader)
        public Color zenith, horizon, nadir;
        public float exponent = 0.55f;
        public Color cool, warm;              // haze: cool body, warm cores
        public float haze = 1f, stars = 1f, turn = 0.0035f;
        public SkyMotif motif;
        public Color motifA, motifB;          // Ridge: far range / near ground. Grid: lines / horizon. Shafts: surface shimmer / rays
        public float motifAmount = 1f;
        public Vector3 sun = new Vector3(0f, 0.03f, 1f);   // Ridge: where the low glow sits

        // light
        public Color ambientSky, ambientEquator, ambientGround;
        public Color light = new Color(1f, 0.97f, 0.92f);
        public bool fog;
        public float fogStart = 14f, fogEnd = 60f;   // beyond the mid layer, so only the far layer is fogged
        public Color clear;                   // camera clear colour (if the sky material is missing)

        // middle layer
        public Motes motes;
        public Color moteA, moteB;
        public int moteMax = 300;
        public float moteRate = 8.5f;
        public Vector2 moteSize = new Vector2(0.010f, 0.034f);
        public Vector2 moteLife = new Vector2(22f, 40f);
        public float moteRise;                // metres per second, + up / − down
        public float moteWander;              // noise strength (fireflies)

        // far layer (Backdrop.cs)
        public Far far;
        public Color farA, farB;              // Land: (unused) / tree line. Deep: far rocks / near rocks. Drawings: lines / numbers. Boards: board / chalk

        /// <summary>A copy, so a course can start from a ready-made look without changing it.</summary>
        public Look Copy() => (Look)MemberwiseClone();

        /// <summary>A copy with some changes: <c>Look.Nature.With(l => { l.zenith = …; })</c>.</summary>
        public Look With(Action<Look> change)
        {
            var l = Copy();
            change?.Invoke(l);
            return l;
        }

        /// <summary>The middle layer as a mote style (Vista.Motes / Vista.Configure).</summary>
        public MoteStyle MoteStyle() => new MoteStyle
        {
            a = moteA, b = moteB, max = moteMax, rate = moteRate, size = moteSize, life = moteLife,
            rise = moteRise, wander = moteWander, blink = motes == Motes.Fireflies, flatten = motes == Motes.Fireflies ? 0.45f : 1f,
        };

        /// <summary>
        /// The course's look: Course.Look if the course has one, else Look.Of(Course.Theme), else Night (worlds made
        /// before themes). Read by reflection so a Course.cs of any age compiles.
        /// </summary>
        public static Look Current
        {
            get
            {
                var course = typeof(Look).Assembly.GetType("PicoWorld.Course");
                if (course == null) return Night;
                const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
                if (Read(course, "Look", F) is Look look) return look;
                if (Read(course, "Theme", F) is Theme theme) return Of(theme);
                return Night;
            }
        }

        static object Read(Type t, string name, BindingFlags f)
        {
            var field = t.GetField(name, f);
            if (field != null) return field.GetValue(null);
            var prop = t.GetProperty(name, f);
            return prop != null ? prop.GetValue(null) : null;
        }

        public static Look Of(Theme t) => t switch
        {
            Theme.Nature => Nature,
            Theme.Blueprint => Blueprint,
            Theme.Chalkboard => Chalkboard,
            Theme.Ocean => Ocean,
            _ => Night,
        };

        public static readonly Look Night = new Look
        {
            zenith = new Color(0.008f, 0.012f, 0.028f), horizon = new Color(0.028f, 0.040f, 0.072f), nadir = new Color(0.012f, 0.014f, 0.024f),
            cool = new Color(0.17f, 0.25f, 0.43f), warm = new Color(0.36f, 0.22f, 0.11f),
            ambientSky = new Color(0.46f, 0.52f, 0.66f), ambientEquator = new Color(0.30f, 0.33f, 0.42f), ambientGround = new Color(0.12f, 0.12f, 0.17f),
            clear = new Color(0.020f, 0.027f, 0.050f),
            motes = Motes.Dust,
            moteA = new Color(0.55f, 0.66f, 0.90f, 0.60f), moteB = new Color(0.84f, 0.76f, 0.62f, 0.34f),
            far = Far.Sentences,
        };

        /// <summary>Late dusk: a warm low glow behind distant ranges, a dark tree line, seeds and fireflies.</summary>
        public static readonly Look Nature = new Look
        {
            zenith = new Color(0.030f, 0.040f, 0.090f), horizon = new Color(0.150f, 0.105f, 0.100f), nadir = new Color(0.030f, 0.040f, 0.032f),
            exponent = 0.45f,
            cool = new Color(0.09f, 0.09f, 0.14f), warm = new Color(0.20f, 0.11f, 0.06f), haze = 0.55f, stars = 0.35f, turn = 0.0015f,
            motif = SkyMotif.Ridge,
            motifA = new Color(0.075f, 0.072f, 0.092f), motifB = new Color(0.048f, 0.060f, 0.046f),
            sun = new Vector3(0.35f, 0.035f, 1f),
            ambientSky = new Color(0.46f, 0.50f, 0.62f), ambientEquator = new Color(0.40f, 0.34f, 0.32f), ambientGround = new Color(0.12f, 0.14f, 0.11f),
            light = new Color(1f, 0.95f, 0.88f),
            fog = true, fogStart = 30f, fogEnd = 220f,
            clear = new Color(0.05f, 0.05f, 0.08f),
            motes = Motes.Fireflies,
            moteA = new Color(0.78f, 0.86f, 0.42f, 0.70f), moteB = new Color(0.82f, 0.76f, 0.62f, 0.38f),
            moteMax = 200, moteRate = 9f, moteSize = new Vector2(0.010f, 0.028f), moteLife = new Vector2(12f, 24f),
            moteRise = 0.004f, moteWander = 0.05f,
            far = Far.Land,
            farA = new Color(0.060f, 0.058f, 0.070f), farB = new Color(0.020f, 0.030f, 0.028f),
        };

        /// <summary>A drawing sheet in deep blue: fine grid in the sky, huge drawings turning slowly around, no particles.</summary>
        public static readonly Look Blueprint = new Look
        {
            zenith = new Color(0.030f, 0.065f, 0.150f), horizon = new Color(0.050f, 0.105f, 0.215f), nadir = new Color(0.022f, 0.045f, 0.105f),
            exponent = 0.7f,
            cool = new Color(0.06f, 0.11f, 0.20f), warm = new Color(0f, 0f, 0f), haze = 0.35f, stars = 0f, turn = 0f,
            motif = SkyMotif.Grid,
            motifA = new Color(0.085f, 0.150f, 0.270f), motifB = new Color(0.150f, 0.230f, 0.360f),
            ambientSky = new Color(0.44f, 0.52f, 0.68f), ambientEquator = new Color(0.30f, 0.36f, 0.48f), ambientGround = new Color(0.12f, 0.14f, 0.20f),
            light = new Color(0.96f, 0.97f, 1f),
            fog = true, fogStart = 10f, fogEnd = 46f,
            clear = new Color(0.04f, 0.085f, 0.18f),
            motes = Motes.None,
            far = Far.Drawings,
            farA = new Color(0.150f, 0.240f, 0.380f), farB = new Color(0.300f, 0.400f, 0.540f),
        };

        /// <summary>A dim classroom: a ring of dark green boards, faint chalk words and marks, chalk dust settling.</summary>
        public static readonly Look Chalkboard = new Look
        {
            zenith = new Color(0.040f, 0.044f, 0.044f), horizon = new Color(0.070f, 0.078f, 0.074f), nadir = new Color(0.040f, 0.038f, 0.036f),
            exponent = 0.6f,
            cool = new Color(0.07f, 0.08f, 0.075f), warm = new Color(0.10f, 0.08f, 0.05f), haze = 0.45f, stars = 0f, turn = 0f,
            ambientSky = new Color(0.48f, 0.52f, 0.54f), ambientEquator = new Color(0.33f, 0.36f, 0.35f), ambientGround = new Color(0.13f, 0.14f, 0.13f),
            light = new Color(1f, 0.97f, 0.92f),
            clear = new Color(0.04f, 0.05f, 0.045f),
            motes = Motes.Chalk,
            moteA = new Color(0.78f, 0.80f, 0.76f, 0.38f), moteB = new Color(0.70f, 0.74f, 0.80f, 0.26f),
            moteMax = 220, moteRate = 8f, moteSize = new Vector2(0.006f, 0.018f), moteLife = new Vector2(18f, 32f),
            moteRise = -0.012f,
            far = Far.Boards,
            farA = new Color(0.060f, 0.098f, 0.082f), farB = new Color(0.62f, 0.66f, 0.62f),
        };

        /// <summary>Under water: lighter blue-green overhead, slow shafts of light, specks rising, dark rocks far off.</summary>
        public static readonly Look Ocean = new Look
        {
            zenith = new Color(0.040f, 0.140f, 0.175f), horizon = new Color(0.016f, 0.066f, 0.092f), nadir = new Color(0.004f, 0.016f, 0.030f),
            exponent = 0.8f,
            cool = new Color(0.02f, 0.08f, 0.09f), warm = new Color(0.02f, 0.06f, 0.05f), haze = 0.6f, stars = 0f, turn = 0.002f,
            motif = SkyMotif.Shafts,
            motifA = new Color(0.070f, 0.170f, 0.170f), motifB = new Color(0.040f, 0.110f, 0.120f),
            ambientSky = new Color(0.38f, 0.56f, 0.62f), ambientEquator = new Color(0.24f, 0.36f, 0.42f), ambientGround = new Color(0.08f, 0.12f, 0.16f),
            light = new Color(0.90f, 0.98f, 1f),
            fog = true, fogStart = 14f, fogEnd = 55f,
            clear = new Color(0.016f, 0.066f, 0.092f),
            motes = Motes.Snow,
            moteA = new Color(0.55f, 0.80f, 0.80f, 0.45f), moteB = new Color(0.70f, 0.80f, 0.86f, 0.28f),
            moteMax = 300, moteRate = 9f, moteSize = new Vector2(0.008f, 0.026f), moteLife = new Vector2(20f, 34f),
            moteRise = 0.03f, moteWander = 0.015f,
            far = Far.Deep,
            farA = new Color(0.012f, 0.050f, 0.070f), farB = new Color(0.006f, 0.026f, 0.040f),
        };
    }
}
