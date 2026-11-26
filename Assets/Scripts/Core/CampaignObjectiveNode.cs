using System;
using Audio;
using Character;
using Feel;
using UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Core
{
    public enum ObjectiveNodeKind
    {
        GateC4Breach,
        FuelValveSabotage,
        RadarSabotage,
        HelipadEvacLZ,
        RailSwitchLever,
        ServerHackHoldout,
        HeliosPylonOverload,
        CoreShutdownConsole,
        IntelTerminal,
        BoatExfilDock,
        TunnelBreachExit,
        FreightLiftExit
    }

    /// <summary>
    /// Interactive 3D campaign objective node supporting C4 gate/train breaches, rail diverter switches,
    /// mainframe decryption holdout defenses, HELIOS pylon overloads, collectible Intel Terminals, and mission exfil points.
    /// </summary>
    public sealed class CampaignObjectiveNode : MonoBehaviour
    {
        private static readonly int Color1 = Shader.PropertyToID("_Color");
        private float _interactRadius = 3.2f;
        private float _requiredDuration = 1.6f;
        private bool _detonateOnComplete = true;

        private GameObject _terminalVisual;
        private GameObject _c4ChargeVisual;
        private MeshRenderer _zoneRingRenderer;
        private Transform _zoneRingTransform;
        private MaterialPropertyBlock _mpb;

        private float _currentProgress;
        private bool _holdStartedNotified;
        private bool _showingPrompt;
        private bool _showingApproachPrompt;
        private string _cachedApproachPrompt;
        private int _lastPromptPct = -1;
        private Material _ringMaterial;
        private Action<CampaignObjectiveNode> _onCompletedCallback;
        private Action<CampaignObjectiveNode> _onStartedCallback;

        public ObjectiveNodeKind Kind { get; private set; }

        public string DisplayTitle { get; private set; } = "PLANT C4";

        public string IntelId { get; private set; } = string.Empty;

        public bool IsUnlocked { get; private set; }

        public bool IsCompleted { get; private set; }

        private float ProgressNormalized => Mathf.Clamp01(_currentProgress / Mathf.Max(0.1f, _requiredDuration));

        public void Configure(
            ObjectiveNodeKind nodeKind,
            string title,
            Vector3 worldPos,
            float radius,
            float armSeconds,
            bool explodeOnFinish,
            Mesh terminalMesh,
            Mesh c4Mesh,
            Material hardwareMat,
            Material accentMat,
            Action<CampaignObjectiveNode> onComplete,
            Action<CampaignObjectiveNode> onStarted = null,
            string intelId = "")
        {
            Kind = nodeKind;
            DisplayTitle = title;
            IntelId = intelId ?? string.Empty;
            _interactRadius = radius;
            _requiredDuration = armSeconds;
            _detonateOnComplete = explodeOnFinish;
            _onCompletedCallback = onComplete;
            _onStartedCallback = onStarted;
            var groundY = Feel.VFXManager.SampleGroundSurfaceY(worldPos, radius * 0.6f);
            transform.position = new Vector3(worldPos.x, groundY, worldPos.z);

            BuildVisuals(terminalMesh, c4Mesh, hardwareMat, accentMat);
            SetState(unlocked: false, completed: false);
        }

        private void BuildVisuals(Mesh terminalMesh, Mesh c4Mesh, Material hardwareMat, Material accentMat)
        {
            for (var i = transform.childCount - 1; i >= 0; i--)
            {
                Destroy(transform.GetChild(i).gameObject);
            }

            var isGroundZoneOnly = Kind is ObjectiveNodeKind.HelipadEvacLZ or ObjectiveNodeKind.BoatExfilDock or ObjectiveNodeKind.TunnelBreachExit or ObjectiveNodeKind.FreightLiftExit;
            if (!isGroundZoneOnly)
            {
                if (terminalMesh != null)
                {
                    _terminalVisual = new GameObject("SabotageTerminal");
                    _terminalVisual.transform.SetParent(transform, false);
                    var mf = _terminalVisual.AddComponent<MeshFilter>();
                    mf.sharedMesh = terminalMesh;
                    var mr = _terminalVisual.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = hardwareMat;
                    if (Kind == ObjectiveNodeKind.IntelTerminal)
                    {
                        _terminalVisual.transform.localScale = Vector3.one * 0.85f;
                    }
                }
                else
                {
                    _terminalVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    _terminalVisual.name = "SabotageTerminal";
                    _terminalVisual.transform.SetParent(transform, false);
                    _terminalVisual.transform.localPosition = new Vector3(0f, 0.65f, 0f);
                    _terminalVisual.transform.localScale = new Vector3(1.1f, 1.3f, 0.85f);
                    var c = _terminalVisual.GetComponent<Collider>();
                    if (c != null) Destroy(c);
                    _terminalVisual.GetComponent<MeshRenderer>().sharedMaterial = hardwareMat;
                }

                if (c4Mesh != null && Kind != ObjectiveNodeKind.IntelTerminal)
                {
                    _c4ChargeVisual = new GameObject("PlantedC4");
                    _c4ChargeVisual.transform.SetParent(transform, false);
                    _c4ChargeVisual.transform.localPosition = new Vector3(0f, 0.96f, 0.36f);
                    _c4ChargeVisual.transform.localRotation = Quaternion.Euler(25f, 0f, 0f);
                    var cmf = _c4ChargeVisual.AddComponent<MeshFilter>();
                    cmf.sharedMesh = c4Mesh;
                    var cmr = _c4ChargeVisual.AddComponent<MeshRenderer>();
                    cmr.sharedMaterial = accentMat;
                    _c4ChargeVisual.SetActive(false);
                }
            }

            if (_ringMaterial != null) Destroy(_ringMaterial);
            _ringMaterial = Palette.CreateParticleMaterial("Mat_ObjectiveZone_" + Kind, UISpriteFactory.GetTelegraphRingTexture());
            var ringMat = _ringMaterial;
            var ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ring.name = "ObjectiveZoneRing";
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.052f, 0f);
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ring.transform.localScale = new Vector3(_interactRadius * 2f, _interactRadius * 2f, 1f);
            var rc = ring.GetComponent<Collider>();
            if (rc != null) Destroy(rc);
            _zoneRingRenderer = ring.GetComponent<MeshRenderer>();
            if (_zoneRingRenderer != null)
            {
                _zoneRingRenderer.sharedMaterial = ringMat;
                _zoneRingRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            _zoneRingTransform = ring.transform;
        }

        public void SetState(bool unlocked, bool completed)
        {
            IsUnlocked = unlocked;
            IsCompleted = completed;
            _holdStartedNotified = false;
            _currentProgress = completed ? _requiredDuration : 0f;
            if (!unlocked || completed)
            {
                ClearPromptIfOwned();
            }

            if (_zoneRingTransform != null)
            {
                _zoneRingTransform.gameObject.SetActive(unlocked && !completed);
            }
            if (_c4ChargeVisual != null)
            {
                _c4ChargeVisual.SetActive(completed);
            }
            ApplyZoneColor(0f);
        }

        private void OnDisable()
        {
            ClearPromptIfOwned();
        }

        private void ClearPromptIfOwned()
        {
            _showingApproachPrompt = false;
            if (!_showingPrompt) return;
            _showingPrompt = false;
            UIManager.Instance?.UpdateContextPrompt(string.Empty);
        }

        private void Update()
        {
            if (!IsUnlocked || IsCompleted)
            {
                ClearPromptIfOwned();
                return;
            }
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing)
            {
                ClearPromptIfOwned();
                return;
            }

            var player = PlayerController.Instance;
            if (player == null || player.IsDead)
            {
                ClearPromptIfOwned();
                return;
            }

            var dt = Time.deltaTime;
            if (dt <= 0f) return;

            var diff = player.transform.position - transform.position;
            diff.y = 0f;
            var dist = diff.magnitude;
            var playerInside = dist <= _interactRadius;

            var squadAssist = SquadDirector.Instance != null && SquadDirector.Instance.HasStandingMemberNear(transform.position, _interactRadius + 1.2f);
            var interactBoost = Keyboard.current != null && Keyboard.current.eKey.isPressed;

            if (playerInside)
            {
                if (!_holdStartedNotified)
                {
                    _holdStartedNotified = true;
                    _onStartedCallback?.Invoke(this);
                }

                var boostBonus = Kind == ObjectiveNodeKind.ServerHackHoldout ? (interactBoost ? 0.35f : 0f) : (interactBoost ? 1.1f : 0f);
                var assistBonus = squadAssist ? (Kind == ObjectiveNodeKind.ServerHackHoldout ? 0.25f : 0.55f) : 0f;
                var rate = 1f + assistBonus + boostBonus;
                _currentProgress = Mathf.Min(_requiredDuration, _currentProgress + dt * rate);

                var pct = Mathf.RoundToInt(ProgressNormalized * 100f);
                var verb = GetInteractionVerb();
                _showingPrompt = true;
                if (pct != _lastPromptPct)
                {
                    _lastPromptPct = pct;
                    UIManager.Instance?.UpdateContextPrompt($"{verb} [{pct}%]  ·  HOLD [E] BOOST");
                }

                if (_currentProgress >= _requiredDuration)
                {
                    CompleteNode();
                    return;
                }
            }
            else if (dist <= _interactRadius + 3.2f)
            {
                if (!_showingApproachPrompt)
                {
                    _showingApproachPrompt = true;
                    _cachedApproachPrompt ??= Kind == ObjectiveNodeKind.IntelTerminal
                        ? $"[E] RECOVER INTEL // {DisplayTitle}"
                        : $"ENTER RING: {DisplayTitle}";
                    _showingPrompt = true;
                    UIManager.Instance?.UpdateContextPrompt(_cachedApproachPrompt);
                }
                var decay = Kind == ObjectiveNodeKind.ServerHackHoldout ? 0.12f : 0.4f;
                _currentProgress = Mathf.Max(0f, _currentProgress - dt * decay);
            }
            else
            {
                ClearPromptIfOwned();
                var decay = Kind == ObjectiveNodeKind.ServerHackHoldout ? 0.12f : 0.6f;
                _currentProgress = Mathf.Max(0f, _currentProgress - dt * decay);
            }

            var pulse = 0.94f + 0.06f * Mathf.Sin(Time.time * 5.2f);
            if (_zoneRingTransform != null)
            {
                _zoneRingTransform.localScale = new Vector3(_interactRadius * 2f * pulse, _interactRadius * 2f * pulse, 1f);
            }
            ApplyZoneColor(ProgressNormalized);
        }

        private string GetInteractionVerb()
        {
            return Kind switch
            {
                ObjectiveNodeKind.HelipadEvacLZ => "SIGNALING VALKYRIE-6",
                ObjectiveNodeKind.BoatExfilDock => "BOARDING EXFIL BOAT",
                ObjectiveNodeKind.TunnelBreachExit => "ENTERING NORTH TUNNEL",
                ObjectiveNodeKind.FreightLiftExit => "ACTIVATING FREIGHT LIFT",
                ObjectiveNodeKind.RailSwitchLever => "THROWING RAIL SWITCH",
                ObjectiveNodeKind.ServerHackHoldout => DisplayTitle.Contains("HOLD", StringComparison.OrdinalIgnoreCase)
                    ? "HOLDING EXTRACTION POSITION"
                    : "DECRYPTING MAINFRAME",
                ObjectiveNodeKind.HeliosPylonOverload => "OVERLOADING CAPACITOR",
                ObjectiveNodeKind.CoreShutdownConsole => "ACCESSING AEON CORE",
                ObjectiveNodeKind.IntelTerminal => "DECRYPTING INTEL LOG",
                _ => "ARMING C4 CHARGE"
            };
        }

        private void CompleteNode()
        {
            IsCompleted = true;
            IsUnlocked = false;
            _currentProgress = _requiredDuration;
            if (_zoneRingTransform != null) _zoneRingTransform.gameObject.SetActive(false);
            if (_c4ChargeVisual != null) _c4ChargeVisual.SetActive(true);
            _showingPrompt = false;
            UIManager.Instance?.UpdateContextPrompt(string.Empty);

            if (Kind == ObjectiveNodeKind.IntelTerminal)
            {
                var pos = transform.position + Vector3.up * 0.7f;
                VFXManager.Instance?.Play(VfxKind.LevelUpNova, pos, Palette.M3HeliosCoreCyan);
                AudioManager.Instance?.PlayMilestoneSting();
                FeelManager.Instance?.SpawnFloatingText(pos + Vector3.up * 0.5f, "INTEL DECRYPTED!", Palette.M3HeliosCoreCyan);
            }
            else if (_detonateOnComplete)
            {
                var blastCenter = transform.position + Vector3.up * 0.85f;
                VFXManager.Instance?.Play(VfxKind.EnemyDeath, blastCenter, Palette.RocketOrange);
                VFXManager.Instance?.Play(VfxKind.LevelUpNova, blastCenter, Palette.C4Amber);
                FeelManager.Instance?.TriggerCameraShake(0.45f);
                AudioManager.Instance?.PlayEnemyExplode();
                var text = Kind == ObjectiveNodeKind.HeliosPylonOverload ? "PYLON OVERLOADED!" : "CHARGE DETONATED!";
                FeelManager.Instance?.SpawnFloatingText(blastCenter + Vector3.up * 0.5f, text, Palette.C4Amber);
            }
            else
            {
                var lzCenter = transform.position + Vector3.up * 0.5f;
                VFXManager.Instance?.Play(VfxKind.LevelUpNova, lzCenter, Palette.RadarGreen);
                AudioManager.Instance?.PlayMilestoneSting();
                var text = Kind == ObjectiveNodeKind.RailSwitchLever ? "SWITCH LOCKED!" :
                    (Kind == ObjectiveNodeKind.ServerHackHoldout ? "AEGIS KEY DECRYPTED!" : "OBJECTIVE SECURED!");
                FeelManager.Instance?.SpawnFloatingText(lzCenter + Vector3.up * 0.6f, text, Palette.RadarGreen);
            }

            _onCompletedCallback?.Invoke(this);
        }

        private void ApplyZoneColor(float armProgress)
        {
            if (_zoneRingRenderer == null) return;
            _mpb ??= new MaterialPropertyBlock();

            var baseCol = Kind switch
            {
                ObjectiveNodeKind.HelipadEvacLZ or ObjectiveNodeKind.BoatExfilDock or ObjectiveNodeKind.TunnelBreachExit or ObjectiveNodeKind.FreightLiftExit => Palette.RadarGreen,
                ObjectiveNodeKind.IntelTerminal or ObjectiveNodeKind.HeliosPylonOverload or ObjectiveNodeKind.CoreShutdownConsole => Palette.M3HeliosCoreCyan,
                ObjectiveNodeKind.ServerHackHoldout => Palette.SquadBlue,
                _ => Palette.C4Amber
            };
            var activeCol = Palette.Lerp(baseCol, Palette.HealthGreen, armProgress * 0.65f);
            activeCol.a = 0.72f + armProgress * 0.25f;
            _zoneRingRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(Color1, activeCol);
            _zoneRingRenderer.SetPropertyBlock(_mpb);
        }
        private void OnDestroy()
        {
            if (_ringMaterial != null)
            {
                Destroy(_ringMaterial);
                _ringMaterial = null;
            }
        }
    }
}
