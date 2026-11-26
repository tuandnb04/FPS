using Audio;
using Character;
using Core;
using Feel;
using UI;
using UnityEngine;

namespace ModernWarfare
{
    /// <summary>
    /// BTR-82A / BMP-2 style Infantry Fighting Vehicle (IFV) with directional armor,
    /// front/side Explosive Reactive Armor (ERA) bricks, 30mm autocannon turret,
    /// and anti-drone slat cage.
    /// </summary>
    public sealed class ArmoredVehicleController : MonoBehaviour
    {
        public float MaxHp { get; private set; } = 520f;
        public float CurrentHp { get; private set; }
        public bool IsDestroyed { get; private set; }
        public bool FrontEraIntact { get; private set; } = true;
        public bool SideEraIntact { get; private set; } = true;

        private Vector3 _patrolOrigin;
        private float _patrolPhase;
        private float _fireCooldown = 2.5f;
        private int _burstRemaining;
        private float _burstTimer;

        private Transform _turretPivot;
        private Transform _muzzleTip;
        private GameObject _frontEraVisual;
        private GameObject _sideEraVisual;
        private MeshRenderer _hullRenderer;
        private Material _hullMat;
        private Material _eraMat;
        private Material _darkMat;
        private bool _thermalActive;
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        public void Initialize(Vector3 worldPos, float maxHp = 520f)
        {
            MaxHp = Mathf.Max(120f, maxHp);
            CurrentHp = MaxHp;
            IsDestroyed = false;
            FrontEraIntact = true;
            SideEraIntact = true;
            _patrolOrigin = new Vector3(worldPos.x, 0f, worldPos.z);
            transform.position = _patrolOrigin;

            BuildVisuals();
            ModernWarfareDirector.RegisterVehicle(this);
        }

        private void BuildVisuals()
        {
            if (_hullRenderer != null) return;

            var col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.05f, 0f);
            col.size = new Vector3(2.4f, 1.9f, 4.8f);

            _hullMat = Palette.CreateLitMaterial("Mat_IfvHullRuntime", new Color(0.24f, 0.28f, 0.22f, 1f), 0.22f, 0.35f);
            _eraMat = Palette.CreateLitMaterial("Mat_IfvEraRuntime", new Color(0.32f, 0.36f, 0.26f, 1f), 0.15f, 0.28f);
            _darkMat = Palette.CreateLitMaterial("Mat_IfvDarkRuntime", new Color(0.11f, 0.12f, 0.14f, 1f), 0.3f, 0.4f);

            var hull = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hull.name = "IfvHull";
            hull.transform.SetParent(transform, false);
            Destroy(hull.GetComponent<Collider>());
            hull.transform.localPosition = new Vector3(0f, 0.72f, 0f);
            hull.transform.localScale = new Vector3(2.35f, 0.95f, 4.7f);
            _hullRenderer = hull.GetComponent<MeshRenderer>();
            _hullRenderer.sharedMaterial = _hullMat;

            _frontEraVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _frontEraVisual.name = "FrontEraBricks";
            _frontEraVisual.transform.SetParent(transform, false);
            Destroy(_frontEraVisual.GetComponent<Collider>());
            _frontEraVisual.transform.localPosition = new Vector3(0f, 0.78f, 2.42f);
            _frontEraVisual.transform.localScale = new Vector3(2.0f, 0.45f, 0.18f);
            _frontEraVisual.GetComponent<MeshRenderer>().sharedMaterial = _eraMat;

            _sideEraVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _sideEraVisual.name = "SideEraBricks";
            _sideEraVisual.transform.SetParent(transform, false);
            Destroy(_sideEraVisual.GetComponent<Collider>());
            _sideEraVisual.transform.localPosition = new Vector3(0f, 0.72f, 0f);
            _sideEraVisual.transform.localScale = new Vector3(2.52f, 0.42f, 3.4f);
            _sideEraVisual.GetComponent<MeshRenderer>().sharedMaterial = _eraMat;

            var turretGo = new GameObject("IfvTurretPivot");
            turretGo.transform.SetParent(transform, false);
            turretGo.transform.localPosition = new Vector3(0f, 1.38f, 0.2f);
            _turretPivot = turretGo.transform;

