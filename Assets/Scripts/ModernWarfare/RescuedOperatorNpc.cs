using Audio;
using Character;
using Combat;
using Core;
using Enemies;
using UI;
using UnityEngine;
using UnityEngine.AI;

namespace ModernWarfare
{
    /// <summary>
    /// Physical allied NPC for Cpl. Daniel Vance (PHANTOM-04) rescued from AEON Sub-Cell 04 in Act V.
    /// Follows Nomad-1 toward Valkyrie-6 and provides suppressive carbine fire without altering SquadDirector._members.
    /// </summary>
    public sealed class RescuedOperatorNpc : MonoBehaviour
    {
        public static RescuedOperatorNpc ActiveDaniel { get; private set; }

        public string Callsign => "CPL. DANIEL VANCE // PHANTOM-04";

        private NavMeshAgent _agent;
        private Material _bduMat;
        private Material _gearMat;
        private Material _ringMat;
        private float _fireCooldown;

        public static RescuedOperatorNpc SpawnAt(Vector3 pos)
        {
            if (ActiveDaniel != null)
            {
                Destroy(ActiveDaniel.gameObject);
                ActiveDaniel = null;
            }
            var go = new GameObject("NPC_Rescued_DanielVance");
            go.transform.position = pos;
            var npc = go.AddComponent<RescuedOperatorNpc>();
            npc.Initialize(pos);
            return npc;
        }

        private void OnDestroy()
        {
            if (ActiveDaniel == this) ActiveDaniel = null;
            if (_bduMat != null) Destroy(_bduMat);
            if (_gearMat != null) Destroy(_gearMat);
            if (_ringMat != null) Destroy(_ringMat);
        }

        private void Initialize(Vector3 pos)
        {
            ActiveDaniel = this;
            transform.position = pos;

            _bduMat = Palette.CreateLitMaterial("Mat_DanielBdu", Palette.CharacterPrimary, 0.1f, 0.35f);
            _gearMat = Palette.CreateLitMaterial("Mat_DanielGear", Palette.CoyoteTan, 0.12f, 0.32f);
            _ringMat = Palette.CreateParticleMaterial("Mat_DanielRing", UISpriteFactory.GetTelegraphRingTexture());
            if (_ringMat != null) _ringMat.color = Palette.HealthGreen;

            BuildPart("Torso", PrimitiveType.Cube, new Vector3(0f, 1.05f, 0f), new Vector3(0.54f, 0.56f, 0.34f), _bduMat);
            BuildPart("PlateCarrier", PrimitiveType.Cube, new Vector3(0f, 1.12f, 0.02f), new Vector3(0.58f, 0.34f, 0.38f), _gearMat);
            BuildPart("Head", PrimitiveType.Sphere, new Vector3(0f, 1.50f, 0.02f), new Vector3(0.36f, 0.38f, 0.36f), _gearMat);
            BuildPart("Rifle", PrimitiveType.Cube, new Vector3(0.16f, 1.15f, 0.42f), new Vector3(0.08f, 0.10f, 0.65f), _gearMat);

            var ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ring.name = "RescueMarkerRing";
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ring.transform.localScale = new Vector3(1.25f, 1.25f, 1f);
            var rc = ring.GetComponent<Collider>();
            if (rc != null) Destroy(rc);
            var rmr = ring.GetComponent<MeshRenderer>();
            if (rmr != null && _ringMat != null) rmr.sharedMaterial = _ringMat;

            _agent = gameObject.AddComponent<NavMeshAgent>();
            _agent.speed = 5.6f;
            _agent.stoppingDistance = 2.4f;
            _agent.radius = 0.4f;
            _agent.height = 1.75f;
            _agent.updateRotation = false;
            if (NavMesh.SamplePosition(pos, out var hit, 4f, NavMesh.AllAreas))
            {
                _agent.Warp(hit.position);
            }
        }

        private void BuildPart(string partName, PrimitiveType type, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = partName;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
        }

        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing) return;
            var dt = Time.deltaTime;
            if (dt <= 0f) return;

            var player = PlayerController.Instance;
            if (player != null && !player.IsDead)
            {
                var followTarget = player.transform.position - player.transform.forward * 2.5f + player.transform.right * 1.4f;
                if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
                {
                    _agent.SetDestination(followTarget);
                }
                else
                {
                    var delta = followTarget - transform.position;
                    delta.y = 0f;
                    if (delta.sqrMagnitude > 6.5f)
                    {
                        transform.position += delta.normalized * (5.2f * dt);
                    }
                }
            }

            if (_fireCooldown > 0f) _fireCooldown -= dt;
            var nearest = FindNearestHostile(24f);
            if (nearest != null)
            {
                var dir = nearest.transform.position - transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir.normalized, Vector3.up), 10f * dt);
                }
                if (_fireCooldown <= 0f)
                {
                    _fireCooldown = 0.45f;
                    var muzzle = transform.position + Vector3.up * 1.15f + transform.forward * 0.65f;
                    Projectile.Spawn(muzzle, Quaternion.LookRotation(dir.normalized, Vector3.up), 40f, 18f, 1.1f, 0, 0f, false, Palette.HealthGreen, new Vector3(0.024f, 0.42f, 0.024f), false);
                    AudioManager.Instance?.PlayWeaponFire(WeaponType.M4A1, 1.05f, 0.25f);
                }
            }
            else if (player != null)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, player.transform.rotation, 6f * dt);
            }
        }

        private EnemyController FindNearestHostile(float maxRange)
        {
            if (EnemySpawner.Instance == null) return null;
            var enemies = EnemySpawner.Instance.ActiveEnemies;
            EnemyController best = null;
            var bestSq = maxRange * maxRange;
            for (var i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (e == null || e.IsDead) continue;
                var dSq = (e.transform.position - transform.position).sqrMagnitude;
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    best = e;
                }
            }
            return best;
        }
    }
}
