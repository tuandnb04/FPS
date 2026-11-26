using System.Collections.Generic;
using Audio;
using Character;
using Core;
using Data;
using Feel;
using ModernWarfare;
using UI;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.Serialization;

namespace Combat
{
    public enum WeaponType
    {
        M4A1 = 0,         // [1] M4A1 SOPMOD (750 RPM 5.56x45 NATO)
        M870 = 1,         // [2] M870 Breacher (8-Pellet 00 Buckshot)
        Mk14Ebr = 2,      // [3] MK14 EBR (7.62x51 AP Semi DMR)
        CarlGustaf = 3,   // [4] M3 Carl Gustaf 84mm HEAT (2-Stage Recoilless)
        KrissVector = 4,  // [5] KRISS Vector .45 (1200 RPM Super-V)
        M249Saw = 5,      // [6] M249 SAW (100-Rd Belt + 5th Tracer)
        M32Mgl = 6        // [7] M32A1 MGL 40mm 6-Shot Rotary Launcher
    }

    public enum ReloadStyle
    {
        DetachableBoxMag = 0,
        ShellByShellShotgun = 1,
        FrontLoadedRocket = 2,
        BeltFedBoxLmg = 3,
        SwingOutCylinder = 4
    }

    [System.Serializable]
    public sealed class WeaponSlotConfig
    {
        public string weaponName;
        public WeaponType weaponType;
        public ReloadStyle reloadStyle;
        public int magazineCapacity = 30;
        public float reloadDuration = 1.15f;
        public float shotgunShellInterval = 0.28f;
        public float shotgunPumpFinishTime = 0.18f;
        public float fireInterval = 0.13f;
        public float damage = 26f;
        public int projectilesPerShot = 1;
        public float projectileSpeed = 36f;
        public float baseSpreadDeg = 1.45f;
        public float moveSpeedMultiplier = 1.0f;
        public GameObject weaponVisual;
        public Transform leftHandGrip;
        public Transform rightHandGrip;
        public Transform muzzleTip;
        public Transform ejectionPort;
        public Transform magVisual;
        public Mesh droppedMagMesh;
        public Material droppedMagMaterial;
    }

    /// <summary>
    /// Handles 10-weapon tactical arsenal switching, pooled projectiles,
    /// straight-from-muzzle parallax-aligned ballistics, AN-94 2-round hyperburst, M16A4 burst-only sear,
    /// XM25 proximity airburst/ricochet smart grenade, laser sight, physical magazine drops, and Roguelite scaling.
    /// </summary>
    public sealed class WeaponController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private ProceduralCharacterMotion characterMotion;
        [SerializeField] private Transform projectilePoolRoot;

        [Header("Ballistics")]
        [SerializeField] private float baseFireInterval = 0.095f;
        [SerializeField] private float projectileSpeed = 38f;
        [SerializeField] private float baseDamage = 22f;

        private float _fireCooldown;
        private static readonly int[] MagazineCapacities = { 30, 8, 12, 4, 30, 100, 6 };
        private static readonly int[] MaxReserveCapacities = { 180, 40, 72, 8, 210, 400, 24 };
        private static readonly float[] ReloadDurations = { 1.15f, 1.35f, 1.25f, 1.55f, 0.92f, 2.15f, 1.80f };
        private readonly int[] _ammoInMag = { 30, 8, 12, 4, 30, 100, 6 };
        private readonly int[] _reserveAmmo = { 180, 40, 72, 8, 210, 400, 24 };

        public int CurrentReserveAmmo
        {
            get
            {
                var wIdx = Mathf.Clamp((int)CurrentWeapon, 0, _reserveAmmo.Length - 1);
                return _reserveAmmo[wIdx];
            }
        }

        public int MaxReserveAmmo
        {
            get
            {
                var wIdx = Mathf.Clamp((int)CurrentWeapon, 0, MaxReserveCapacities.Length - 1);
                return MaxReserveCapacities[wIdx];
            }
        }

        public bool IsInfiniteReserve => ShootingRangeController.IsShootingRangeActive;

        public void RefillAllReserves()
        {
            for (var i = 0; i < _reserveAmmo.Length; i++)
            {
                _reserveAmmo[i] = MaxReserveCapacities[i];
            }
        }

        public void AddReserveAmmoPercent(float pct)
        {
            var clamped = Mathf.Clamp01(pct);
            for (var i = 0; i < _reserveAmmo.Length; i++)
            {
                var add = Mathf.Max(1, Mathf.RoundToInt(MaxReserveCapacities[i] * clamped));
                _reserveAmmo[i] = Mathf.Min(MaxReserveCapacities[i], _reserveAmmo[i] + add);
            }
        }
        private float _reloadTimer;
        private float _reloadDuration = 1.15f;
        private float _shotgunShellTimer;
        private float _shotgunShellInterval = 0.28f;
        private bool _shotgunPumpPhase;
        [SerializeField] private GameObject[] weaponVisuals = new GameObject[SaveManager.WeaponCount];
        [SerializeField] private Transform[] weaponLeftGrips = new Transform[SaveManager.WeaponCount];
        [SerializeField] private Transform[] weaponRightGrips = new Transform[SaveManager.WeaponCount];
        [SerializeField] private Transform[] weaponMuzzleTips = new Transform[SaveManager.WeaponCount];
        [SerializeField] private Transform[] weaponEjectionPorts = new Transform[SaveManager.WeaponCount];
        [SerializeField] private Transform[] weaponMagVisuals = new Transform[SaveManager.WeaponCount];
        [SerializeField] private Mesh[] weaponMagMeshes = new Mesh[SaveManager.WeaponCount];
        [SerializeField] private Material[] weaponMagMaterials = new Material[SaveManager.WeaponCount];
        [SerializeField] private Mesh shotgunShellMesh;
        [SerializeField] private Material shotgunShellMaterial;
        [SerializeField] private WeaponSlotConfig[] weaponConfigs = new WeaponSlotConfig[SaveManager.WeaponCount];
        [SerializeField] private WeaponDefinitionSO[] weaponDefinitions = new WeaponDefinitionSO[SaveManager.WeaponCount];
        private readonly Vector3[] _baseMagLocalPos = new Vector3[SaveManager.WeaponCount];
        private readonly Quaternion[] _baseMagLocalRot = new Quaternion[SaveManager.WeaponCount];
        private bool _hasCachedMagPoses;

        // AN-94 hyperburst / M16A4 burst-only / M249 belt states
        private bool _an94HyperburstReady = true;
        private WeaponType _queuedFollowupWeapon = WeaponType.M4A1;
        private Vector3 _queuedFollowupDirection = Vector3.forward;
        private bool _burstTriggerLatched;
        private int _m249BeltCounter;
        private float _queuedFollowupTimer;
        private float _queuedFollowupInterval = 0.033f;
        private float _queuedFollowupDamage;
        private Vector3 _lastAimDirection = Vector3.forward;
        private Vector3? _lastExactAimWorldPoint;

        public bool IsBurstTriggerLatched => _burstTriggerLatched;
        public int QueuedBurstRounds => QueuedFollowupShots;

        // Armory tactical modifiers
        private float _permanentDamageMult = 1f;
        private float _reloadTimeMult = 1f;
        private float _magCapacityMult = 1f;
        private float _blastScaleMult = 1f;
        [FormerlySerializedAs("_droppedMagMesh")] [SerializeField] private Mesh droppedMagMesh;
        [FormerlySerializedAs("_droppedMagMat")] [SerializeField] private Material droppedMagMat;
        private LineRenderer _tacticalSightLine;
        private Material _sightLineMat;
        private static readonly RaycastHit[] SightRayBuffer = new RaycastHit[8];

        private readonly WeaponReadyState _readyState = new();
        private readonly WeaponAdsState _adsState = new();
        private readonly WeaponFiringState _firingState = new();
        private readonly WeaponReloadingState _reloadingState = new();
        private StateMachine<WeaponController> _weaponFsm;

        private readonly List<WeaponAttachmentSO> _activeAttachments = new();
        private IWeaponStats _cachedDecoratedStats;
        private int _cachedStatsWeaponIdx = -1;
        private int _gunsmithMuzzle;
        private int _gunsmithUnderbarrel;
        private int _gunsmithMagazine;
        private int _gunsmithOptic;
        private int _gunsmithAmmo;
        private readonly Vector3[] _baseMagLocalScale = new Vector3[SaveManager.WeaponCount];
        private Transform _gunsmithAttachmentsRoot;
        private Material _attachGunmetalMat;
        private Material _attachTanMat;

        public int GunsmithMuzzle => _gunsmithMuzzle;
        public int GunsmithUnderbarrel => _gunsmithUnderbarrel;
        public int GunsmithMagazine => _gunsmithMagazine;
        public int GunsmithOptic => _gunsmithOptic;
        public int GunsmithAmmo => _gunsmithAmmo;
        private bool HasGunsmithMods => !ShootingRangeController.IsShootingRangeActive && (_gunsmithMuzzle != 0 || _gunsmithUnderbarrel != 0 || _gunsmithMagazine != 0 || _gunsmithOptic != 0 || _gunsmithAmmo != 0);
        public bool IsCurrentWeaponSuppressed => HasGunsmithMods && _gunsmithMuzzle == 1 && CurrentWeapon != WeaponType.CarlGustaf && CurrentWeapon != WeaponType.M32Mgl;
        public bool IsUsingArmorPiercingAmmo => HasGunsmithMods && _gunsmithAmmo == 1;
        public bool IsUsingSubsonicAmmo => HasGunsmithMods && _gunsmithAmmo == 2;
        private bool HasAnyDecoratedStats => _activeAttachments.Count > 0 || HasGunsmithMods;

        public string ActiveStateName => _weaponFsm != null ? _weaponFsm.CurrentStateName : "Ready";
        public string ActiveAttachmentPresetName { get; private set; } = "STOCK";
        public IReadOnlyList<WeaponAttachmentSO> ActiveAttachments => _activeAttachments;

        public WeaponType CurrentWeapon { get; private set; } = WeaponType.M4A1;

        public bool IsAimingDownSights { get; private set; }
        public float CurrentSpreadBloom { get; private set; }
        public bool IsSightLineVisible => _tacticalSightLine != null && _tacticalSightLine.enabled;

