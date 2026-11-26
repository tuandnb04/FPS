using System.Collections;
using System.Collections.Generic;
using Audio;
using Character;
using Core;
using Enemies;
using Feel;
using UI;
using UnityEngine;

namespace ModernWarfare
{
    /// <summary>
    /// Central orchestrator for all Modern Warfare systems: Drones, EW Jammers, Armored IFVs,
    /// Landmines, Smoke Clouds, Destructible Cover, Trenches, Ammo Resupply, and Counter-Battery Glide Bombs.
    /// </summary>
    public sealed class ModernWarfareDirector : MonoBehaviour
    {
        public static ModernWarfareDirector Instance { get; private set; }

        public static readonly List<DroneUnit> ActiveDrones = new(8);
        public static readonly List<EwJammerNode> ActiveJammers = new(4);
        public static readonly List<ArmoredVehicleController> ActiveVehicles = new(4);
        public static readonly List<TacticalMine> ActiveMines = new(16);
        public static readonly List<SmokeCloud> ActiveSmokeClouds = new(8);
        public static readonly List<DestructibleCover> ActiveDestructibleCovers = new(32);
        public static readonly List<TrenchZone> ActiveTrenches = new(4);
        public static readonly List<AmmoResupplyCrate> ActiveAmmoCrates = new(8);

        private readonly List<GameObject> _missionSpawnedObjects = new(24);
        private float _fpvSpawnTimer = 16f;
        private float _dropperSpawnTimer = 24f;
        private float _lowAmmoCooldown;

        private Vector3 _lastFireAnchor;
        private float _staticFireTime;
        private float _counterBatteryCooldown;
        private bool _campaignSystemsActive;
        private int _activeMissionIndex = 1;
        private bool _dronesEnabled = true;
        private float _fpvCadence = 18f;
        private float _dropperCadence = 26f;

        public static ModernWarfareDirector EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("[ModernWarfareDirector]");
            Instance = go.AddComponent<ModernWarfareDirector>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static void RegisterDrone(DroneUnit d) { if (d != null && !ActiveDrones.Contains(d)) ActiveDrones.Add(d); }
        public static void UnregisterDrone(DroneUnit d) => ActiveDrones.Remove(d);
        public static void RegisterJammer(EwJammerNode j) { if (j != null && !ActiveJammers.Contains(j)) ActiveJammers.Add(j); }
        public static void UnregisterJammer(EwJammerNode j) => ActiveJammers.Remove(j);
        public static void RegisterVehicle(ArmoredVehicleController v) { if (v != null && !ActiveVehicles.Contains(v)) ActiveVehicles.Add(v); }
        public static void UnregisterVehicle(ArmoredVehicleController v) => ActiveVehicles.Remove(v);
        public static void RegisterMine(TacticalMine m) { if (m != null && !ActiveMines.Contains(m)) ActiveMines.Add(m); }
        public static void UnregisterMine(TacticalMine m) => ActiveMines.Remove(m);
        public static void RegisterSmokeCloud(SmokeCloud s) { if (s != null && !ActiveSmokeClouds.Contains(s)) ActiveSmokeClouds.Add(s); }
        public static void UnregisterSmokeCloud(SmokeCloud s) => ActiveSmokeClouds.Remove(s);
        public static void RegisterDestructibleCover(DestructibleCover c) { if (c != null && !ActiveDestructibleCovers.Contains(c)) ActiveDestructibleCovers.Add(c); }
        public static void UnregisterDestructibleCover(DestructibleCover c) => ActiveDestructibleCovers.Remove(c);
        public static void RegisterTrench(TrenchZone t) { if (t != null && !ActiveTrenches.Contains(t)) ActiveTrenches.Add(t); }
        public static void UnregisterTrench(TrenchZone t) => ActiveTrenches.Remove(t);
        public static void RegisterAmmoCrate(AmmoResupplyCrate c) { if (c != null && !ActiveAmmoCrates.Contains(c)) ActiveAmmoCrates.Add(c); }
        public static void UnregisterAmmoCrate(AmmoResupplyCrate c) => ActiveAmmoCrates.Remove(c);

