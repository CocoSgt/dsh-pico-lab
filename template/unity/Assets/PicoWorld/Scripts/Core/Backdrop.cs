using TMPro;
using UnityEngine;

namespace PicoWorld
{
    /// <summary>
    /// The far layer of the background (ART.md §6): the corpus itself, seen from a distance. Three wide rings
    /// of very faint sentences stand 6–13 m away and turn slowly around the viewer, each at its own pace and
    /// direction, so the nearer ring slides against the farther one; every few seconds one sentence comes up
    /// a little and sinks back. Nothing here is meant to be read, and nothing here ever gets brighter than a
    /// third of a foreground label — it is the texture of "being inside language", not content.
    /// Sentences come from Course.BackdropLines (they are in a script, so the font atlas bakes their glyphs).
    /// </summary>
    public class Backdrop : MonoBehaviour
    {
        // radius (m), lines, glyph size in degrees, resting alpha, turn in degrees per second
        static readonly (float radius, int count, float degrees, float alpha, float turn)[] Rings =
        {
            (6.0f, 9, 0.95f, 0.150f, 0.45f),
            (9.0f, 12, 0.78f, 0.105f, -0.30f),
            (13.0f, 15, 0.62f, 0.070f, 0.20f),
        };
        const float GlintGain = 2.4f, GlintTime = 5f;

        Transform[] _rings;
        TextMeshPro[] _lines;
        float[] _rest;
        int _glint = -1;
        float _glintT, _nextGlint = 4f;

        void Start()
        {
            var head = WorldKit.Head;
            transform.position = head != null ? head.position : new Vector3(0, 1.6f, 0);
            var src = Course.BackdropLines;
            if (src == null || src.Length == 0) { enabled = false; return; }
            var rng = new System.Random(7);
            int total = 0;
            foreach (var r in Rings) total += r.count;
            _rings = new Transform[Rings.Length];
            _lines = new TextMeshPro[total];
            _rest = new float[total];
            int n = 0;
            for (int k = 0; k < Rings.Length; k++)
            {
                var ring = Rings[k];
                var root = new GameObject("Ring " + k).transform;
                root.SetParent(transform, false);
                _rings[k] = root;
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
                    _rest[n] = ring.alpha * Mathf.Lerp(0.7f, 1f, (float)rng.NextDouble());
                    t.alpha = _rest[n];
                    _lines[n++] = t;
                }
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int k = 0; k < _rings.Length; k++) _rings[k].Rotate(0f, Rings[k].turn * dt, 0f, Space.Self);

            // one sentence at a time comes up and sinks back: a slow swell, never a flash
            if (_glint < 0)
            {
                _nextGlint -= dt;
                if (_nextGlint <= 0f) { _glint = Random.Range(0, _lines.Length); _glintT = 0f; }
                return;
            }
            _glintT += dt / GlintTime;
            float s = Mathf.Sin(Mathf.Clamp01(_glintT) * Mathf.PI);
            _lines[_glint].alpha = _rest[_glint] * (1f + (GlintGain - 1f) * s * s);
            if (_glintT >= 1f)
            {
                _lines[_glint].alpha = _rest[_glint];
                _glint = -1;
                _nextGlint = Random.Range(1.5f, 4f);
            }
        }
    }
}
