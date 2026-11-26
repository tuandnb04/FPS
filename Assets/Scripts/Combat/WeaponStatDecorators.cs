using System.Collections.Generic;
using Data;
using UnityEngine;

namespace Combat
{
    /// <summary>
    /// Decorator interface for composable runtime weapon stat modifiers (attachments & perks).
    /// </summary>
    public interface IWeaponStats
    {
        float Damage { get; }
        float FireInterval { get; }
        float BaseSpreadDeg { get; }
        float ProjectileSpeed { get; }
        int MagazineCapacity { get; }
        float ReloadDuration { get; }
        float MoveSpeedMultiplier { get; }
        string BuildSummary();
    }

    /// <summary>
    /// Leaf implementation reading base stats from runtime <see cref="WeaponSlotConfig"/> or <see cref="WeaponDefinitionSO"/>.
    /// </summary>
    public sealed class BaseWeaponStats : IWeaponStats
    {
        private readonly string _name;

        public float Damage { get; }
        public float FireInterval { get; }
        public float BaseSpreadDeg { get; }
        public float ProjectileSpeed { get; }
        public int MagazineCapacity { get; }
        public float ReloadDuration { get; }
        public float MoveSpeedMultiplier { get; }

        public BaseWeaponStats(WeaponSlotConfig cfg)
        {
            _name = cfg != null && !string.IsNullOrEmpty(cfg.weaponName) ? cfg.weaponName : "Weapon";
            Damage = cfg != null ? Mathf.Max(1f, cfg.damage) : 26f;
            FireInterval = cfg != null ? Mathf.Max(0.02f, cfg.fireInterval) : 0.10f;
            BaseSpreadDeg = cfg != null ? Mathf.Max(0f, cfg.baseSpreadDeg) : 1.45f;
            ProjectileSpeed = cfg != null ? Mathf.Max(1f, cfg.projectileSpeed) : 36f;
            MagazineCapacity = cfg != null ? Mathf.Max(1, cfg.magazineCapacity) : 30;
            ReloadDuration = cfg != null ? Mathf.Max(0.1f, cfg.reloadDuration) : 1.15f;
            MoveSpeedMultiplier = cfg != null && cfg.moveSpeedMultiplier > 0.1f ? cfg.moveSpeedMultiplier : 1f;
        }

        public BaseWeaponStats(WeaponDefinitionSO def)
        {
            _name = def != null ? def.displayName : "Weapon";
            Damage = def != null ? Mathf.Max(1f, def.damage) : 26f;
            FireInterval = def != null ? Mathf.Max(0.02f, def.fireInterval) : 0.10f;
            BaseSpreadDeg = def != null ? Mathf.Max(0f, def.baseSpreadDeg) : 1.45f;
            ProjectileSpeed = def != null ? Mathf.Max(1f, def.projectileSpeed) : 36f;
            MagazineCapacity = def != null ? Mathf.Max(1, def.magazineCapacity) : 30;
            ReloadDuration = def != null ? Mathf.Max(0.1f, def.reloadDuration) : 1.15f;
            MoveSpeedMultiplier = def != null && def.moveSpeedMultiplier > 0.1f ? def.moveSpeedMultiplier : 1f;
        }

        public string BuildSummary() => _name;
    }

    public abstract class WeaponStatsDecorator : IWeaponStats
    {
        protected readonly IWeaponStats Inner;
        private readonly string _tag;

        protected WeaponStatsDecorator(IWeaponStats inner, string tag)
        {
            Inner = inner;
            _tag = tag;
        }

        public virtual float Damage => Inner.Damage;
        public virtual float FireInterval => Inner.FireInterval;
        public virtual float BaseSpreadDeg => Inner.BaseSpreadDeg;
        public virtual float ProjectileSpeed => Inner.ProjectileSpeed;
        public virtual int MagazineCapacity => Inner.MagazineCapacity;
        public virtual float ReloadDuration => Inner.ReloadDuration;
        public virtual float MoveSpeedMultiplier => Inner.MoveSpeedMultiplier;

        public string BuildSummary() => Inner.BuildSummary() + " + " + _tag;
    }

    public sealed class SuppressorDecorator : WeaponStatsDecorator
    {
        private readonly float _dmgMult;
        private readonly float _spreadMult;
        private readonly float _speedMult;

        public SuppressorDecorator(IWeaponStats inner, float dmgMult = 0.95f, float spreadMult = 0.72f, float speedMult = 1.08f)
            : base(inner, "Suppressor")
        {
            _dmgMult = dmgMult;
            _spreadMult = spreadMult;
            _speedMult = speedMult;
        }