            var turretBody = GameObject.CreatePrimitive(PrimitiveType.Cube);
            turretBody.name = "TurretBody";
            turretBody.transform.SetParent(_turretPivot, false);
            Destroy(turretBody.GetComponent<Collider>());
            turretBody.transform.localScale = new Vector3(1.25f, 0.58f, 1.55f);
            turretBody.GetComponent<MeshRenderer>().sharedMaterial = _hullMat;

            var barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            barrel.name = "Autocannon30mm";
            barrel.transform.SetParent(_turretPivot, false);
            Destroy(barrel.GetComponent<Collider>());
            barrel.transform.localPosition = new Vector3(0f, 0.05f, 1.55f);
            barrel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            barrel.transform.localScale = new Vector3(0.11f, 1.15f, 0.11f);
            barrel.GetComponent<MeshRenderer>().sharedMaterial = _darkMat;

            var muzzleGo = new GameObject("IfvMuzzleTip");
            muzzleGo.transform.SetParent(_turretPivot, false);
            muzzleGo.transform.localPosition = new Vector3(0f, 0.05f, 2.75f);
            _muzzleTip = muzzleGo.transform;
        }

        public void SetThermalHighlight(bool active)
        {
            _thermalActive = active;
            if (_hullRenderer == null || _hullMat == null) return;
            if (_thermalActive)
            {
                _hullMat.EnableKeyword("_EMISSION");
                _hullMat.SetColor(EmissionColor, Palette.C4Amber * 1.1f);
            }
            else
            {
                _hullMat.SetColor(EmissionColor, Color.black);
            }
        }

        private void Update()
        {
            if (IsDestroyed) return;
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing) return;

            var dt = Time.deltaTime;
            if (dt <= 0f) return;

