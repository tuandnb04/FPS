using Combat;
using UnityEngine;

namespace Data
{
    /// <summary>
    /// ScriptableObject asset holding authored base weapon configuration and validation rules.
    /// </summary>
    [CreateAssetMenu(menuName = "Vanguard/Data/Weapon Definition", fileName = "SO_Weapon")]
    public sealed class WeaponDefinitionSO : ScriptableObject
    {
        [Header("Identity")]
        public int weaponId;
        public WeaponType weaponType = WeaponType.PulseRifle;
        public string displayName = "M4A1 Carbine";
        public string caliberLabel = "5.56x45 NATO";
        public ReloadStyle reloadStyle = ReloadStyle.DetachableBoxMag;

        [Header("Capacity & Timing")]
        [Min(1)] public int magazineCapacity = 30;
        [Min(0.1f)] public float reloadDuration = 1.15f;
        [Min(0.02f)] public float fireInterval = 0.078f;

        [Header("Ballistics & Handling")]
        [Min(1f)] public float damage = 26f;
        [Min(1)] public int projectilesPerShot = 1;
        [Min(1f)] public float projectileSpeed = 36f;
        [Min(0f)] public float baseSpreadDeg = 1.45f;
        [Range(0.5f, 1.4f)] public float moveSpeedMultiplier = 1f;

        [Header("UI & Armory Presentation")]
        public string hudTitle = "M4A1 CARBINE";
        public string barShortLabel = "M4A1";
        public string shortTag = "5.56 AUTO";
        public string caliberModeDescription = "5.56x45 NATO · 800 RPM";
        public int unlockCostCredits;

        [Header("Burst & Special Ballistics")]
        [Min(0)] public int burstFollowupCount;
        [Min(0.01f)] public float burstFollowupInterval = 0.044f;
        [Min(0)] public int pierceCount;
        [Min(0f)] public float explosionRadius;
        [Min(0f)] public float proximityAirburstRadius;
        [Min(0)] public int ricochetCount;
        public float gravityArc;
        public bool ejectsShotgunShell;

        [Header("Tracer & Game Feel")]
        public Color tracerColor = new(1f, 0.78f, 0.28f, 1f);
        public Vector3 tracerVisualScale = new(0.028f, 0.50f, 0.028f);
        public float cameraShakeIntensity = 0.055f;
        public Vector3 recoilKickLocal = new(0f, 0.005f, -0.048f);
        public float recoilPitchRiseDeg = 4.2f;
        public float bloomPerShot = 0.35f;
        public float audioPitch = 1.0f;
        public float audioVolume = 0.56f;

        public bool Validate(out string report)
        {
            if (string.IsNullOrWhiteSpace(displayName))
            {
                report = "Display Name cannot be empty.";
                return false;
            }
            if (magazineCapacity <= 0)
            {
                report = "Magazine Capacity must be positive.";
                return false;
            }
            if (reloadDuration <= 0.05f)
            {
                report = "Reload Duration must exceed 0.05s.";
                return false;
            }
            if (fireInterval <= 0.01f)
            {
                report = "Fire Interval must exceed 0.01s.";
                return false;
            }
            if (damage <= 0f || projectileSpeed <= 0f || projectilesPerShot <= 0)
            {
                report = "Damage, projectile speed, and pellets/shot must all be positive.";
                return false;
            }

            report = $"{displayName} ({caliberLabel}) OK — DMG {damage}, CAP {magazineCapacity}, RPM {Mathf.RoundToInt(60f / fireInterval)}";
            return true;
        }
    }
}
