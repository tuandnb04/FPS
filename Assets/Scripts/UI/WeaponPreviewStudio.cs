using Character;
using Core;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    /// <summary>
    /// Renders the currently equipped 3D weapon on an isolated off-stage turntable
    /// camera into a RenderTexture displayed inside the HUD weapon preview card.
    /// </summary>
    public sealed class WeaponPreviewStudio : MonoBehaviour
    {
        public static WeaponPreviewStudio Instance { get; private set; }

        [SerializeField] private UnityEngine.Camera previewCamera;
        [SerializeField] private RenderTexture renderTexture;
        [SerializeField] private Transform turntablePivot;
        [SerializeField] private GameObject[] weaponDisplayModels;
        [SerializeField] private RawImage hudPreviewImage;
        [SerializeField] private float spinDegreesPerSec = 36f;

        public RenderTexture ActiveRenderTexture => renderTexture;
        public int ActiveWeaponIndex { get; private set; } = -1;

        public void Configure(
            UnityEngine.Camera cam,
            RenderTexture rt,
            Transform pivot,
            GameObject[] models,
            RawImage rawImg,
            float spinSpeed = 36f)
        {
            previewCamera = cam;
            renderTexture = rt;
            turntablePivot = pivot;
            weaponDisplayModels = models;
            hudPreviewImage = rawImg;
            spinDegreesPerSec = spinSpeed;
            BindRenderTarget();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BindRenderTarget();
        }

        private void OnDestroy()
        {
            if (previewCamera != null)
            {
                previewCamera.targetTexture = null;
                previewCamera.enabled = false;
            }
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Start()
        {
            BindRenderTarget();
            var idx = PlayerController.Instance != null && PlayerController.Instance.Weapon != null
                ? (int)PlayerController.Instance.Weapon.CurrentWeapon
                : 0;
            ShowWeapon(idx);
        }

        private void BindRenderTarget()
        {
            if (previewCamera != null && renderTexture != null)
            {
                previewCamera.targetTexture = renderTexture;
            }
            if (hudPreviewImage != null && renderTexture != null)
            {
                hudPreviewImage.texture = renderTexture;
            }
        }

        public void ShowWeapon(int weaponIndex)
        {
            if (weaponDisplayModels == null || weaponDisplayModels.Length == 0) return;
            var clamped = Mathf.Clamp(weaponIndex, 0, weaponDisplayModels.Length - 1);
            if (ActiveWeaponIndex == clamped) return;
            ActiveWeaponIndex = clamped;

            for (var i = 0; i < weaponDisplayModels.Length; i++)
            {
                if (weaponDisplayModels[i] != null)
                {
                    weaponDisplayModels[i].SetActive(i == clamped);
                }
            }
        }

        private void Update()
        {
            if (previewCamera != null)
            {
                var shouldRender = hudPreviewImage == null || (hudPreviewImage.gameObject.activeInHierarchy
                    && (Core.GameManager.Instance == null || Core.GameManager.Instance.CurrentState == GameState.Playing));
                if (previewCamera.enabled != shouldRender) previewCamera.enabled = shouldRender;
            }

            if (turntablePivot != null)
            {
                turntablePivot.Rotate(Vector3.up, spinDegreesPerSec * Time.unscaledDeltaTime, Space.Self);
            }

            var player = PlayerController.Instance;
            if (player != null && player.Weapon != null)
            {
                var idx = (int)player.Weapon.CurrentWeapon;
                if (idx != ActiveWeaponIndex)
                {
                    ShowWeapon(idx);
                }
            }
        }
    }
}
