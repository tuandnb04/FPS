using UnityEngine;

namespace Data
{
    public enum AttachmentKind
    {
        Suppressor = 0,
        HeavyBarrel = 1,
        ExtendedMag = 2,
        TacticalGrip = 3,
        MatchTrigger = 4,
        QuickMag = 5
    }

    /// <summary>
    /// ScriptableObject asset describing a modular tactical weapon attachment mapped to a Decorator.
    /// </summary>
    [CreateAssetMenu(menuName = "Vanguard/Data/Weapon Attachment", fileName = "SO_Attachment")]
    public sealed class WeaponAttachmentSO : ScriptableObject
    {
        [Header("Attachment Identity")]
        public string attachmentName = "Tactical Attachment";
        public AttachmentKind kind = AttachmentKind.Suppressor;

        [Header("Stat Multipliers")]
        [Min(0.1f)] public float damageMultiplier = 1f;
        [Min(0.1f)] public float spreadMultiplier = 1f;
        [Min(0.1f)] public float fireIntervalMultiplier = 1f;
        [Min(0.1f)] public float projectileSpeedMultiplier = 1f;
        [Min(0.5f)] public float magCapacityMultiplier = 1f;
        [Min(0.4f)] public float reloadDurationMultiplier = 1f;
        [Min(0.5f)] public float moveSpeedMultiplier = 1f;
    }
}