        public static bool IsPositionEwJammed(Vector3 pos, out float intensity)
        {
            intensity = 0f;
            for (var i = 0; i < ActiveJammers.Count; i++)
            {
                var j = ActiveJammers[i];
                if (j == null || j.IsDestroyed) continue;
                var val = j.GetJamIntensityAt(pos);
                if (val > intensity) intensity = val;
            }
            return intensity > 0.01f;
        }

        public static bool IsLineBlockedBySmoke(Vector3 a, Vector3 b)
        {
            for (var i = 0; i < ActiveSmokeClouds.Count; i++)
            {
                var s = ActiveSmokeClouds[i];
                if (s != null && s.IntersectsSegment2D(a, b)) return true;
            }
            return false;
        }

        public static bool IsPositionInTrench(Vector3 pos)
        {
            for (var i = 0; i < ActiveTrenches.Count; i++)
            {
                var t = ActiveTrenches[i];
                if (t != null && t.ContainsPoint(pos)) return true;
            }
            return false;
        }

        public static bool IsRevealedByFriendlyRecon(Vector3 pos)
        {
            for (var i = 0; i < ActiveDrones.Count; i++)
            {
                var d = ActiveDrones[i];
                if (d == null || d.IsDead || d.Kind != DroneKind.FriendlyReconStrike) continue;
                var delta = d.transform.position - pos;
                delta.y = 0f;
                if (delta.sqrMagnitude <= 24f * 24f)
                {
                    return true;
                }
            }
            return false;
        }

        public static void ApplyThermalHighlights(bool active)
        {
            for (var i = 0; i < ActiveDrones.Count; i++)
            {
                if (ActiveDrones[i] != null) ActiveDrones[i].SetThermalHighlight(active);
            }
            for (var i = 0; i < ActiveVehicles.Count; i++)
            {
                if (ActiveVehicles[i] != null) ActiveVehicles[i].SetThermalHighlight(active);
            }
            for (var i = 0; i < ActiveMines.Count; i++)
            {
                if (ActiveMines[i] != null) ActiveMines[i].SetThermalHighlight(active);
            }
        }