        public bool IsReloading => _reloadTimer > 0f;
        public System.Collections.Generic.IReadOnlyList<WeaponSlotConfig> WeaponConfigs => weaponConfigs;
        public ReloadStyle ActiveReloadStyle => GetWeaponReloadStyle(CurrentWeapon);
        public float ShotgunShellPhase => _shotgunShellInterval > 0.001f ? Mathf.Clamp01(1f - _shotgunShellTimer / _shotgunShellInterval) : 0f;
        public bool IsShotgunPumpPhase => _shotgunPumpPhase;

        public Mesh ActiveHeldReloadMesh
        {
            get
            {
                var idx = Mathf.Clamp((int)CurrentWeapon, 0, SaveManager.WeaponCount - 1);
                if (ActiveReloadStyle == ReloadStyle.ShellByShellShotgun && shotgunShellMesh != null)
                {
                    return shotgunShellMesh;
                }
                if (DroppedMagazine.TryGetBakedVisualMesh(GetMagVisual(idx), out var visualMesh, out _) && visualMesh != null)
                {
                    return visualMesh;
                }
                if (weaponConfigs != null && idx < weaponConfigs.Length && weaponConfigs[idx]?.droppedMagMesh != null)
                {
                    return weaponConfigs[idx].droppedMagMesh;
                }
                if (weaponMagMeshes != null && idx < weaponMagMeshes.Length && weaponMagMeshes[idx] != null)
                {
                    return weaponMagMeshes[idx];
                }
                return droppedMagMesh;
            }
        }

        public Material ActiveHeldReloadMaterial
        {
            get
            {
                var idx = Mathf.Clamp((int)CurrentWeapon, 0, SaveManager.WeaponCount - 1);
                if (ActiveReloadStyle == ReloadStyle.ShellByShellShotgun && shotgunShellMaterial != null)
                {
                    return shotgunShellMaterial;
                }
                var magTf = GetMagVisual(idx);
                if (DroppedMagazine.TryGetBakedVisualMesh(magTf, out _, out var visualMats) && visualMats is { Length: > 0 } && visualMats[0] != null)
                {
                    return visualMats[0];
                }
                if (magTf != null)
                {
                    var mr = magTf.GetComponentInChildren<MeshRenderer>(true);
                    if (mr != null && mr.sharedMaterial != null) return mr.sharedMaterial;
                }
                if (weaponConfigs != null && idx < weaponConfigs.Length && weaponConfigs[idx]?.droppedMagMaterial != null)
                {
                    return weaponConfigs[idx].droppedMagMaterial;
                }
                if (weaponMagMaterials != null && idx < weaponMagMaterials.Length && weaponMagMaterials[idx] != null)
                {
                    return weaponMagMaterials[idx];
                }
                return droppedMagMat;
            }
        }

        public Vector3 ActiveHeldReloadScale
        {
            get
            {
                if (ActiveReloadStyle == ReloadStyle.ShellByShellShotgun)
                {
                    return Vector3.one * 0.68f;
                }
                var idx = Mathf.Clamp((int)CurrentWeapon, 0, SaveManager.WeaponCount - 1);
                var magTf = GetMagVisual(idx);
                return magTf != null ? magTf.localScale : Vector3.one * 0.66f;
            }
        }

        private Transform GetMagVisual(int idx)
        {
            if (weaponConfigs != null && idx >= 0 && idx < weaponConfigs.Length && weaponConfigs[idx]?.magVisual != null)
            {
                return weaponConfigs[idx].magVisual;
            }
            if (weaponMagVisuals != null && idx >= 0 && idx < weaponMagVisuals.Length)
            {
                return weaponMagVisuals[idx];
            }
            return null;
        }

        public ReloadStyle GetWeaponReloadStyle(WeaponType weapon)
        {
            var idx = Mathf.Clamp((int)weapon, 0, SaveManager.WeaponCount - 1);
            if (weaponConfigs != null && idx < weaponConfigs.Length && weaponConfigs[idx] != null && !string.IsNullOrEmpty(weaponConfigs[idx].weaponName))
            {
                return weaponConfigs[idx].reloadStyle;
            }
            return weapon switch
            {
                WeaponType.M870 => ReloadStyle.ShellByShellShotgun,
                WeaponType.CarlGustaf => ReloadStyle.FrontLoadedRocket,
                WeaponType.M249Saw => ReloadStyle.BeltFedBoxLmg,
                WeaponType.M32Mgl => ReloadStyle.SwingOutCylinder,
                _ => ReloadStyle.DetachableBoxMag
            };
        }

        public int CurrentMagAmmo => _ammoInMag[Mathf.Clamp((int)CurrentWeapon, 0, _ammoInMag.Length - 1)];
        public int CurrentMagCapacity => GetEffectiveMagCapacity(Mathf.Clamp((int)CurrentWeapon, 0, MagazineCapacities.Length - 1));
        public float ReloadProgress => _reloadDuration > 0.001f ? Mathf.Clamp01(1f - _reloadTimer / _reloadDuration) : 1f;
        public Transform MuzzleTransform => GetActiveMuzzleTransform();
        private int QueuedFollowupShots { get; set; }

        public float MoveSpeedMultiplier
        {
            get
            {
                if (HasAnyDecoratedStats)
                {
                    return GetActiveWeaponStats().MoveSpeedMultiplier;
                }
                var idx = Mathf.Clamp((int)CurrentWeapon, 0, SaveManager.WeaponCount - 1);
                if (weaponConfigs != null && idx < weaponConfigs.Length && weaponConfigs[idx] != null && weaponConfigs[idx].moveSpeedMultiplier > 0.1f)
                {
                    return weaponConfigs[idx].moveSpeedMultiplier;
                }
                return CurrentWeapon switch
                {
                    WeaponType.M870 => 1.02f,
                    WeaponType.KrissVector => 1.14f,
                    WeaponType.CarlGustaf => 0.94f,
                    WeaponType.M249Saw => 0.91f,
                    WeaponType.M32Mgl => 0.95f,
                    _ => 1.0f
                };
            }
        }

        public int TotalShotsFired { get; private set; }
        public Vector3 LastFiredOrigin { get; private set; }
        public Vector3 LastFiredDirection { get; private set; } = Vector3.forward;

        public void BindDroppedMagazine(Mesh magMesh, Material magMat)
        {
            droppedMagMesh = magMesh;
            droppedMagMat = magMat;
        }

        public void BindWeaponMagazines(
            Transform[] magVisuals,
            Mesh[] magMeshes,
            Mesh shellMesh,
            Material[] magMaterials = null,
            Material shellMat = null)
        {
            if (magVisuals != null) weaponMagVisuals = magVisuals;
            if (magMeshes != null) weaponMagMeshes = magMeshes;
            if (magMaterials != null) weaponMagMaterials = magMaterials;
            if (shellMesh != null) shotgunShellMesh = shellMesh;
            if (shellMat != null) shotgunShellMaterial = shellMat;
            EnsureDefaultWeaponConfigs();
            SyncConfigsFromArrays();
            _hasCachedMagPoses = false;
            CacheMagBaseTransforms();
            UpdateActiveWeaponMagVisual();
        }

        private void EnsureDefaultWeaponConfigs()
        {
            if (weaponConfigs == null || weaponConfigs.Length != SaveManager.WeaponCount)
            {
                weaponConfigs = new WeaponSlotConfig[SaveManager.WeaponCount];
            }
            for (var i = 0; i < SaveManager.WeaponCount; i++)
            {
                if (weaponConfigs[i] != null && !string.IsNullOrEmpty(weaponConfigs[i].weaponName)) continue;
                var w = (WeaponType)i;
                weaponConfigs[i] = new WeaponSlotConfig
                {
                    weaponName = w.ToString(),
                    weaponType = w,
                    reloadStyle = w switch
                    {
                        WeaponType.M870 => ReloadStyle.ShellByShellShotgun,
                        WeaponType.CarlGustaf => ReloadStyle.FrontLoadedRocket,
                        WeaponType.M249Saw => ReloadStyle.BeltFedBoxLmg,
                        WeaponType.M32Mgl => ReloadStyle.SwingOutCylinder,
                        _ => ReloadStyle.DetachableBoxMag
                    },
                    magazineCapacity = MagazineCapacities[i],
                    reloadDuration = ReloadDurations[i],
                    shotgunShellInterval = 0.28f,
                    shotgunPumpFinishTime = 0.18f,
                    fireInterval = w switch
                    {
                        WeaponType.M870 => 0.48f,
                        WeaponType.Mk14Ebr => 0.44f,
                        WeaponType.CarlGustaf => 0.68f,
                        WeaponType.KrissVector => 0.050f,
                        WeaponType.M249Saw => 0.082f,
                        WeaponType.M32Mgl => 0.46f,
                        _ => 0.095f
                    },
                    damage = w switch
                    {
                        WeaponType.M870 => 21f,
                        WeaponType.Mk14Ebr => 102f,
                        WeaponType.CarlGustaf => 165f,
                        WeaponType.KrissVector => 18f,
                        WeaponType.M249Saw => 27f,
                        WeaponType.M32Mgl => 108f,
                        _ => baseDamage
                    },
                    projectilesPerShot = w == WeaponType.M870 ? 8 : 1,
                    projectileSpeed = w switch
                    {
                        WeaponType.M870 => 35f,
                        WeaponType.Mk14Ebr => 64f,
                        WeaponType.CarlGustaf => 21f,
                        WeaponType.KrissVector => 36f,
                        WeaponType.M249Saw => 42f,
                        WeaponType.M32Mgl => 23f,
                        _ => projectileSpeed
                    },
                    baseSpreadDeg = w switch
                    {
                        WeaponType.Mk14Ebr => 0.20f,
                        WeaponType.CarlGustaf => 0.60f,
                        WeaponType.M32Mgl => 0.80f,
                        WeaponType.M4A1 => 1.35f,
                        WeaponType.M870 => 1.75f,
                        WeaponType.KrissVector => 2.10f,
                        WeaponType.M249Saw => 2.40f,
                        _ => 1.35f
                    },
                    moveSpeedMultiplier = w switch
                    {
                        WeaponType.M870 => 1.02f,
                        WeaponType.KrissVector => 1.14f,
                        WeaponType.CarlGustaf => 0.94f,
                        WeaponType.M249Saw => 0.91f,
                        WeaponType.M32Mgl => 0.95f,
                        _ => 1.0f
                    }
                };
            }
        }

