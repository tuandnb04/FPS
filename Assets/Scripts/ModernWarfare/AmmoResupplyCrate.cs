using Audio;
using Character;
using Core;
using Feel;
using UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ModernWarfare
{
    /// <summary>
    /// Field munition & ordnance resupply crate. Refills 100% reserve ammo, +1 Frag, +1 Smoke, +1 Trauma Kit.
    /// </summary>
    public sealed class AmmoResupplyCrate : MonoBehaviour
    {
        public bool IsConsumed { get; private set; }

        private Material _crateMat;
        private Material _trimMat;
        private float _bobTime;

        public void Initialize(Vector3 worldPos)
        {
            transform.position = new Vector3(worldPos.x, 0.02f, worldPos.z);
            IsConsumed = false;
            gameObject.SetActive(true);
            BuildVisuals();
            ModernWarfareDirector.RegisterAmmoCrate(this);
        }

        private void BuildVisuals()
        {
            if (_crateMat != null) return;

            _crateMat = Palette.CreateLitMaterial("Mat_AmmoCrateRuntime", new Color(0.22f, 0.32f, 0.20f, 1f), 0.12f, 0.35f);
            _trimMat = Palette.CreateUnlitMaterial("Mat_AmmoCrateTrimRuntime", Palette.Accent, 1.55f);

            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "CrateBody";
            box.transform.SetParent(transform, false);
            var bc = box.GetComponent<Collider>();
            if (bc != null) Destroy(bc);
            box.transform.localPosition = new Vector3(0f, 0.34f, 0f);
            box.transform.localScale = new Vector3(0.95f, 0.65f, 0.65f);
            box.GetComponent<MeshRenderer>().sharedMaterial = _crateMat;

            var band = GameObject.CreatePrimitive(PrimitiveType.Cube);
            band.name = "CrateBeacon";
            band.transform.SetParent(transform, false);
            var bnc = band.GetComponent<Collider>();
            if (bnc != null) Destroy(bnc);
            band.transform.localPosition = new Vector3(0f, 0.68f, 0f);
            band.transform.localScale = new Vector3(0.75f, 0.08f, 0.45f);
            band.GetComponent<MeshRenderer>().sharedMaterial = _trimMat;
        }

        private void Update()
        {
            if (IsConsumed) return;
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing) return;

            _bobTime += Time.deltaTime;
            var player = PlayerController.Instance;
            if (player == null || player.IsDead) return;

            var d = player.transform.position - transform.position;
            d.y = 0f;
            var sqr = d.sqrMagnitude;
            var interactPressed = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
            if (sqr <= 2.1f * 2.1f || (sqr <= 3.2f * 3.2f && interactPressed))
            {
                Consume(player);
            }
        }

        public void Consume(PlayerController player)
        {
            if (IsConsumed || player == null) return;
            IsConsumed = true;

            player.Weapon?.RefillAllReserves();
            player.AddTacticalResupply(fragGain: 1, smokeGain: 1, traumaGain: 1);
            VFXManager.Instance?.Play(VfxKind.PickupBurst, transform.position + Vector3.up * 0.5f, Palette.Accent);
            AudioManager.Instance?.PlayPickupBlip();
            FeelManager.Instance?.SpawnFloatingText(transform.position + Vector3.up * 1.1f, "RESUPPLY // AMMO + ORDNANCE FULL", Palette.Accent);
            UIManager.Instance?.UpdateAmmoHud(
                player.Weapon != null ? player.Weapon.CurrentMagAmmo : 0,
                player.Weapon != null ? player.Weapon.CurrentMagCapacity : 0,
                player.Weapon != null && player.Weapon.IsReloading,
                1f);

            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            ModernWarfareDirector.UnregisterAmmoCrate(this);
            if (_crateMat != null) Destroy(_crateMat);
            if (_trimMat != null) Destroy(_trimMat);
        }
    }
}
