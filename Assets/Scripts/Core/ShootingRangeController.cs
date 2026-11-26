using System.Collections.Generic;
using Audio;
using Character;
using Combat;
using Data;
using Feel;
using UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Core
{
    /// <summary>
    /// Coordinates the interactive Tactical Firing Range: [E] weapon bench pickups,
    /// [B] Decorator attachment preset cycling, [T] range reset, and [F3] perf monitor.
    /// </summary>
    public sealed class ShootingRangeController : MonoBehaviour
    {
        public static ShootingRangeController Instance { get; private set; }
        public static bool IsShootingRangeActive => Instance != null && Instance.isActiveAndEnabled;

        private static readonly string[] PresetNames = { "STOCK", "SPEC-OPS", "HEAVY ASSAULT", "COMPETITION" };

        [SerializeField] private WeaponAttachmentSO[] allAttachments;

        public int TotalHits { get; private set; }
        public int TotalKnockdowns { get; private set; }
        public float TotalDamage { get; private set; }
        public float LastHitDamage { get; private set; }
        public int ActivePresetIndex { get; private set; }

        private float _barrelRespawnTimer;
        private ExplosiveBarrel[] _barrels;
        private bool _showingStandPrompt;
        private WeaponPickupStand _lastPromptStand;
        private readonly List<WeaponAttachmentSO> _presetBuffer = new(4);

        public void BindAttachments(WeaponAttachmentSO[] attachments)
        {
            allAttachments = attachments;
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
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Start()
        {
            _barrels = FindObjectsByType<ExplosiveBarrel>(FindObjectsInactive.Include);
            RefreshHudStatus();
        }

        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing)
            {
                UIManager.Instance?.UpdateContextPrompt(string.Empty);
                return;
            }

            var player = PlayerController.Instance;
            WeaponPickupStand nearest = null;
            if (player != null && !player.IsDead)
            {
                nearest = WeaponPickupStand.FindNearestInRange(player.transform.position);
            }

            if (nearest != null)
            {
                if (!_showingStandPrompt || nearest != _lastPromptStand)
                {
                    _showingStandPrompt = true;
                    _lastPromptStand = nearest;
                    UIManager.Instance?.UpdateContextPrompt($"[E] EQUIP [{nearest.HotkeyLabel}] {nearest.DisplayName}");
                }
            }
            else if (_showingStandPrompt)
            {
                _showingStandPrompt = false;
                _lastPromptStand = null;
                UIManager.Instance?.UpdateContextPrompt(string.Empty);
            }

            if (Keyboard.current != null)
            {
                if (nearest != null && player != null && !player.IsDead && Keyboard.current.eKey.wasPressedThisFrame)
                {
                    if (player.TrySwitchWeapon(nearest.WeaponIndex))
                    {
                        FeelManager.Instance?.SpawnFloatingText(player.transform.position + Vector3.up * 1.9f, "EQUIPPED: " + nearest.DisplayName, Palette.CreditGold);
                        RefreshHudStatus();
                    }
                }

                if (Keyboard.current.tKey.wasPressedThisFrame)
                {
                    ResetRange();
                }

                if (Keyboard.current.bKey.wasPressedThisFrame)
                {
                    CycleAttachmentPreset();
                }
            }

            if (Mouse.current != null && player != null && !player.IsDead && player.Weapon != null)
            {
                var scrollY = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.1f)
                {
                    var cur = (int)player.Weapon.CurrentWeapon;
                    var step = scrollY > 0.1f ? -1 : 1;
                    var next = (cur + step + SaveManager.WeaponCount) % SaveManager.WeaponCount;
                    player.TrySwitchWeapon(next);
                }
            }

            StepBarrelAutoRespawn();
        }

        private void StepBarrelAutoRespawn()
        {
            if (_barrels == null || _barrels.Length == 0) return;

            var anyDetonated = false;
            for (var i = 0; i < _barrels.Length; i++)
            {
                if (_barrels[i] != null && _barrels[i].IsDetonated)
                {
                    anyDetonated = true;
                    break;
                }
            }

            if (!anyDetonated)
            {
                _barrelRespawnTimer = 0f;
                return;
            }

            if (_barrelRespawnTimer <= 0f)
            {
                _barrelRespawnTimer = 5.0f;
                return;
            }

            _barrelRespawnTimer -= Time.deltaTime;
            if (_barrelRespawnTimer <= 0f)
            {
                _barrelRespawnTimer = 0f;
                ExplosiveBarrel.ResetAllBarrels();
            }
        }

        public void RecordHit(float damage, bool knockedDown, string label)
        {
            TotalHits++;
            TotalDamage += damage;
            LastHitDamage = damage;
            if (knockedDown)
            {
                TotalKnockdowns++;
            }
            RefreshHudStatus();
        }

        private WeaponAttachmentSO FindAttachment(AttachmentKind kind)
        {
            if (allAttachments == null) return null;
            for (var i = 0; i < allAttachments.Length; i++)
            {
                if (allAttachments[i] != null && allAttachments[i].kind == kind)
                {
                    return allAttachments[i];
                }
            }
            return null;
        }

        private void AddIfValid(WeaponAttachmentSO att)
        {
            if (att != null) _presetBuffer.Add(att);
        }

        public void CycleAttachmentPreset()
        {
            ActivePresetIndex = (ActivePresetIndex + 1) % PresetNames.Length;
            var presetName = PresetNames[ActivePresetIndex];
            _presetBuffer.Clear();

            switch (ActivePresetIndex)
            {
                case 1:
                    AddIfValid(FindAttachment(AttachmentKind.Suppressor));
                    AddIfValid(FindAttachment(AttachmentKind.TacticalGrip));
                    break;
                case 2:
                    AddIfValid(FindAttachment(AttachmentKind.HeavyBarrel));
                    AddIfValid(FindAttachment(AttachmentKind.ExtendedMag));
                    break;
                case 3:
                    AddIfValid(FindAttachment(AttachmentKind.MatchTrigger));
                    AddIfValid(FindAttachment(AttachmentKind.TacticalGrip));
                    AddIfValid(FindAttachment(AttachmentKind.ExtendedMag));
                    break;
            }

            var player = PlayerController.Instance;
            if (player != null && player.Weapon != null)
            {
                player.Weapon.SetAttachmentPreset(presetName, _presetBuffer);
                FeelManager.Instance?.SpawnFloatingText(player.transform.position + Vector3.up * 2.1f, "MOD: " + presetName, Palette.RailgunCyan);
            }

            AudioManager.Instance?.PlayUIClick();
            RefreshHudStatus();
        }

        public void ResetRange()
        {
            ShootingRangeTarget.ResetAllTargets();
            ExplosiveBarrel.ResetAllBarrels();
            PhysicsRangeProp.ResetAllProps();
            _barrelRespawnTimer = 0f;
            PlayerController.Instance?.RefillRangeSupplies();
            TotalHits = 0;
            TotalKnockdowns = 0;
            TotalDamage = 0f;
            LastHitDamage = 0f;
            AudioManager.Instance?.PlayUIClick();
            UIManager.Instance?.ShowMilestoneBanner("RANGE RESET // TARGETS & BARRELS RESTORED");
            RefreshHudStatus();
        }

        public void RefreshHudStatus()
        {
            var uprightCount = 0;
            var targets = ShootingRangeTarget.ActiveTargets;
            for (var i = 0; i < targets.Count; i++)
            {
                if (targets[i] != null && !targets[i].IsKnockedDown)
                {
                    uprightCount++;
                }
            }

            var preset = PlayerController.Instance != null && PlayerController.Instance.Weapon != null
                ? PlayerController.Instance.Weapon.ActiveAttachmentPresetName
                : PresetNames[ActivePresetIndex];

            UIManager.Instance?.UpdateMissionStatus(
                "FIRING RANGE // ALL 10 WEAPONS",
                uprightCount,
                $"HITS {TotalHits} | DMG {Mathf.RoundToInt(TotalDamage)} | MOD: {preset} [B] | [T] RESET | [F3] PERF");
        }
    }
}