        private void SyncConfigsFromArrays()
        {
            for (var i = 0; i < SaveManager.WeaponCount; i++)
            {
                var cfg = weaponConfigs[i];
                if (cfg == null) continue;
                if (weaponVisuals != null && i < weaponVisuals.Length && weaponVisuals[i] != null) cfg.weaponVisual = weaponVisuals[i];
                if (weaponLeftGrips != null && i < weaponLeftGrips.Length && weaponLeftGrips[i] != null) cfg.leftHandGrip = weaponLeftGrips[i];
                if (weaponRightGrips != null && i < weaponRightGrips.Length && weaponRightGrips[i] != null) cfg.rightHandGrip = weaponRightGrips[i];
                if (weaponMuzzleTips != null && i < weaponMuzzleTips.Length && weaponMuzzleTips[i] != null) cfg.muzzleTip = weaponMuzzleTips[i];
                if (weaponMagVisuals != null && i < weaponMagVisuals.Length && weaponMagVisuals[i] != null) cfg.magVisual = weaponMagVisuals[i];
                if (weaponMagMeshes != null && i < weaponMagMeshes.Length && weaponMagMeshes[i] != null) cfg.droppedMagMesh = weaponMagMeshes[i];
                if (weaponMagMaterials != null && i < weaponMagMaterials.Length && weaponMagMaterials[i] != null) cfg.droppedMagMaterial = weaponMagMaterials[i];
            }
        }

        private void CacheMagBaseTransforms()
        {
            if (_hasCachedMagPoses) return;
            for (var i = 0; i < SaveManager.WeaponCount; i++)
            {
                var magTf = GetMagVisual(i);
                if (magTf != null)
                {
                    _baseMagLocalPos[i] = magTf.localPosition;
                    _baseMagLocalRot[i] = magTf.localRotation;
                    _baseMagLocalScale[i] = magTf.localScale;
                }
            }
            _hasCachedMagPoses = true;
        }

        public void BindWeaponDefinitions(WeaponDefinitionSO[] definitions)
        {
            if (definitions == null) return;
            weaponDefinitions = definitions;
            EnsureDefaultWeaponConfigs();
            for (var i = 0; i < SaveManager.WeaponCount && i < weaponDefinitions.Length; i++)
            {
                var def = weaponDefinitions[i];
                var cfg = weaponConfigs[i];
                if (def == null || cfg == null) continue;
                cfg.weaponName = def.displayName;
                cfg.reloadStyle = def.reloadStyle;
                cfg.magazineCapacity = def.magazineCapacity;
                cfg.reloadDuration = def.reloadDuration;
                cfg.fireInterval = def.fireInterval;
                cfg.damage = def.damage;
                cfg.projectilesPerShot = def.projectilesPerShot;
                cfg.projectileSpeed = def.projectileSpeed;
                cfg.baseSpreadDeg = def.baseSpreadDeg;
                cfg.moveSpeedMultiplier = def.moveSpeedMultiplier;
            }
            _cachedStatsWeaponIdx = -1;
            _cachedDecoratedStats = null;
        }

        public IWeaponStats GetActiveWeaponStats()
        {
            var wIdx = Mathf.Clamp((int)CurrentWeapon, 0, SaveManager.WeaponCount - 1);
            if (_cachedDecoratedStats != null && _cachedStatsWeaponIdx == wIdx)
            {
                return _cachedDecoratedStats;
            }

            var cfg = GetWeaponConfig(wIdx);
            IWeaponStats baseStats;
            if (weaponDefinitions != null && wIdx < weaponDefinitions.Length && weaponDefinitions[wIdx] != null)
            {
                baseStats = new BaseWeaponStats(weaponDefinitions[wIdx]);
            }
            else
            {
                baseStats = new BaseWeaponStats(cfg);
            }

            if (_activeAttachments.Count > 0)
            {
                _cachedDecoratedStats = WeaponStatsDecoratorFactory.Wrap(baseStats, _activeAttachments);
            }
            else if (HasGunsmithMods)
            {
                IWeaponStats current = baseStats;
                if (_gunsmithMuzzle == 1) current = new SuppressorDecorator(current, 0.95f, 0.72f, 1.08f);
                else if (_gunsmithMuzzle == 2) current = new HeavyBarrelDecorator(current, 1.16f, 1.14f, 1.08f);

                if (_gunsmithUnderbarrel == 1) current = new TacticalGripDecorator(current, 0.65f, 1.05f);
                else if (_gunsmithUnderbarrel == 2) current = new MatchTriggerDecorator(current, 0.86f);

                if (_gunsmithMagazine == 1) current = new ExtendedMagDecorator(current, 1.30f, 1.10f);
                else if (_gunsmithMagazine == 2) current = new QuickMagDecorator(current, 0.78f);

                if (_gunsmithOptic == 2) current = new TacticalGripDecorator(current, 0.68f, 1f);
                if (_gunsmithAmmo == 2) current = new SuppressorDecorator(current, 1f, 1f, 0.88f);

                _cachedDecoratedStats = current;
            }
            else
            {
                _cachedDecoratedStats = baseStats;
            }
            _cachedStatsWeaponIdx = wIdx;
            return _cachedDecoratedStats;
        }

        public void ApplyGunsmithLoadout(int muzzleMod, int underbarrelMod, int magazineMod, int opticMod = 0, int ammoMod = 0)
        {
            _gunsmithMuzzle = Mathf.Clamp(muzzleMod, 0, 2);
            _gunsmithUnderbarrel = Mathf.Clamp(underbarrelMod, 0, 2);
            _gunsmithMagazine = Mathf.Clamp(magazineMod, 0, 2);
            _gunsmithOptic = Mathf.Clamp(opticMod, 0, 2);
            _gunsmithAmmo = Mathf.Clamp(ammoMod, 0, 2);
            _cachedStatsWeaponIdx = -1;
            _cachedDecoratedStats = null;

            for (var i = 0; i < _ammoInMag.Length; i++)
            {
                _ammoInMag[i] = GetEffectiveMagCapacity(i);
                var maxRes = GetMaxReserveForWeapon(i);
                if (_reserveAmmo[i] > maxRes) _reserveAmmo[i] = maxRes;
            }
            var wIdx = Mathf.Clamp((int)CurrentWeapon, 0, SaveManager.WeaponCount - 1);
            UIManager.Instance?.UpdateAmmoHud(_ammoInMag[wIdx], GetEffectiveMagCapacity(wIdx), IsReloading, ReloadProgress);
            RefreshGunsmithAttachmentVisuals();
        }

        private int GetMaxReserveForWeapon(int wIdx)
        {
            var baseMax = MaxReserveCapacities[Mathf.Clamp(wIdx, 0, MaxReserveCapacities.Length - 1)];
            return IsUsingArmorPiercingAmmo ? Mathf.Max(4, Mathf.RoundToInt(baseMax * 0.85f)) : baseMax;
        }

        public void SetAttachmentPreset(string presetName, IReadOnlyList<WeaponAttachmentSO> attachments)
        {
            _activeAttachments.Clear();
            if (attachments != null)
            {
                for (var i = 0; i < attachments.Count; i++)
                {
                    if (attachments[i] != null) _activeAttachments.Add(attachments[i]);
                }
            }
            ActiveAttachmentPresetName = string.IsNullOrEmpty(presetName) ? "STOCK" : presetName;
            _cachedStatsWeaponIdx = -1;
            _cachedDecoratedStats = null;

            var wIdx = Mathf.Clamp((int)CurrentWeapon, 0, SaveManager.WeaponCount - 1);
            var effectiveCap = GetEffectiveMagCapacity(wIdx);
            _ammoInMag[wIdx] = Mathf.Clamp(_ammoInMag[wIdx] > 0 ? effectiveCap : 0, 0, effectiveCap);
            if (_ammoInMag[wIdx] == 0 && !IsReloading) _ammoInMag[wIdx] = effectiveCap;
            UIManager.Instance?.UpdateAmmoHud(_ammoInMag[wIdx], effectiveCap, IsReloading, ReloadProgress);
        }

        private int GetEffectiveMagCapacity(int wIdx)
        {
            var baseCap = (weaponConfigs != null && wIdx < weaponConfigs.Length && weaponConfigs[wIdx] != null && weaponConfigs[wIdx].magazineCapacity > 0)
                ? weaponConfigs[wIdx].magazineCapacity
                : MagazineCapacities[wIdx];
            if (wIdx == (int)CurrentWeapon && HasAnyDecoratedStats)
            {
                baseCap = GetActiveWeaponStats().MagazineCapacity;
            }
            else if (HasGunsmithMods && _gunsmithMagazine == 1)
            {
                baseCap = Mathf.Max(1, Mathf.RoundToInt(baseCap * 1.30f));
            }
            return Mathf.Max(1, Mathf.RoundToInt(baseCap * _magCapacityMult));
        }

        public void InstantRefillCurrentMagazine()
        {
            var wIdx = Mathf.Clamp((int)CurrentWeapon, 0, MagazineCapacities.Length - 1);
            _reloadTimer = 0f;
            _shotgunShellTimer = 0f;
            _shotgunPumpPhase = false;
            QueuedFollowupShots = 0;
            _burstTriggerLatched = false;
            _ammoInMag[wIdx] = GetEffectiveMagCapacity(wIdx);
            UpdateActiveWeaponMagVisual();
            UIManager.Instance?.UpdateAmmoHud(_ammoInMag[wIdx], GetEffectiveMagCapacity(wIdx), false, 1f);
        }

        public void BindReferences(Transform muzzle, ProceduralCharacterMotion motion, Transform poolRoot)
        {
            muzzlePoint = muzzle;
            characterMotion = motion;
            projectilePoolRoot = poolRoot;
        }

        public void BindWeaponVisuals(GameObject[] visuals)
        {
            if (visuals == null) return;
            weaponVisuals = visuals;
            RefreshWeaponVisuals();
        }

        public void BindWeaponGrips(Transform[] leftGrips, Transform[] rightGrips, Transform[] muzzleTips, Transform[] ejectionPorts = null)
        {
            if (leftGrips != null) weaponLeftGrips = leftGrips;
            if (rightGrips != null) weaponRightGrips = rightGrips;
            if (muzzleTips != null) weaponMuzzleTips = muzzleTips;
            if (ejectionPorts != null) weaponEjectionPorts = ejectionPorts;
            EnsureDefaultWeaponConfigs();
            for (var i = 0; i < SaveManager.WeaponCount; i++)
            {
                if (weaponConfigs[i] == null) continue;
                if (weaponLeftGrips != null && i < weaponLeftGrips.Length && weaponLeftGrips[i] != null) weaponConfigs[i].leftHandGrip = weaponLeftGrips[i];
                if (weaponRightGrips != null && i < weaponRightGrips.Length && weaponRightGrips[i] != null) weaponConfigs[i].rightHandGrip = weaponRightGrips[i];
                if (weaponMuzzleTips != null && i < weaponMuzzleTips.Length && weaponMuzzleTips[i] != null) weaponConfigs[i].muzzleTip = weaponMuzzleTips[i];
                if (weaponEjectionPorts != null && i < weaponEjectionPorts.Length && weaponEjectionPorts[i] != null) weaponConfigs[i].ejectionPort = weaponEjectionPorts[i];
            }
            RefreshWeaponVisuals();
        }

