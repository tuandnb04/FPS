using System.Collections.Generic;
using Audio;
using Character;
using Core;
using Enemies;
using Feel;
using ModernWarfare;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Combat
{
    /// <summary>
    /// Data-oriented, zero-GameObject projectile simulation and GPU-instanced tracer renderer.
    /// Simulates all active projectiles in a flat pre-allocated struct array and renders them in
    /// batched Graphics.DrawMeshInstanced calls (1 draw call per tracer color).
    /// </summary>
    public static class Projectile
    {
        internal enum TargetKind : byte
        {
            Environment = 0,
            Enemy = 1,
            Player = 2,
            SquadAlly = 3,
            Barrel = 4,
            RangeTarget = 5,
            PhysicsProp = 6,
            Drone = 7,
            ArmoredVehicle = 8,
            EwJammer = 9,
            Landmine = 10,
            DestructibleCover = 11
        }

        internal readonly struct CachedColliderTarget
        {
            public readonly TargetKind Kind;
            public readonly EnemyController Enemy;
            public readonly PlayerController Player;
            public readonly SquadMemberController Ally;
            public readonly ExplosiveBarrel Barrel;
            public readonly ShootingRangeTarget RangeTarget;
            public readonly PhysicsRangeProp PhysicsProp;
            public readonly DroneUnit Drone;
            public readonly ArmoredVehicleController ArmoredVehicle;
            public readonly EwJammerNode EwJammer;
            public readonly TacticalMine Landmine;
            public readonly DestructibleCover DestructibleCover;

            public CachedColliderTarget(EnemyController enemy)
            {
                Kind = TargetKind.Enemy;
                Enemy = enemy;
                Player = null;
                Ally = null;
                Barrel = null;
                RangeTarget = null;
                PhysicsProp = null;
                Drone = null;
                ArmoredVehicle = null;
                EwJammer = null;
                Landmine = null;
                DestructibleCover = null;
            }

            public CachedColliderTarget(PlayerController player)
            {
                Kind = TargetKind.Player;
                Enemy = null;
                Player = player;
                Ally = null;
                Barrel = null;
                RangeTarget = null;
                PhysicsProp = null;
                Drone = null;
                ArmoredVehicle = null;
                EwJammer = null;
                Landmine = null;
                DestructibleCover = null;
            }

            public CachedColliderTarget(SquadMemberController ally)
            {
                Kind = TargetKind.SquadAlly;
                Enemy = null;
                Player = null;
                Ally = ally;
                Barrel = null;
                RangeTarget = null;
                PhysicsProp = null;
                Drone = null;
                ArmoredVehicle = null;
                EwJammer = null;
                Landmine = null;
                DestructibleCover = null;
            }

            public CachedColliderTarget(ExplosiveBarrel barrel)
            {
                Kind = TargetKind.Barrel;
                Enemy = null;
                Player = null;
                Ally = null;
                Barrel = barrel;
                RangeTarget = null;
                PhysicsProp = null;
                Drone = null;
                ArmoredVehicle = null;
                EwJammer = null;
                Landmine = null;
                DestructibleCover = null;
            }

            public CachedColliderTarget(ShootingRangeTarget rangeTarget)
            {
                Kind = TargetKind.RangeTarget;
                Enemy = null;
                Player = null;
                Ally = null;
                Barrel = null;
                RangeTarget = rangeTarget;
                PhysicsProp = null;
                Drone = null;
                ArmoredVehicle = null;
                EwJammer = null;
                Landmine = null;
                DestructibleCover = null;
            }

            public CachedColliderTarget(PhysicsRangeProp physicsProp)
            {
                Kind = TargetKind.PhysicsProp;
                Enemy = null;
                Player = null;
                Ally = null;
                Barrel = null;
                RangeTarget = null;
                PhysicsProp = physicsProp;
                Drone = null;
                ArmoredVehicle = null;
                EwJammer = null;
                Landmine = null;
                DestructibleCover = null;
            }

            public CachedColliderTarget(DroneUnit drone)
            {
                Kind = TargetKind.Drone;
                Enemy = null;
                Player = null;
                Ally = null;
                Barrel = null;
                RangeTarget = null;
                PhysicsProp = null;
                Drone = drone;
                ArmoredVehicle = null;
                EwJammer = null;
                Landmine = null;
                DestructibleCover = null;
            }

            public CachedColliderTarget(ArmoredVehicleController vehicle)
            {
                Kind = TargetKind.ArmoredVehicle;
                Enemy = null;
                Player = null;
                Ally = null;
                Barrel = null;
                RangeTarget = null;
                PhysicsProp = null;
                Drone = null;
                ArmoredVehicle = vehicle;
                EwJammer = null;
                Landmine = null;
                DestructibleCover = null;
            }

            public CachedColliderTarget(EwJammerNode jammer)
            {
                Kind = TargetKind.EwJammer;
                Enemy = null;
                Player = null;
                Ally = null;
                Barrel = null;
                RangeTarget = null;
                PhysicsProp = null;
                Drone = null;
                ArmoredVehicle = null;
                EwJammer = jammer;
                Landmine = null;
                DestructibleCover = null;
            }

            public CachedColliderTarget(TacticalMine mine)
            {
                Kind = TargetKind.Landmine;
                Enemy = null;
                Player = null;
                Ally = null;
                Barrel = null;
                RangeTarget = null;
                PhysicsProp = null;
                Drone = null;
                ArmoredVehicle = null;
                EwJammer = null;
                Landmine = mine;
                DestructibleCover = null;
            }

            public CachedColliderTarget(DestructibleCover cover)
            {
                Kind = TargetKind.DestructibleCover;
                Enemy = null;
                Player = null;
                Ally = null;
                Barrel = null;
                RangeTarget = null;
                PhysicsProp = null;
                Drone = null;
                ArmoredVehicle = null;
                EwJammer = null;
                Landmine = null;
                DestructibleCover = cover;
            }

            public CachedColliderTarget(TargetKind kind)
            {
                Kind = kind;
                Enemy = null;
                Player = null;
                Ally = null;
                Barrel = null;
                RangeTarget = null;
                PhysicsProp = null;
                Drone = null;
                ArmoredVehicle = null;
                EwJammer = null;
                Landmine = null;
                DestructibleCover = null;
            }
        }

        public readonly struct ActiveProjectileInfo
        {
            public readonly int Id;
            public readonly Vector3 Position;
            public readonly Quaternion Rotation;
            public readonly Vector3 Forward;
            public readonly Vector3 VisualScale;
            public readonly Vector3 VisualCenterWorld;
            public readonly Vector3 TailWorldPosition;
            public readonly bool IsEnemy;
            public readonly Color Tint;

            public ActiveProjectileInfo(
                int id,
                Vector3 position,
                Quaternion rotation,
                Vector3 forward,
                Vector3 visualScale,
                Vector3 visualCenterWorld,
                Vector3 tailWorldPosition,
                bool isEnemy,
                Color tint)
            {
                Id = id;
                Position = position;
                Rotation = rotation;
                Forward = forward;
                VisualScale = visualScale;
                VisualCenterWorld = visualCenterWorld;
                TailWorldPosition = tailWorldPosition;
                IsEnemy = isEnemy;
                Tint = tint;
            }
        }

        private struct ProjectileData
        {
            public int Id;
            public Vector3 Position;
            public Quaternion Rotation;
            public Vector3 FlatForward;
            public Vector3 VisualScale;
            public float Speed;
            public float Damage;
            public float RemainingLifetime;
            public int RemainingPierces;
            public float ExplosionRadius;
            public bool IsEnemy;
            public bool IsCrit;
            public Color Tint;
            public uint TintKey;
            public float GravityArc;
            public float VerticalVelocity;
            public bool HasSmokeTrail;
            public float SmokeEmitTimer;
            public float Acceleration;
            public float MaxSpeed;
            public int RemainingRicochets;
            public float ProximityAirburstRadius;
            private EntityId _hit0;
            private EntityId _hit1;
            private EntityId _hit2;
            private EntityId _hit3;
            private EntityId _hit4;
            private EntityId _hit5;
            private byte _hitCount;

            public void ClearHits() => _hitCount = 0;

            public bool TryRecordHit(EntityId id)
            {
                if (_hitCount > 0 && _hit0 == id) return false;
                if (_hitCount > 1 && _hit1 == id) return false;
                if (_hitCount > 2 && _hit2 == id) return false;
                if (_hitCount > 3 && _hit3 == id) return false;
                if (_hitCount > 4 && _hit4 == id) return false;
                if (_hitCount > 5 && _hit5 == id) return false;

                switch (_hitCount)
                {
                    case 0: _hit0 = id; break;
                    case 1: _hit1 = id; break;
                    case 2: _hit2 = id; break;
                    case 3: _hit3 = id; break;
                    case 4: _hit4 = id; break;
                    case 5: _hit5 = id; break;
                    default: return true;
                }
                _hitCount++;
                return true;
            }
        }

        private sealed class RenderBatch
        {
            public uint TintKey;
            public Material Material;
            public readonly Matrix4x4[] Matrices = new Matrix4x4[MaxProjectiles];
            public int Count;
        }

        private sealed class SimulationRunner : MonoBehaviour
        {
            private void Update()
            {
                TickAll(Time.deltaTime);
                RenderAll();
            }

            private void OnDestroy()
            {
                if (_runner == this) _runner = null;
            }
        }

        private const int MaxProjectiles = 256;
        private static readonly ProjectileData[] Slots = new ProjectileData[MaxProjectiles];
        private static int _activeCount;
        private static int _nextProjectileId = 1;
        private static SimulationRunner _runner;
        private static Mesh _sharedBulletMesh;
        private static float _meshHalfExtentY = 1f;
        private static bool _sceneHookRegistered;
        private static int _projectileLayer = -1;
        private static readonly Quaternion BoltMeshRotation = Quaternion.Euler(90f, 0f, 0f);

        private static readonly List<RenderBatch> RenderBatches = new(16);
        private static readonly Dictionary<uint, int> TintKeyToBatchIdx = new(16);
        private static readonly Dictionary<EntityId, CachedColliderTarget> ColliderCache = new(256);
        private static readonly HashSet<EnemyController> ExplosionBuffer = new();
        private static readonly HashSet<ShootingRangeTarget> ExplosionRangeTargetBuffer = new();
        private static readonly HashSet<PhysicsRangeProp> ExplosionPhysicsPropBuffer = new();
        private static readonly RaycastHit[] RayHitBuffer = new RaycastHit[16];
        private static readonly Collider[] OverlapBuffer = new Collider[32];
        private static readonly Color ConcreteDustColor = new(0.71f, 0.65f, 0.57f, 1f);

        public static int ActiveCount => _activeCount;
        public static int TotalSpawnedCount { get; private set; }

        /// <summary>
        /// Builds and caches a lightweight 10-vertex, 16-triangle tapered diamond-bolt tracer mesh
        /// (bounds.extents.y == 1.0) oriented along local +Y for batched GPU instancing.
        /// </summary>
        public static Mesh GetOrCreateSharedBulletMesh()
        {
            if (_sharedBulletMesh != null) return _sharedBulletMesh;

            const int segs = 4;
            const float yTail = -1.0f;
            const float yRear = -0.45f;
            const float yCollar = 0.35f;
            const float yTip = 1.0f;
            const float rRear = 0.24f;
            const float rCollar = 0.55f;

            var verts = new Vector3[segs * 2 + 2];
            for (var i = 0; i < segs; i++)
            {
                var a = i * (Mathf.PI * 2f / segs) + Mathf.PI * 0.25f;
                var cos = Mathf.Cos(a);
                var sin = Mathf.Sin(a);
                verts[i] = new Vector3(cos * rRear, yRear, sin * rRear);
                verts[segs + i] = new Vector3(cos * rCollar, yCollar, sin * rCollar);
            }
            var tailIdx = segs * 2;
            var tipIdx = tailIdx + 1;
            verts[tailIdx] = new Vector3(0f, yTail, 0f);
            verts[tipIdx] = new Vector3(0f, yTip, 0f);

            var tris = new int[segs * 12];
            var ti = 0;
            for (var i = 0; i < segs; i++)
            {
                var next = (i + 1) % segs;
                var c0 = segs + i;
                var c1 = segs + next;

                // Tail pinpoint -> Rear ring
                tris[ti++] = tailIdx;
                tris[ti++] = i;
                tris[ti++] = next;

                // Rear ring -> Collar ring
                tris[ti++] = i;
                tris[ti++] = c0;
                tris[ti++] = next;
                tris[ti++] = next;
                tris[ti++] = c0;
                tris[ti++] = c1;

                // Collar ring -> Sharp tip
                tris[ti++] = c0;
                tris[ti++] = tipIdx;
                tris[ti++] = c1;
            }

            var mesh = new Mesh
            {
                name = "SharedTaperedTracerMesh",
                hideFlags = HideFlags.HideAndDontSave,
                vertices = verts,
                triangles = tris
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _sharedBulletMesh = mesh;
            _meshHalfExtentY = Mathf.Max(0.1f, mesh.bounds.extents.y);
            return _sharedBulletMesh;
        }

        private static void EnsureInitialized()
        {
            if (!_sceneHookRegistered)
            {
                _sceneHookRegistered = true;
                SceneManager.activeSceneChanged += OnActiveSceneChanged;
            }
            if (_sharedBulletMesh == null)
            {
                GetOrCreateSharedBulletMesh();
            }
            if (_projectileLayer < 0)
            {
                var l = LayerMask.NameToLayer("Projectile");
                _projectileLayer = l >= 0 ? l : 0;
            }
            if (_runner == null)
            {
                var go = new GameObject("[ProjectileSimulationRunner]")
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                if (Application.isPlaying)
                {
                    Object.DontDestroyOnLoad(go);
                }
                _runner = go.AddComponent<SimulationRunner>();
            }
        }

        private static void OnActiveSceneChanged(Scene _, Scene __)
        {
            ColliderCache.Clear();
            ClearAll();
        }

        public static void ClearAll()
        {
            _activeCount = 0;
            for (var i = 0; i < RenderBatches.Count; i++)
            {
                RenderBatches[i].Count = 0;
            }
        }

        public static void CopyActiveSnapshots(List<ActiveProjectileInfo> destination)
        {
            if (destination == null) return;
            destination.Clear();
            for (var i = 0; i < _activeCount; i++)
            {
                ref readonly var p = ref Slots[i];
                var fwd = p.Rotation * Vector3.forward;
                var halfLen = p.VisualScale.y * _meshHalfExtentY;
                var center = p.Position + fwd * (halfLen + 0.03f);
                var tail = center - fwd * halfLen;
                destination.Add(new ActiveProjectileInfo(
                    p.Id,
                    p.Position,
                    p.Rotation,
                    fwd,
                    p.VisualScale,
                    center,
                    tail,
                    p.IsEnemy,
                    p.Tint));
            }
        }

        private static uint QuantizeTintKey(Color tint)
        {
            Color32 c = tint;
            return (uint)c.r | ((uint)c.g << 8) | ((uint)c.b << 16) | ((uint)c.a << 24);
        }

        private static void EnsureBatchForTint(uint key, Color tint)
        {
            if (TintKeyToBatchIdx.TryGetValue(key, out var idx))
            {
                if (RenderBatches[idx].Material != null) return;
                var rebuilt = Palette.CreateUnlitMaterial("Mat_Tracer_" + key.ToString("X8"), tint, 1.65f);
                if (rebuilt != null) rebuilt.hideFlags = HideFlags.HideAndDontSave;
                RenderBatches[idx].Material = rebuilt;
                return;
            }

            var mat = Palette.CreateUnlitMaterial("Mat_Tracer_" + key.ToString("X8"), tint, 1.65f);
            if (mat != null) mat.hideFlags = HideFlags.HideAndDontSave;
            var batch = new RenderBatch
            {
                TintKey = key,
                Material = mat,
                Count = 0
            };
            TintKeyToBatchIdx[key] = RenderBatches.Count;
            RenderBatches.Add(batch);
        }

        public static int Spawn(
            Vector3 position,
            Quaternion rotation,
            float projectileSpeed,
            float projectileDamage,
            float lifetime = 1.6f,
            int pierceCount = 0,
            float aoeRadius = 0f,
            bool enemyProjectile = false,
            Color? tintColor = null,
            Vector3? visualScale = null,
            bool criticalHit = false,
            float gravityArc = 0f,
            bool hasSmokeTrail = false,
            float acceleration = 0f,
            float maxSpeed = 0f,
            int ricochetCount = 0,
            float proximityAirburstRadius = 0f)
        {
            EnsureInitialized();

            if (_activeCount >= MaxProjectiles)
            {
                RemoveAt(0);
            }

            var slotIdx = _activeCount++;
            ref var p = ref Slots[slotIdx];
            var id = _nextProjectileId++;
            if (_nextProjectileId <= 0) _nextProjectileId = 1;

            var tint = tintColor ?? (enemyProjectile ? Palette.BossPurple : Palette.Accent);
            var tintKey = QuantizeTintKey(tint);
            EnsureBatchForTint(tintKey, tint);

            var fwd = rotation * Vector3.forward;
            fwd.y = 0f;
            var flatFwd = fwd.sqrMagnitude > 0.0001f ? fwd.normalized : Vector3.forward;

            p.Id = id;
            p.Position = position;
            p.Rotation = rotation;
            p.FlatForward = flatFwd;
            p.VisualScale = visualScale ?? new Vector3(0.06f, 0.28f, 0.06f);
            p.Speed = projectileSpeed;
            p.Damage = projectileDamage;
            p.RemainingLifetime = lifetime;
            p.RemainingPierces = Mathf.Max(0, pierceCount);
            p.ExplosionRadius = Mathf.Max(0f, aoeRadius);
            p.IsEnemy = enemyProjectile;
            p.IsCrit = criticalHit;
            p.Tint = tint;
            p.TintKey = tintKey;
            p.GravityArc = Mathf.Max(0f, gravityArc);
            p.VerticalVelocity = p.GravityArc > 0.01f ? p.GravityArc * 0.25f : 0f;
            p.HasSmokeTrail = hasSmokeTrail;
            p.SmokeEmitTimer = 0.012f;
            p.Acceleration = Mathf.Max(0f, acceleration);
            p.MaxSpeed = maxSpeed > projectileSpeed ? maxSpeed : projectileSpeed;
            p.RemainingRicochets = Mathf.Max(0, ricochetCount);
            p.ProximityAirburstRadius = Mathf.Max(0f, proximityAirburstRadius);
            p.ClearHits();

            TotalSpawnedCount++;
            return id;
        }

        private static void RemoveAt(int idx)
        {
            if (idx < 0 || idx >= _activeCount) return;
            var last = _activeCount - 1;
            if (idx != last)
            {
                Slots[idx] = Slots[last];
            }
            _activeCount = last;
        }

        private static void TickAll(float dt)
        {
            if (dt <= 0f || _activeCount == 0) return;
            for (var i = _activeCount - 1; i >= 0; i--)
            {
                if (i >= _activeCount) continue;
                TickSlot(i, dt);
            }
        }

        private static void TickSlot(int idx, float dt)
        {
            ref var p = ref Slots[idx];
            var id = p.Id;

            p.RemainingLifetime -= dt;
            if (p.RemainingLifetime <= 0f)
            {
                if (p.GravityArc > 0.01f && p.ExplosionRadius > 0.1f)
                {
                    var explodePos = new Vector3(p.Position.x, 0.08f, p.Position.z);
                    var dmg = p.Damage;
                    var rad = p.ExplosionRadius;
                    var crit = p.IsCrit;
                    var fwd = p.FlatForward;
                    RemoveAt(idx);
                    DetonateAoE(explodePos, rad, dmg, crit, fwd);
                    return;
                }
                RemoveAt(idx);
                return;
            }

            if (p.HasSmokeTrail)
            {
                p.SmokeEmitTimer -= dt;
                if (p.SmokeEmitTimer <= 0f)
                {
                    p.SmokeEmitTimer = 0.055f;
                    var fwd = p.Rotation * Vector3.forward;
                    VFXManager.Instance?.Play(VfxKind.RocketSmoke, p.Position - fwd * 0.22f, new Color(0.76f, 0.78f, 0.82f, 0.82f));
                }
            }

            if (p.Acceleration > 0.01f && p.Speed < p.MaxSpeed)
            {
                p.Speed = Mathf.Min(p.MaxSpeed, p.Speed + p.Acceleration * dt);
            }

            Vector3 step;
            if (p.GravityArc > 0.01f)
            {
                p.VerticalVelocity -= p.GravityArc * dt;
                step = p.FlatForward * (p.Speed * dt) + Vector3.up * (p.VerticalVelocity * dt);
            }
            else
            {
                step = (p.Rotation * Vector3.forward) * (p.Speed * dt);
            }

            var dist = step.magnitude;
            if (dist > 0.0001f)
            {
                var rayDir = step / dist;
                var hitCount = Physics.RaycastNonAlloc(p.Position, rayDir, RayHitBuffer, dist + 0.28f, GetCombatHitLayerMask(), QueryTriggerInteraction.Ignore);
                if (hitCount > 0)
                {
                    for (var i = 1; i < hitCount; i++)
                    {
                        var key = RayHitBuffer[i];
                        var j = i - 1;
                        while (j >= 0 && RayHitBuffer[j].distance > key.distance)
                        {
                            RayHitBuffer[j + 1] = RayHitBuffer[j];
                            j--;
                        }
                        RayHitBuffer[j + 1] = key;
                    }

                    var shotForward = p.Rotation * Vector3.forward;
                    for (var i = 0; i < hitCount; i++)
                    {
                        var hit = RayHitBuffer[i];
                        if (hit.collider == null) continue;
                        var target = ResolveColliderTarget(hit.collider);

                        if (p.IsEnemy)
                        {
                            if (target.Kind == TargetKind.Enemy) continue;

                            if (target.Kind == TargetKind.Player && target.Player != null)
                            {
                                var dmg = p.Damage;
                                RemoveAt(idx);
                                target.Player.TakeDamage(dmg, hit.point - shotForward * 6f);
                                VFXManager.Instance?.Play(VfxKind.HitSpark, hit.point, Palette.DamageBloodRed);
                                return;
                            }

                            if (target.Kind == TargetKind.SquadAlly && target.Ally != null)
                            {
                                if (target.Ally.IsDowned) continue;
                                var dmg = p.Damage;
                                RemoveAt(idx);
                                target.Ally.TakeDamage(dmg);
                                VFXManager.Instance?.Play(VfxKind.HitSpark, hit.point, Palette.DamageBloodRed);
                                return;
                            }

                            VFXManager.Instance?.Play(VfxKind.HitSpark, hit.point, ConcreteDustColor);
                            RemoveAt(idx);
                            return;
                        }
                        else
                        {
                            if (target.Kind is TargetKind.Player or TargetKind.SquadAlly) continue;

                            if (target.Kind == TargetKind.Barrel && target.Barrel != null && !target.Barrel.IsDetonated)
                            {
                                var rad = p.ExplosionRadius;
                                var dmg = p.Damage;
                                var crit = p.IsCrit;
                                RemoveAt(idx);
                                if (rad > 0.1f)
                                {
                                    DetonateAoE(hit.point, rad, dmg, crit, shotForward);
                                }
                                else
                                {
                                    var exploded = target.Barrel.ApplyDamage(dmg);
                                    FeelManager.Instance?.TriggerHitmarker(exploded);
                                }
                                return;
                            }

                            if (target.Kind == TargetKind.Enemy && target.Enemy != null)
                            {
                                var enemy = target.Enemy;
                                if (!p.TryRecordHit(enemy.GetEntityId())) continue;

                                if (p.ExplosionRadius > 0.1f)
                                {
                                    var rad = p.ExplosionRadius;
                                    var dmg = p.Damage;
                                    var crit = p.IsCrit;
                                    RemoveAt(idx);
                                    DetonateAoE(hit.point, rad, dmg, crit, shotForward);
                                    return;
                                }

                                var wasDead = enemy.IsDead;
                                enemy.ApplyDamage(p.Damage, hit.point, shotForward, p.IsCrit, isExplosive: false, isArmorPiercing: p.RemainingPierces > 0);
                                var killed = !wasDead && enemy.IsDead;
                                FeelManager.Instance?.TriggerHitmarker(killed);
                                if (killed)
                                {
                                    FeelManager.Instance?.TriggerKillFeed("VANCE", enemy.DisplayCallsign, "5.56");
                                }
                                var impactColor = enemy.Archetype == EnemyArchetype.Chaser
                                    ? Palette.DamageBloodRed
                                    : Palette.Accent;
                                VFXManager.Instance?.Play(VfxKind.HitSpark, hit.point, impactColor);
                                AudioManager.Instance?.PlayHit();

                                if (idx >= _activeCount || Slots[idx].Id != id) return;
                                if (Slots[idx].RemainingPierces > 0)
                                {
                                    Slots[idx].RemainingPierces--;
                                    continue;
                                }

                                RemoveAt(idx);
                                return;
                            }

                            if (target.Kind == TargetKind.RangeTarget && target.RangeTarget != null)
                            {
                                var rangeTarget = target.RangeTarget;
                                if (rangeTarget.IsKnockedDown) continue;
                                if (!p.TryRecordHit(rangeTarget.GetEntityId())) continue;

                                if (p.ExplosionRadius > 0.1f)
                                {
                                    var rad = p.ExplosionRadius;
                                    var dmg = p.Damage;
                                    var crit = p.IsCrit;
                                    RemoveAt(idx);
                                    DetonateAoE(hit.point, rad, dmg, crit, shotForward);
                                    return;
                                }

                                var downed = rangeTarget.ApplyDamage(p.Damage, hit.point, p.IsCrit);
                                FeelManager.Instance?.TriggerHitmarker(downed);
                                VFXManager.Instance?.Play(VfxKind.HitSpark, hit.point, Palette.Accent);
                                AudioManager.Instance?.PlayHit();

                                if (idx >= _activeCount || Slots[idx].Id != id) return;
                                if (Slots[idx].RemainingPierces > 0)
                                {
                                    Slots[idx].RemainingPierces--;
                                    continue;
                                }

                                RemoveAt(idx);
                                return;
                            }

                            if (target.Kind == TargetKind.PhysicsProp && target.PhysicsProp != null)
                            {
                                var rad = p.ExplosionRadius;
                                var dmg = p.Damage;
                                var crit = p.IsCrit;
                                RemoveAt(idx);
                                if (rad > 0.1f)
                                {
                                    DetonateAoE(hit.point, rad, dmg, crit, shotForward);
                                }
                                else
                                {
                                    target.PhysicsProp.ApplyBallisticImpulse(hit.point, rayDir, dmg);
                                }
                                return;
                            }

                            if (target.Kind == TargetKind.Drone && target.Drone != null && !target.Drone.IsDead)
                            {
                                target.Drone.ApplyDamage(p.Damage, hit.point);
                                FeelManager.Instance?.TriggerHitmarker(target.Drone.IsDead);
                                RemoveAt(idx);
                                return;
                            }

                            if (target.Kind == TargetKind.ArmoredVehicle && target.ArmoredVehicle != null && !target.ArmoredVehicle.IsDestroyed)
                            {
                                var rad = p.ExplosionRadius;
                                var dmg = p.Damage;
                                var crit = p.IsCrit;
                                var isAp = p.RemainingPierces > 0;
                                RemoveAt(idx);
                                if (rad > 0.1f)
                                {
                                    DetonateAoE(hit.point, rad, dmg, crit, shotForward);
                                }
                                else
                                {
                                    target.ArmoredVehicle.ApplyBallisticHit(dmg, hit.point, shotForward, isExplosive: false, isArmorPiercing: isAp);
                                    FeelManager.Instance?.TriggerHitmarker(target.ArmoredVehicle.IsDestroyed);
                                }
                                return;
                            }

                            if (target.Kind == TargetKind.EwJammer && target.EwJammer != null && !target.EwJammer.IsDestroyed)
                            {
                                var rad = p.ExplosionRadius;
                                var dmg = p.Damage;
                                var crit = p.IsCrit;
                                RemoveAt(idx);
                                if (rad > 0.1f)
                                {
                                    DetonateAoE(hit.point, rad, dmg, crit, shotForward);
                                }
                                else
                                {
                                    target.EwJammer.ApplyDamage(dmg, hit.point, isExplosive: false);
                                    FeelManager.Instance?.TriggerHitmarker(target.EwJammer.IsDestroyed);
                                }
                                return;
                            }

                            if (target.Kind == TargetKind.Landmine && target.Landmine != null && !target.Landmine.IsDetonated)
                            {
                                target.Landmine.ApplyDamage(p.Damage);
                                RemoveAt(idx);
                                return;
                            }

                            if (target.Kind == TargetKind.DestructibleCover && target.DestructibleCover != null && !target.DestructibleCover.IsDestroyed)
                            {
                                var rad = p.ExplosionRadius;
                                var dmg = p.Damage;
                                var crit = p.IsCrit;
                                RemoveAt(idx);
                                if (rad > 0.1f)
                                {
                                    DetonateAoE(hit.point, rad, dmg, crit, shotForward);
                                }
                                else
                                {
                                    target.DestructibleCover.ApplyDamage(dmg, hit.point, isExplosive: false);
                                }
                                return;
                            }

                            // Hit solid wall or tactical cover
                            if (p.RemainingRicochets > 0)
                            {
                                p.RemainingRicochets--;
                                var refl = Vector3.Reflect(rayDir, hit.normal);
                                refl.y = 0f;
                                if (refl.sqrMagnitude < 0.001f) refl = -rayDir;
                                refl.Normalize();
                                p.FlatForward = refl;
                                p.Position = hit.point + refl * 0.08f;
                                p.Rotation = Quaternion.LookRotation(refl, Vector3.up);
                                VFXManager.Instance?.Play(VfxKind.HitSpark, hit.point, Palette.RailgunCyan);
                                AudioManager.Instance?.PlayHit();
                                return;
                            }

                            var wallRad = p.ExplosionRadius;
                            var wallDmg = p.Damage;
                            var wallCrit = p.IsCrit;
                            RemoveAt(idx);
                            if (wallRad > 0.1f)
                            {
                                DetonateAoE(hit.point, wallRad, wallDmg, wallCrit, shotForward);
                            }
                            else
                            {
                                VFXManager.Instance?.Play(VfxKind.HitSpark, hit.point, ConcreteDustColor);
                            }
                            return;
                        }
                    }
                }
            }

            p.Position += step;
            if (!p.IsEnemy)
            {
                var enemies = EnemySpawner.Instance != null ? EnemySpawner.Instance.ActiveEnemies : null;
                if (enemies != null)
                {
                    var supAmt = (p.RemainingPierces > 0 || p.ExplosionRadius > 0.1f) ? 0.32f : 0.16f;
                    for (var i = 0; i < enemies.Count; i++)
                    {
                        var e = enemies[i];
                        if (e == null || e.IsDead) continue;
                        var d = e.transform.position - p.Position;
                        d.y = 0f;
                        if (d.sqrMagnitude <= 2.4f * 2.4f)
                        {
                            e.AddSuppression(supAmt);
                        }
                    }
                }
            }
            if (!p.IsEnemy && p.ProximityAirburstRadius > 0.1f && p.ExplosionRadius > 0.1f)
            {
                var proxCount = Physics.OverlapSphereNonAlloc(p.Position, p.ProximityAirburstRadius, OverlapBuffer, GetCombatHitLayerMask(), QueryTriggerInteraction.Ignore);
                for (var i = 0; i < proxCount; i++)
                {
                    var col = OverlapBuffer[i];
                    if (col == null) continue;
                    var proxTarget = ResolveColliderTarget(col);
                    if ((proxTarget.Kind == TargetKind.Enemy && proxTarget.Enemy != null && !proxTarget.Enemy.IsDead) ||
                        (proxTarget.Kind == TargetKind.RangeTarget && proxTarget.RangeTarget != null && !proxTarget.RangeTarget.IsKnockedDown))
                    {
                        var center = p.Position;
                        var rad = p.ExplosionRadius;
                        var dmg = p.Damage;
                        var crit = p.IsCrit;
                        var fwd = p.Rotation * Vector3.forward;
                        RemoveAt(idx);
                        DetonateAoE(center, rad, dmg, crit, fwd);
                        return;
                    }
                }
            }

            if (p.GravityArc > 0.01f)
            {
                if (step.sqrMagnitude > 0.00001f)
                {
                    p.Rotation = Quaternion.LookRotation(step.normalized, Vector3.up);
                }
                if (p.Position.y <= 0.08f)
                {
                    if (p.ExplosionRadius > 0.1f)
                    {
                        var center = new Vector3(p.Position.x, 0.08f, p.Position.z);
                        var rad = p.ExplosionRadius;
                        var dmg = p.Damage;
                        var crit = p.IsCrit;
                        var fwd = p.FlatForward;
                        RemoveAt(idx);
                        DetonateAoE(center, rad, dmg, crit, fwd);
                        return;
                    }
                    RemoveAt(idx);
                }
            }
        }

        private static void RenderAll()
        {
            if (_activeCount == 0 || _sharedBulletMesh == null) return;

            for (var b = 0; b < RenderBatches.Count; b++)
            {
                RenderBatches[b].Count = 0;
            }

            for (var i = 0; i < _activeCount; i++)
            {
                ref readonly var p = ref Slots[i];
                if (!TintKeyToBatchIdx.TryGetValue(p.TintKey, out var bIdx)) continue;
                var batch = RenderBatches[bIdx];
                if (batch.Count >= MaxProjectiles) continue;

                var fwd = p.Rotation * Vector3.forward;
                var visualCenter = p.Position + fwd * (p.VisualScale.y * _meshHalfExtentY + 0.03f);
                batch.Matrices[batch.Count++] = Matrix4x4.TRS(visualCenter, p.Rotation * BoltMeshRotation, p.VisualScale);
            }

            var instancingSupported = SystemInfo.supportsInstancing;
            for (var b = 0; b < RenderBatches.Count; b++)
            {
                var batch = RenderBatches[b];
                if (batch.Count <= 0 || batch.Material == null) continue;

                if (instancingSupported)
                {
                    Graphics.DrawMeshInstanced(
                        _sharedBulletMesh,
                        0,
                        batch.Material,
                        batch.Matrices,
                        batch.Count,
                        null,
                        ShadowCastingMode.Off,
                        false,
                        _projectileLayer);
                }
                else
                {
                    for (var m = 0; m < batch.Count; m++)
                    {
                        Graphics.DrawMesh(
                            _sharedBulletMesh,
                            batch.Matrices[m],
                            batch.Material,
                            _projectileLayer,
                            null,
                            0,
                            null,
                            ShadowCastingMode.Off,
                            false);
                    }
                }
            }
        }

        internal static CachedColliderTarget ResolveColliderTarget(Collider col)
        {
            if (!_sceneHookRegistered)
            {
                _sceneHookRegistered = true;
                SceneManager.activeSceneChanged += OnActiveSceneChanged;
            }

            var id = col.GetEntityId();
            if (ColliderCache.TryGetValue(id, out var cached))
            {
                var valid = cached.Kind switch
                {
                    TargetKind.Environment => true,
                    TargetKind.Enemy => cached.Enemy != null,
                    TargetKind.Player => cached.Player != null,
                    TargetKind.SquadAlly => cached.Ally != null,
                    TargetKind.Barrel => cached.Barrel != null,
                    TargetKind.RangeTarget => cached.RangeTarget != null,
                    TargetKind.PhysicsProp => cached.PhysicsProp != null,
                    TargetKind.Drone => cached.Drone != null,
                    TargetKind.ArmoredVehicle => cached.ArmoredVehicle != null,
                    TargetKind.EwJammer => cached.EwJammer != null,
                    TargetKind.Landmine => cached.Landmine != null,
                    TargetKind.DestructibleCover => cached.DestructibleCover != null,
                    _ => true
                };
                if (valid) return cached;
            }

            if (ColliderCache.Count > 2048) ColliderCache.Clear();

            CachedColliderTarget resolved;
            var enemy = col.GetComponentInParent<EnemyController>();
            if (enemy != null)
            {
                resolved = new CachedColliderTarget(enemy);
            }
            else
            {
                var player = col.GetComponentInParent<PlayerController>();
                if (player != null)
                {
                    resolved = new CachedColliderTarget(player);
                }
                else
                {
                    var ally = col.GetComponentInParent<SquadMemberController>();
                    if (ally != null)
                    {
                        resolved = new CachedColliderTarget(ally);
                    }
                    else
                    {
                        var barrel = col.GetComponentInParent<ExplosiveBarrel>();
                        if (barrel != null)
                        {
                            resolved = new CachedColliderTarget(barrel);
                        }
                        else
                        {
                            var rangeTarget = col.GetComponentInParent<ShootingRangeTarget>();
                            if (rangeTarget != null)
                            {
                                resolved = new CachedColliderTarget(rangeTarget);
                            }
                            else
                            {
                                var physicsProp = col.GetComponentInParent<PhysicsRangeProp>();
                                if (physicsProp != null)
                                {
                                    resolved = new CachedColliderTarget(physicsProp);
                                }
                                else
                                {
                                    var drone = col.GetComponentInParent<DroneUnit>();
                                    if (drone != null) resolved = new CachedColliderTarget(drone);
                                    else
                                    {
                                        var vehicle = col.GetComponentInParent<ArmoredVehicleController>();
                                        if (vehicle != null) resolved = new CachedColliderTarget(vehicle);
                                        else
                                        {
                                            var jammer = col.GetComponentInParent<EwJammerNode>();
                                            if (jammer != null) resolved = new CachedColliderTarget(jammer);
                                            else
                                            {
                                                var mine = col.GetComponentInParent<TacticalMine>();
                                                if (mine != null) resolved = new CachedColliderTarget(mine);
                                                else
                                                {
                                                    var cover = col.GetComponentInParent<DestructibleCover>();
                                                    resolved = cover != null
                                                        ? new CachedColliderTarget(cover)
                                                        : new CachedColliderTarget(TargetKind.Environment);
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }

            ColliderCache[id] = resolved;
            return resolved;
        }

        private static int _combatHitLayerMask;

        internal static int GetCombatHitLayerMask()
        {
            if (_combatHitLayerMask != 0) return _combatHitLayerMask;
            // Exclude Ignore Raycast (2), Pickup (10), Projectile (12), and WeaponProp (13) at PhysX level
            _combatHitLayerMask = ~((1 << 2) | (1 << 10) | (1 << 12) | (1 << 13));
            return _combatHitLayerMask;
        }

        private static void DetonateAoE(Vector3 center, float explosionRadius, float damage, bool isCrit, Vector3 fallbackForward)
        {
            ExplosionBuffer.Clear();
            ExplosionRangeTargetBuffer.Clear();
            ExplosionPhysicsPropBuffer.Clear();
            var overlapCount = Physics.OverlapSphereNonAlloc(center, explosionRadius, OverlapBuffer, GetCombatHitLayerMask(), QueryTriggerInteraction.Ignore);
            var anyHit = false;
            var anyKill = false;
            for (var i = 0; i < overlapCount; i++)
            {
                var t = OverlapBuffer[i];
                if (t == null) continue;

                var target = ResolveColliderTarget(t);
                if (target.Kind == TargetKind.Barrel && target.Barrel != null && !target.Barrel.IsDetonated)
                {
                    if (target.Barrel.ApplyDamage(damage)) anyKill = true;
                    anyHit = true;
                    continue;
                }

                if (target.Kind == TargetKind.RangeTarget && target.RangeTarget != null && !target.RangeTarget.IsKnockedDown)
                {
                    ExplosionRangeTargetBuffer.Add(target.RangeTarget);
                    continue;
                }

                if (target.Kind == TargetKind.PhysicsProp && target.PhysicsProp != null)
                {
                    ExplosionPhysicsPropBuffer.Add(target.PhysicsProp);
                    continue;
                }

                if (target.Kind == TargetKind.Enemy && target.Enemy != null && !target.Enemy.IsDead)
                {
                    ExplosionBuffer.Add(target.Enemy);
                }
                else if (target.Kind == TargetKind.ArmoredVehicle && target.ArmoredVehicle != null && !target.ArmoredVehicle.IsDestroyed)
                {
                    anyHit = true;
                    target.ArmoredVehicle.ApplyBallisticHit(damage, center, fallbackForward, isExplosive: true, isArmorPiercing: true);
                    if (target.ArmoredVehicle.IsDestroyed) anyKill = true;
                }
                else if (target.Kind == TargetKind.EwJammer && target.EwJammer != null && !target.EwJammer.IsDestroyed)
                {
                    anyHit = true;
                    target.EwJammer.ApplyDamage(damage, center, isExplosive: true);
                    if (target.EwJammer.IsDestroyed) anyKill = true;
                }
                else if (target.Kind == TargetKind.Drone && target.Drone != null && !target.Drone.IsDead)
                {
                    anyHit = true;
                    target.Drone.ApplyDamage(damage, center);
                    if (target.Drone.IsDead) anyKill = true;
                }
                else if (target.Kind == TargetKind.DestructibleCover && target.DestructibleCover != null && !target.DestructibleCover.IsDestroyed)
                {
                    target.DestructibleCover.ApplyDamage(damage, center, isExplosive: true);
                }
            }

            foreach (var prop in ExplosionPhysicsPropBuffer)
            {
                anyHit = true;
                prop.ApplyBlastImpulse(center, explosionRadius, damage);
            }

            foreach (var rt in ExplosionRangeTargetBuffer)
            {
                anyHit = true;
                if (rt.ApplyDamage(damage, rt.transform.position + Vector3.up * 0.9f, isCrit))
                {
                    anyKill = true;
                }
            }

            foreach (var enemy in ExplosionBuffer)
            {
                anyHit = true;
                var wasDead = enemy.IsDead;
                var dir = enemy.transform.position - center;
                dir.y = 0f;
                enemy.ApplyDamage(damage, enemy.transform.position + Vector3.up * 0.8f, dir.sqrMagnitude > 0.001f ? dir.normalized : fallbackForward, isCrit, isExplosive: true);
                if (!wasDead && enemy.IsDead)
                {
                    anyKill = true;
                    FeelManager.Instance?.TriggerKillFeed("VANCE", enemy.DisplayCallsign, "HE");
                }
            }

            if (anyHit)
            {
                FeelManager.Instance?.TriggerHitmarker(anyKill);
            }

            VFXManager.Instance?.Play(VfxKind.EnemyDeath, center, Palette.RocketOrange);
            VFXManager.Instance?.Play(VfxKind.LevelUpNova, center, Palette.Accent);
            VFXManager.Instance?.SpawnScorchMark(center, Mathf.Max(1.6f, explosionRadius * 0.68f));
            AudioManager.Instance?.PlayEnemyExplode();
            FeelManager.Instance?.TriggerCameraShake(0.28f);
        }
    }
}
