using Audio;
using Core;
using Feel;
using UI;
using UnityEngine;

namespace ModernWarfare
{
    /// <summary>
    /// Enemy Electronic Warfare (EW) Jammer tower. Disrupts player radar, blocks 155mm artillery [F]
    /// and Friendly Recon/Strike Drone [U] within JamRadius until destroyed.
    /// </summary>
    public sealed class EwJammerNode : MonoBehaviour
    {
        public float JamRadius { get; private set; } = 16f;
        public float MaxHp { get; private set; } = 160f;
        public float CurrentHp { get; private set; }
        public bool IsDestroyed { get; private set; }

        private Transform _dishPivot;
        private Material _mastMat;
        private Material _ringMat;
        private Material _ringGroundMat;
        private MeshRenderer _ringRenderer;

        public void Initialize(Vector3 worldPos, float jamRadius = 16f, float maxHp = 160f)
        {
            var groundY = VFXManager.SampleGroundSurfaceY(worldPos, 1.5f);
            transform.position = new Vector3(worldPos.x, groundY, worldPos.z);
            JamRadius = Mathf.Max(6f, jamRadius);
            MaxHp = Mathf.Max(40f, maxHp);
            CurrentHp = MaxHp;
            IsDestroyed = false;

            BuildVisuals();
            ModernWarfareDirector.RegisterJammer(this);
        }

        private void BuildVisuals()
        {
            if (_mastMat != null) return;

            var col = gameObject.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.3f, 0f);
            col.radius = 0.72f;
            col.height = 2.6f;

            _mastMat = Palette.CreateLitMaterial("Mat_EwMastRuntime", new Color(0.24f, 0.27f, 0.30f, 1f), 0.35f, 0.48f);
            _ringMat = Palette.CreateUnlitMaterial("Mat_EwRingRuntime", Palette.BossPurple, 1.4f);

            var baseBox = GameObject.CreatePrimitive(PrimitiveType.Cube);
            baseBox.name = "EwGeneratorBase";
            baseBox.transform.SetParent(transform, false);
            Destroy(baseBox.GetComponent<Collider>());
            baseBox.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            baseBox.transform.localScale = new Vector3(1.1f, 0.9f, 1.1f);
            baseBox.GetComponent<MeshRenderer>().sharedMaterial = _mastMat;

            var mast = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            mast.name = "EwMast";
            mast.transform.SetParent(transform, false);
            Destroy(mast.GetComponent<Collider>());
            mast.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            mast.transform.localScale = new Vector3(0.22f, 1.2f, 0.22f);
            mast.GetComponent<MeshRenderer>().sharedMaterial = _mastMat;

            var dishGo = new GameObject("EwDishPivot");
            dishGo.transform.SetParent(transform, false);
            dishGo.transform.localPosition = new Vector3(0f, 2.75f, 0f);
            _dishPivot = dishGo.transform;

            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = "EwDipoleArray";
            bar.transform.SetParent(_dishPivot, false);
            Destroy(bar.GetComponent<Collider>());
            bar.transform.localScale = new Vector3(1.35f, 0.14f, 0.24f);
            bar.GetComponent<MeshRenderer>().sharedMaterial = _ringMat;

            var ringGo = new GameObject("EwRadiusRing");
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localPosition = new Vector3(0f, 0.044f, 0f);
            ringGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ringGo.transform.localScale = new Vector3(JamRadius * 2f, JamRadius * 2f, 1f);
            ringGo.AddComponent<MeshFilter>().sharedMesh = VFXManager.GetOrCreateSharedQuadMesh();
            _ringRenderer = ringGo.AddComponent<MeshRenderer>();
            if (_ringGroundMat != null) Destroy(_ringGroundMat);
            _ringGroundMat = Palette.CreateParticleMaterial("Mat_EwRingGroundRuntime", UISpriteFactory.GetTelegraphRingTexture());
            _ringGroundMat.color = Palette.WithAlpha(Palette.BossPurple, 0.35f);
            _ringRenderer.sharedMaterial = _ringGroundMat;
            _ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void Update()
        {
            if (IsDestroyed) return;
            if (_dishPivot != null)
            {
                _dishPivot.Rotate(0f, 95f * Time.deltaTime, 0f, Space.Self);
            }
        }

        public float GetJamIntensityAt(Vector3 worldPos)
        {
            if (IsDestroyed) return 0f;
            var d = worldPos - transform.position;
            d.y = 0f;
            var dist = d.magnitude;
            if (dist > JamRadius) return 0f;
            return Mathf.Clamp01(1f - (dist / JamRadius) * 0.5f);
        }

        public void ApplyDamage(float dmg, Vector3 hitPoint, bool isExplosive)
        {
            if (IsDestroyed || dmg <= 0f) return;
            var effective = isExplosive ? dmg * 1.6f : dmg;
            CurrentHp = Mathf.Max(0f, CurrentHp - effective);
            VFXManager.Instance?.Play(VfxKind.HitSpark, hitPoint, Palette.BossPurple);

            if (CurrentHp <= 0f)
            {
                DestroyJammer();
            }
        }

        private void DestroyJammer()
        {
            if (IsDestroyed) return;
            IsDestroyed = true;

            var pos = transform.position;
            VFXManager.Instance?.Play(VfxKind.EnemyDeath, pos + Vector3.up * 1.1f, Palette.M3HeliosCoreCyan);
            VFXManager.Instance?.Play(VfxKind.LevelUpNova, pos + Vector3.up * 0.8f, Palette.M3HeliosCoreCyan);
            VFXManager.Instance?.SpawnScorchMark(pos, 2.4f);
            AudioManager.Instance?.PlayEwJamPulse(0.40f);
            AudioManager.Instance?.PlayEnemyExplode();
            FeelManager.Instance?.TriggerCameraShake(0.35f);
            FeelManager.Instance?.SpawnFloatingText(pos + Vector3.up * 2.2f, "EW JAMMER DESTROYED // COMMS RESTORED", Palette.M3HeliosCoreCyan);
            UIManager.Instance?.ShowMilestoneBanner("EW JAMMER DESTROYED // CAS & DRONES ONLINE");
            StoryDirector.NotifyEwJammerDestroyed();
            GameManager.Instance?.AddScoreAndKill(150);

            ModernWarfareDirector.UnregisterJammer(this);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            ModernWarfareDirector.UnregisterJammer(this);
            if (_mastMat != null) Destroy(_mastMat);
            if (_ringMat != null) Destroy(_ringMat);
            if (_ringGroundMat != null) Destroy(_ringGroundMat);
        }
    }
}