        public void GetActiveEjectionPort(out Vector3 worldPos, out Vector3 ejectRightDir)
        {
            var idx = Mathf.Clamp((int)CurrentWeapon, 0, SaveManager.WeaponCount - 1);
            var cfg = GetWeaponConfig(idx);
            var port = cfg?.ejectionPort;
            if (port == null && weaponEjectionPorts != null && idx < weaponEjectionPorts.Length)
            {
                port = weaponEjectionPorts[idx];
            }
            if (port == null)
            {
                var vis = cfg?.weaponVisual ?? (weaponVisuals != null && idx < weaponVisuals.Length ? weaponVisuals[idx] : null);
                if (vis != null) port = vis.transform.Find("EjectionPort");
            }

            if (port != null)
            {
                worldPos = port.position;
                ejectRightDir = port.right.sqrMagnitude > 0.001f ? port.right.normalized : transform.right;
                return;
            }

            var fwd = GetFlatBarrelForward();
            worldPos = GetMuzzlePosition(fwd) - fwd * 0.28f;
            ejectRightDir = transform.right;
        }

        private void Awake()
        {
            var sightGo = new GameObject("TacticalLaserSight");
            sightGo.transform.SetParent(transform, false);
            _tacticalSightLine = sightGo.AddComponent<LineRenderer>();
            _tacticalSightLine.positionCount = 2;
            _tacticalSightLine.startWidth = 0.018f;
            _tacticalSightLine.endWidth = 0.008f;
            _tacticalSightLine.useWorldSpace = true;
            _tacticalSightLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _tacticalSightLine.receiveShadows = false;
            var spriteShader = Shader.Find("Sprites/Default");
            if (spriteShader != null)
            {
                _sightLineMat = new Material(spriteShader) { name = "Mat_TacticalLaserSightRuntime" };
                _tacticalSightLine.sharedMaterial = _sightLineMat;
            }
            _tacticalSightLine.enabled = false;
            EnsureDefaultWeaponConfigs();
            CacheMagBaseTransforms();
            UpdateActiveWeaponMagVisual();
            _weaponFsm = new StateMachine<WeaponController>(this);
            _weaponFsm.ChangeState(_readyState);
        }

        private void OnDestroy()
        {
            if (_sightLineMat != null)
            {
                Destroy(_sightLineMat);
                _sightLineMat = null;
            }
            if (_attachGunmetalMat != null) { Destroy(_attachGunmetalMat); _attachGunmetalMat = null; }
            if (_attachTanMat != null) { Destroy(_attachTanMat); _attachTanMat = null; }
        }

        public void SetAimDownSights(bool aiming)
        {
            IsAimingDownSights = aiming;
            SyncWeaponStateMachine(0f);
        }

        public void SetAimInput(Vector3 flatAimDirection, Vector3? exactAimWorldPoint = null)
        {
            if (flatAimDirection.sqrMagnitude > 0.001f)
            {
                _lastAimDirection = new Vector3(flatAimDirection.x, 0f, flatAimDirection.z).normalized;
                transform.rotation = Quaternion.LookRotation(_lastAimDirection, Vector3.up);
                characterMotion?.AlignWeaponBarrelWithBodyYaw();
            }
            _lastExactAimWorldPoint = exactAimWorldPoint;
        }

        public WeaponDefinitionSO GetWeaponDefinition(int weaponIndex)
        {
            if (weaponDefinitions != null && weaponIndex >= 0 && weaponIndex < weaponDefinitions.Length)
            {
                return weaponDefinitions[weaponIndex];
            }
            return null;
        }

        public float GetEffectiveSpreadDeg(WeaponType type)
        {
            if (IsAimingDownSights)
            {
                return 0f;
            }

            var idx = Mathf.Clamp((int)type, 0, SaveManager.WeaponCount - 1);
            var baseSpread = (weaponConfigs != null && idx < weaponConfigs.Length && weaponConfigs[idx] != null && weaponConfigs[idx].baseSpreadDeg > 0.01f)
                ? weaponConfigs[idx].baseSpreadDeg
                : type switch
                {
                    WeaponType.Mk14Ebr => 0.20f,
                    WeaponType.CarlGustaf => 0.60f,
                    WeaponType.M32Mgl => 0.80f,
                    WeaponType.M4A1 => 1.35f,
                    WeaponType.M870 => 1.75f,
                    WeaponType.KrissVector => 2.10f,
                    WeaponType.M249Saw => 2.40f,
                    _ => 1.35f
                };
            if (type == CurrentWeapon && HasAnyDecoratedStats)
            {
                baseSpread = GetActiveWeaponStats().BaseSpreadDeg;
            }
            return baseSpread + CurrentSpreadBloom;
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            if (_fireCooldown > 0f)
            {
                _fireCooldown = Mathf.Max(0f, _fireCooldown - dt);
            }

            if (dt > 0f && CurrentSpreadBloom > 0f)
            {
                CurrentSpreadBloom = Mathf.MoveTowards(CurrentSpreadBloom, 0f, dt * (IsAimingDownSights ? 14f : 9.5f));
            }

            UpdateTacticalSightLine();

            if (_reloadTimer > 0f)
            {
                _reloadTimer = Mathf.Max(0f, _reloadTimer - dt);
                var wIdx = Mathf.Clamp((int)CurrentWeapon, 0, SaveManager.WeaponCount - 1);
                var effectiveCap = GetEffectiveMagCapacity(wIdx);
                var style = GetWeaponReloadStyle(CurrentWeapon);
                if (style == ReloadStyle.ShellByShellShotgun)
                {
                    if (!_shotgunPumpPhase && _ammoInMag[wIdx] < effectiveCap)
                    {
                        _shotgunShellTimer -= dt;
                        while (_shotgunShellTimer <= 0f && _ammoInMag[wIdx] < effectiveCap)
                        {
                            _ammoInMag[wIdx] = Mathf.Min(effectiveCap, _ammoInMag[wIdx] + 1);
                            AudioManager.Instance?.PlayShotgunShellInsert();
                            if (_ammoInMag[wIdx] >= effectiveCap)
                            {
                                _shotgunPumpPhase = true;
                                _shotgunShellInterval = Mathf.Max(0.10f, _reloadTimer);
                                _shotgunShellTimer = _shotgunShellInterval;
                                AudioManager.Instance?.PlayReload();
                            }
                            else
                            {
                                _shotgunShellTimer += _shotgunShellInterval;
                            }
                        }
                    }
                    else if (_shotgunPumpPhase)
                    {
                        _shotgunShellTimer = Mathf.Max(0f, _reloadTimer);
                    }

                    if (_reloadTimer <= 0f && _ammoInMag[wIdx] < effectiveCap)
                    {
                        _ammoInMag[wIdx] = Mathf.Min(effectiveCap, _ammoInMag[wIdx] + 1);
                        AudioManager.Instance?.PlayShotgunShellInsert();
                    }
                }

                if (_reloadTimer <= 0f)
                {
                    if (IsInfiniteReserve)
                    {
                        _ammoInMag[wIdx] = effectiveCap;
                    }
                    else
                    {
                        var needed = Mathf.Max(0, effectiveCap - _ammoInMag[wIdx]);
                        var take = Mathf.Min(needed, _reserveAmmo[wIdx]);
                        _reserveAmmo[wIdx] -= take;
                        _ammoInMag[wIdx] += take;
                        if (_reserveAmmo[wIdx] <= MaxReserveCapacities[wIdx] * 0.25f)
                        {
                            ModernWarfareDirector.Instance?.NotifyPlayerLowAmmo();
                        }
                    }
                    _shotgunPumpPhase = false;
                    _shotgunShellTimer = 0f;
                    UIManager.Instance?.UpdateAmmoHud(_ammoInMag[wIdx], effectiveCap, false, 1f);
                }
                else
                {
                    UIManager.Instance?.UpdateAmmoHud(_ammoInMag[wIdx], effectiveCap, true, ReloadProgress);
                }
            }

            UpdateActiveWeaponMagVisual();
            SyncWeaponStateMachine(dt);

            if (QueuedFollowupShots <= 0 || !(dt > 0f)) return;
            _queuedFollowupTimer -= dt;
            while (QueuedFollowupShots > 0 && _queuedFollowupTimer <= 0f)
            {
                QueuedFollowupShots--;
                _queuedFollowupTimer += _queuedFollowupInterval;
                FireAn94FollowupRound();
            }
        }

        private void SyncWeaponStateMachine(float dt)
        {
            if (_weaponFsm == null) return;
            IState<WeaponController> target = IsReloading
                ? _reloadingState
                : (_fireCooldown > 0.01f || QueuedFollowupShots > 0
                    ? _firingState
                    : (IsAimingDownSights ? _adsState : _readyState));
            _weaponFsm.ChangeState(target);
            if (dt > 0f) _weaponFsm.Tick(dt);
        }

        public void EquipWeapon(WeaponType weapon)
        {
            CurrentWeapon = weapon;
            _fireCooldown = Mathf.Min(_fireCooldown, 0.05f);
            QueuedFollowupShots = 0;
            _burstTriggerLatched = false;
            _reloadTimer = 0f;
            _shotgunShellTimer = 0f;
            _shotgunPumpPhase = false;
            CurrentSpreadBloom = 0f;
            _an94HyperburstReady = true;
            _cachedStatsWeaponIdx = -1;
            _cachedDecoratedStats = null;
            RefreshWeaponVisuals();
            UpdateActiveWeaponMagVisual();
            UIManager.Instance?.UpdateAmmoHud(CurrentMagAmmo, CurrentMagCapacity, false, 1f);
            SyncWeaponStateMachine(0f);
        }

