using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PicoWorld.EditorTools
{
    /// <summary>
    /// One-shot, re-runnable setup of the PICO World scene. Called from the CLI:
    /// unity command script eval --code 'PicoWorld.EditorTools.WorldSetup.Run(); return "ok";'
    /// </summary>
    public static class WorldSetup
    {
        const string ResDir = "Assets/PicoWorld/Resources";
        const string ScenePath = "Assets/PicoWorld/PicoWorld.unity";

        [MenuItem("PICO World/Setup Scene")]
        public static string Run()
        {
            Directory.CreateDirectory(ResDir);
            MakeMaterials();
            EnableHandTracking();
            AmbientImport();
            BakeFont();
            SubtitleMaterial();

            var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
            // The sky of the course's theme (Course.Theme, Core/Theme.cs, ART.md §6): a dithered gradient with
            // an up and a down, plus the theme's one motif. Ambient is a three-colour gradient and the one light
            // shines straight down, so shading looks the same whichever way the viewer happens to face when a
            // chapter is laid out. Fog (where a theme has it) starts beyond the mid layer: it only softens the far one.
            var look = Look.Of(Course.Theme);
            var sky = AssetDatabase.LoadAssetAtPath<Material>("Assets/PicoWorld/WorldSky.mat");
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = look.ambientSky;
            RenderSettings.ambientEquatorColor = look.ambientEquator;
            RenderSettings.ambientGroundColor = look.ambientGround;
            RenderSettings.fog = look.fog;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = look.horizon;
            RenderSettings.fogStartDistance = look.fogStart;
            RenderSettings.fogEndDistance = look.fogEnd;
            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = sky != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                cam.backgroundColor = look.clear;
                var data = cam.GetComponent<UniversalAdditionalCameraData>();
                if (data != null) data.renderPostProcessing = true;
            }

            var light = GameObject.Find("Directional Light");
            if (light != null)
            {
                var l = light.GetComponent<Light>();
                l.intensity = 0.5f;
                l.color = look.light;
                l.shadows = LightShadows.None;
                light.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            }

            Replace("PICO World", go =>
            {
                go.AddComponent<Hands>();
                var lesson = go.AddComponent<Lesson>();
                lesson.order = Course.Order;   // the course decides its chapters (Scripts/Course/Course.cs)
            });
            AddPicoHands();
            Replace("Star Field", go => BuildStars(go, look));
            Replace("Backdrop", go => go.AddComponent<Backdrop>());
            Replace("Glow Volume", BuildVolume);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            return "scene saved to " + ScenePath;
        }

        /// <summary>PICO's own skinned hand models, driven by PXR_Hand, under the tracking space.</summary>
        static void AddPicoHands()
        {
            var old = GameObject.Find("Hands");
            if (old != null) Object.DestroyImmediate(old);
            var offset = GameObject.Find("Camera Offset");
            if (offset == null) return;
            foreach (var n in new[] { "HandLeft", "HandRight" })
            {
                var existing = offset.transform.Find(n);
                if (existing != null) Object.DestroyImmediate(existing.gameObject);
                var prefab = Resources.Load<GameObject>("Prefabs/" + n);
                if (prefab == null) { Debug.LogWarning("missing PICO hand prefab " + n); continue; }
                var hand = (GameObject)PrefabUtility.InstantiatePrefab(prefab, offset.transform);
                hand.name = n;
                foreach (var t in hand.GetComponentsInChildren<Transform>(true))
                    if (t.name == "DefaultRay") t.gameObject.SetActive(false);
            }
        }

        static void Replace(string name, System.Action<GameObject> build)
        {
            var old = GameObject.Find(name);
            if (old != null) Object.DestroyImmediate(old);
            var go = new GameObject(name);
            build(go);
        }

        static void MakeMaterials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var glow = LoadOrCreate(ResDir + "/WorldGlow.mat", lit);
            Matte(glow);
            glow.EnableKeyword("_EMISSION");
            glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            glow.SetColor("_BaseColor", new Color(0.4f, 0.6f, 1f));
            glow.SetColor("_EmissionColor", new Color(0.4f, 0.6f, 1f) * 1.5f);
            EditorUtility.SetDirty(glow);

            var glass = LoadOrCreate(ResDir + "/WorldGlass.mat", lit);
            glass.SetFloat("_Surface", 1);
            glass.SetFloat("_Blend", 0);
            glass.SetOverrideTag("RenderType", "Transparent");
            glass.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            glass.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            glass.SetInt("_ZWrite", 0);
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.EnableKeyword("_EMISSION");
            Matte(glass);
            glass.renderQueue = 3000;
            glass.SetColor("_BaseColor", new Color(0.3f, 0.5f, 1f, 0.2f));
            glass.SetColor("_EmissionColor", new Color(0.3f, 0.5f, 1f));
            EditorUtility.SetDirty(glass);

            var particle = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var spark = LoadOrCreate(ResDir + "/WorldSpark.mat", particle);
            spark.SetFloat("_Surface", 1);
            spark.SetFloat("_Blend", 2); // additive
            spark.SetOverrideTag("RenderType", "Transparent");
            spark.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            spark.SetInt("_DstBlend", (int)BlendMode.One);
            spark.SetInt("_ZWrite", 0);
            spark.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            spark.renderQueue = 3100;
            var tex = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
            if (tex != null) spark.SetTexture("_BaseMap", tex);
            spark.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(spark);

            // unlit opaque colour: rules, lines, bars of light (Art.Flat)
            var line = LoadOrCreate(ResDir + "/WorldLine.mat", Shader.Find("Universal Render Pipeline/Unlit"));
            line.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(line);

            // rounded cards (Art.Plate): in the world, and drawn over everything (subtitle plate, veil)
            var plateShader = Shader.Find("PicoWorld/Plate");
            if (plateShader != null)
            {
                var plate = LoadOrCreate(ResDir + "/WorldPlate.mat", plateShader);
                plate.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
                plate.SetFloat("_ZWrite", 1);
                plate.renderQueue = 2990;
                EditorUtility.SetDirty(plate);
                var top = LoadOrCreate(ResDir + "/WorldPlateTop.mat", plateShader);
                top.SetFloat("_ZTest", (float)CompareFunction.Always);
                top.SetFloat("_ZWrite", 0);
                top.renderQueue = 3990;
                EditorUtility.SetDirty(top);
            }
            else Debug.LogWarning("[PicoWorld] shader PicoWorld/Plate not found");

            var skyShader = Shader.Find("PicoWorld/Sky");
            if (skyShader != null)
            {
                var look = Look.Of(Course.Theme);   // every number is in Core/Theme.cs
                var sky = LoadOrCreate("Assets/PicoWorld/WorldSky.mat", skyShader);
                sky.SetColor("_Zenith", look.zenith);
                sky.SetColor("_Horizon", look.horizon);
                sky.SetColor("_Nadir", look.nadir);
                sky.SetFloat("_Exponent", look.exponent);
                sky.SetTexture("_Haze", BuildHaze());
                sky.SetColor("_Cool", look.cool);
                sky.SetColor("_Warm", look.warm);
                sky.SetFloat("_HazeAmount", look.haze);
                sky.SetFloat("_StarAmount", look.stars);
                sky.SetFloat("_Turn", look.turn);
                sky.SetFloat("_Motif", (float)look.motif);
                foreach (SkyMotif m in System.Enum.GetValues(typeof(SkyMotif)))
                {
                    var kw = "_MOTIF_" + m.ToString().ToUpperInvariant();
                    if (m == look.motif) sky.EnableKeyword(kw); else sky.DisableKeyword(kw);
                }
                sky.SetColor("_MotifA", look.motifA);
                sky.SetColor("_MotifB", look.motifB);
                sky.SetFloat("_MotifAmount", look.motifAmount);
                sky.SetVector("_SunDir", look.sun.normalized);
                EditorUtility.SetDirty(sky);
            }
            else Debug.LogWarning("[PicoWorld] shader PicoWorld/Sky not found");
        }

        // ---------------- sky haze (baked once, sampled once per pixel) ----------------

        static float Hash(int x, int y, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f;
            }
        }

        static float Noise(Vector3 p)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            float fx = p.x - x, fy = p.y - y, fz = p.z - z;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); fz = fz * fz * (3 - 2 * fz);
            float a = Mathf.Lerp(Mathf.Lerp(Hash(x, y, z), Hash(x + 1, y, z), fx), Mathf.Lerp(Hash(x, y + 1, z), Hash(x + 1, y + 1, z), fx), fy);
            float b = Mathf.Lerp(Mathf.Lerp(Hash(x, y, z + 1), Hash(x + 1, y, z + 1), fx), Mathf.Lerp(Hash(x, y + 1, z + 1), Hash(x + 1, y + 1, z + 1), fx), fy);
            return Mathf.Lerp(a, b, fz);
        }

        static float Fbm(Vector3 p, int octaves)
        {
            float v = 0, a = 0.5f, sum = 0;
            for (int i = 0; i < octaves; i++) { v += a * Noise(p); sum += a; p = p * 2.03f + new Vector3(13.1f, 7.7f, 3.3f); a *= 0.5f; }
            return v / sum;
        }

        /// <summary>
        /// The haze of the sky as a small cubemap: a broad, broken band on a tilted great circle (the river
        /// of text, from very far away) with darker lanes through it. R = cool haze, G = warm cores inside the
        /// densest parts, B = fine grain. Stored bright; Sky.shader scales it down to almost nothing.
        /// </summary>
        static Cubemap BuildHaze()
        {
            const string path = "Assets/PicoWorld/WorldHaze.cubemap";
            const int size = 256;
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            if (cube == null)
            {
                cube = new Cubemap(size, TextureFormat.RGB24, true);
                AssetDatabase.CreateAsset(cube, path);
            }
            var axis = new Vector3(0.30f, 0.92f, 0.25f).normalized;   // the band's pole: tilted, so the band crosses every heading
            var faces = new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ };
            var px = new Color[size * size];
            foreach (var face in faces)
            {
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2 - 1, v = (y + 0.5f) / size * 2 - 1;
                    Vector3 d = face switch
                    {
                        CubemapFace.PositiveX => new Vector3(1, -v, -u),
                        CubemapFace.NegativeX => new Vector3(-1, -v, u),
                        CubemapFace.PositiveY => new Vector3(u, 1, v),
                        CubemapFace.NegativeY => new Vector3(u, -1, -v),
                        CubemapFace.PositiveZ => new Vector3(u, -v, 1),
                        _ => new Vector3(-u, -v, -1),
                    };
                    d.Normalize();
                    float off = Vector3.Dot(d, axis) + 0.22f * (Fbm(d * 1.6f + new Vector3(5, 1, 9), 3) - 0.5f);
                    float band = Mathf.Exp(-off * off / (0.30f * 0.30f));
                    float cloud = Fbm(d * 2.6f, 5);
                    float lanes = Mathf.Abs(Fbm(d * 4.2f + new Vector3(31, 17, 5), 4) - 0.5f) * 2f;      // 0 along thin dark lanes
                    float cool = Mathf.Pow(Mathf.Clamp01(cloud * 1.5f - 0.28f), 1.6f) * (0.16f + 0.84f * band) * Mathf.SmoothStep(0.02f, 0.35f, lanes);
                    float warm = Mathf.Pow(Mathf.Clamp01(Fbm(d * 3.4f + new Vector3(2, 40, 11), 4) * 2.2f - 1.05f), 2f) * band * cool * 2.2f;
                    float grain = Fbm(d * 22f, 3);
                    px[y * size + x] = new Color(Mathf.Clamp01(cool), Mathf.Clamp01(warm), grain);
                }
                cube.SetPixels(px, face);
            }
            cube.Apply(true);
            EditorUtility.SetDirty(cube);
            return cube;
        }

        /// <summary>House surface: matte, no specular glints, no reflection probe — cheaper and calmer.</summary>
        static void Matte(Material m)
        {
            m.SetFloat("_Smoothness", 0.25f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_SpecularHighlights", 0f);
            m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.SetFloat("_EnvironmentReflections", 0f);
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        }

        static Material LoadOrCreate(string path, Shader shader)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else m.shader = shader;
            return m;
        }

        /// <summary>The 74 s ambience bed: keep it compressed in memory instead of decoding ~13 MB of PCM.</summary>
        static void AmbientImport()
        {
            const string path = ResDir + "/Audio/ambient.wav";
            if (AssetImporter.GetAtPath(path) is not AudioImporter imp) return;
            var s = imp.defaultSampleSettings;
            if (s.loadType == AudioClipLoadType.CompressedInMemory && s.compressionFormat == AudioCompressionFormat.Vorbis) return;
            s.loadType = AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.6f;
            imp.defaultSampleSettings = s;
            imp.SaveAndReimport();
        }

        /// <summary>
        /// One static SDF atlas holding every character the lesson's scripts use. A dynamic atlas that fills up
        /// mid-lesson opens a second page, and glyphs on it rendered as magenta squares on the headset.
        /// Rebuilt only when the character set changes.
        /// </summary>
        static void BakeFont()
        {
            const string path = ResDir + "/NotoSansSC SDF.asset";
            var chars = new System.Collections.Generic.SortedSet<char>();
            for (char c = ' '; c <= '~'; c++) chars.Add(c);
            foreach (var c in "，。、：；？！“”‘’（）《》—…·％") chars.Add(c);
            foreach (var f in Directory.GetFiles("Assets/PicoWorld/Scripts", "*.cs", SearchOption.AllDirectories))
                foreach (var c in File.ReadAllText(f))
                    if (c >= 0x80 && !char.IsSurrogate(c) && !char.IsControl(c)) chars.Add(c);
            var text = new string(new System.Collections.Generic.List<char>(chars).ToArray());
            const string stamp = "Library/picoworld-font-chars.txt";
            if (File.Exists(stamp) && File.ReadAllText(stamp) == text && AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(path) != null)
                return;

            var src = AssetDatabase.LoadAssetAtPath<Font>("Assets/PicoWorld/Fonts/NotoSansSC-Medium.ttf");
            if (src == null) { Debug.LogWarning("font source missing"); return; }
            AssetDatabase.DeleteAsset(path);
            var fa = TMPro.TMP_FontAsset.CreateFontAsset(src, 56, 6, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
                2048, 2048, TMPro.AtlasPopulationMode.Dynamic, false);
            fa.name = "NotoSansSC SDF";
            AssetDatabase.CreateAsset(fa, path);
            fa.atlasTexture.name = "NotoSansSC SDF Atlas";
            fa.material.name = "NotoSansSC SDF Material";
            AssetDatabase.AddObjectToAsset(fa.atlasTexture, fa);
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            if (!fa.TryAddCharacters(text, out var missing)) Debug.LogWarning("font missing chars: " + missing);
            fa.atlasPopulationMode = TMPro.AtlasPopulationMode.Static;
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            File.WriteAllText(stamp, text);
            Debug.Log($"[PicoWorld] baked {text.Length} characters into {path}");
        }

        /// <summary>Subtitle text: drawn over everything, with a soft dark halo for contrast.</summary>
        static void SubtitleMaterial()
        {
            var font = Resources.Load<TMPro.TMP_FontAsset>("NotoSansSC SDF");
            if (font == null) return;
            const string path = ResDir + "/SubtitleText.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(font.material); AssetDatabase.CreateAsset(m, path); }
            else m.CopyPropertiesFromMaterial(font.material);
            var onTop = Shader.Find("PicoWorld/Subtitle On Top");   // TMP mobile SDF with ZTest Always
            if (onTop != null) m.shader = onTop;
            m.renderQueue = 4000;
            m.EnableKeyword("UNDERLAY_ON");
            // the plate behind the line does the heavy lifting; the underlay only firms up the glyph edges
            m.SetColor("_UnderlayColor", new Color(0.01f, 0.014f, 0.028f, 0.9f));
            m.SetFloat("_UnderlaySoftness", 0.35f);
            m.SetFloat("_UnderlayDilate", 0.35f);
            EditorUtility.SetDirty(m);
        }

        static void EnableHandTracking()
        {
            var settings = Resources.Load<ByteDance.PICO.XR.PXR_ProjectSetting>("PXR_ProjectSetting");
            if (settings == null) return;
            settings.handTracking = true;
            EditorUtility.SetDirty(settings);
        }

        /// <summary>
        /// The middle layer of the background: sparse motes between the viewer and the far layer (3–11 m), which
        /// is what gives the space real stereo depth. What they are follows the theme (Look.motes): dust under the
        /// night sky, seeds and fireflies at dusk, chalk dust settling, specks rising in the sea; the blueprint has
        /// none. Each mote drifts a few centimetres a second and fades in and out over its life, so the field is
        /// never frozen and never busy. At most ~300 alive, none bright enough to reach the bloom threshold.
        /// </summary>
        static void BuildStars(GameObject go, Look look)
        {
            if (look.motes == Motes.None) return;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.duration = 30f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(look.moteLife.x, look.moteLife.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.006f, 0.03f);
            main.startSize = new ParticleSystem.MinMaxCurve(look.moteSize.x, look.moteSize.y);
            main.startColor = new ParticleSystem.MinMaxGradient(look.moteA, look.moteB);
            main.maxParticles = look.moteMax;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = look.moteRate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 11f;
            shape.radiusThickness = 0.72f;
            shape.randomDirectionAmount = 1f;
            if (look.motes == Motes.Fireflies) shape.scale = new Vector3(1f, 0.45f, 1f);   // low, over the grass
            if (look.moteRise != 0f)
            {
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                // all three axes in the same mode (two constants), or Unity rejects the curves
                vel.x = new ParticleSystem.MinMaxCurve(-0.004f, 0.004f);
                vel.y = new ParticleSystem.MinMaxCurve(look.moteRise * 0.6f, look.moteRise * 1.4f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.004f, 0.004f);
            }
            if (look.moteWander > 0f)
            {
                var noise = ps.noise;
                noise.enabled = true;
                noise.strength = look.moteWander;
                noise.frequency = 0.25f;
                noise.scrollSpeed = 0.04f;
                noise.octaveCount = 1;
                noise.quality = ParticleSystemNoiseQuality.Low;
            }
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                look.motes == Motes.Fireflies
                    ? new[]   // fireflies glow up and down a few times in their life, slowly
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
            go.transform.position = new Vector3(0, look.motes == Motes.Fireflies ? 1.0f : 1.5f, 0);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(ResDir + "/WorldSpark.mat");
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static void BuildVolume(GameObject go)
        {
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            const string profilePath = "Assets/PicoWorld/GlowProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }
            profile.components.RemoveAll(c => c == null);   // drop entries lost on reload
            if (!profile.TryGet<Bloom>(out var bloom)) bloom = profile.Add<Bloom>(true);
            if (!AssetDatabase.IsSubAsset(bloom) && !AssetDatabase.Contains(bloom))
                AssetDatabase.AddObjectToAsset(bloom, profile);   // save the effect inside the profile asset
            bloom.active = true;
            // The colour buffer is LDR, so bloom can only see "brighter than 0.95". Text and surfaces are kept
            // under 0.86 (Art.Ink); only thin elements coloured with Art.Lit reach 1.0 and pick up a halo.
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(1.6f);
            bloom.scatter.Override(0.45f);
            bloom.tint.Override(Color.white);
            bloom.highQualityFiltering.Override(false);
            bloom.maxIterations.Override(4);
            EditorUtility.SetDirty(profile);
            vol.sharedProfile = profile;
        }
    }
}
