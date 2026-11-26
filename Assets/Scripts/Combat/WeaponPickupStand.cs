using System.Collections.Generic;
using Character;
using Core;
using UnityEngine;

namespace Combat
{
    /// <summary>
    /// Interactive firing range armory bench slot showcasing a physical weapon prefab
    /// and allowing [E] pickup/equip within range.
    /// </summary>
    public sealed class WeaponPickupStand : MonoBehaviour
    {
        private static readonly List<WeaponPickupStand> AllStands = new(16);
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private int weaponIndex;
        [SerializeField] private string displayName;
        [SerializeField] private string hotkeyLabel;
        [SerializeField] private Transform displayPivot;
        [SerializeField] private MeshRenderer accentRenderer;
        [SerializeField] private float interactRadius = 2.4f;

        private Vector3 _basePivotLocalPos;
        private bool _hasCachedPivotPos;
        private MaterialPropertyBlock _mpb;

        public static IReadOnlyList<WeaponPickupStand> ActiveStands => AllStands;

        public int WeaponIndex => weaponIndex;
        public string DisplayName => displayName;
        public string HotkeyLabel => hotkeyLabel;
        public float InteractRadius => interactRadius;

        public void Configure(
            int index,
            string nameLabel,
            string hotkey,
            Transform pivot,
            MeshRenderer accent,
            float radius = 2.4f)
        {
            weaponIndex = index;
            displayName = nameLabel;
            hotkeyLabel = hotkey;
            displayPivot = pivot;
            accentRenderer = accent;
            interactRadius = Mathf.Max(0.5f, radius);
            if (displayPivot != null)
            {
                _basePivotLocalPos = displayPivot.localPosition;
                _hasCachedPivotPos = true;
            }
        }

        public static WeaponPickupStand FindNearestInRange(Vector3 worldPos)
        {
            WeaponPickupStand best = null;
            var bestDistSq = float.MaxValue;
            for (var i = 0; i < AllStands.Count; i++)
            {
                var stand = AllStands[i];
                if (stand == null || !stand.isActiveAndEnabled) continue;
                var delta = stand.transform.position - worldPos;
                delta.y = 0f;
                var distSq = delta.sqrMagnitude;
                var maxSq = stand.interactRadius * stand.interactRadius;
                if (distSq <= maxSq && distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    best = stand;
                }
            }
            return best;
        }

        private void Awake()
        {
            if (displayPivot != null && !_hasCachedPivotPos)
            {
                _basePivotLocalPos = displayPivot.localPosition;
                _hasCachedPivotPos = true;
            }
        }

        private void OnEnable()
        {
            if (!AllStands.Contains(this))
            {
                AllStands.Add(this);
            }
        }

        private void OnDisable()
        {
            AllStands.Remove(this);
        }

        private void Update()
        {
            if (displayPivot != null)
            {
                if (!_hasCachedPivotPos)
                {
                    _basePivotLocalPos = displayPivot.localPosition;
                    _hasCachedPivotPos = true;
                }
                var bob = Mathf.Sin(Time.time * 2.1f + weaponIndex * 0.7f) * 0.018f;
                displayPivot.localPosition = _basePivotLocalPos + Vector3.up * bob;
            }

            if (accentRenderer == null) return;
            var player = PlayerController.Instance;
            var isEquipped = player != null && player.Weapon != null && (int)player.Weapon.CurrentWeapon == weaponIndex;
            var inRange = false;
            if (player != null)
            {
                var delta = transform.position - player.transform.position;
                delta.y = 0f;
                inRange = delta.sqrMagnitude <= interactRadius * interactRadius;
            }

            var glow = isEquipped
                ? Palette.CreditGold * 1.4f
                : (inRange ? Palette.M3HeliosCoreCyan * 1.15f : Palette.Accent * 0.18f);
            if (_visualStateInitialized && _lastEquipped == isEquipped && _lastInRange == inRange) return;
            _visualStateInitialized = true;
            _lastEquipped = isEquipped;
            _lastInRange = inRange;
            _mpb ??= new MaterialPropertyBlock();
            accentRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(EmissionColor, glow);
            accentRenderer.SetPropertyBlock(_mpb);
        }

        private bool _visualStateInitialized;
        private bool _lastEquipped;
        private bool _lastInRange;
    }
}