        public bool StartReload(bool quiet = false)
        {
            var wIdx = Mathf.Clamp((int)CurrentWeapon, 0, MagazineCapacities.Length - 1);
            var effectiveCap = GetEffectiveMagCapacity(wIdx);
            if (_reloadTimer > 0f || _ammoInMag[wIdx] >= effectiveCap)
            {
                return false;
            }
            if (!IsInfiniteReserve && _reserveAmmo[wIdx] <= 0)
            {
                FeelManager.Instance?.SpawnFloatingText(transform.position + Vector3.up * 1.4f, "OUT OF AMMO — FIND CRATE", Palette.EnemySecondary);
                ModernWarfareDirector.Instance?.NotifyPlayerLowAmmo();
                return false;
            }
            QueuedFollowupShots = 0;
            _burstTriggerLatched = false;
            var style = GetWeaponReloadStyle(CurrentWeapon);

            if (style == ReloadStyle.ShellByShellShotgun)
            {
                var cfg = (weaponConfigs != null && wIdx < weaponConfigs.Length) ? weaponConfigs[wIdx] : null;
                var baseShellInterval = cfg != null && cfg.shotgunShellInterval > 0.05f ? cfg.shotgunShellInterval : 0.28f;
                var basePumpTail = cfg != null && cfg.shotgunPumpFinishTime > 0.05f ? cfg.shotgunPumpFinishTime : 0.18f;
                var missing = Mathf.Max(1, effectiveCap - _ammoInMag[wIdx]);
                _shotgunShellInterval = Mathf.Max(0.14f, baseShellInterval * _reloadTimeMult);
                _reloadDuration = missing * _shotgunShellInterval + basePumpTail;
                _reloadTimer = _reloadDuration;
                _shotgunShellTimer = _shotgunShellInterval;
                _shotgunPumpPhase = false;
            }
            else
            {
                _shotgunPumpPhase = false;
                var cfg = (weaponConfigs != null && wIdx < weaponConfigs.Length) ? weaponConfigs[wIdx] : null;
                var baseDur = (cfg != null && cfg.reloadDuration > 0.1f) ? cfg.reloadDuration : ReloadDurations[wIdx];
                if (HasAnyDecoratedStats)
                {
                    baseDur = GetActiveWeaponStats().ReloadDuration;
                }
                _reloadDuration = Mathf.Max(0.35f, baseDur * _reloadTimeMult);
                _reloadTimer = _reloadDuration;
                if (!quiet)
                {
                    AudioManager.Instance?.PlayReload();
                }

                if (Application.isPlaying)
                {
                    var barrelDir = GetFlatBarrelForward();
                    var muzzlePos = GetMuzzlePosition(barrelDir);
                    var ejectPos = muzzlePos - barrelDir * 0.30f - Vector3.up * 0.10f;
                    var ejectVel = (-transform.right * 1.45f - barrelDir * 0.35f) + Vector3.up * 1.05f;

                    if (style == ReloadStyle.DetachableBoxMag || style == ReloadStyle.BeltFedBoxLmg)
                    {
                        var dropMesh = cfg?.droppedMagMesh != null
                            ? cfg.droppedMagMesh
                            : (weaponMagMeshes != null && wIdx < weaponMagMeshes.Length && weaponMagMeshes[wIdx] != null ? weaponMagMeshes[wIdx] : droppedMagMesh);
                        var dropMat = cfg?.droppedMagMaterial != null
                            ? cfg.droppedMagMaterial
                            : (weaponMagMaterials != null && wIdx < weaponMagMaterials.Length && weaponMagMaterials[wIdx] != null ? weaponMagMaterials[wIdx] : droppedMagMat);
                        DroppedMagazine.SpawnFromVisual(GetMagVisual(wIdx), dropMesh, dropMat, ejectPos, transform.rotation, ejectVel);
                    }
                    else if (style == ReloadStyle.SwingOutCylinder)
                    {
                        var drumPos = muzzlePos - barrelDir * 0.24f - transform.right * 0.08f - Vector3.up * 0.04f;
                        for (var s = 0; s < 4; s++)
                        {
                            DroppedMagazine.SpawnShellCasing(drumPos + barrelDir * (s * 0.02f), -transform.right);
                        }
                    }
                }
            }

            UpdateActiveWeaponMagVisual();
            UIManager.Instance?.UpdateAmmoHud(_ammoInMag[wIdx], effectiveCap, true, 0f);
            SyncWeaponStateMachine(0f);
            return true;
        }

        public void SetStatModifiers(
            float permDmgMult,
            float reloadTimeMult = 1f,
            float magCapacityMult = 1f,
            float blastScaleMult = 1f)
        {
            var prevMagMult = _magCapacityMult;
            _permanentDamageMult = Mathf.Max(0.5f, permDmgMult);
            _reloadTimeMult = Mathf.Clamp(reloadTimeMult, 0.35f, 1.5f);
            _magCapacityMult = Mathf.Clamp(magCapacityMult, 0.75f, 2.5f);
            _blastScaleMult = Mathf.Clamp(blastScaleMult, 0.75f, 2.2f);

            if (_magCapacityMult > prevMagMult + 0.01f)
            {
                for (var i = 0; i < _ammoInMag.Length; i++)
                {
                    _ammoInMag[i] = GetEffectiveMagCapacity(i);
                }
                UIManager.Instance?.UpdateAmmoHud(CurrentMagAmmo, CurrentMagCapacity, _reloadTimer > 0f, ReloadProgress);
            }
        }

        private WeaponSlotConfig GetWeaponConfig(int idx)
        {
            return weaponConfigs != null && idx >= 0 && idx < weaponConfigs.Length ? weaponConfigs[idx] : null;
        }

        private Transform GetActiveMuzzleTransform()
        {
            var idx = (int)CurrentWeapon;
            var cfg = GetWeaponConfig(idx);
            if (cfg != null && cfg.muzzleTip != null) return cfg.muzzleTip;
            if (weaponMuzzleTips != null && idx >= 0 && idx < weaponMuzzleTips.Length && weaponMuzzleTips[idx] != null)
            {
                return weaponMuzzleTips[idx];
            }
            return muzzlePoint;
        }

        private Vector3 GetMuzzlePosition(Vector3 fallbackDir)
        {
            var active = GetActiveMuzzleTransform();
            return active != null ? active.position : transform.position + Vector3.up * 1.18f + fallbackDir * 0.85f;
        }

        private void SyncMuzzlePointToActiveTip()
        {
            var idx = (int)CurrentWeapon;
            var cfg = GetWeaponConfig(idx);
            var muzzleTip = cfg?.muzzleTip != null
                ? cfg.muzzleTip
                : ((weaponMuzzleTips != null && idx >= 0 && idx < weaponMuzzleTips.Length) ? weaponMuzzleTips[idx] : null);
            if (muzzlePoint != null && muzzleTip != null)
            {
                muzzlePoint.SetPositionAndRotation(muzzleTip.position, muzzleTip.rotation);
            }
        }

        private void RefreshWeaponVisuals()
        {
            var idx = (int)CurrentWeapon;
            for (var i = 0; i < SaveManager.WeaponCount; i++)
            {
                var vis = GetWeaponConfig(i)?.weaponVisual
                    ?? ((weaponVisuals != null && i < weaponVisuals.Length) ? weaponVisuals[i] : null);
                if (vis != null)
                {
                    vis.SetActive(i == idx);
                }
            }

            var activeCfg = GetWeaponConfig(idx);
            var leftGrip = activeCfg?.leftHandGrip
                ?? ((weaponLeftGrips != null && idx >= 0 && idx < weaponLeftGrips.Length) ? weaponLeftGrips[idx] : null);
            var rightGrip = activeCfg?.rightHandGrip
                ?? ((weaponRightGrips != null && idx >= 0 && idx < weaponRightGrips.Length) ? weaponRightGrips[idx] : null);
            characterMotion?.SetWeaponGripTargets(leftGrip, rightGrip);

            SyncMuzzlePointToActiveTip();
            UpdateActiveWeaponMagVisual();
            RefreshGunsmithAttachmentVisuals();
        }

