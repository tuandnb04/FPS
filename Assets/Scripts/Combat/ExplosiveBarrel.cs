using System.Collections.Generic;
using Audio;
using Character;
using Core;
using Enemies;
using Feel;
using UnityEngine;

namespace Combat
{
    /// <summary>
    /// Shootable red/amber tactical fuel drum inspired by Modern Warfare compound firefights.
    /// Detonates cleanly via non-alloc OverlapSphere, triggers VFX + camera shake + chained blasts,
    /// and resets cleanly between campaign runs without destroying scene instances.
    /// </summary>
    public sealed class ExplosiveBarrel : MonoBehaviour
    {
        private static readonly List<ExplosiveBarrel> AllBarrels = new(16);
        private static readonly Collider[] OverlapBuffer = new Collider[32];
        private static readonly HashSet<EnemyController> DamagedEnemiesBuffer = new();
        private static readonly HashSet<ShootingRangeTarget> DamagedRangeTargetsBuffer = new();
        private static readonly HashSet<PhysicsRangeProp> DamagedPhysicsPropsBuffer = new();
        private static readonly HashSet<SquadMemberController> DamagedAlliesBuffer = new();

        [SerializeField] private float maxHp = 45f;
        [SerializeField] private float explosionRadius = 5.5f;
        [SerializeField] private float enemyDamage = 195f;
        [SerializeField] private float friendlyDamage = 14f;

        private float _hp;
        private Collider _col;
        private Renderer[] _renderers;

        public bool IsDetonated { get; private set; }

        private void Awake()
        {
            _hp = maxHp;
            _col = GetComponent<Collider>();
            _renderers = GetComponentsInChildren<Renderer>(true);
        }

        private void OnEnable()
        {
            if (!AllBarrels.Contains(this))
            {
                AllBarrels.Add(this);
            }
        }

        private void OnDisable()
        {
            AllBarrels.Remove(this);
        }

        public static void ResetAllBarrels()
        {
            for (var i = 0; i < AllBarrels.Count; i++)
            {
                var barrel = AllBarrels[i];
                if (barrel != null) barrel.ResetBarrel();
            }
        }

        private void ResetBarrel()
        {
            _hp = maxHp;
            IsDetonated = false;
            if (_col != null) _col.enabled = true;
            if (_renderers == null) return;
            foreach (var t in _renderers)
            {
                if (t != null) t.enabled = true;
            }
        }

        public bool ApplyDamage(float amount)
        {
            if (IsDetonated || amount <= 0f) return false;
            _hp -= amount;
            VFXManager.Instance?.Play(VfxKind.HitSpark, transform.position + Vector3.up * 0.6f, Palette.C4Amber);
            if (!(_hp <= 0f)) return false;
            Detonate();
            return true;
        }

        private void Detonate()
        {
            if (IsDetonated) return;
            IsDetonated = true;

            if (_col != null) _col.enabled = false;
            if (_renderers != null)
            {
                foreach (var t in _renderers)
                {
                    if (t != null) t.enabled = false;
                }
            }

            var center = transform.position + Vector3.up * 0.6f;
            VFXManager.Instance?.Play(VfxKind.EnemyDeath, center, Palette.RocketOrange);
            VFXManager.Instance?.Play(VfxKind.LevelUpNova, center, Palette.C4Amber);
            VFXManager.Instance?.SpawnScorchMark(transform.position, explosionRadius * 0.72f);
            AudioManager.Instance?.PlayEnemyExplode();
            FeelManager.Instance?.TriggerCameraShake(0.48f);
            FeelManager.Instance?.SpawnFloatingText(center + Vector3.up * 0.5f, "FUEL DETONATION!", Palette.RocketOrange);

            var hitCount = Physics.OverlapSphereNonAlloc(transform.position, explosionRadius, OverlapBuffer, Projectile.GetCombatHitLayerMask(), QueryTriggerInteraction.Ignore);
            DamagedEnemiesBuffer.Clear();
            DamagedRangeTargetsBuffer.Clear();
            DamagedPhysicsPropsBuffer.Clear();
            DamagedAlliesBuffer.Clear();
            List<ExplosiveBarrel> chainedBarrels = null;
            for (var i = 0; i < hitCount; i++)
            {
                var col = OverlapBuffer[i];
                if (col == null) continue;
                var target = Projectile.ResolveColliderTarget(col);

                if (target.Kind == Projectile.TargetKind.Barrel && target.Barrel != null && target.Barrel != this && !target.Barrel.IsDetonated)
                {
                    chainedBarrels ??= new List<ExplosiveBarrel>(4);
                    if (!chainedBarrels.Contains(target.Barrel)) chainedBarrels.Add(target.Barrel);
                    continue;
                }

                if (target.Kind == Projectile.TargetKind.RangeTarget && target.RangeTarget != null && !target.RangeTarget.IsKnockedDown && DamagedRangeTargetsBuffer.Add(target.RangeTarget))
                {
                    var dist = Vector3.Distance(transform.position, target.RangeTarget.transform.position);
                    var falloff = Mathf.Clamp01(1f - (dist / explosionRadius) * 0.45f);
                    target.RangeTarget.ApplyDamage(Mathf.RoundToInt(enemyDamage * falloff), target.RangeTarget.transform.position + Vector3.up * 0.9f, isCrit: true);
                    continue;
                }

                if (target.Kind == Projectile.TargetKind.PhysicsProp && target.PhysicsProp != null && DamagedPhysicsPropsBuffer.Add(target.PhysicsProp))
                {
                    target.PhysicsProp.ApplyBlastImpulse(transform.position, explosionRadius, enemyDamage);
                    continue;
                }

                if (target.Kind == Projectile.TargetKind.SquadAlly && target.Ally != null && !target.Ally.IsDowned && !target.Ally.IsKia && DamagedAlliesBuffer.Add(target.Ally))
                {
                    if (friendlyDamage > 0f)
                    {
                        var dist = Vector3.Distance(transform.position, target.Ally.transform.position);
                        if (dist <= explosionRadius * 0.72f)
                        {
                            target.Ally.TakeDamage(friendlyDamage);
                        }
                    }
                    continue;
                }

                if (target.Kind != Projectile.TargetKind.Enemy || target.Enemy == null || target.Enemy.IsDead || !DamagedEnemiesBuffer.Add(target.Enemy)) continue;
                var enemy = target.Enemy;
                var pushDir = enemy.transform.position - transform.position;
                pushDir.y = 0f;
                var normalizedPush = pushDir.sqrMagnitude > 0.01f ? pushDir.normalized : Vector3.forward;
                var wasDead = enemy.IsDead;
                enemy.ApplyDamage(enemyDamage, enemy.transform.position + Vector3.up * 0.9f, normalizedPush, isCrit: true, isExplosive: true);
                if (!wasDead && enemy.IsDead)
                {
                    FeelManager.Instance?.TriggerKillFeed("VANCE", enemy.DisplayCallsign, "FUEL DRUM");
                }
            }

            if (chainedBarrels != null)
            {
                for (var i = 0; i < chainedBarrels.Count; i++)
                {
                    var b = chainedBarrels[i];
                    if (b != null && !b.IsDetonated) b.ApplyDamage(maxHp);
                }
            }

            var player = PlayerController.Instance;
            if (player == null || player.IsDead || !(friendlyDamage > 0f)) return;
            var d = player.transform.position - transform.position;
            d.y = 0f;
            if (d.magnitude <= explosionRadius * 0.72f)
            {
                player.TakeDamage(friendlyDamage, transform.position);
            }
        }
    }
}
