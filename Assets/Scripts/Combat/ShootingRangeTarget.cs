using System.Collections.Generic;
using Core;
using Feel;
using UnityEngine;

namespace Combat
{
    /// <summary>
    /// Reactive steel shooting range target with hit flash, floating damage readouts,
    /// optional horizontal strafe motion, and timed knockdown/recovery.
    /// </summary>
    public sealed class ShootingRangeTarget : MonoBehaviour
    {
        private static readonly List<ShootingRangeTarget> AllTargets = new(32);
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private float maxHp = 100f;
        [SerializeField] private float respawnDelay = 3f;
        [SerializeField] private float moveAmplitude;
        [SerializeField] private float moveSpeed = 2f;
        [SerializeField] private float movePhaseOffset;
        [SerializeField] private string targetLabel = "TARGET";
        [SerializeField] private Transform targetPivot;
        [SerializeField] private Collider hitCollider;
        [SerializeField] private MeshRenderer[] plateRenderers;

        private float _hp;
        private float _respawnTimer;
        private float _hitFlashTimer;
        private float _currentTiltX;
        private Vector3 _baseLocalPos;
        private float _moveTime;
        private MaterialPropertyBlock _mpb;

        public static IReadOnlyList<ShootingRangeTarget> ActiveTargets => AllTargets;

        public bool IsKnockedDown { get; private set; }
        public float CurrentHp => _hp;
        public float MaxHp => maxHp;
        public string TargetLabel => targetLabel;

        public static void ResetAllTargets()
        {
            for (var i = 0; i < AllTargets.Count; i++)
            {
                var target = AllTargets[i];
                if (target != null)
                {
                    target.ResetTarget();
                }
            }
        }

        public void Configure(
            Transform pivot,
            Collider col,
            MeshRenderer[] renderers,
            float hp,
            float respawnSec,
            float amp,
            float spd,
            float phase,
            string label)
        {
            targetPivot = pivot;
            hitCollider = col;
            plateRenderers = renderers;
            maxHp = Mathf.Max(1f, hp);
            respawnDelay = Mathf.Max(0.25f, respawnSec);
            moveAmplitude = Mathf.Max(0f, amp);
            moveSpeed = Mathf.Max(0f, spd);
            movePhaseOffset = phase;
            targetLabel = string.IsNullOrEmpty(label) ? "TARGET" : label;
            _hp = maxHp;
            _baseLocalPos = transform.localPosition;
        }

        private bool _hasBaseLocalPos;

        private void Awake()
        {
            _hp = maxHp;
            _baseLocalPos = transform.localPosition;
            _hasBaseLocalPos = true;
            if (hitCollider == null) hitCollider = GetComponentInChildren<Collider>();
        }

        private void OnEnable()
        {
            if (!AllTargets.Contains(this))
            {
                AllTargets.Add(this);
            }
            _hp = maxHp;
            if (!_hasBaseLocalPos)
            {
                _baseLocalPos = transform.localPosition;
                _hasBaseLocalPos = true;
            }
        }

        private void OnDisable()
        {
            AllTargets.Remove(this);
        }

        public bool ApplyDamage(float amount, Vector3 hitPoint, bool isCrit = false)
        {
            if (IsKnockedDown || amount <= 0f) return false;

            _hp = Mathf.Max(0f, _hp - amount);
            _hitFlashTimer = 0.14f;

            var dmgColor = isCrit ? Palette.C4Amber : Palette.Accent;
            var dmgText = isCrit ? $"{Mathf.RoundToInt(amount)}!" : $"{Mathf.RoundToInt(amount)}";
            FeelManager.Instance?.SpawnFloatingText(hitPoint + Vector3.up * 0.45f, dmgText, dmgColor);

            if (_hp <= 0f)
            {
                IsKnockedDown = true;
                _respawnTimer = respawnDelay;
                if (hitCollider != null) hitCollider.enabled = false;
                FeelManager.Instance?.SpawnFloatingText(hitPoint + Vector3.up * 0.95f, "DOWN!", Palette.HealthGreen);
            }

            ShootingRangeController.Instance?.RecordHit(amount, IsKnockedDown, targetLabel);
            return IsKnockedDown;
        }

        public void ResetTarget()
        {
            _hp = maxHp;
            IsKnockedDown = false;
            _respawnTimer = 0f;
            _hitFlashTimer = 0f;
            if (hitCollider != null) hitCollider.enabled = true;
            ApplyEmissionFlash(0f);
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (IsKnockedDown)
            {
                _respawnTimer -= dt;
                if (_respawnTimer <= 0f)
                {
                    ResetTarget();
                }
            }
            else if (moveAmplitude > 0.01f)
            {
                _moveTime += dt * moveSpeed;
                transform.localPosition = _baseLocalPos + Vector3.right * (Mathf.Sin(_moveTime + movePhaseOffset) * moveAmplitude);
            }

            if (targetPivot != null)
            {
                var goalTilt = IsKnockedDown ? -82f : 0f;
                if (Mathf.Abs(_currentTiltX - goalTilt) > 0.05f)
                {
                    _currentTiltX = Mathf.MoveTowards(_currentTiltX, goalTilt, 360f * dt);
                    targetPivot.localRotation = Quaternion.Euler(_currentTiltX, 0f, 0f);
                }
            }

            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer = Mathf.Max(0f, _hitFlashTimer - dt);
                ApplyEmissionFlash(_hitFlashTimer / 0.14f);
            }
        }

        private void ApplyEmissionFlash(float normalizedIntensity)
        {
            if (plateRenderers == null || plateRenderers.Length == 0) return;
            _mpb ??= new MaterialPropertyBlock();
            var glow = Palette.Accent * (normalizedIntensity * 1.8f);
            for (var i = 0; i < plateRenderers.Length; i++)
            {
                var mr = plateRenderers[i];
                if (mr == null) continue;
                mr.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionColor, glow);
                mr.SetPropertyBlock(_mpb);
            }
        }
    }
}