        private void RefreshGunsmithAttachmentVisuals()
        {
            if (!Application.isPlaying) return;
            if (_gunsmithAttachmentsRoot == null)
            {
                var rootGo = new GameObject("GunsmithAttachmentsRoot");
                rootGo.transform.SetParent(transform, false);
                _gunsmithAttachmentsRoot = rootGo.transform;
            }
            for (var i = _gunsmithAttachmentsRoot.childCount - 1; i >= 0; i--)
            {
                Destroy(_gunsmithAttachmentsRoot.GetChild(i).gameObject);
            }

            if (_attachGunmetalMat == null)
            {
                _attachGunmetalMat = Palette.CreateLitMaterial("Mat_GunsmithGunmetal", Palette.Gunmetal, 0.35f, 0.45f);
            }
            if (_attachTanMat == null)
            {
                _attachTanMat = Palette.CreateLitMaterial("Mat_GunsmithTan", Palette.CoyoteTan, 0.15f, 0.32f);
            }

            var wIdx = Mathf.Clamp((int)CurrentWeapon, 0, SaveManager.WeaponCount - 1);
            var cfg = GetWeaponConfig(wIdx);
            var vis = cfg?.weaponVisual ?? (weaponVisuals != null && wIdx < weaponVisuals.Length ? weaponVisuals[wIdx] : null);
            if (vis == null) return;

            var magTf = GetMagVisual(wIdx);
            if (magTf != null && _hasCachedMagPoses)
            {
                var baseScale = _baseMagLocalScale[wIdx];
                if (baseScale.sqrMagnitude > 0.0001f)
                {
                    magTf.localScale = (!ShootingRangeController.IsShootingRangeActive && _gunsmithMagazine == 1)
                        ? new Vector3(baseScale.x, baseScale.y * 1.38f, baseScale.z)
                        : baseScale;
                }
            }

            if (ShootingRangeController.IsShootingRangeActive) return;

            var muzzleTf = GetActiveMuzzleTransform();
            var isLauncher = CurrentWeapon == WeaponType.CarlGustaf || CurrentWeapon == WeaponType.M32Mgl;
            if (!isLauncher && muzzleTf != null)
            {
                if (_gunsmithMuzzle == 1)
                {
                    SpawnAttachmentPart("Gunsmith_SuppressorCollar", PrimitiveType.Cylinder, muzzleTf, new Vector3(0f, 0f, 0.018f), new Vector3(90f, 0f, 0f), new Vector3(0.050f, 0.022f, 0.050f), _attachTanMat);
                    SpawnAttachmentPart("Gunsmith_SuppressorTube", PrimitiveType.Cylinder, muzzleTf, new Vector3(0f, 0f, 0.098f), new Vector3(90f, 0f, 0f), new Vector3(0.044f, 0.080f, 0.044f), _attachGunmetalMat);
                    SpawnAttachmentPart("Gunsmith_SuppressorCap", PrimitiveType.Cylinder, muzzleTf, new Vector3(0f, 0f, 0.175f), new Vector3(90f, 0f, 0f), new Vector3(0.038f, 0.010f, 0.038f), _attachTanMat);
                }
                else if (_gunsmithMuzzle == 2)
                {
                    SpawnAttachmentPart("Gunsmith_Compensator", PrimitiveType.Cube, muzzleTf, new Vector3(0f, 0f, 0.042f), Vector3.zero, new Vector3(0.048f, 0.046f, 0.075f), _attachGunmetalMat);
                }
            }

            var leftGrip = cfg?.leftHandGrip ?? (weaponLeftGrips != null && wIdx < weaponLeftGrips.Length ? weaponLeftGrips[wIdx] : null);
            var rightGrip = cfg?.rightHandGrip ?? (weaponRightGrips != null && wIdx < weaponRightGrips.Length ? weaponRightGrips[wIdx] : null);

            if (_gunsmithOptic == 1 && rightGrip != null)
            {
                SpawnAttachmentPart("Gunsmith_AcogMount", PrimitiveType.Cube, vis.transform, new Vector3(0f, 0.068f, 0.03f), Vector3.zero, new Vector3(0.036f, 0.024f, 0.095f), _attachGunmetalMat);
                SpawnAttachmentPart("Gunsmith_AcogScope", PrimitiveType.Cylinder, vis.transform, new Vector3(0f, 0.092f, 0.03f), new Vector3(90f, 0f, 0f), new Vector3(0.040f, 0.085f, 0.040f), _attachGunmetalMat);
                SpawnAttachmentPart("Gunsmith_AcogBell", PrimitiveType.Cylinder, vis.transform, new Vector3(0f, 0.092f, 0.105f), new Vector3(90f, 0f, 0f), new Vector3(0.048f, 0.024f, 0.048f), _attachTanMat);
            }
            else if (_gunsmithOptic == 2 && leftGrip != null)
            {
                SpawnAttachmentPart("Gunsmith_Peq15Box", PrimitiveType.Cube, vis.transform, new Vector3(0.024f, 0.068f, 0.17f), Vector3.zero, new Vector3(0.044f, 0.030f, 0.078f), _attachTanMat);
                SpawnAttachmentPart("Gunsmith_Peq15Lens", PrimitiveType.Cylinder, vis.transform, new Vector3(0.024f, 0.068f, 0.212f), new Vector3(90f, 0f, 0f), new Vector3(0.018f, 0.008f, 0.018f), _attachGunmetalMat);
            }

            if (_gunsmithUnderbarrel == 1 && leftGrip != null)
            {
                SpawnAttachmentPart("Gunsmith_GripClamp", PrimitiveType.Cube, vis.transform, new Vector3(0f, -0.020f, 0.16f), Vector3.zero, new Vector3(0.038f, 0.018f, 0.056f), _attachGunmetalMat);
                SpawnAttachmentPart("Gunsmith_AngledGrip", PrimitiveType.Cube, vis.transform, new Vector3(0f, -0.046f, 0.16f), new Vector3(22f, 0f, 0f), new Vector3(0.034f, 0.062f, 0.040f), _attachTanMat);
            }
        }

        private void SpawnAttachmentPart(string partName, PrimitiveType primitive, Transform parent, Vector3 localPos, Vector3 localEuler, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(primitive);
            go.name = partName;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
        }

        private void UpdateActiveWeaponMagVisual()
        {
            CacheMagBaseTransforms();
            var idx = Mathf.Clamp((int)CurrentWeapon, 0, SaveManager.WeaponCount - 1);
            var magTf = GetMagVisual(idx);
            if (magTf == null) return;
            var style = GetWeaponReloadStyle(CurrentWeapon);
            switch (style)
            {
                case ReloadStyle.DetachableBoxMag:
                case ReloadStyle.BeltFedBoxLmg:
                {
                    var showAttached = !IsReloading || ReloadProgress >= 0.68f;
                    if (magTf.gameObject.activeSelf != showAttached)
                    {
                        magTf.gameObject.SetActive(showAttached);
                    }
                    break;
                }
                case ReloadStyle.FrontLoadedRocket:
                {
                    var showWarhead = (!IsReloading && _ammoInMag[idx] > 0 && _fireCooldown <= 0.40f)
                                      || (IsReloading && ReloadProgress >= 0.66f);
                    if (magTf.gameObject.activeSelf != showWarhead)
                    {
                        magTf.gameObject.SetActive(showWarhead);
                    }
                    break;
                }
                case ReloadStyle.SwingOutCylinder:
                {
                    if (!magTf.gameObject.activeSelf) magTf.gameObject.SetActive(true);
                    if (IsReloading && ReloadProgress >= 0.10f && ReloadProgress < 0.74f)
                    {
                        var openIn = Mathf.Clamp01((ReloadProgress - 0.10f) / 0.14f);
                        var closeOut = Mathf.Clamp01((0.74f - ReloadProgress) / 0.12f);
                        var swing = Mathf.Min(openIn, closeOut);
                        magTf.localPosition = _baseMagLocalPos[idx] + new Vector3(-0.072f, -0.016f, 0f) * swing;
                        magTf.localRotation = Quaternion.Slerp(
                            _baseMagLocalRot[idx],
                            _baseMagLocalRot[idx] * Quaternion.Euler(0f, 0f, -38f),
                            swing);
                    }
                    else
                    {
                        magTf.localPosition = _baseMagLocalPos[idx];
                        magTf.localRotation = _baseMagLocalRot[idx];
                    }
                    break;
                }
            }
        }

        private Vector3 GetFlatBarrelForward()
        {
            var active = GetActiveMuzzleTransform();
            if (active != null)
            {
                var fwd = new Vector3(active.forward.x, 0f, active.forward.z);
                if (fwd.sqrMagnitude > 0.0001f)
                {
                    return fwd.normalized;
                }
            }

            var bodyFwd = new Vector3(transform.forward.x, 0f, transform.forward.z);
            return bodyFwd.sqrMagnitude > 0.0001f ? bodyFwd.normalized : Vector3.forward;
        }

        /// <summary>Keeps muzzlePoint synced with the active firearm barrel tip and updates the ADS laser sight line.</summary>
        public void SyncActiveMuzzle()
        {
            SyncMuzzlePointToActiveTip();
            UpdateTacticalSightLine();
        }

        private Vector3 ResolveMuzzleFireDirection(Vector3 spawnPos, Vector3 flatAimDirection, Vector3? exactAimWorldPoint)
        {
            var barrelFwd = GetFlatBarrelForward();
            if (barrelFwd.sqrMagnitude > 0.0001f)
            {
                return barrelFwd;
            }

            if (flatAimDirection.sqrMagnitude > 0.001f)
            {
                return new Vector3(flatAimDirection.x, 0f, flatAimDirection.z).normalized;
            }

            var bodyFwd = new Vector3(transform.forward.x, 0f, transform.forward.z);
            return bodyFwd.sqrMagnitude > 0.001f ? bodyFwd.normalized : Vector3.forward;
        }

        private void UpdateTacticalSightLine()
        {
            if (_tacticalSightLine == null) return;
            var playing = GameManager.Instance == null || GameManager.Instance.CurrentState == GameState.Playing;
            var peqActive = HasGunsmithMods && _gunsmithOptic == 2 && PlayerController.Instance != null && (PlayerController.Instance.IsNvgActive || IsAimingDownSights);
            if ((!IsAimingDownSights && !peqActive) || IsReloading || !playing)
            {
                _tacticalSightLine.enabled = false;
                return;
            }

            SyncMuzzlePointToActiveTip();
            var origin = GetMuzzlePosition(_lastAimDirection);
            var aimFwd = ResolveMuzzleFireDirection(origin, _lastAimDirection, _lastExactAimWorldPoint);
            var range = peqActive ? 18f : (CurrentWeapon == WeaponType.Mk14Ebr ? 24f : 12.5f);
            var endPoint = origin + aimFwd * range;

            var hitCount = Physics.RaycastNonAlloc(origin, aimFwd, SightRayBuffer, range, Projectile.GetCombatHitLayerMask(), QueryTriggerInteraction.Ignore);
            var bestDist = range;
            for (var i = 0; i < hitCount; i++)
            {
                var h = SightRayBuffer[i];
                if (h.collider == null || h.collider.CompareTag("Player")) continue;
                if (Combat.Projectile.ResolveColliderTarget(h.collider).Kind == Combat.Projectile.TargetKind.SquadAlly) continue;
                if (h.distance < bestDist)
                {
                    bestDist = h.distance;
                    endPoint = h.point;
                }
            }

            Color col;
            if (peqActive)
            {
                var nvgOn = PlayerController.Instance != null && PlayerController.Instance.IsNvgActive;
                col = new Color(Palette.NvgPhosphor.r, Palette.NvgPhosphor.g, Palette.NvgPhosphor.b, nvgOn ? 0.78f : 0.48f);
            }
            else
            {
                col = CurrentWeapon == WeaponType.Mk14Ebr
                    ? new Color(Palette.RailgunCyan.r, Palette.RailgunCyan.g, Palette.RailgunCyan.b, 0.72f)
                    : new Color(1f, 0.28f, 0.22f, 0.42f);
            }
            _tacticalSightLine.startColor = col;
            _tacticalSightLine.endColor = new Color(col.r, col.g, col.b, 0.12f);
            _tacticalSightLine.SetPosition(0, origin);
            _tacticalSightLine.SetPosition(1, endPoint);
            _tacticalSightLine.enabled = true;
        }

        private Vector3 ApplySpreadToDirection(Vector3 dir, WeaponType type)
        {
            if (IsAimingDownSights || CurrentSpreadBloom <= 0.01f)
            {
                characterMotion?.SetWeaponSpreadYaw(0f);
                return dir;
            }

            var spreadDeg = GetEffectiveSpreadDeg(type);
            if (spreadDeg <= 0.01f)
            {
                characterMotion?.SetWeaponSpreadYaw(0f);
                return dir;
            }

            var spreadYaw = UnityEngine.Random.Range(-spreadDeg * 0.5f, spreadDeg * 0.5f);
            characterMotion?.SetWeaponSpreadYaw(spreadYaw);
            SyncMuzzlePointToActiveTip();
            return Quaternion.Euler(0f, spreadYaw, 0f) * dir;
        }

