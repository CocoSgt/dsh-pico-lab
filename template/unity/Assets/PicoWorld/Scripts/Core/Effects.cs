using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PicoWorld
{
    /// <summary>Springy wobble a block does when a finger pokes it.</summary>
    public class Wobble : MonoBehaviour
    {
        Vector3 _home, _vel;
        bool _hasHome;
        float _cooldown;

        public void SetHome(Vector3 local) { _home = local; _hasHome = true; }

        public void Kick()
        {
            if (!_hasHome || _cooldown > 0) return;
            _vel += new Vector3(Random.Range(-0.12f, 0.12f), 0.22f, 0.4f);
            _cooldown = 0.4f;
        }

        void Update()
        {
            if (!_hasHome) return;
            _cooldown -= Time.deltaTime;
            var x = transform.localPosition - _home;
            _vel += (-70f * x - 12f * _vel) * Time.deltaTime;   // one soft give, no jelly
            transform.localPosition += _vel * Time.deltaTime;
        }
    }

    /// <summary>
    /// One-shot puff of fine light dust (no asset needed). Deliberately small and quiet: a few motes that
    /// drift outwards and fade, marking where something just happened — not a celebration.
    /// </summary>
    public static class Burst
    {
        static Material s_Mat;

        public static void Spawn(Vector3 at, Color color, int count)
        {
            count = Mathf.Clamp(Mathf.RoundToInt(count * 0.4f), 3, 18);
            color = Color.Lerp(Art.Lit(color), Art.Paper, 0.25f);
            var go = new GameObject("Burst");
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 1f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.28f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.003f, 0.008f);
            main.startColor = color;
            main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var em = ps.emission;
            em.rateOverTime = 0;
            em.SetBursts(new[] { new ParticleSystem.Burst(0, (short)count) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.012f;
            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.dampen = 0.12f;
            drag.limit = 0.05f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(color, 0), new GradientColorKey(color, 1) },
                new[] { new GradientAlphaKey(0.9f, 0), new GradientAlphaKey(0.5f, 0.4f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            if (s_Mat == null) s_Mat = Resources.Load<Material>("WorldSpark");
            r.material = s_Mat;
            ps.Play();
        }
    }
}
