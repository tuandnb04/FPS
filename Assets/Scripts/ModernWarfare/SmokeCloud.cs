using Core;
using Feel;
using UI;
using UnityEngine;

namespace ModernWarfare
{
    /// <summary>
    /// Volumetric M18 smoke screen that blocks enemy, sniper, IFV, and drone line-of-sight
    /// while remaining penetrable by Thermal FLIR optics.
    /// </summary>
    public sealed class SmokeCloud : MonoBehaviour
    {
        public float Radius { get; private set; } = 4.6f;
        public float RemainingDuration { get; private set; } = 10.5f;

        private ParticleSystem _smokePs;
        private Material _smokeMat;

        public void Initialize(Vector3 worldPos, float radius = 4.6f, float duration = 10.5f)
        {
            transform.position = new Vector3(worldPos.x, 0.1f, worldPos.z);
            Radius = Mathf.Max(2.0f, radius);
            RemainingDuration = Mathf.Max(1.0f, duration);

            BuildVisuals();
            ModernWarfareDirector.RegisterSmokeCloud(this);
        }

        private void BuildVisuals()
        {
            if (_smokePs != null) return;

            var go = new GameObject("SmokePlume");
            go.transform.SetParent(transform, false);
            _smokePs = go.AddComponent<ParticleSystem>();
            _smokePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _smokePs.main;
            main.loop = true;
            main.playOnAwake = true;
            main.duration = 2.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.0f, 3.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.75f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.9f, 3.1f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.76f, 0.79f, 0.82f, 0.62f),
                new Color(0.60f, 0.64f, 0.68f, 0.50f));
            main.gravityModifier = -0.04f;
            main.maxParticles = 72;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = _smokePs.emission;
            emission.rateOverTime = 24f;

            var shape = _smokePs.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = Radius * 0.72f;
            shape.rotation = new Vector3(90f, 0f, 0f);

            var sizeOverLifetime = _smokePs.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            var curve = new AnimationCurve(
                new Keyframe(0f, 0.45f),
                new Keyframe(0.3f, 1.0f),
                new Keyframe(0.85f, 1.15f),
                new Keyframe(1f, 0f));
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, curve);

            _smokeMat = Palette.CreateParticleMaterial("Mat_M18SmokeRuntime", UISpriteFactory.GetSoftParticleTexture());
            var renderer = _smokePs.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _smokeMat;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;

            _smokePs.Play();
        }

        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing) return;

            RemainingDuration -= Time.deltaTime;
            if (RemainingDuration <= 1.2f && _smokePs != null)
            {
                var emission = _smokePs.emission;
                emission.rateOverTime = 0f;
            }
            if (RemainingDuration <= 0f)
            {
                Destroy(gameObject);
            }
        }

        public bool IntersectsSegment2D(Vector3 a, Vector3 b)
        {
            var p = transform.position;
            var ax = a.x;
            var az = a.z;
            var bx = b.x;
            var bz = b.z;
            var dx = bx - ax;
            var dz = bz - az;
            var lenSq = dx * dx + dz * dz;
            if (lenSq < 0.0001f)
            {
                var ddx = p.x - ax;
                var ddz = p.z - az;
                return ddx * ddx + ddz * ddz <= Radius * Radius;
            }

            var t = Mathf.Clamp01(((p.x - ax) * dx + (p.z - az) * dz) / lenSq);
            var cx = ax + t * dx - p.x;
            var cz = az + t * dz - p.z;
            return cx * cx + cz * cz <= Radius * Radius;
        }

        private void OnDestroy()
        {
            ModernWarfareDirector.UnregisterSmokeCloud(this);
            if (_smokeMat != null)
            {
                Destroy(_smokeMat);
                _smokeMat = null;
            }
        }
    }
}