        public bool TryFire(bool triggerHeld, Vector3 flatAimDirection, Vector3? exactAimWorldPoint = null)
        {
            SetAimInput(flatAimDirection, exactAimWorldPoint);

            if (!triggerHeld)
            {
                return false;
            }

            var wIdx = Mathf.Clamp((int)CurrentWeapon, 0, SaveManager.WeaponCount - 1);
            if (_reloadTimer > 0f)
            {
                if (GetWeaponReloadStyle(CurrentWeapon) == ReloadStyle.ShellByShellShotgun && _ammoInMag[wIdx] > 0)
                {
                    _reloadTimer = 0f;
                    _shotgunShellTimer = 0f;
                    _shotgunPumpPhase = false;
                    UIManager.Instance?.UpdateAmmoHud(_ammoInMag[wIdx], GetEffectiveMagCapacity(wIdx), false, 1f);
                }
                else
                {
                    return false;
                }
            }

            if (_ammoInMag[wIdx] <= 0)
            {
                StartReload();
                return false;
            }

            if (_fireCooldown > 0f)
            {
                return false;
            }

            _ammoInMag[wIdx] = Mathf.Max(0, _ammoInMag[wIdx] - 1);
            UIManager.Instance?.UpdateAmmoHud(_ammoInMag[wIdx], GetEffectiveMagCapacity(wIdx), false, 1f);

            SyncMuzzlePointToActiveTip();
            var spawnPos = GetMuzzlePosition(_lastAimDirection);
            var dir = ResolveMuzzleFireDirection(spawnPos, _lastAimDirection, exactAimWorldPoint);

            var dmgScale = _permanentDamageMult;
            var activeCfg = GetWeaponConfig(wIdx);
            var decoratedStats = HasAnyDecoratedStats ? GetActiveWeaponStats() : null;
            var suppressed = IsCurrentWeaponSuppressed;
            var apPierceBonus = IsUsingArmorPiercingAmmo ? 1 : 0;
            var subsonic = IsUsingSubsonicAmmo;
            var noiseRadius = suppressed ? (subsonic ? 0f : 7.5f) : 22f;
            if (noiseRadius > 0.1f)
            {
                Enemies.EnemySpawner.Instance?.NotifyPlayerGunshotNoise(spawnPos, noiseRadius);
            }
            float CfgInterval(float fallback) => decoratedStats != null ? decoratedStats.FireInterval : (activeCfg != null && activeCfg.fireInterval > 0.01f ? activeCfg.fireInterval : fallback);
            float CfgDmg(float fallback) => decoratedStats != null ? decoratedStats.Damage : (activeCfg != null && activeCfg.damage > 0.1f ? activeCfg.damage : fallback);
            float CfgSpd(float fallback) => decoratedStats != null ? decoratedStats.ProjectileSpeed : (activeCfg != null && activeCfg.projectileSpeed > 1f ? activeCfg.projectileSpeed : fallback);
            int CfgPellets(int fallback) => activeCfg != null && activeCfg.projectilesPerShot > 0 ? activeCfg.projectilesPerShot : fallback;

            switch (CurrentWeapon)
            {
                case WeaponType.M870:
                {
                    _fireCooldown = CfgInterval(0.48f);
                    var pellets = CfgPellets(8);
                    var totalArc = IsAimingDownSights ? 3.2f : 7.2f;
                    var pelletDmg = CfgDmg(21f) * dmgScale;
                    var spd = CfgSpd(35f);
                    for (var i = 0; i < pellets; i++)
                    {
                        var yaw = 0f;
                        if (i < pellets - 1 && pellets > 1)
                        {
                            var pairIdx = i / 2 + 1;
                            var sign = (i & 1) == 0 ? -1f : 1f;
                            yaw = sign * ((float)pairIdx / (pellets * 0.5f)) * (totalArc * 0.5f);
                        }
                        var rot = Quaternion.LookRotation(Quaternion.Euler(0f, yaw, 0f) * dir, Vector3.up);
                        SpawnBolt(spawnPos, rot, spd, pelletDmg, 0.54f, 0, 0f, Palette.Accent, new Vector3(0.024f, 0.28f, 0.024f), false);
                    }
                    CurrentSpreadBloom = Mathf.Min(6.5f, CurrentSpreadBloom + 0.9f);
                    GetActiveEjectionPort(out var portPos, out var ejectRight);
                    DroppedMagazine.SpawnShellCasing(portPos, ejectRight, isShotgunShell: true, shotgunShellMesh, shotgunShellMaterial);
                    VFXManager.Instance?.Play(VfxKind.MuzzleFlash, spawnPos, Palette.Accent);
                    FeelManager.Instance?.TriggerCameraShake(0.16f);
                    characterMotion?.TriggerSquash(new Vector3(1.03f, 0.98f, 0.97f), 0.09f);
                    characterMotion?.TriggerWeaponRecoil(new Vector3(0f, 0.014f, -0.092f), 11.5f);
                    AudioManager.Instance?.PlayWeaponFire(WeaponType.M870, 0.98f, 0.68f);
                    break;
                }
                case WeaponType.Mk14Ebr:
                {
                    _fireCooldown = CfgInterval(0.44f);
                    var slugDmg = CfgDmg(102f) * dmgScale;
                    var shotDir = ApplySpreadToDirection(dir, WeaponType.Mk14Ebr);
                    SpawnBolt(spawnPos, Quaternion.LookRotation(shotDir, Vector3.up), CfgSpd(64f), slugDmg, 1.20f, 3, 0f, Palette.RailgunCyan, new Vector3(0.036f, 0.88f, 0.036f), IsAimingDownSights);
                    CurrentSpreadBloom = Mathf.Min(6.5f, CurrentSpreadBloom + 0.55f);
                    GetActiveEjectionPort(out var portPos, out var ejectRight);
                    DroppedMagazine.SpawnShellCasing(portPos, ejectRight);
                    VFXManager.Instance?.Play(VfxKind.MuzzleFlash, spawnPos, Palette.RailgunCyan);
                    FeelManager.Instance?.TriggerCameraShake(0.20f);
                    characterMotion?.TriggerSquash(new Vector3(1.03f, 0.98f, 0.97f), 0.09f);
                    characterMotion?.TriggerWeaponRecoil(new Vector3(0f, 0.012f, -0.088f), 10.5f);
                    AudioManager.Instance?.PlayWeaponFire(WeaponType.Mk14Ebr, 1.0f, 0.65f);
                    break;
                }
                case WeaponType.CarlGustaf:
                {
                    _fireCooldown = CfgInterval(0.68f);
                    var rocketDmg = CfgDmg(155f) * dmgScale;
                    var shotDir = ApplySpreadToDirection(dir, WeaponType.CarlGustaf);
                    var rot = Quaternion.LookRotation(shotDir, Vector3.up);
                    // PG-7VL 2-stage rocket: launches at 19 m/s with rear venturi backblast, accelerating in flight up to 46 m/s
                    SpawnBolt(spawnPos, rot, CfgSpd(19f), rocketDmg, 1.7f, 0, 3.50f * _blastScaleMult, Palette.RocketOrange, new Vector3(0.095f, 0.34f, 0.095f), false, 0f, true, acceleration: 34f, maxSpeed: 46f);
                    CurrentSpreadBloom = Mathf.Min(6.5f, CurrentSpreadBloom + 0.65f);
                    VFXManager.Instance?.Play(VfxKind.MuzzleFlash, spawnPos, Palette.RocketOrange);
                    VFXManager.Instance?.Play(VfxKind.RocketSmoke, spawnPos - shotDir * 0.90f, new Color(0.75f, 0.75f, 0.78f, 0.85f));
                    FeelManager.Instance?.TriggerCameraShake(0.22f);
                    characterMotion?.TriggerSquash(new Vector3(1.03f, 0.98f, 0.97f), 0.10f);
                    characterMotion?.TriggerWeaponRecoil(new Vector3(0f, 0.015f, -0.105f), 12f);
                    AudioManager.Instance?.PlayWeaponFire(WeaponType.CarlGustaf, 0.88f, 0.70f);
                    break;
                }
                case WeaponType.KrissVector:
                {
                    _fireCooldown = CfgInterval(0.050f);
                    var smgDmg = CfgDmg(18f) * dmgScale;
                    var shotDir = ApplySpreadToDirection(dir, WeaponType.KrissVector);
                    var rot = Quaternion.LookRotation(shotDir, Vector3.up);
                    SpawnBolt(spawnPos, rot, CfgSpd(36f), smgDmg, 0.78f, 0, 0f, Palette.Accent, new Vector3(0.024f, 0.34f, 0.024f), false);
                    CurrentSpreadBloom = Mathf.Min(6.5f, CurrentSpreadBloom + 0.52f);
                    GetActiveEjectionPort(out var portPos, out var ejectRight);
                    DroppedMagazine.SpawnShellCasing(portPos, ejectRight);
                    VFXManager.Instance?.Play(VfxKind.MuzzleFlash, spawnPos, Palette.Accent);
                    FeelManager.Instance?.TriggerCameraShake(0.025f);
                    characterMotion?.TriggerSquash(new Vector3(1.015f, 0.99f, 0.985f), 0.05f);
                    // KRISS Super V counter-mass drives bolt downward into grip -> minimal muzzle climb
                    characterMotion?.TriggerWeaponRecoil(new Vector3(0f, -0.005f, -0.036f), 0.75f);
                    AudioManager.Instance?.PlayWeaponFire(WeaponType.KrissVector, 1.02f, 0.46f);
                    break;
                }
                case WeaponType.M249Saw:
                {
                    _fireCooldown = CfgInterval(0.082f);
                    _m249BeltCounter++;
                    var isTracer = (_m249BeltCounter % 5) == 0;
                    var sawDmg = CfgDmg(27f) * dmgScale * (isTracer ? 1.40f : 1.0f);
                    var shotDir = ApplySpreadToDirection(dir, WeaponType.M249Saw);
                    var rot = Quaternion.LookRotation(shotDir, Vector3.up);
                    var tint = isTracer ? Palette.RocketOrange : Palette.Accent;
                    var visScale = isTracer ? new Vector3(0.042f, 0.62f, 0.042f) : new Vector3(0.032f, 0.46f, 0.032f);
                    SpawnBolt(spawnPos, rot, CfgSpd(42f), sawDmg, 1.45f, 1, 0f, tint, visScale, isTracer);
                    // Open-belt sustained bipod LMG stabilization: reverse bloom tightens as you walk fire on target
                    CurrentSpreadBloom = Mathf.Max(0.15f, CurrentSpreadBloom - 0.38f);
                    GetActiveEjectionPort(out var portPos, out var ejectRight);
                    DroppedMagazine.SpawnShellCasing(portPos, ejectRight);
                    VFXManager.Instance?.Play(VfxKind.MuzzleFlash, spawnPos, tint);
                    FeelManager.Instance?.TriggerCameraShake(0.065f);
                    characterMotion?.TriggerSquash(new Vector3(1.022f, 0.985f, 0.982f), 0.06f);
                    characterMotion?.TriggerWeaponRecoil(new Vector3(0f, 0.007f, -0.060f), 6.2f);
                    AudioManager.Instance?.PlayWeaponFire(WeaponType.M249Saw, isTracer ? 1.04f : 0.96f, 0.58f);
                    break;
                }
                case WeaponType.M32Mgl:
                {
                    _fireCooldown = CfgInterval(0.46f);
                    var shellDmg = CfgDmg(108f) * dmgScale;
                    var shotDir = ApplySpreadToDirection(dir, WeaponType.M32Mgl);
                    var rot = Quaternion.LookRotation(shotDir, Vector3.up);
                    SpawnBolt(spawnPos, rot, CfgSpd(23f), shellDmg, 1.15f, 0, 3.65f * _blastScaleMult, Palette.C4Amber, new Vector3(0.09f, 0.24f, 0.09f), false, 8.5f, true);
                    CurrentSpreadBloom = Mathf.Min(6.5f, CurrentSpreadBloom + 0.75f);
                    VFXManager.Instance?.Play(VfxKind.MuzzleFlash, spawnPos, Palette.C4Amber);
                    FeelManager.Instance?.TriggerCameraShake(0.18f);
                    characterMotion?.TriggerSquash(new Vector3(1.03f, 0.98f, 0.97f), 0.09f);
                    characterMotion?.TriggerWeaponRecoil(new Vector3(0f, 0.014f, -0.096f), 11.0f);
                    AudioManager.Instance?.PlayWeaponFire(WeaponType.M32Mgl, 1.06f, 0.66f);
                    break;
                }
                case WeaponType.M4A1:
                default: // [1] M4A1 SOPMOD (~750 RPM)
                {
                    _fireCooldown = CfgInterval(baseFireInterval);
                    var boltDmg = CfgDmg(baseDamage) * dmgScale;
                    var shotDir = ApplySpreadToDirection(dir, WeaponType.M4A1);
                    SpawnBolt(spawnPos, Quaternion.LookRotation(shotDir, Vector3.up), CfgSpd(projectileSpeed), boltDmg, 1.45f, 0, 0f, Palette.Accent, new Vector3(0.028f, 0.48f, 0.028f), false);
                    CurrentSpreadBloom = Mathf.Min(6.5f, CurrentSpreadBloom + 0.70f);
                    GetActiveEjectionPort(out var portPos, out var ejectRight);
                    DroppedMagazine.SpawnShellCasing(portPos, ejectRight);
                    VFXManager.Instance?.Play(VfxKind.MuzzleFlash, spawnPos, Palette.Accent);
                    FeelManager.Instance?.TriggerCameraShake(0.07f);
                    characterMotion?.TriggerSquash(new Vector3(1.025f, 0.985f, 0.98f), 0.07f);
                    characterMotion?.TriggerWeaponRecoil(new Vector3(0f, 0.006f, -0.058f), 6.2f);
                    AudioManager.Instance?.PlayWeaponFire(WeaponType.M4A1, 1.0f, 0.56f, suppressed);
                    break;
                }
            }

            if (_ammoInMag[wIdx] <= 0 && QueuedFollowupShots == 0)
            {
                StartReload(quiet: false);
            }
            else
            {
                UpdateActiveWeaponMagVisual();
            }

            SyncWeaponStateMachine(0f);
            return true;
        }