        public void InitializeForMission(int missionIndex)
        {
            StopAllCoroutines();
            for (var i = _missionSpawnedObjects.Count - 1; i >= 0; i--)
            {
                if (_missionSpawnedObjects[i] != null) Destroy(_missionSpawnedObjects[i]);
            }
            _missionSpawnedObjects.Clear();

            for (var i = ActiveSmokeClouds.Count - 1; i >= 0; i--)
            {
                if (ActiveSmokeClouds[i] != null) Destroy(ActiveSmokeClouds[i].gameObject);
            }

            _fpvSpawnTimer = 16f;
            _dropperSpawnTimer = 24f;
            _staticFireTime = 0f;
            _counterBatteryCooldown = 0f;
            _lowAmmoCooldown = 0f;

            AttachDestructibleCoversToSceneProps();
            for (var i = 0; i < ActiveDestructibleCovers.Count; i++)
            {
                if (ActiveDestructibleCovers[i] != null) ActiveDestructibleCovers[i].ResetCover();
            }

            _campaignSystemsActive = !ShootingRangeController.IsShootingRangeActive;
            if (!_campaignSystemsActive) return;

            _activeMissionIndex = Mathf.Clamp(missionIndex, 1, StoryDirector.CampaignMissionCount);
            _dronesEnabled = _activeMissionIndex != 3;

            switch (_activeMissionIndex)
            {
                case 1: // Act I: Night Stealth Pier & EW Sabotage
                    _fpvCadence = 20f;
                    _dropperCadence = 30f;
                    SpawnTrench(new Vector3(-10f, 0f, -22f), 0f);
                    SpawnAmmoCrate(new Vector3(-10f, 0f, -22f));
                    SpawnAmmoCrate(new Vector3(-12f, 0f, 18f));
                    SpawnEwJammer(new Vector3(24f, 0f, 4f), 13.5f);
                    SpawnEwJammer(new Vector3(-24f, 0f, 10f), 13.5f);
                    SpawnArmoredVehicle(new Vector3(0f, 0f, 14f));
                    SpawnMine(new Vector3(-14f, 0f, -12f), MineKind.AntiPersonnelTripwire);
                    SpawnMine(new Vector3(14f, 0f, -15f), MineKind.AntiPersonnelTripwire);
                    SpawnMine(new Vector3(9f, 0f, 6f), MineKind.AntiPersonnelTripwire);
                    SpawnMine(new Vector3(-6f, 0f, 14f), MineKind.AntiTank);
                    break;

                case 2: // Act II: Mechanized Trench Line & Armor Assault
                    _fpvCadence = 11f;
                    _dropperCadence = 17f;
                    SpawnTrench(new Vector3(-14f, 0f, -26f), 0f);
                    SpawnTrench(new Vector3(-12f, 0f, 4f), 0f);
                    SpawnTrench(new Vector3(12f, 0f, 4f), 0f);
                    SpawnAmmoCrate(new Vector3(-14f, 0f, -26f));
                    SpawnAmmoCrate(new Vector3(-12f, 0f, 4f));
                    SpawnAmmoCrate(new Vector3(12f, 0f, 18f));
                    SpawnEwJammer(new Vector3(14f, 0f, -4f));
                    SpawnArmoredVehicle(new Vector3(-10f, 0f, 14f));
                    SpawnArmoredVehicle(new Vector3(11f, 0f, 18f));
                    SpawnMine(new Vector3(-12f, 0f, -12f), MineKind.AntiTank);
                    SpawnMine(new Vector3(10f, 0f, -10f), MineKind.AntiTank);
                    SpawnMine(new Vector3(0f, 0f, 10f), MineKind.AntiTank);
                    SpawnMine(new Vector3(-18f, 0f, 0f), MineKind.AntiPersonnelTripwire);
                    SpawnMine(new Vector3(18f, 0f, 0f), MineKind.AntiPersonnelTripwire);
                    break;

                case 3: // Act III: Subterranean CQB Bunker & Minefield (0 BTRs, 0 Drones)
                    _dronesEnabled = false;
                    SpawnTrench(new Vector3(-8f, 0f, -22f), 0f);
                    SpawnAmmoCrate(new Vector3(-8f, 0f, -22f));
                    SpawnAmmoCrate(new Vector3(12f, 0f, 14f));
                    SpawnEwJammer(new Vector3(-22f, 0f, -4f));
                    SpawnEwJammer(new Vector3(22f, 0f, -4f));
                    SpawnMine(new Vector3(-12f, 0f, -16f), MineKind.AntiPersonnelTripwire);
                    SpawnMine(new Vector3(12f, 0f, -16f), MineKind.AntiPersonnelTripwire);
                    SpawnMine(new Vector3(-16f, 0f, -6f), MineKind.AntiPersonnelTripwire);
                    SpawnMine(new Vector3(16f, 0f, -6f), MineKind.AntiPersonnelTripwire);
                    SpawnMine(new Vector3(-24f, 0f, 4f), MineKind.AntiPersonnelTripwire);
                    SpawnMine(new Vector3(24f, 0f, 4f), MineKind.AntiPersonnelTripwire);
                    SpawnMine(new Vector3(-8f, 0f, 10f), MineKind.AntiPersonnelTripwire);
                    SpawnMine(new Vector3(8f, 0f, 10f), MineKind.AntiPersonnelTripwire);
                    break;

                case 4: // Act IV: Alpine Sniper Ridge & Drone Hunt
                    _fpvCadence = 11.5f;
                    _dropperCadence = 16f;
                    SpawnTrench(new Vector3(-12f, 0f, -14f), 0f);
                    SpawnTrench(new Vector3(12f, 0f, -14f), 0f);
                    SpawnAmmoCrate(new Vector3(-12f, 0f, -14f));
                    SpawnAmmoCrate(new Vector3(12f, 0f, 16f));
                    SpawnEwJammer(new Vector3(-20f, 0f, 2f));
                    SpawnEwJammer(new Vector3(20f, 0f, 2f));
                    SpawnArmoredVehicle(new Vector3(0f, 0f, 12f));
                    SpawnMine(new Vector3(-16f, 0f, -4f), MineKind.AntiPersonnelTripwire);
                    SpawnMine(new Vector3(16f, 0f, -4f), MineKind.AntiPersonnelTripwire);
                    SpawnMine(new Vector3(-8f, 0f, 14f), MineKind.AntiTank);
                    SpawnMine(new Vector3(8f, 0f, 14f), MineKind.AntiTank);
                    break;

                default: // Act V: Combined-Arms Blacksite Siege
                    _fpvCadence = 13f;
                    _dropperCadence = 20f;
                    SpawnTrench(new Vector3(-11f, 0f, -22f), 0f);
                    SpawnTrench(new Vector3(11f, 0f, 8f), 0f);
                    SpawnAmmoCrate(new Vector3(-11f, 0f, -22f));
                    SpawnAmmoCrate(new Vector3(11f, 0f, 8f));
                    SpawnAmmoCrate(new Vector3(0f, 0f, 24f));
                    SpawnEwJammer(new Vector3(-16f, 0f, -2f));
                    SpawnEwJammer(new Vector3(16f, 0f, -2f));
                    SpawnArmoredVehicle(new Vector3(-9f, 0f, 14f));
                    SpawnArmoredVehicle(new Vector3(9f, 0f, 14f));
                    SpawnMine(new Vector3(-14f, 0f, -12f), MineKind.AntiPersonnelTripwire);
                    SpawnMine(new Vector3(14f, 0f, -12f), MineKind.AntiPersonnelTripwire);
                    SpawnMine(new Vector3(-18f, 0f, 6f), MineKind.AntiPersonnelTripwire);
                    SpawnMine(new Vector3(18f, 0f, 6f), MineKind.AntiPersonnelTripwire);
                    SpawnMine(new Vector3(-6f, 0f, 16f), MineKind.AntiTank);
                    SpawnMine(new Vector3(6f, 0f, 16f), MineKind.AntiTank);
                    break;
            }
        }

