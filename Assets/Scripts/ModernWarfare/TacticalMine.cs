using Audio;
using Character;
using Combat;
using Core;
using Enemies;
using Feel;
using UI;
using UnityEngine;

namespace ModernWarfare
{
    public enum MineKind
    {
        AntiPersonnelTripwire,
        AntiTank
    }

    /// <summary>
    /// Tactical landmine (Anti-Personnel Tripwire or Anti-Tank).
    /// Can be spotted by Recon Drones / Thermal optics and safely cleared by shooting from afar.
    /// </summary>
    public sealed class TacticalMine : MonoBehaviour
    {
        public MineKind Kind { get; private set; } = MineKind.AntiPersonnelTripwire;
        public bool IsDetonated { get; private set; }
        public bool IsSpotted { get; private set; }

        private float _hp = 14f;
        private float _triggerRadius = 1.45f;
        private float _blastRadius = 3.8f;
        private float _damage = 32f;
        private float _armTimer = 0.6f;
        private float _scanTimer;

        private MeshRenderer _bodyRenderer;
        private MeshRenderer _ledRenderer;
        private Material _bodyMat;
        private Material _ledMat;
        private LineRenderer _tripwireLine;
        private bool _thermalActive;

        private static readonly Collider[] OverlapBuffer = new Collider[24];
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        public void Initialize(Vector3 worldPos, MineKind kind)
        {
            Kind = kind;
            IsDetonated = false;
            IsSpotted = false;
            _armTimer = 0.6f;
            transform.position = new Vector3(worldPos.x, 0.02f, worldPos.z);

            if (kind == MineKind.AntiTank)
            {
                _hp = 24f;
                _triggerRadius = 2.15f;
                _blastRadius = 5.0f;
                _damage = 260f;
            }
            else
            {
                _hp = 14f;
                _triggerRadius = 1.45f;
                _blastRadius = 3.8f;
                _damage = 32f;
            }

            BuildVisuals();
            ModernWarfareDirector.RegisterMine(this);
        }

        private void BuildVisuals()
        {
            if (_bodyRenderer != null) return;

            var col = gameObject.AddComponent<SphereCollider>();
            col.radius = Kind == MineKind.AntiTank ? 0.55f : 0.40f;
            col.center = new Vector3(0f, 0.25f, 0f);

            var bodyGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bodyGo.name = "MineBody";
            bodyGo.transform.SetParent(transform, false);
            var bodyCol = bodyGo.GetComponent<Collider>();
            if (bodyCol != null) Destroy(bodyCol);
            bodyGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            bodyGo.transform.localScale = Kind == MineKind.AntiTank
                ? new Vector3(0.68f, 0.08f, 0.68f)
                : new Vector3(0.34f, 0.09f, 0.34f);

            _bodyMat = Palette.CreateLitMaterial("Mat_MineBodyRuntime", new Color(0.24f, 0.28f, 0.20f, 1f), 0.15f, 0.35f);
            _bodyRenderer = bodyGo.GetComponent<MeshRenderer>();
            _bodyRenderer.sharedMaterial = _bodyMat;
            _bodyRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var ledGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ledGo.name = "MineLed";
            ledGo.transform.SetParent(transform, false);
            var ledCol = ledGo.GetComponent<Collider>();
            if (ledCol != null) Destroy(ledCol);
            ledGo.transform.localPosition = new Vector3(0f, 0.17f, 0f);
            ledGo.transform.localScale = Vector3.one * 0.10f;
            _ledMat = Palette.CreateUnlitMaterial("Mat_MineLedRuntime", Palette.EnemySecondary, 1.5f);
            _ledRenderer = ledGo.GetComponent<MeshRenderer>();
            _ledRenderer.sharedMaterial = _ledMat;
            _ledRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            if (Kind == MineKind.AntiPersonnelTripwire)
            {
                var wireGo = new GameObject("Tripwire");
                wireGo.transform.SetParent(transform, false);
                _tripwireLine = wireGo.AddComponent<LineRenderer>();
                _tripwireLine.positionCount = 2;
                _tripwireLine.startWidth = 0.015f;
                _tripwireLine.endWidth = 0.015f;
                _tripwireLine.useWorldSpace = false;
                _tripwireLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _tripwireLine.SetPosition(0, new Vector3(-1.35f, 0.12f, 0f));
                _tripwireLine.SetPosition(1, new Vector3(1.35f, 0.12f, 0f));
                _tripwireLine.sharedMaterial = _ledMat;
            }
        }

        public void SetSpotted(bool spotted)
        {
            IsSpotted = spotted;
            RefreshHighlight();
        }

        public void SetThermalHighlight(bool active)
        {
            _thermalActive = active;
            RefreshHighlight();
        }

