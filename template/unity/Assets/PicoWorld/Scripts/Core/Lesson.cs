using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PicoWorld
{
    /// <summary>
    /// A chapter of the lesson. It builds its own objects under <see cref="Root"/>, plays, and is torn down.
    /// Write chapters as one coroutine that reads like the narration script.
    /// </summary>
    public abstract class Chapter : MonoBehaviour
    {
        public Lesson L { get; internal set; }
        public Transform Root { get; internal set; }
        public abstract string Title { get; }
        public abstract IEnumerator Play();
        /// <summary>
        /// A prelude plays before the numbered chapters (the opening): it gets no title card of its own and
        /// does not count in the chapter numbers shown on the cards that follow.
        /// </summary>
        public virtual bool Prelude => false;
    }

    /// <summary>
    /// Runs the chapters in order and owns the shared services: narration + subtitles, the two
    /// interaction zones (within reach / reading distance), sound effects.
    /// </summary>
    public class Lesson : MonoBehaviour
    {
        public static Lesson I { get; private set; }

        [Tooltip("Chapter types to run, in order (component type names).")]
        public string[] order;
        public int startAt;

        public float reach = 0.38f;   // things you touch: within arm reach
        public float read = 0.85f;    // things you only read

        AudioSource _voice, _music;
        readonly AudioSource[] _sfxPool = new AudioSource[6];
        int _sfxNext;
        TextMeshPro _subtitle;
        Transform _subRoot;
        Plate _subPlate;
        float _subAlpha;
        int _subToken;
        Transform _titleRoot;
        TextMeshPro _chapterTitle, _chapterIndex;
        Plate _titleRule, _veil;
        readonly Dictionary<string, AudioClip> _tones = new();

        /// <summary>Pose taken at the start of each chapter: in front of the head, facing it, at eye height.</summary>
        public Vector3 Origin { get; private set; }
        public Quaternion Facing { get; private set; }

        /// <summary>
        /// Editor test run without a headset: interaction waits give up after a moment, time runs faster,
        /// sound is muted, and every narration line saves a screenshot to Builds/autoplay/.
        /// </summary>
        public static bool Autopilot { get; private set; }

        /// <summary>
        /// Raised as each chapter starts, while the view is still dark: (index in Course.Order, class name).
        /// Backdrop forwards it to the course's Scenery.OnChapter, so the background can follow the lesson.
        /// </summary>
        public static event Action<int, string> ChapterStarted;

        /// <summary>Index in Course.Order of the chapter playing now (−1 before the first).</summary>
        public static int ChapterIndex { get; private set; } = -1;
        float _autoStart;

        // ---------------- autopilot report (Builds/autoplay/report.json) ----------------

        [Serializable] class ChapterEntry { public int index; public string type, title; public float start; }
        [Serializable] class LineEntry { public string key, text; public bool audio; public float seconds; }
        [Serializable] class Report
        {
            public bool finished;
            public float seconds;
            public List<ChapterEntry> chapters = new();
            public List<LineEntry> lines = new();
            public List<string> skippedWaits = new();
        }
        readonly Report _report = new();

        void Awake()
        {
            I = this;
            Autopilot = Application.isEditor && !UnityEngine.XR.XRSettings.isDeviceActive;
            if (Autopilot)
            {
                Time.timeScale = 3f;
                AudioListener.volume = 0;
                System.IO.Directory.CreateDirectory("Builds/autoplay");
                foreach (var f in System.IO.Directory.GetFiles("Builds/autoplay")) System.IO.File.Delete(f);
                if (Camera.main != null)
                {
                    // the editor view is much narrower than the headset's; look slightly down so the
                    // screenshots take in the hand layer and the subtitle together
                    Camera.main.transform.position = new Vector3(0, 1.6f, 0);
                    Camera.main.transform.rotation = Quaternion.Euler(9f, 0, 0);
                }
            }
            _voice = gameObject.AddComponent<AudioSource>();
            _voice.spatialBlend = 0;
            _music = gameObject.AddComponent<AudioSource>();
            _music.loop = true;
            _music.volume = 0.3f;
            for (int i = 0; i < _sfxPool.Length; i++)
            {
                _sfxPool[i] = gameObject.AddComponent<AudioSource>();
                _sfxPool[i].volume = 0.6f;
            }
            var amb = Resources.Load<AudioClip>("Audio/ambient");
            if (amb != null) { _music.clip = amb; _music.Play(); }
        }

        IEnumerator Start()
        {
            yield return new WaitForSeconds(1.0f);
            BuildSubtitle();
            int number = 0;   // chapter number on the title cards; preludes are not counted
            for (int i = 0; i < startAt && i < order.Length; i++)
            {
                var skipped = Type.GetType("PicoWorld." + order[i]);
                if (skipped != null && !IsPrelude(skipped)) number++;
            }
            for (int i = startAt; i < order.Length; i++)
            {
                var type = Type.GetType("PicoWorld." + order[i]);
                if (type == null) { Debug.LogError("[PicoWorld] no chapter " + order[i]); continue; }
                Recenter();
                SubtitleDrop = SubDrop;
                var root = new GameObject(order[i]).transform;
                root.SetPositionAndRotation(Origin, Facing);
                var ch = (Chapter)root.gameObject.AddComponent(type);
                ch.L = this;
                ch.Root = root;
                Debug.Log($"[PicoWorld] chapter {i}: {ch.Title} at {Time.time:F1}s");
                ChapterIndex = i;
                try { ChapterStarted?.Invoke(i, order[i]); }
                catch (Exception e) { Debug.LogException(e); }   // a background mistake must not stop the lesson
                _report.chapters.Add(new ChapterEntry { index = i, type = order[i], title = ch.Title, start = Time.time });
                if (ch.Prelude) StartCoroutine(Veil(0f, 1.4f));   // the opening simply comes up out of the dark
                else
                {
                    yield return ShowTitle(number++, order[i], ch.Title);
                    StartCoroutine(Veil(0f, 0.8f));      // the scene comes up out of the dark
                }
                yield return ch.Play();
                StartCoroutine(FadeAway(root, 0.7f));
                yield return Veil(1f, 0.7f);             // dip to dark; the next title is set on it
                Destroy(root.gameObject);
            }
            Debug.Log($"[PicoWorld] lesson finished at {Time.time:F1}s");
            if (Autopilot)
            {
                _report.finished = true;
                _report.seconds = Time.time;
                System.IO.File.WriteAllText("Builds/autoplay/report.json", JsonUtility.ToJson(_report, true));
            }
        }

        static bool IsPrelude(Type t) => t.Name.StartsWith("ChIntro");

        /// <summary>Re-reads the head pose; chapters place things relative to it.</summary>
        public void Recenter()
        {
            var head = WorldKit.Head;
            var f = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up) : Vector3.forward;
            if (f.sqrMagnitude < 0.01f) f = Vector3.forward;
            f.Normalize();
            Origin = head != null ? head.position : new Vector3(0, 1.6f, 0);
            Facing = Quaternion.LookRotation(f, Vector3.up);
        }

        /// <summary>Local point (x right, y up, z forward) around the chapter origin → world.</summary>
        public Vector3 At(Vector3 local) => Origin + Facing * local;
        public Vector3 Reach(float x = 0, float y = -0.1f) => At(new Vector3(x, y, reach));
        public Vector3 ReadAt(float x = 0, float y = 0.15f) => At(new Vector3(x, y, read));

        // ---------------- narration ----------------

        /// <summary>
        /// Speak one line: plays Resources/Narration/{key} if it exists and shows the subtitle.
        /// Without audio it waits a reading time, so chapters can be built before the voice exists.
        /// </summary>
        public IEnumerator Say(string key, string subtitle, float extraHold = 0.4f)
        {
            yield return Speak(key, subtitle, extraHold, false);
        }

        IEnumerator Speak(string key, string subtitle, float extraHold, bool prompt)
        {
            var clip = Resources.Load<AudioClip>("Narration/" + key);
            if (Autopilot) _report.lines.Add(new LineEntry { key = key, text = subtitle, audio = clip != null, seconds = clip != null ? clip.length : 0 });
            int token = ++_subToken;
            var parts = Sentences(subtitle);
            SetSubtitle(parts[0], prompt);
            if (Autopilot) StartCoroutine(Shot(key));
            yield return FadeSub(token, 1, 0.3f);
            float dur;
            if (clip != null) { _voice.clip = clip; _voice.Play(); dur = clip.length; }
            else dur = 0.8f + subtitle.Length * 0.2f;
            // one sentence on screen at a time, each for its share of the voice (by character count)
            int total = 0;
            foreach (var p in parts) total += p.Length;
            for (int i = 1; i < parts.Count; i++)
            {
                yield return new WaitForSeconds(dur * parts[i - 1].Length / total);
                if (token != _subToken) yield break;
                SetSubtitle(parts[i], prompt);
                if (Autopilot) StartCoroutine(Shot(key + "_" + i));
            }
            yield return new WaitForSeconds(dur * parts[parts.Count - 1].Length / total + extraHold);
            yield return FadeSub(token, 0, 0.3f);
        }

        /// <summary>
        /// Split a narration line into sentences for the subtitle: break after 。！？；, drop the 。 and ；
        /// (a one-line caption needs no full stop), keep ！ and ？.
        /// </summary>
        static List<string> Sentences(string text)
        {
            var list = new List<string>();
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bool end = c == '。' || c == '！' || c == '？' || c == '；';
                if (end && c != '。' && c != '；') sb.Append(c);
                if (!end) sb.Append(c);
                // a closing quote right after the stop belongs to this sentence
                if (end && i + 1 < text.Length && text[i + 1] == '”') { sb.Append('”'); i++; }
                if (end) { var t = sb.ToString().Trim(); if (t.Length > 0) list.Add(t); sb.Clear(); }
            }
            var rest = sb.ToString().Trim();
            if (rest.Length > 0) list.Add(rest);
            if (list.Count == 0) list.Add(text);
            return list;
        }

        /// <summary>Set the line and fit the dark plate around it. Action prompts get an amber edge.</summary>
        void SetSubtitle(string text, bool prompt)
        {
            _subtitle.text = text;
            _subtitle.ForceMeshUpdate();
            var b = _subtitle.textBounds;
            const float padX = 0.05f, padY = 0.032f;
            float h = Mathf.Max(b.size.y, SubSize * 0.1f);
            _subPlate.Size(Mathf.Max(b.size.x, 0.1f) + padX * 2, h + padY * 2);
            // hang the card from its top edge: a second line grows downwards, away from the scene
            float shift = -padY - h * 0.5f - b.center.y;
            _subtitle.transform.localPosition = new Vector3(0, shift, 0);
            _subPlate.transform.localPosition = new Vector3(b.center.x, shift + b.center.y, 0.004f);
            _subPlate.Border(prompt ? Art.A(Art.Amber, 0.85f) : Art.A(Art.Line, 0.6f), prompt ? 0.0022f : 0.0014f);
        }

        /// <summary>Fade text and plate together. A newer line takes over: the older fade just stops.</summary>
        IEnumerator FadeSub(int token, float to, float dur)
        {
            float from = _subAlpha;
            for (float k = 0; k < 1; k += Time.deltaTime / dur)
            {
                if (token != _subToken) yield break;
                ApplySub(Mathf.Lerp(from, to, k));
                yield return null;
            }
            if (token == _subToken) ApplySub(to);
        }

        void ApplySub(float a)
        {
            _subAlpha = a;
            _subtitle.alpha = a;
            _subPlate.Alpha(a);
        }

        /// <summary>Editor test runs only: when > 0, also save a screenshot every this many (game) seconds.</summary>
        public static float AutoShotEvery;
        float _nextAutoShot;

        void Update()
        {
            if (!Autopilot || AutoShotEvery <= 0 || Time.time < _nextAutoShot) return;
            _nextAutoShot = Time.time + AutoShotEvery;
            ScreenCapture.CaptureScreenshot($"Builds/autoplay/{_shotN++:D2}_t{Time.time:F0}.png");
        }

        IEnumerator Shot(string key)
        {
            yield return new WaitForSeconds(1.2f);
            ScreenCapture.CaptureScreenshot($"Builds/autoplay/{_shotN++:D2}_{key}.png");
        }
        int _shotN;

        /// <summary>Show a line without waiting (e.g. while the player is busy).</summary>
        public void SayAsync(string key, string subtitle) => StartCoroutine(Say(key, subtitle));

        /// <summary>
        /// How long the current wait has dragged on, as 0 → 1 (it starts to rise after 8 s and is full at 12 s).
        /// Props that beckon scale their motion by (1 + Urge): the first step of a hint is the prop itself
        /// asking a little more plainly.
        /// </summary>
        public float Urge { get; private set; }

        GhostHand _ghost;

        /// <summary>
        /// Wait until done() is true. Nothing is said at first: the prop beckons on its own. The hint then
        /// grows in steps — the beckoning gets larger (<see cref="Urge"/>, from 8 s), a ghost hand performs the
        /// gesture once (the cue, from ~15 s, again every 11 s), and only after hintAfter seconds (25 by
        /// default) does the voice offer its line, then again every 20 s.
        /// </summary>
        public IEnumerator WaitFor(Func<bool> done, string hintKey, string hint, float hintAfter = 25f, Cue cue = null)
        {
            float t = 0, nextHint = hintAfter, nextGhost = cue != null ? cue.ghostAfter : float.PositiveInfinity;
            var simFrom = At(new Vector3(0.22f, -0.3f, 0.2f));
            bool ghostShown = false;
            int shots = 0;
            while (!done())
            {
                t += Time.deltaTime;
                Urge = Mathf.Clamp01((t - 8f) / 4f);
                if (Autopilot)
                {
                    // Test run: a puppet hand comes close (so approach feedback shows in the screenshots),
                    // then the ghost hand demonstrates, then the wait is skipped.
                    Urge = Mathf.Clamp01(t / 1.2f);
                    if (cue != null && shots == 0 && t > 1.35f) { shots = 1; ScreenCapture.CaptureScreenshot($"Builds/autoplay/{_shotN++:D2}_{hintKey}_near.png"); }
                    if (cue != null && shots == 1 && t > 2.3f) { shots = 2; ScreenCapture.CaptureScreenshot($"Builds/autoplay/{_shotN++:D2}_{hintKey}_ghost.png"); }
                    if (cue != null && Hands.I != null && t < 1.5f)
                        Hands.I.Simulate(true, Vector3.Lerp(simFrom, cue.at() + Facing * new Vector3(0.02f, -0.02f, -0.06f), WorldKit.EaseInOut(t / 1.2f)));
                    else if (cue != null && !ghostShown)
                    {
                        ghostShown = true;
                        if (Hands.I != null) Hands.I.StopSimulating();
                        ShowGhost(cue);
                    }
                    if (t > (cue != null ? 4.2f : 1.5f))
                    {
                        Debug.Log("[PicoWorld] autopilot: skipped wait " + hintKey);
                        _report.skippedWaits.Add(hintKey);
                        break;
                    }
                    yield return null;
                    continue;
                }
                if (t > nextGhost && (_ghost == null || !_ghost.Busy))
                {
                    nextGhost = t + 11f;
                    ShowGhost(cue);
                }
                if (hint != null && t > nextHint)
                {
                    nextHint = t + 20f;
                    StartCoroutine(Speak(hintKey, hint, 0.2f, true));
                }
                yield return null;
            }
            Urge = 0;
            if (_ghost != null) _ghost.Hide();
            if (Autopilot && Hands.I != null) Hands.I.StopSimulating();
        }

        void ShowGhost(Cue cue)
        {
            if (_ghost == null) _ghost = GhostHand.Create();
            _ghost.Show(cue, Facing);
        }

        // ---------------- sound ----------------

        /// <summary>Short sound: Resources/SFX/{name} if present, else a soft synthetic tone.</summary>
        public void Sfx(string name, float pitch = 1f, float volume = 1f)
        {
            var clip = Resources.Load<AudioClip>("SFX/" + name);
            if (clip == null) clip = Tone(name);
            // round-robin sources: each sound keeps its own pitch even when they overlap
            var src = _sfxPool[_sfxNext++ % _sfxPool.Length];
            src.pitch = pitch;
            src.PlayOneShot(clip, volume);
        }

        AudioClip Tone(string name)
        {
            if (_tones.TryGetValue(name, out var c)) return c;
            float freq = name switch { "snap" => 880, "pop" => 660, "whoosh" => 220, "error" => 180, "done" => 523, "tick" => 1568, _ => 440 };
            int rate = 44100, n = (int)(rate * (name == "tick" ? 0.05f : 0.18f));
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, env = Mathf.Exp(-t * (name == "tick" ? 90f : 18f));
                data[i] = env * 0.35f * (Mathf.Sin(2 * Mathf.PI * freq * t) + 0.3f * Mathf.Sin(2 * Mathf.PI * freq * 2 * t));
            }
            c = AudioClip.Create(name, n, 1, rate, false);
            c.SetData(data, 0);
            _tones[name] = c;
            return c;
        }

        // ---------------- visuals ----------------

        // Subtitle: 3.2 cm glyphs at 1.1 m (≈ 1.7°), at most ~28 per line, on a dark plate that is drawn over
        // everything. It hangs low in the view and leans back to face the eyes. SubDrop is where the TOP edge
        // of the card sits (24° below the horizon); the hand layer keeps above 16 cm below the chapter origin
        // (≈ 23° at arm's length), so the card never lies over something you are meant to touch.
        const float SubSize = 0.32f, SubWidth = 0.92f, SubDistance = 1.1f, SubDrop = 0.49f;

        void BuildSubtitle()
        {
            _subRoot = new GameObject("Subtitle").transform;
            _subPlate = Art.Plate(_subRoot, new Vector3(0, 0, 0.004f), 0.4f, 0.08f, 0.014f,
                Art.A(Art.Void, 0.9f), Art.A(Art.Line, 0.6f), true);
            _subtitle = WorldKit.Text("", _subRoot, Vector3.zero, SubSize, Art.Paper);
            _subtitle.textWrappingMode = TextWrappingModes.Normal;
            _subtitle.rectTransform.sizeDelta = new Vector2(SubWidth, 0.3f);
            _subtitle.lineSpacing = 12f;
            OnTop(_subtitle);
            ApplySub(0);

            // chapter title card: small index line, the title, a short amber rule
            _titleRoot = new GameObject("Chapter Title").transform;
            _chapterIndex = WorldKit.Text("", _titleRoot, new Vector3(0, 0.085f, 0), 0.24f, Art.Mist);
            _chapterIndex.characterSpacing = 18f;
            _chapterIndex.alpha = 0;
            OnTop(_chapterIndex);
            _chapterTitle = WorldKit.Text("", _titleRoot, Vector3.zero, 0.8f, Art.Paper);
            _chapterTitle.characterSpacing = 10f;
            _chapterTitle.alpha = 0;
            OnTop(_chapterTitle);
            _titleRule = Art.Plate(_titleRoot, new Vector3(0, -0.075f, 0), 0.1f, 0.003f, 0.0015f,
                Art.Lit(Art.Amber), Art.A(Art.Amber, 0f), true);
            _titleRule.GetComponent<Renderer>().sharedMaterial.renderQueue = 3995;
            _titleRule.Alpha(0);

            // veil: a dark card in front of the eyes, used to dip to dark between chapters
            var head = WorldKit.Head;
            if (head != null)
            {
                _veil = Art.Plate(head, new Vector3(0, 0, 0.5f), 8f, 8f, 0f, Art.A(Art.Void, 0.96f), Art.A(Art.Void, 0f), true);
                _veil.GetComponent<Renderer>().sharedMaterial.renderQueue = 3980;
                _veil.Alpha(1f);
                _veilAlpha = 1f;
            }
        }

        float _veilAlpha;

        IEnumerator Veil(float to, float dur)
        {
            if (_veil == null) yield break;
            float from = _veilAlpha;
            _veil.gameObject.SetActive(true);
            for (float k = 0; k < 1; k += Time.deltaTime / dur)
            {
                _veilAlpha = Mathf.Lerp(from, to, WorldKit.EaseInOut(k));
                _veil.Alpha(_veilAlpha);
                yield return null;
            }
            _veilAlpha = to;
            _veil.Alpha(to);
            if (to <= 0.001f) _veil.gameObject.SetActive(false);   // no full-screen layer while a chapter plays
        }

        /// <summary>Draw over everything (subtitles must never sink behind the props) with a dark halo.</summary>
        static void OnTop(TextMeshPro t)
        {
            // material made by WorldSetup (a Resources asset, so the underlay shader variant ships in the build)
            var m = Resources.Load<Material>("SubtitleText");
            if (m != null) t.fontSharedMaterial = m;
        }

        /// <summary>
        /// How far below eye level the top edge of the subtitle card hangs (metres, at 1.1 m). Reset to the
        /// house position for every chapter; a chapter whose props fill the low part of the view (the loss
        /// landscape) may raise the card so it does not lie over them. Layout only — never the text.
        /// </summary>
        public float SubtitleDrop { get; set; } = SubDrop;

        void LateUpdate()
        {
            if (_subRoot == null) return;
            var head = WorldKit.Head;
            if (head == null) return;
            // subtitles hang low in the view at reading distance and lazily follow the head
            var f = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            var want = head.position + f * SubDistance + Vector3.down * SubtitleDrop;
            var k = 1f - Mathf.Exp(-Time.deltaTime * 2f);
            _subRoot.position = Vector3.Lerp(_subRoot.position, want, k);
            var look = _subRoot.position - head.position;
            if (look.sqrMagnitude > 1e-4f)
                _subRoot.rotation = Quaternion.Slerp(_subRoot.rotation, Quaternion.LookRotation(look, Vector3.up), k);
        }

        /// <summary>Title card on the dark veil: "03  DIRECTIONS" / 方向 / an amber rule that draws itself.</summary>
        IEnumerator ShowTitle(int index, string typeName, string title)
        {
            _titleRoot.SetPositionAndRotation(At(new Vector3(0, -0.03f, 1.15f)), Facing);
            int cut = 2;
            while (cut < typeName.Length && char.IsDigit(typeName[cut])) cut++;
            string en = typeName.Length > cut ? typeName.Substring(cut).ToUpperInvariant() : "";
            _chapterIndex.text = $"{index + 1:D2}  {en}";
            _chapterTitle.text = title;
            var home = _titleRoot.position;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.7f)
            {
                float e = Art.EaseOut(k);
                _chapterTitle.alpha = e;
                _chapterIndex.alpha = Mathf.Clamp01(k * 1.6f - 0.3f) * 0.9f;
                _titleRule.Alpha(e);
                _titleRule.Size(Mathf.Lerp(0.004f, 0.11f, e), 0.003f);
                _titleRoot.position = home + Vector3.down * (0.012f * (1 - e));
                yield return null;
            }
            _titleRoot.position = home;
            if (Autopilot) ScreenCapture.CaptureScreenshot($"Builds/autoplay/{_shotN++:D2}_title{index}.png");
            yield return new WaitForSeconds(1.5f);
            for (float k = 0; k < 1; k += Time.deltaTime / 0.45f)
            {
                float a = 1 - Art.EaseIn(k);
                _chapterTitle.alpha = a;
                _chapterIndex.alpha = a * 0.9f;
                _titleRule.Alpha(a);
                yield return null;
            }
            _chapterTitle.alpha = _chapterIndex.alpha = 0;
            _titleRule.Alpha(0);
        }

        public static IEnumerator FadeText(TextMeshPro t, float a, float b, float dur)
        {
            for (float k = 0; k < 1; k += Time.deltaTime / dur) { t.alpha = Mathf.Lerp(a, b, k); yield return null; }
            t.alpha = b;
        }

        /// <summary>End of chapter: texts fade and the whole root settles back slightly while the veil closes.</summary>
        public static IEnumerator FadeAway(Transform root, float dur)
        {
            var s0 = root.localScale;
            var texts = root.GetComponentsInChildren<TextMeshPro>();
            for (float k = 0; k < 1; k += Time.deltaTime / dur)
            {
                if (root == null) yield break;
                float e = WorldKit.EaseInOut(k);
                root.localScale = s0 * (1 - 0.04f * e);
                foreach (var t in texts) if (t != null) t.alpha = Mathf.Min(t.alpha, 1 - e);
                yield return null;
            }
        }
    }
}