        private static void AttachDestructibleCoversToSceneProps()
        {
            var renderers = FindObjectsByType<MeshRenderer>();
            for (var i = 0; i < renderers.Length; i++)
            {
                var mr = renderers[i];
                if (mr == null) continue;
                var n = mr.gameObject.name;
                var isSandbag = n.Contains("Sandbag");
                var isBarrier = n.Contains("Jersey") || n.Contains("Hesco");
                if (!isSandbag && !isBarrier) continue;
                var targetGo = mr.transform.parent != null && mr.transform.parent.name.StartsWith("M")
                    ? mr.transform.parent.gameObject
                    : mr.gameObject;
                if (targetGo.GetComponent<DestructibleCover>() != null) continue;
                var dc = targetGo.AddComponent<DestructibleCover>();
                dc.Configure(isSandbag ? 140f : 260f);
            }
        }

        public SmokeCloud SpawnSmokeCloud(Vector3 pos, float radius = 4.6f, float duration = 10.5f)
        {
            var go = new GameObject("SmokeCloud");
            _missionSpawnedObjects.Add(go);
            var cloud = go.AddComponent<SmokeCloud>();
            cloud.Initialize(pos, radius, duration);
            return cloud;
        }

        public DroneUnit SpawnDrone(Vector3 pos, DroneKind kind)
        {
            var go = new GameObject("Drone_" + kind);
            _missionSpawnedObjects.Add(go);
            var drone = go.AddComponent<DroneUnit>();
            drone.Initialize(pos, kind);
            if (kind == DroneKind.EnemyFpvKamikaze) StoryDirector.NotifyFpvDroneSpotted();
            return drone;
        }

        public EwJammerNode SpawnEwJammer(Vector3 pos, float jamRadius = 16f)
        {
            var go = new GameObject("EwJammerNode");
            _missionSpawnedObjects.Add(go);
            var jammer = go.AddComponent<EwJammerNode>();
            jammer.Initialize(pos, jamRadius);
            return jammer;
        }

        public ArmoredVehicleController SpawnArmoredVehicle(Vector3 pos)
        {
            var go = new GameObject("ArmoredIfv_BTR82");
            _missionSpawnedObjects.Add(go);
            var ifv = go.AddComponent<ArmoredVehicleController>();
            ifv.Initialize(pos);
            StoryDirector.NotifyArmoredIfvSpotted();
            return ifv;
        }

        public TacticalMine SpawnMine(Vector3 pos, MineKind kind)
        {
            var go = new GameObject("TacticalMine_" + kind);
            _missionSpawnedObjects.Add(go);
            var mine = go.AddComponent<TacticalMine>();
            mine.Initialize(pos, kind);
            return mine;
        }

        public TrenchZone SpawnTrench(Vector3 pos, float yawDeg)
        {
            var go = new GameObject("TrenchZone");
            _missionSpawnedObjects.Add(go);
            var trench = go.AddComponent<TrenchZone>();
            trench.Initialize(pos, yawDeg);
            return trench;
        }

