using System.Collections.Generic;
using Audio;
using Core;
using Feel;
using UnityEngine;

namespace Combat
{
    /// <summary>
    /// Dynamic 3D physics range prop (pendulums, physics crates) responding to ballistic
    /// impulses, explosion forces, PhysicsMaterial collisions, and [T] range reset.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class PhysicsRangeProp : MonoBehaviour
    {
        private static readonly List<PhysicsRangeProp> AllProps = new(16);

        [SerializeField] private float impactImpulseScale = 10f;
        [SerializeField] private string propLabel = "STEEL PROP";
        [SerializeField] private Rigidbody body;

        private Vector3 _spawnPos;
        private Quaternion _spawnRot;
        private float _lastCollisionSoundTime = -10f;

        public Rigidbody Body => body;
        public string PropLabel => propLabel;

        public static IReadOnlyList<PhysicsRangeProp> ActiveProps => AllProps;

        public static void ResetAllProps()
        {
            for (var i = 0; i < AllProps.Count; i++)
            {
                if (AllProps[i] != null)
                {
                    AllProps[i].ResetPose();
                }
            }
        }

        public void Configure(Rigidbody rb, float impulseScale, string label)
        {
            body = rb;
            impactImpulseScale = Mathf.Max(1f, impulseScale);
            if (!string.IsNullOrEmpty(label)) propLabel = label;
            _spawnPos = transform.position;
            _spawnRot = transform.rotation;
        }

        private void Awake()
        {
            if (body == null) body = GetComponent<Rigidbody>();
            _spawnPos = transform.position;
            _spawnRot = transform.rotation;
        }

        private void OnEnable()
        {
            if (!AllProps.Contains(this))
            {
                AllProps.Add(this);
            }
        }

        private void OnDisable()
        {
            AllProps.Remove(this);
        }

        public void ApplyBallisticImpulse(Vector3 hitPoint, Vector3 direction, float damage)
        {
            if (body == null) body = GetComponent<Rigidbody>();
            if (body == null) return;

            var dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            var impulseMag = impactImpulseScale + damage * 0.14f;
            body.WakeUp();
            body.AddForceAtPosition(dir * impulseMag, hitPoint, ForceMode.Impulse);
            body.AddTorque(Vector3.Cross(Vector3.up, dir) * (impulseMag * 0.18f), ForceMode.Impulse);

            VFXManager.Instance?.Play(VfxKind.HitSpark, hitPoint, Palette.Accent);
            AudioManager.Instance?.PlayHit();
            FeelManager.Instance?.TriggerHitmarker(false);
        }

        public void ApplyBlastImpulse(Vector3 center, float explosionRadius, float damage)
        {
            if (body == null) body = GetComponent<Rigidbody>();
            if (body == null) return;

            var impulseMag = (impactImpulseScale + damage * 0.18f) * 1.4f;
            body.WakeUp();
            body.AddExplosionForce(impulseMag, center, Mathf.Max(1f, explosionRadius), 0.45f, ForceMode.Impulse);
        }

        public void ResetPose()
        {
            if (body == null) body = GetComponent<Rigidbody>();
            if (body != null)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            transform.SetPositionAndRotation(_spawnPos, _spawnRot);
            if (body != null)
            {
                body.Sleep();
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision == null) return;
            if (collision.relativeVelocity.magnitude <= 1.6f) return;
            if (Time.time - _lastCollisionSoundTime < 0.15f) return;

            _lastCollisionSoundTime = Time.time;
            var hitPt = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            VFXManager.Instance?.Play(VfxKind.HitSpark, hitPt, Palette.RailgunCyan);
            AudioManager.Instance?.PlayHit();
        }
    }
}