        private void RefreshHighlight()
        {
            if (_bodyRenderer == null || _bodyMat == null) return;
            var highlight = _thermalActive || IsSpotted;
            if (highlight)
            {
                _bodyMat.EnableKeyword("_EMISSION");
                _bodyMat.SetColor(EmissionColor, Palette.C4Amber * 1.4f);
            }
            else
            {
                _bodyMat.SetColor(EmissionColor, Color.black);
            }
        }

        public void ApplyDamage(float dmg)
        {
            if (IsDetonated) return;
            _hp -= dmg;
            if (_hp <= 0f)
            {
                Detonate(triggeredByShot: true);
            }
        }

        private void Update()
        {
            if (IsDetonated) return;
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing) return;

            var dt = Time.deltaTime;
            if (_armTimer > 0f)
            {
                _armTimer -= dt;
                return;
            }

            _scanTimer -= dt;
            if (_scanTimer > 0f) return;
            _scanTimer = 0.08f;

            var pos = transform.position;
            var rSq = _triggerRadius * _triggerRadius;

            if (Kind == MineKind.AntiTank)
            {
                var vehicles = ModernWarfareDirector.ActiveVehicles;
                for (var i = 0; i < vehicles.Count; i++)
                {
                    var v = vehicles[i];
                    if (v == null || v.IsDestroyed) continue;
                    var d = v.transform.position - pos;
                    d.y = 0f;
                    if (d.sqrMagnitude <= rSq)
                    {
                        Detonate(triggeredByShot: false);
                        return;
                    }
                }
                return;
            }

            var player = PlayerController.Instance;
            if (player != null && !player.IsDead)
            {
                var d = player.transform.position - pos;
                d.y = 0f;
                if (d.sqrMagnitude <= rSq)
                {
                    Detonate(triggeredByShot: false);
                    return;
                }
            }

            var enemies = EnemySpawner.Instance != null ? EnemySpawner.Instance.ActiveEnemies : null;
            if (enemies != null)
            {
                for (var i = 0; i < enemies.Count; i++)
                {
                    var e = enemies[i];
                    if (e == null || e.IsDead) continue;
                    var d = e.transform.position - pos;
                    d.y = 0f;
                    if (d.sqrMagnitude <= rSq)
                    {
                        Detonate(triggeredByShot: false);
                        return;
                    }
                }
            }
        }

        public void Detonate(bool triggeredByShot)
        {
            if (IsDetonated) return;
            IsDetonated = true;

            var center = transform.position;
            VFXManager.Instance?.Play(VfxKind.EnemyDeath, center + Vector3.up * 0.4f, Palette.RocketOrange);
            VFXManager.Instance?.Play(VfxKind.LevelUpNova, center + Vector3.up * 0.25f, Palette.C4Amber);
            VFXManager.Instance?.SpawnScorchMark(center, _blastRadius * 0.65f);
            AudioManager.Instance?.PlayEnemyExplode();
            FeelManager.Instance?.TriggerCameraShake(0.32f);

            if (triggeredByShot)
            {
                FeelManager.Instance?.SpawnFloatingText(center + Vector3.up * 1.1f, "MINE CLEARED!", Palette.Accent);
            }

            var hitCount = Physics.OverlapSphereNonAlloc(center, _blastRadius, OverlapBuffer, Projectile.GetCombatHitLayerMask(), QueryTriggerInteraction.Ignore);
            for (var i = 0; i < hitCount; i++)
            {
                var col = OverlapBuffer[i];
                if (col == null) continue;
                var target = Projectile.ResolveColliderTarget(col);

                if (target.Kind == Projectile.TargetKind.Player && target.Player != null && !triggeredByShot)
                {
                    target.Player.TakeDamage(_damage, center, isExplosive: true, inflictBleed: true);
                }
                else if (target.Kind == Projectile.TargetKind.Enemy && target.Enemy != null && !target.Enemy.IsDead)
                {
                    target.Enemy.ApplyDamage(triggeredByShot ? 110f : _damage, target.Enemy.transform.position + Vector3.up * 0.8f, Vector3.up, isCrit: true, isExplosive: true);
                }
                else if (target.Kind == Projectile.TargetKind.ArmoredVehicle && target.ArmoredVehicle != null && !target.ArmoredVehicle.IsDestroyed)
                {
                    target.ArmoredVehicle.ApplyBallisticHit(_damage, center, Vector3.up, isExplosive: true, isArmorPiercing: true, isTopAttack: true);
                }
            }

            ModernWarfareDirector.UnregisterMine(this);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            ModernWarfareDirector.UnregisterMine(this);
            if (_bodyMat != null) Destroy(_bodyMat);
            if (_ledMat != null) Destroy(_ledMat);
        }
    }
}
