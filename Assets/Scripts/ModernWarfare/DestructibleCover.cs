using Audio;
using Core;
using Feel;
using UnityEngine;
using UnityEngine.AI;

namespace ModernWarfare
{
    /// <summary>
    /// Destructible cover component for sandbags, jersey barriers, and crates.
    /// Degrades visually as it takes fire and collapses into passable rubble at 0 HP.
    /// </summary>
    public sealed class DestructibleCover : MonoBehaviour
    {
        [SerializeField] private float maxHp = 140f;

        public float MaxHp => maxHp;
        public float CurrentHp { get; private set; }
        public bool IsDestroyed { get; private set; }

        private Vector3 _initialScale = Vector3.one;
        private bool _hasCapturedInitial;
        private Collider[] _colliders;
        private NavMeshObstacle[] _obstacles;
        private MeshRenderer[] _renderers;

        public void Configure(float hp)
        {
            maxHp = Mathf.Max(20f, hp);
            CaptureInitialState();
            ResetCover();
        }

        private void Awake()
        {
            CaptureInitialState();
            ResetCover();
        }

        private void OnEnable()
        {
            ModernWarfareDirector.RegisterDestructibleCover(this);
        }

        private void OnDisable()
        {
            ModernWarfareDirector.UnregisterDestructibleCover(this);
        }

        private void CaptureInitialState()
        {
            if (_hasCapturedInitial) return;
            _hasCapturedInitial = true;
            _initialScale = transform.localScale;
            _colliders = GetComponentsInChildren<Collider>(true);
            _obstacles = GetComponentsInChildren<NavMeshObstacle>(true);
            _renderers = GetComponentsInChildren<MeshRenderer>(true);
        }

        public void ResetCover()
        {
            CaptureInitialState();
            CurrentHp = maxHp;
            IsDestroyed = false;
            transform.localScale = _initialScale;

            if (_colliders != null)
            {
                for (var i = 0; i < _colliders.Length; i++)
                {
                    if (_colliders[i] != null) _colliders[i].enabled = true;
                }
            }
            if (_obstacles != null)
            {
                for (var i = 0; i < _obstacles.Length; i++)
                {
                    if (_obstacles[i] != null) _obstacles[i].enabled = true;
                }
            }
        }

        public void ApplyDamage(float damage, Vector3 hitPoint, bool isExplosive)
        {
            if (IsDestroyed || damage <= 0f) return;

            var effective = isExplosive ? damage * 2.5f : damage;
            CurrentHp = Mathf.Max(0f, CurrentHp - effective);
            VFXManager.Instance?.Play(VfxKind.HitSpark, hitPoint, new Color(0.76f, 0.70f, 0.58f, 1f));

            var ratio = CurrentHp / maxHp;
            if (ratio <= 0f)
            {
                CollapseCover();
            }
            else if (ratio < 0.30f)
            {
                transform.localScale = new Vector3(_initialScale.x, _initialScale.y * 0.62f, _initialScale.z);
            }
            else if (ratio < 0.65f)
            {
                transform.localScale = new Vector3(_initialScale.x, _initialScale.y * 0.86f, _initialScale.z);
            }
        }

        private void CollapseCover()
        {
            if (IsDestroyed) return;
            IsDestroyed = true;

            transform.localScale = new Vector3(_initialScale.x, _initialScale.y * 0.18f, _initialScale.z);
            if (_colliders != null)
            {
                for (var i = 0; i < _colliders.Length; i++)
                {
                    if (_colliders[i] != null) _colliders[i].enabled = false;
                }
            }
            if (_obstacles != null)
            {
                for (var i = 0; i < _obstacles.Length; i++)
                {
                    if (_obstacles[i] != null) _obstacles[i].enabled = false;
                }
            }

            var pos = transform.position;
            VFXManager.Instance?.Play(VfxKind.EnemyDeath, pos + Vector3.up * 0.4f, new Color(0.65f, 0.58f, 0.48f, 1f));
            VFXManager.Instance?.SpawnScorchMark(pos, 1.5f);
            AudioManager.Instance?.PlayHit();
            FeelManager.Instance?.SpawnFloatingText(pos + Vector3.up * 0.9f, "COVER BREACHED!", Palette.C4Amber);
        }
    }
}