        public AmmoResupplyCrate SpawnAmmoCrate(Vector3 pos)
        {
            var go = new GameObject("AmmoResupplyCrate");
            _missionSpawnedObjects.Add(go);
            var crate = go.AddComponent<AmmoResupplyCrate>();
            crate.Initialize(pos);
            return crate;
        }

        public void NotifyPlayerFired(Vector3 firePos)
        {
            if (!_campaignSystemsActive || _counterBatteryCooldown > 0f) return;
            var d = firePos - _lastFireAnchor;
            d.y = 0f;
            if (d.sqrMagnitude > 4.2f * 4.2f)
            {
                _lastFireAnchor = firePos;
                _staticFireTime = 0f;
            }
            else
            {
                _staticFireTime += 0.35f;
                if (_staticFireTime >= 7.5f)
                {
                    _staticFireTime = 0f;
                    _counterBatteryCooldown = 18f;
                    TriggerCounterBatteryStrike(firePos);
                }
            }
        }

        public void NotifyPlayerLowAmmo()
        {
            if (!_campaignSystemsActive || _lowAmmoCooldown > 0f) return;
            var player = PlayerController.Instance;
            if (player == null) return;
            _lowAmmoCooldown = 25f;
            var dropPos = player.transform.position + player.transform.right * 3.5f;
            SpawnAmmoCrate(dropPos);
            FeelManager.Instance?.SpawnFloatingText(dropPos + Vector3.up * 1.4f, "SUPPLY DRONE DROPPED AMMO!", Palette.Accent);
        }

        public void TriggerCounterBatteryStrike(Vector3 targetPos)
        {
            UIManager.Instance?.TriggerThreatWarning("!! COUNTER-BATTERY: FAB-500 GLIDE BOMB INBOUND !!", 2.4f);
            AudioManager.Instance?.PlayGlideBombWhistle(0.36f);
            StoryDirector.NotifyCounterBatteryIncoming();
            StartCoroutine(GlideBombRoutine(new Vector3(targetPos.x, 0.04f, targetPos.z)));
        }

        private IEnumerator GlideBombRoutine(Vector3 center)
        {
            EnemySpawner.Instance?.SpawnHazardTelegraph(center, 5.5f, 65f);
            yield return Ease.GetWait(1.2f);
            VFXManager.Instance?.SpawnScorchMark(center, 4.2f);
        }

        private void Update()
        {
            if (!_campaignSystemsActive) return;
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing) return;

            var dt = Time.deltaTime;
            if (_counterBatteryCooldown > 0f) _counterBatteryCooldown -= dt;
            if (_lowAmmoCooldown > 0f) _lowAmmoCooldown -= dt;
            if (_staticFireTime > 0f) _staticFireTime = Mathf.Max(0f, _staticFireTime - dt * 0.4f);

            var player = PlayerController.Instance;
            if (player == null || player.IsDead) return;

            if (!_dronesEnabled) return;

            var fpvCount = 0;
            var dropperCount = 0;
            for (var i = 0; i < ActiveDrones.Count; i++)
            {
                var d = ActiveDrones[i];
                if (d == null || d.IsDead) continue;
                if (d.Kind == DroneKind.EnemyFpvKamikaze) fpvCount++;
                else if (d.Kind == DroneKind.EnemyGrenadeDropper) dropperCount++;
            }

            _fpvSpawnTimer -= dt;
            if (_fpvSpawnTimer <= 0f && fpvCount < 2)
            {
                _fpvSpawnTimer = _fpvCadence;
                var angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
                var spawnPos = player.transform.position + new Vector3(Mathf.Cos(angle) * 22f, 0f, Mathf.Sin(angle) * 22f);
                SpawnDrone(spawnPos, DroneKind.EnemyFpvKamikaze);
            }

            _dropperSpawnTimer -= dt;
            if (_dropperSpawnTimer <= 0f && dropperCount < 1)
            {
                _dropperSpawnTimer = _dropperCadence;
                var angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
                var spawnPos = player.transform.position + new Vector3(Mathf.Cos(angle) * 24f, 0f, Mathf.Sin(angle) * 24f);
                SpawnDrone(spawnPos, DroneKind.EnemyGrenadeDropper);
            }
        }
    }
}