        public override float Damage => Inner.Damage * _dmgMult;
        public override float BaseSpreadDeg => Inner.BaseSpreadDeg * _spreadMult;
        public override float ProjectileSpeed => Inner.ProjectileSpeed * _speedMult;
    }

    public sealed class HeavyBarrelDecorator : WeaponStatsDecorator
    {
        private readonly float _dmgMult;
        private readonly float _speedMult;
        private readonly float _spreadMult;

        public HeavyBarrelDecorator(IWeaponStats inner, float dmgMult = 1.18f, float speedMult = 1.15f, float spreadMult = 1.10f)
            : base(inner, "HeavyBarrel")
        {
            _dmgMult = dmgMult;
            _speedMult = speedMult;
            _spreadMult = spreadMult;
        }

        public override float Damage => Inner.Damage * _dmgMult;
        public override float ProjectileSpeed => Inner.ProjectileSpeed * _speedMult;
        public override float BaseSpreadDeg => Inner.BaseSpreadDeg * _spreadMult;
    }

    public sealed class ExtendedMagDecorator : WeaponStatsDecorator
    {
        private readonly float _capMult;
        private readonly float _reloadMult;

        public ExtendedMagDecorator(IWeaponStats inner, float capMult = 1.35f, float reloadMult = 1.10f)
            : base(inner, "ExtendedMag")
        {
            _capMult = capMult;
            _reloadMult = reloadMult;
        }

        public override int MagazineCapacity => Mathf.Max(1, Mathf.RoundToInt(Inner.MagazineCapacity * _capMult));
        public override float ReloadDuration => Inner.ReloadDuration * _reloadMult;
    }

    public sealed class TacticalGripDecorator : WeaponStatsDecorator
    {
        private readonly float _spreadMult;
        private readonly float _moveMult;

        public TacticalGripDecorator(IWeaponStats inner, float spreadMult = 0.65f, float moveMult = 1.05f)
            : base(inner, "TacticalGrip")
        {
            _spreadMult = spreadMult;
            _moveMult = moveMult;
        }

        public override float BaseSpreadDeg => Inner.BaseSpreadDeg * _spreadMult;
        public override float MoveSpeedMultiplier => Inner.MoveSpeedMultiplier * _moveMult;
    }

    public sealed class MatchTriggerDecorator : WeaponStatsDecorator
    {
        private readonly float _intervalMult;

        public MatchTriggerDecorator(IWeaponStats inner, float intervalMult = 0.86f)
            : base(inner, "MatchTrigger")
        {
            _intervalMult = intervalMult;
        }

        public override float FireInterval => Mathf.Max(0.02f, Inner.FireInterval * _intervalMult);
    }

    public sealed class QuickMagDecorator : WeaponStatsDecorator
    {
        private readonly float _reloadMult;

        public QuickMagDecorator(IWeaponStats inner, float reloadMult = 0.78f)
            : base(inner, "QuickMag")
        {
            _reloadMult = reloadMult;
        }

        public override float ReloadDuration => Mathf.Max(0.25f, Inner.ReloadDuration * _reloadMult);
    }

    public static class WeaponStatsDecoratorFactory
    {
        public static IWeaponStats Wrap(IWeaponStats baseStats, IReadOnlyList<WeaponAttachmentSO> attachments)
        {
            if (baseStats == null || attachments == null || attachments.Count == 0)
            {
                return baseStats;
            }

            var current = baseStats;
            for (var i = 0; i < attachments.Count; i++)
            {
                var att = attachments[i];
                if (att == null) continue;
                current = att.kind switch
                {
                    AttachmentKind.Suppressor => new SuppressorDecorator(current, att.damageMultiplier, att.spreadMultiplier, att.projectileSpeedMultiplier),
                    AttachmentKind.HeavyBarrel => new HeavyBarrelDecorator(current, att.damageMultiplier, att.projectileSpeedMultiplier, att.spreadMultiplier),
                    AttachmentKind.ExtendedMag => new ExtendedMagDecorator(current, att.magCapacityMultiplier, att.reloadDurationMultiplier),
                    AttachmentKind.TacticalGrip => new TacticalGripDecorator(current, att.spreadMultiplier, att.moveSpeedMultiplier),
                    AttachmentKind.MatchTrigger => new MatchTriggerDecorator(current, att.fireIntervalMultiplier),
                    AttachmentKind.QuickMag => new QuickMagDecorator(current, att.reloadDurationMultiplier),
                    _ => current
                };
            }
            return current;
        }
    }
}