        private void FireAn94FollowupRound()
        {
            var wIdx = Mathf.Clamp((int)_queuedFollowupWeapon, 0, MagazineCapacities.Length - 1);
            if (_ammoInMag[wIdx] <= 0)
            {
                QueuedFollowupShots = 0;
                StartReload(quiet: false);
                return;
            }
            _ammoInMag[wIdx]--;
            UIManager.Instance?.UpdateAmmoHud(_ammoInMag[wIdx], GetEffectiveMagCapacity(wIdx), _reloadTimer > 0f, ReloadProgress);

            SyncMuzzlePointToActiveTip();
            if (_queuedFollowupWeapon == WeaponType.M4A1)
            {
                var roundDir = GetFlatBarrelForward();
                var spawnPos = GetMuzzlePosition(roundDir);
                var isFinalBurstRound = QueuedFollowupShots == 0;
                var roundDmg = isFinalBurstRound ? _queuedFollowupDamage * 1.25f : _queuedFollowupDamage;
                var roundPierce = isFinalBurstRound ? 1 : 0;
                var boltTint = isFinalBurstRound ? Palette.RailgunCyan : Palette.Accent;
                SpawnBolt(spawnPos, Quaternion.LookRotation(roundDir, Vector3.up), 52f, roundDmg, 1.50f, roundPierce, 0f, boltTint, new Vector3(0.028f, 0.54f, 0.028f), isFinalBurstRound);
                GetActiveEjectionPort(out var burstPort, out var burstRight);
                DroppedMagazine.SpawnShellCasing(burstPort, burstRight);
                VFXManager.Instance?.Play(VfxKind.MuzzleFlash, spawnPos, boltTint);
                FeelManager.Instance?.TriggerCameraShake(isFinalBurstRound ? 0.08f : 0.05f);
                characterMotion?.TriggerWeaponRecoil(new Vector3(0f, 0.004f, -0.048f), isFinalBurstRound ? 5.5f : 3.5f);
                AudioManager.Instance?.PlayWeaponFire(WeaponType.M4A1, isFinalBurstRound ? 1.14f : 1.09f, 0.54f);
            }
            else
            {
                // AN-94 2-round hyperburst: lock barrel & Round 2 onto Round 1's exact trajectory (0° deviation from barrel & Round 1)
                var lockedDir = _queuedFollowupDirection.sqrMagnitude > 0.001f ? _queuedFollowupDirection : GetFlatBarrelForward();
                transform.rotation = Quaternion.LookRotation(lockedDir, Vector3.up);
                characterMotion?.AlignWeaponBarrelWithBodyYaw();
                SyncMuzzlePointToActiveTip();
                var spawnPos = GetMuzzlePosition(lockedDir);
                SpawnBolt(spawnPos, Quaternion.LookRotation(lockedDir, Vector3.up), 46f, _queuedFollowupDamage, 1.35f, 0, 0f, Palette.RailgunCyan, new Vector3(0.028f, 0.52f, 0.028f), false);
                CurrentSpreadBloom = Mathf.Min(6.5f, CurrentSpreadBloom + 0.45f);
                GetActiveEjectionPort(out var followupPort, out var followupRight);
                DroppedMagazine.SpawnShellCasing(followupPort, followupRight);
                VFXManager.Instance?.Play(VfxKind.MuzzleFlash, spawnPos, Palette.RailgunCyan);
                FeelManager.Instance?.TriggerCameraShake(0.07f);
                characterMotion?.TriggerWeaponRecoil(new Vector3(0f, 0.008f, -0.068f), 7.2f);
                AudioManager.Instance?.PlayWeaponFire(WeaponType.M4A1, 1.16f, 0.55f);
            }

            if (_ammoInMag[wIdx] <= 0 && QueuedFollowupShots == 0)
            {
                StartReload(quiet: false);
            }
        }

        private void SpawnBolt(
            Vector3 pos,
            Quaternion rot,
            float spd,
            float dmg,
            float lifetime,
            int pierce,
            float aoe,
            Color tint,
            Vector3 scale,
            bool crit,
            float gravityArc = 0f,
            bool hasSmokeTrail = false,
            float acceleration = 0f,
            float maxSpeed = 0f,
            int ricochetCount = 0,
            float proximityAirburstRadius = 0f)
        {
            TotalShotsFired++;
            LastFiredOrigin = pos;
            var fwd = rot * Vector3.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude > 0.0001f) LastFiredDirection = fwd.normalized;
            ModernWarfareDirector.Instance?.NotifyPlayerFired(pos);
            if (IsCurrentWeaponSuppressed && IsUsingSubsonicAmmo)
            {
                tint = Color.Lerp(tint, Palette.Gunmetal, 0.55f);
            }
            if (IsUsingArmorPiercingAmmo)
            {
                pierce += 1;
            }
            Projectile.Spawn(pos, rot, spd, dmg, lifetime, pierce, aoe, false, tint, scale, crit, gravityArc, hasSmokeTrail, acceleration, maxSpeed, ricochetCount, proximityAirburstRadius);
        }

        public void SpawnEnemyProjectile(Vector3 pos, Vector3 flatDir, float spd, float dmg, Color tintColor, Vector3? visualScale = null, float lifetime = 2.8f)
        {
            var d = new Vector3(flatDir.x, 0f, flatDir.z);
            if (d.sqrMagnitude < 0.001f) d = Vector3.forward;
            var scale = visualScale ?? new Vector3(0.032f, 0.34f, 0.032f);
            Projectile.Spawn(pos, Quaternion.LookRotation(d.normalized, Vector3.up), spd, dmg, lifetime, 0, 0f, true, tintColor, scale);
        }

        public void ReturnAllActive()
        {
            _fireCooldown = 0f;
            QueuedFollowupShots = 0;
            _reloadTimer = 0f;
            _shotgunShellTimer = 0f;
            _shotgunPumpPhase = false;
            CurrentSpreadBloom = 0f;
            IsAimingDownSights = false;
            if (_tacticalSightLine != null) _tacticalSightLine.enabled = false;
            _an94HyperburstReady = true;
            _burstTriggerLatched = false;
            _reloadTimeMult = 1f;
            _magCapacityMult = 1f;
            _blastScaleMult = 1f;
            for (var i = 0; i < MagazineCapacities.Length; i++)
            {
                _ammoInMag[i] = GetEffectiveMagCapacity(i);
            }
            RefillAllReserves();
            UpdateActiveWeaponMagVisual();
            DroppedMagazine.ReturnAllActive();
            Projectile.ClearAll();
            UIManager.Instance?.UpdateAmmoHud(CurrentMagAmmo, CurrentMagCapacity, false, 1f);
        }
    }
}
