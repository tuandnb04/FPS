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
    public enum DroneKind
    {
        EnemyFpvKamikaze,
        EnemyGrenadeDropper,
        FriendlyReconStrike
    }

    /// <summary>
    /// Modern drone unit: Enemy FPV Kamikaze, Enemy Mavic-style Grenade Dropper,
    /// and Friendly Recon/Strike FPV Drone. Features a vertical capsule hitbox so horizontal
    /// small arms & shotguns can shoot drones out of mid-air.
    /// </summary>
    public sealed class DroneUnit : MonoBehaviour
    {
        public DroneKind Kind { get; private set; }
        public float MaxHp { get; private set; } = 28f;
        public float CurrentHp { get; private set; }
        public bool IsDead { get; private set; }

        private float _cruiseHeight = 2.5f;
        private float _speed = 8.2f;
        private float _buzzTimer;
        private float _dropCooldown = 3.2f;
        private float _orbitAngle;
        private float _friendlyLife = 14f;
        private bool _diving;
        private Vector3 _diveTarget;
        private Transform _lockedEnemyTf;
        private EwJammerNode _lockedJammer;
        private ArmoredVehicleController _lockedVehicle;
        private EnemyController _lockedInfantry;

        private readonly Transform[] _rotors = new Transform[4];
        private Material _frameMat;
        private Material _ledMat;
        private MeshRenderer _frameRenderer;
        private bool _thermalActive;
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly Collider[] OverlapBuffer = new Collider[24];

        public void Initialize(Vector3 spawnWorldPos, DroneKind kind)
        {
            Kind = kind;
            IsDead = false;
            _diving = false;
            _buzzTimer = 0.4f;
            _dropCooldown = 2.4f;
            _friendlyLife = 14f;
            _orbitAngle = Random.Range(0f, 360f);

            switch (kind)
            {
                case DroneKind.EnemyFpvKamikaze:
                    MaxHp = 28f;
                    _cruiseHeight = 2.5f;
                    _speed = 8.2f;
                    break;
                case DroneKind.EnemyGrenadeDropper:
                    MaxHp = 40f;
                    _cruiseHeight = 4.0f;
                    _speed = 5.4f;
                    break;
                case DroneKind.FriendlyReconStrike:
                    MaxHp = 45f;
                    _cruiseHeight = 3.2f;
                    _speed = 11.5f;
                    break;
            }
            CurrentHp = MaxHp;
            transform.position = new Vector3(spawnWorldPos.x, _cruiseHeight, spawnWorldPos.z);

            BuildVisuals();
            ModernWarfareDirector.RegisterDrone(this);
        }

        private void BuildVisuals()
        {
            if (_frameRenderer != null) return;

            // Vertical capsule hitbox reaching down to y = 1.15m so horizontal bullets hit mid-air drones
            var col = gameObject.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, -0.65f, 0f);
            col.radius = 0.68f;
            col.height = 2.2f;

            _frameMat = Palette.CreateLitMaterial("Mat_DroneFrameRuntime", new Color(0.16f, 0.18f, 0.21f, 1f), 0.35f, 0.45f);
            var ledColor = Kind == DroneKind.FriendlyReconStrike ? Palette.M3HeliosCoreCyan : Palette.EnemySecondary;
            _ledMat = Palette.CreateUnlitMaterial("Mat_DroneLedRuntime", ledColor, 1.7f);

            var hub = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hub.name = "DroneHub";
            hub.transform.SetParent(transform, false);
            Destroy(hub.GetComponent<Collider>());
            hub.transform.localScale = new Vector3(0.36f, 0.14f, 0.46f);
            _frameRenderer = hub.GetComponent<MeshRenderer>();
            _frameRenderer.sharedMaterial = _frameMat;

            var led = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            led.name = "DroneLed";
            led.transform.SetParent(transform, false);
            Destroy(led.GetComponent<Collider>());
            led.transform.localPosition = new Vector3(0f, 0.10f, 0f);
            led.transform.localScale = Vector3.one * 0.14f;
            led.GetComponent<MeshRenderer>().sharedMaterial = _ledMat;

            Vector3[] armOffsets =
            {
                new(-0.34f, 0.04f, 0.34f),
                new(0.34f, 0.04f, 0.34f),
                new(-0.34f, 0.04f, -0.34f),
                new(0.34f, 0.04f, -0.34f)
            };
            for (var i = 0; i < 4; i++)
            {
                var rotor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                rotor.name = "Rotor_" + i;
                rotor.transform.SetParent(transform, false);
                Destroy(rotor.GetComponent<Collider>());
                rotor.transform.localPosition = armOffsets[i];
                rotor.transform.localScale = new Vector3(0.34f, 0.015f, 0.34f);
                var rmr = rotor.GetComponent<MeshRenderer>();
                rmr.sharedMaterial = _frameMat;
                rmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _rotors[i] = rotor.transform;
            }
        }

        public void SetThermalHighlight(bool active)
        {
            _thermalActive = active;
            if (_frameRenderer == null || _frameMat == null) return;
            if (_thermalActive)
            {
                _frameMat.EnableKeyword("_EMISSION");
                _frameMat.SetColor(EmissionColor, Palette.C4Amber * 1.35f);
            }
            else
            {
                _frameMat.SetColor(EmissionColor, Color.black);
            }
        }

        private void Update()
        {
            if (IsDead) return;
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing) return;

            var dt = Time.deltaTime;
            if (dt <= 0f) return;

            for (var i = 0; i < _rotors.Length; i++)
            {
                if (_rotors[i] != null) _rotors[i].Rotate(0f, 1440f * dt, 0f, Space.Self);
            }

            if (Kind == DroneKind.FriendlyReconStrike)
            {
                StepFriendlyReconStrike(dt);
            }
            else if (Kind == DroneKind.EnemyFpvKamikaze)
            {
                StepEnemyFpvKamikaze(dt);
            }
            else
            {
                StepEnemyGrenadeDropper(dt);
            }
        }

        private void StepEnemyFpvKamikaze(float dt)
        {
            _buzzTimer -= dt;
            if (_buzzTimer <= 0f)
            {
                _buzzTimer = 1.6f;
                AudioManager.Instance?.PlayFpvBuzz(0.22f);
            }

            var player = PlayerController.Instance;
            if (player == null || player.IsDead) return;

            var targetPos = player.transform.position + Vector3.up * 0.9f;
            if (ModernWarfareDirector.IsLineBlockedBySmoke(transform.position, targetPos))
            {
                transform.Rotate(0f, 45f * dt, 0f);
                return;
            }

            var toTarget = targetPos - transform.position;
            var flatDist = new Vector2(toTarget.x, toTarget.z).magnitude;
            if (flatDist < 6.2f) _diving = true;

            var desiredY = _diving ? 0.9f : _cruiseHeight;
            var moveTarget = new Vector3(targetPos.x, desiredY, targetPos.z);
            var dir = (moveTarget - transform.position);
            var dist = dir.magnitude;
            if (dist > 0.01f)
            {
                var step = dir / dist * (_speed * (_diving ? 1.35f : 1f) * dt);
                transform.position += step;
                var flatFwd = new Vector3(dir.x, 0f, dir.z);
                if (flatFwd.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(flatFwd.normalized, Vector3.up);
            }

            if (dist <= 1.45f)
            {
                DetonatePayload(transform.position, 3.2f, 36f, isFriendly: false, inflictBleed: true);
            }
        }

        private void StepEnemyGrenadeDropper(float dt)
        {
            var player = PlayerController.Instance;
            if (player == null || player.IsDead) return;

            var targetPos = player.transform.position;
            var desiredPos = new Vector3(targetPos.x, _cruiseHeight, targetPos.z);
            var delta = desiredPos - transform.position;
            if (delta.magnitude > 1.2f)
            {
                transform.position += delta.normalized * (_speed * dt);
            }

            if (ModernWarfareDirector.IsLineBlockedBySmoke(transform.position, targetPos))
            {
                return;
            }

            _dropCooldown -= dt;
            if (_dropCooldown <= 0f)
            {
                _dropCooldown = 4.5f;
                EnemySpawner.Instance?.SpawnHazardTelegraph(targetPos, 3.0f, 34f);
                FeelManager.Instance?.SpawnFloatingText(transform.position, "VOG-17 DROP!", Palette.EnemySecondary);
            }
        }

        private void StepFriendlyReconStrike(float dt)
        {
            _friendlyLife -= dt;
            if (_friendlyLife <= 0f)
            {
                AcquireStrikeTarget();
                if (_lockedEnemyTf != null)
                {
                    _diving = true;
                }
                else
                {
                    Die(killedByPlayer: false);
                    return;
                }
            }

            if (!_diving)
            {
                var player = PlayerController.Instance;
                var center = player != null ? player.transform.position : transform.position;
                _orbitAngle += 62f * dt;
                var rad = _orbitAngle * Mathf.Deg2Rad;
                var desired = center + new Vector3(Mathf.Cos(rad) * 7.2f, _cruiseHeight, Mathf.Sin(rad) * 7.2f);
                transform.position = Vector3.MoveTowards(transform.position, desired, _speed * dt);

                if (_friendlyLife <= 3.5f)
                {
                    AcquireStrikeTarget();
                    if (_lockedEnemyTf != null) _diving = true;
                }
                return;
            }

            if (_lockedEnemyTf == null)
            {
                Die(killedByPlayer: false);
                return;
            }

            _diveTarget = _lockedEnemyTf.position + Vector3.up * 0.8f;
            var dir = _diveTarget - transform.position;
            var dist = dir.magnitude;
            if (dist > 0.01f)
            {
                transform.position += (dir / dist) * (_speed * 1.5f * dt);
            }
            if (dist <= 1.6f)
            {
                DetonatePayload(_diveTarget, 4.2f, 165f, isFriendly: true, inflictBleed: false);
            }
        }

        private void AcquireStrikeTarget()
        {
            _lockedEnemyTf = null;
            _lockedJammer = null;
            _lockedVehicle = null;
            _lockedInfantry = null;

            var jammers = ModernWarfareDirector.ActiveJammers;
            for (var i = 0; i < jammers.Count; i++)
            {
                if (jammers[i] != null && !jammers[i].IsDestroyed)
                {
                    _lockedJammer = jammers[i];
                    _lockedEnemyTf = jammers[i].transform;
                    return;
                }
            }

            var vehicles = ModernWarfareDirector.ActiveVehicles;
            for (var i = 0; i < vehicles.Count; i++)
            {
                if (vehicles[i] != null && !vehicles[i].IsDestroyed)
                {
                    _lockedVehicle = vehicles[i];
                    _lockedEnemyTf = vehicles[i].transform;
                    return;
                }
            }

            var enemies = EnemySpawner.Instance != null ? EnemySpawner.Instance.ActiveEnemies : null;
            if (enemies != null)
            {
                for (var i = 0; i < enemies.Count; i++)
                {
                    if (enemies[i] != null && !enemies[i].IsDead)
                    {
                        _lockedInfantry = enemies[i];
                        _lockedEnemyTf = enemies[i].transform;
                        return;
                    }
                }
            }
        }

        public void ApplyDamage(float dmg, Vector3 hitPoint)
        {
            if (IsDead || dmg <= 0f) return;
            CurrentHp -= dmg;
            VFXManager.Instance?.Play(VfxKind.HitSpark, hitPoint, Palette.Accent);
            if (CurrentHp <= 0f)
            {
                Die(killedByPlayer: true);
            }
        }

        public void DisableByEwJammer()
        {
            if (IsDead || Kind == DroneKind.FriendlyReconStrike) return;
            IsDead = true;
            VFXManager.Instance?.Play(VfxKind.HitSpark, transform.position, Palette.M3HeliosCoreCyan);
            FeelManager.Instance?.SpawnFloatingText(transform.position + Vector3.up * 0.6f, "DRONE JAMMED!", Palette.M3HeliosCoreCyan);
            GameManager.Instance?.AddScoreAndKill(60);
            ModernWarfareDirector.UnregisterDrone(this);
            Destroy(gameObject);
        }

        private void Die(bool killedByPlayer)
        {
            if (IsDead) return;
            IsDead = true;

            VFXManager.Instance?.Play(VfxKind.EnemyDeath, transform.position, Kind == DroneKind.FriendlyReconStrike ? Palette.M3HeliosCoreCyan : Palette.RocketOrange);
            if (killedByPlayer && Kind != DroneKind.FriendlyReconStrike)
            {
                AudioManager.Instance?.PlayEnemyExplode();
                FeelManager.Instance?.SpawnFloatingText(transform.position + Vector3.up * 0.6f, "FPV INTERCEPTED!", Palette.Accent);
                GameManager.Instance?.AddScoreAndKill(80);
            }

            ModernWarfareDirector.UnregisterDrone(this);
            Destroy(gameObject);
        }

        private void DetonatePayload(Vector3 center, float radius, float dmg, bool isFriendly, bool inflictBleed)
        {
            if (IsDead) return;
            IsDead = true;

            VFXManager.Instance?.Play(VfxKind.EnemyDeath, center, Palette.RocketOrange);
            VFXManager.Instance?.Play(VfxKind.LevelUpNova, center, Palette.C4Amber);
            VFXManager.Instance?.SpawnScorchMark(center, radius * 0.7f);
            AudioManager.Instance?.PlayEnemyExplode();
            FeelManager.Instance?.TriggerCameraShake(0.32f);

            var hitCount = Physics.OverlapSphereNonAlloc(center, radius, OverlapBuffer, Projectile.GetCombatHitLayerMask(), QueryTriggerInteraction.Ignore);
            for (var i = 0; i < hitCount; i++)
            {
                var col = OverlapBuffer[i];
                if (col == null) continue;
                var target = Projectile.ResolveColliderTarget(col);

                if (isFriendly)
                {
                    if (target.Kind == Projectile.TargetKind.Enemy && target.Enemy != null && !target.Enemy.IsDead)
                    {
                        target.Enemy.ApplyDamage(dmg, target.Enemy.transform.position + Vector3.up * 0.8f, Vector3.down, isCrit: true, isExplosive: true);
                    }
                    else if (target.Kind == Projectile.TargetKind.ArmoredVehicle && target.ArmoredVehicle != null && !target.ArmoredVehicle.IsDestroyed)
                    {
                        target.ArmoredVehicle.ApplyBallisticHit(dmg, center, Vector3.down, isExplosive: true, isArmorPiercing: true, isTopAttack: true);
                    }
                    else if (target.Kind == Projectile.TargetKind.EwJammer && target.EwJammer != null && !target.EwJammer.IsDestroyed)
                    {
                        target.EwJammer.ApplyDamage(dmg, center, isExplosive: true);
                    }
                }
                else
                {
                    if (target.Kind == Projectile.TargetKind.Player && target.Player != null)
                    {
                        target.Player.TakeDamage(dmg, center, isExplosive: true, inflictBleed: inflictBleed);
                    }
                }
            }

            ModernWarfareDirector.UnregisterDrone(this);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            ModernWarfareDirector.UnregisterDrone(this);
            if (_frameMat != null) Destroy(_frameMat);
            if (_ledMat != null) Destroy(_ledMat);
        }
    }
}