            _patrolPhase += dt * 0.35f;
            var desiredX = _patrolOrigin.x + Mathf.Sin(_patrolPhase) * 6.5f;
            var nextPos = Vector3.MoveTowards(transform.position, new Vector3(desiredX, 0f, _patrolOrigin.z), 2.8f * dt);
            var moveDir = nextPos - transform.position;
            if (moveDir.sqrMagnitude > 0.0001f)
            {
                transform.position = nextPos;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(moveDir.normalized, Vector3.up), 4f * dt);
            }

            var player = PlayerController.Instance;
            if (player == null || player.IsDead) return;

            var aimOrigin = _muzzleTip != null ? _muzzleTip.position : transform.position + Vector3.up * 1.4f;
            var targetPos = player.transform.position + Vector3.up * 0.9f;
            var toTarget = targetPos - aimOrigin;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.01f && _turretPivot != null)
            {
                _turretPivot.rotation = Quaternion.Slerp(_turretPivot.rotation, Quaternion.LookRotation(toTarget.normalized, Vector3.up), 5f * dt);
            }

            if (ModernWarfareDirector.IsLineBlockedBySmoke(aimOrigin, targetPos))
            {
                _burstRemaining = 0;
                return;
            }

            if (_burstRemaining > 0)
            {
                _burstTimer -= dt;
                if (_burstTimer <= 0f)
                {
                    _burstRemaining--;
                    _burstTimer = 0.16f;
                    FireAutocannon(player);
                }
                return;
            }

            _fireCooldown -= dt;
            if (_fireCooldown <= 0f && toTarget.sqrMagnitude <= 26f * 26f)
            {
                _fireCooldown = 2.8f;
                _burstRemaining = 4;
                _burstTimer = 0f;
            }
        }

        private void FireAutocannon(PlayerController player)
        {
            if (player == null || player.Weapon == null || _muzzleTip == null) return;
            var dir = _turretPivot != null ? _turretPivot.forward : transform.forward;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
            player.Weapon.SpawnEnemyProjectile(_muzzleTip.position, dir.normalized, 22f, 18f, Palette.C4Amber, new Vector3(0.08f, 0.45f, 0.08f), 2.2f);
            VFXManager.Instance?.Play(VfxKind.MuzzleFlash, _muzzleTip.position, Palette.C4Amber);
            AudioManager.Instance?.PlayAutocannonShot(0.32f);
        }

        public void ApplyBallisticHit(float damage, Vector3 hitPoint, Vector3 shotDir, bool isExplosive, bool isArmorPiercing, bool isTopAttack = false)
        {
            if (IsDestroyed || damage <= 0f) return;

            var effectiveDmg = damage;
            if (isTopAttack)
            {
                effectiveDmg *= 1.5f;
                FeelManager.Instance?.SpawnFloatingText(hitPoint + Vector3.up * 0.7f, "TOP-ATTACK -" + Mathf.RoundToInt(effectiveDmg), Palette.C4Amber);
            }
            else
            {
                var flatShot = new Vector3(shotDir.x, 0f, shotDir.z);
                if (flatShot.sqrMagnitude > 0.001f) flatShot.Normalize();
                var dot = Vector3.Dot(flatShot, transform.forward);

                if (dot < -0.35f)
                {
                    if (!isExplosive && !isArmorPiercing)
                    {
                        VFXManager.Instance?.Play(VfxKind.HitSpark, hitPoint, Palette.Accent);
                        AudioManager.Instance?.PlayArmorRicochet();
                        FeelManager.Instance?.SpawnFloatingText(hitPoint + Vector3.up * 0.5f, "ARMOR RICOCHET!", Palette.MutedText);
                        return;
                    }
                    if (isExplosive && FrontEraIntact)
                    {
                        FrontEraIntact = false;
                        if (_frontEraVisual != null) _frontEraVisual.SetActive(false);
                        effectiveDmg *= 0.55f;
                        VFXManager.Instance?.Play(VfxKind.LevelUpNova, hitPoint, Palette.C4Amber);
                        FeelManager.Instance?.SpawnFloatingText(hitPoint + Vector3.up * 0.7f, "FRONT ERA DETONATED!", Palette.C4Amber);
                    }
                }
                else if (dot <= 0.35f)
                {
                    if (isExplosive && SideEraIntact)
                    {
                        SideEraIntact = false;
                        if (_sideEraVisual != null) _sideEraVisual.SetActive(false);
                        effectiveDmg *= 0.75f;
                    }
                    else
                    {
                        effectiveDmg *= isExplosive ? 1.25f : (isArmorPiercing ? 0.85f : 0.35f);
                    }
                }
                else
                {
                    effectiveDmg *= isExplosive ? 1.65f : 0.85f;
                }
            }

            CurrentHp = Mathf.Max(0f, CurrentHp - effectiveDmg);
            VFXManager.Instance?.Play(VfxKind.HitSpark, hitPoint, Palette.RocketOrange);

            if (CurrentHp <= 0f)
            {
                DestroyVehicle();
            }
        }

        private void DestroyVehicle()
        {
            if (IsDestroyed) return;
            IsDestroyed = true;

            var pos = transform.position;
            VFXManager.Instance?.Play(VfxKind.EnemyDeath, pos + Vector3.up * 1.1f, Palette.RocketOrange);
            VFXManager.Instance?.Play(VfxKind.LevelUpNova, pos + Vector3.up * 0.8f, Palette.C4Amber);
            VFXManager.Instance?.SpawnScorchMark(pos, 3.6f);
            AudioManager.Instance?.PlayEnemyExplode();
            FeelManager.Instance?.TriggerCameraShake(0.55f);
            FeelManager.Instance?.SpawnFloatingText(pos + Vector3.up * 2.2f, "IFV DESTROYED! +350", Palette.CreditGold);
            GameManager.Instance?.AddScoreAndKill(350);

            if (_hullMat != null) _hullMat.color = new Color(0.08f, 0.08f, 0.09f, 1f);
            if (_frontEraVisual != null) _frontEraVisual.SetActive(false);
            if (_sideEraVisual != null) _sideEraVisual.SetActive(false);

            ModernWarfareDirector.Instance?.SpawnAmmoCrate(pos + transform.right * 2.6f);
            ModernWarfareDirector.UnregisterVehicle(this);
        }

        private void OnDestroy()
        {
            ModernWarfareDirector.UnregisterVehicle(this);
            if (_hullMat != null) Destroy(_hullMat);
            if (_eraMat != null) Destroy(_eraMat);
            if (_darkMat != null) Destroy(_darkMat);
        }
    }
}
