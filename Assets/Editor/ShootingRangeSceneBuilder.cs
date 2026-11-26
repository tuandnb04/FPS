using System.Collections.Generic;
using System.IO;
using Audio;
using Combat;
using Core;
using Data;
using Feel;
using TMPro;
using UI;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.ProBuilder;
using UnityEngine.ProBuilder.MeshOperations;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Editor
{
    /// <summary>
    /// Builds Assets/Scenes/ShootingRange.unity with ProBuilder range architecture,
    /// all 10 playable firearms on interactive [E] pickup benches, 3 OPFOR showcase rifles,
    /// and 4 specialized ballistic target lanes (CQB, Rifle/Moving/Armored, Sniper Pierce, Ordnance/Airburst/Ricochet).
    /// </summary>
    public static partial class SceneSetupBuilder
    {
        private const string ShootingRangeScenePath = "Assets/Scenes/ShootingRange.unity";

        private static readonly string[] RangeWeaponShortLabels =
        {
            "M4A1",
            "M870",
            "MK14 EBR",
            "RPG-7V2",
            "AN-94",
            "VECTOR .45",
            "M249 SAW",
            "M32 MGL",
            "M16A4",
            "XM25"
        };

        private static readonly string[] RangeWeaponHotkeys =
        {
            "1", "2", "3", "4", "5", "6", "7", "8", "9", "0"
        };

        [MenuItem("Vanguard/Build Shooting Range Scene")]
        public static void BuildShootingRangeScene()
        {
            EnsureFolders();
            EnsurePhysicsLayersAndMatrix();
            ConfigureUrpAssetOptimization();

            var meshes = LoadVanguardMeshes(preserveExistingPrefabs: true);
            var uiSprites = BuildOrLoadUiSprites(meshes);
            var floorGridTex = SaveRepeatingTextureAsset(UISpriteFactory.GetTacticalFloorTexture(), TexturesDir + "/Tex_TacticalFloorGrid.png");

            var matFloor = SaveOrUpdateLitMaterial("Mat_RangeFloorLane", Palette.FromHex("#485058"), 0.04f, 0.20f, false, 0f, floorGridTex, new Vector2(18f, 24f));
            var matWalls = SaveOrUpdateLitMaterial("Mat_Walls_M1", Palette.Walls, 0.03f, 0.18f, false, 0f);
            var matProps = SaveOrUpdateLitMaterial("Mat_Props", Palette.Props, 0.03f, 0.20f, false, 0f);
            var matTrim = SaveOrUpdateLitMaterial("Mat_TrimDark", Palette.Gunmetal, 0.45f, 0.36f, false, 0f);
            var matAccent = SaveOrUpdateLitMaterial("Mat_AccentEmissive", Palette.HazardYellow, 0.05f, 0.22f, false, 0f);
            var matPlayerPrimary = SaveOrUpdateLitMaterial("Mat_PlayerPrimary", Palette.CharacterPrimary, 0.06f, 0.24f, false, 0f);
            var matPlayerSecondary = SaveOrUpdateLitMaterial("Mat_PlayerSecondary", Palette.CoyoteTan, 0.05f, 0.22f, false, 0f);
            var matCyanGlow = SaveOrUpdateLitMaterial("Mat_CyanGlow", Palette.NvgGreen, 0.18f, 0.45f, false, 0f);
            var matBarrelHazard = SaveOrUpdateLitMaterial("Mat_BarrelHazard", Palette.BarrelHazardRed, 0.18f, 0.34f, false, 0f);
            var matTargetPlate = SaveOrUpdateLitMaterial("Mat_RangeTargetPlate", Palette.FromHex("#E6E1D3"), 0.24f, 0.42f, false, 0f);
            var matTargetBullseye = SaveOrUpdateLitMaterial("Mat_RangeTargetBullseye", Palette.FromHex("#DC3E2B"), 0.12f, 0.36f, false, 0f);
            var matArmoredPlate = SaveOrUpdateLitMaterial("Mat_RangeArmoredPlate", Palette.FromHex("#3A414A"), 0.65f, 0.50f, false, 0f);
            var matStandPad = SaveOrUpdateLitMaterial("Mat_RangeStandPad", Palette.FromHex("#2B323A"), 0.35f, 0.55f, true, 0.35f);
            var matSkybox = SaveOrUpdateSkyboxMaterial("Mat_ArenaSkybox_Range", 1);

            EnsureAllMaterialsInstanced();
            var profile = ConfigureVolumeProfile(1);

            var scene = File.Exists(ShootingRangeScenePath)
                ? EditorSceneManager.OpenScene(ShootingRangeScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            ClearOldGeneratedRoots();
            DestroyAllNamed("ShootingRangeEnvironment");
            DestroyAllNamed("WeaponPreviewStudio");

            BuildOrLoadRangeDataAndAssets(out var weaponDefs, out var attachments, out var bouncySteelMat, out var previewRt);

            ConfigureEnvironmentLighting(matSkybox, profile, 1);
            var keyLightObj = GameObject.Find("Directional Light");
            if (keyLightObj != null && keyLightObj.TryGetComponent<Light>(out var keyLight))
            {
                keyLight.intensity = 2.05f;
            }
            var fillLightObj = GameObject.Find("DirectionalFillLight");
            if (fillLightObj != null && fillLightObj.TryGetComponent<Light>(out var fillLight))
            {
                fillLight.intensity = 0.95f;
            }
            var mainCam = ConfigureMainCamera();

            var env = new GameObject("ShootingRangeEnvironment");
            var envLayer = LayerMask.NameToLayer("Environment");
            if (envLayer < 0) envLayer = 0;

            BuildRangeArchitecture(env.transform, envLayer, matFloor, matWalls, matProps, matTrim, matAccent);
            BuildRangeArmoryBenches(env.transform, envLayer, meshes, matProps, matTrim, matStandPad);
            BuildRangeOpforShowcase(env.transform, envLayer, meshes, matProps, matTrim);
            BuildRangeControlConsole(env.transform, envLayer, meshes, matTrim, matProps);

            var barrelMats = new ArenaMaterialPack
            {
                BarrelHazard = matBarrelHazard,
                Trim = matTrim,
                Accent = matAccent
            };
            BuildRangeTargetLanes(env.transform, envLayer, matWalls, matTrim, matTargetPlate, matTargetBullseye, matArmoredPlate, barrelMats, bouncySteelMat, matAccent);
            BuildRangeLightingAndProbes(env.transform);
            BuildArenaNavMesh(env);

            var inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            var spawnPos = new Vector3(0f, 0.02f, -3.5f);
            var player = BuildPlayerRig(inputAsset, matPlayerPrimary, matPlayerSecondary, matCyanGlow, meshes, spawnPos);
            player.SetSpawnPosition(spawnPos);
            BuildCameraRig(player.transform, mainCam);

            var systemsRoot = new GameObject("GameSystems");
            var projPoolRoot = new GameObject("ProjectilePoolRoot").transform;
            projPoolRoot.SetParent(systemsRoot.transform, false);
            player.Weapon.BindReferences(player.transform.Find("VisualRoot/WeaponAnchor/MuzzlePoint"), player.Motion, projPoolRoot);

            var vfxPoolRoot = new GameObject("VFXPoolRoot").transform;
            vfxPoolRoot.SetParent(systemsRoot.transform, false);
            var textRoot = new GameObject("FloatingTextRoot").transform;
            textRoot.SetParent(systemsRoot.transform, false);

            systemsRoot.AddComponent<SaveManager>();
            var rangeAudio = systemsRoot.AddComponent<AudioManager>();
            var rangeAudioBank = AssetDatabase.LoadAssetAtPath<AudioBankSO>("Assets/Data/Audio/SO_AudioBank.asset");
            if (rangeAudioBank != null) rangeAudio.BindAudioBank(rangeAudioBank);
            var vfx = systemsRoot.AddComponent<VFXManager>();
            vfx.BindPoolRoot(vfxPoolRoot);

            var impulse = systemsRoot.AddComponent<CinemachineImpulseSource>();
            var feel = systemsRoot.AddComponent<FeelManager>();
            feel.BindComponents(impulse, textRoot);

            var ui = BuildGameCanvasAndUI(1, systemsRoot, uiSprites);
            systemsRoot.GetComponent<PerformanceMonitorHud>()?.SetDefaultVisible(true);
            player.Weapon.BindWeaponDefinitions(weaponDefs);
            BuildWeaponPreviewStudioAndHud(meshes, previewRt, uiSprites, matTrim, ui);

            var gm = systemsRoot.AddComponent<GameManager>();
            gm.ConfigureShootingRangeMode(true);
            var rangeCtrl = systemsRoot.AddComponent<ShootingRangeController>();
            rangeCtrl.BindAttachments(attachments);

            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ShootingRangeScenePath);
            RegisterSceneInBuildSettings(ShootingRangeScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ShootingRangeSceneBuilder] Built playable Shooting Range scene at " + ShootingRangeScenePath);
        }

        private static void BuildRangeArchitecture(
            Transform envRoot,
            int envLayer,
            Material matFloor,
            Material matWalls,
            Material matProps,
            Material matTrim,
            Material matAccent)
        {
            var archRoot = new GameObject("Architecture");
            archRoot.transform.SetParent(envRoot, false);

            // Floor Slab covering X: [-24, 24], Z: [-15.5, 56.5]
            CreateProBuilderCube("RangeFloor", archRoot.transform, new Vector3(0f, -0.2f, 20.5f), new Vector3(48f, 0.4f, 72f), Quaternion.identity, matFloor, addMeshCollider: true, layer: envLayer);

            // Perimeter walls + angled north bullet trap berm
            CreateProBuilderCube("Wall_NorthBackstop", archRoot.transform, new Vector3(0f, 2.25f, 54.5f), new Vector3(48f, 4.5f, 1.5f), Quaternion.identity, matWalls, addMeshCollider: true, layer: envLayer);
            CreateProBuilderCube("Backstop_SteelBerm", archRoot.transform, new Vector3(0f, 1.8f, 53.2f), new Vector3(46f, 3.8f, 0.4f), Quaternion.Euler(28f, 0f, 0f), matTrim, addMeshCollider: true, layer: envLayer);
            CreateProBuilderCube("Wall_South", archRoot.transform, new Vector3(0f, 2.0f, -13.5f), new Vector3(48f, 4.0f, 1.5f), Quaternion.identity, matWalls, addMeshCollider: true, layer: envLayer);
            CreateProBuilderCube("Wall_West", archRoot.transform, new Vector3(-22.5f, 2.0f, 20.5f), new Vector3(1.5f, 4.0f, 69.5f), Quaternion.identity, matWalls, addMeshCollider: true, layer: envLayer);
            CreateProBuilderCube("Wall_East", archRoot.transform, new Vector3(22.5f, 2.0f, 20.5f), new Vector3(1.5f, 4.0f, 69.5f), Quaternion.identity, matWalls, addMeshCollider: true, layer: envLayer);

            // Firing line hazard strip
            CreateProBuilderCube("FiringLineStrip", archRoot.transform, new Vector3(0f, 0.01f, 0f), new Vector3(38f, 0.02f, 0.25f), Quaternion.identity, matAccent, addMeshCollider: false, layer: envLayer);

            // 5 lane divider strips + low concrete booth piers
            float[] dividerX = { -15.5f, -6.5f, 2.5f, 10.5f, 19.5f };
            for (var i = 0; i < dividerX.Length; i++)
            {
                var x = dividerX[i];
                CreateProBuilderCube("LaneStripe_" + i, archRoot.transform, new Vector3(x, 0.01f, 26f), new Vector3(0.14f, 0.02f, 52f), Quaternion.identity, matAccent, addMeshCollider: false, layer: envLayer);
                CreateProBuilderCube("BoothPier_" + i, archRoot.transform, new Vector3(x, 0.525f, -0.8f), new Vector3(0.36f, 1.05f, 1.6f), Quaternion.identity, matProps, addMeshCollider: true, layer: envLayer);
            }

            // World-space distance markers
            int[] distances = { 10, 20, 30, 40, 50 };
            foreach (var dist in distances)
            {
                CreateWorldLabel(
                    "DistMarker_" + dist + "M",
                    archRoot.transform,
                    new Vector3(-6.5f, 0.03f, dist),
                    Quaternion.Euler(90f, 0f, 0f),
                    dist + "M",
                    5.5f,
                    new Vector2(6f, 2f),
                    Palette.HazardYellow);
            }

            // Lane headers near Z = 1.5f
            (float x, string title)[] laneHeaders =
            {
                (-11.0f, "LANE 1: CQB"),
                (-2.0f, "LANE 2: RIFLE"),
                (6.5f, "LANE 3: SNIPER PIERCE"),
                (15.0f, "LANE 4: ORDNANCE / AIRBURST")
            };
            for (var i = 0; i < laneHeaders.Length; i++)
            {
                CreateWorldLabel(
                    "LaneHeader_" + (i + 1),
                    archRoot.transform,
                    new Vector3(laneHeaders[i].x, 0.04f, 1.5f),
                    Quaternion.Euler(90f, 0f, 0f),
                    laneHeaders[i].title,
                    3.6f,
                    new Vector2(8.5f, 1.5f),
                    Palette.CharacterSecondary);
            }
        }

        private static void BuildRangeArmoryBenches(
            Transform envRoot,
            int envLayer,
            VanguardMeshPack meshes,
            Material matProps,
            Material matTrim,
            Material matStandPad)
        {
            var benchRoot = new GameObject("ArmoryBenches");
            benchRoot.transform.SetParent(envRoot, false);

            CreateProBuilderCube("WestBench", benchRoot.transform, new Vector3(-8.0f, 0.43f, -5.8f), new Vector3(12.8f, 0.86f, 1.1f), Quaternion.identity, matProps, addMeshCollider: true, layer: envLayer);
            CreateProBuilderCube("EastBench", benchRoot.transform, new Vector3(8.0f, 0.43f, -5.8f), new Vector3(12.8f, 0.86f, 1.1f), Quaternion.identity, matProps, addMeshCollider: true, layer: envLayer);

            float[] standX = { -13.0f, -10.4f, -7.8f, -5.2f, -2.6f, 2.6f, 5.2f, 7.8f, 10.4f, 13.0f };
            var prefabs = meshes.EditablePrefabs.PlayerWeaponPrefabs;
            Mesh[] fallbackMeshes =
            {
                meshes.WeaponPulseRifle, meshes.WeaponShotgun, meshes.WeaponRailgun, meshes.WeaponRocket, meshes.WeaponAN94,
                meshes.WeaponVectorSMG, meshes.WeaponM249, meshes.WeaponM32, meshes.WeaponM16A4, meshes.WeaponXM25
            };
            var weaponPropLayer = LayerMask.NameToLayer("WeaponProp");
            if (weaponPropLayer < 0) weaponPropLayer = 13;

            for (var i = 0; i < SaveManager.WeaponCount; i++)
            {
                var standGo = new GameObject($"WeaponStand_{i}_{RangeWeaponShortLabels[i]}");
                standGo.transform.SetParent(benchRoot.transform, false);
                standGo.transform.localPosition = new Vector3(standX[i], 0f, -5.8f);

                var padGo = CreateProBuilderCube("StandPad", standGo.transform, new Vector3(0f, 0.88f, 0f), new Vector3(1.15f, 0.04f, 0.65f), Quaternion.identity, matStandPad, addMeshCollider: false, layer: weaponPropLayer, isStatic: false);
                var accentRenderer = padGo.GetComponent<MeshRenderer>();

                var displayPivot = new GameObject("DisplayPivot").transform;
                displayPivot.SetParent(standGo.transform, false);
                displayPivot.localPosition = new Vector3(0f, 1.12f, 0f);
                displayPivot.localRotation = Quaternion.Euler(0f, 90f, 0f);
                displayPivot.localScale = Vector3.one * 1.35f;

                var prefabAsset = prefabs != null && i < prefabs.Length ? prefabs[i] : null;
                InstantiateDisplayWeaponVisual(prefabAsset, fallbackMeshes[i], matTrim, displayPivot, weaponPropLayer, $"Display_{RangeWeaponShortLabels[i]}");

                CreateWorldLabel(
                    "Plaque",
                    standGo.transform,
                    new Vector3(0f, 0.91f, 0.42f),
                    Quaternion.Euler(65f, 0f, 0f),
                    $"[{RangeWeaponHotkeys[i]}] {RangeWeaponShortLabels[i]}",
                    2.15f,
                    new Vector2(2.4f, 0.7f),
                    Palette.Accent);

                var pickupStand = standGo.AddComponent<WeaponPickupStand>();
                pickupStand.Configure(i, RangeWeaponShortLabels[i], RangeWeaponHotkeys[i], displayPivot, accentRenderer, 2.4f);
            }
        }

        private static void BuildRangeOpforShowcase(
            Transform envRoot,
            int envLayer,
            VanguardMeshPack meshes,
            Material matProps,
            Material matTrim)
        {
            var rackRoot = new GameObject("OpforShowcaseRack");
            rackRoot.transform.SetParent(envRoot, false);

            CreateProBuilderCube("OpforBench", rackRoot.transform, new Vector3(0f, 0.43f, -10.2f), new Vector3(10.2f, 0.86f, 1.1f), Quaternion.identity, matProps, addMeshCollider: true, layer: envLayer);

            var weaponPropLayer = LayerMask.NameToLayer("WeaponProp");
            if (weaponPropLayer < 0) weaponPropLayer = 13;

            (float x, string label, GameObject prefab, Mesh fallback)[] opforItems =
            {
                (-3.6f, "OPFOR AK-74", meshes.EditablePrefabs.Ak74Prefab, meshes.WeaponAK74),
                (0.0f, "OPFOR PKM", meshes.EditablePrefabs.PkmPrefab, meshes.WeaponPKM),
                (3.6f, "OPFOR SNIPER", meshes.EditablePrefabs.SniperPrefab, meshes.SniperRifle)
            };

            for (var i = 0; i < opforItems.Length; i++)
            {
                var item = opforItems[i];
                var slotGo = new GameObject(item.label.Replace(' ', '_'));
                slotGo.transform.SetParent(rackRoot.transform, false);
                slotGo.transform.localPosition = new Vector3(item.x, 0f, -10.2f);

                CreateProBuilderCube("RackMount", slotGo.transform, new Vector3(0f, 0.88f, 0f), new Vector3(1.25f, 0.04f, 0.65f), Quaternion.identity, matTrim, addMeshCollider: false, layer: weaponPropLayer);

                var pivot = new GameObject("DisplayPivot").transform;
                pivot.SetParent(slotGo.transform, false);
                pivot.localPosition = new Vector3(0f, 1.12f, 0f);
                pivot.localRotation = Quaternion.Euler(0f, 90f, 0f);
                pivot.localScale = Vector3.one * 1.35f;

                InstantiateDisplayWeaponVisual(item.prefab, item.fallback, matTrim, pivot, weaponPropLayer, item.label);

                CreateWorldLabel(
                    "OpforPlaque",
                    slotGo.transform,
                    new Vector3(0f, 0.91f, 0.42f),
                    Quaternion.Euler(65f, 0f, 0f),
                    item.label,
                    2.05f,
                    new Vector2(3.0f, 0.7f),
                    Palette.CharacterSecondary);
            }
        }

        private static void BuildRangeControlConsole(
            Transform envRoot,
            int envLayer,
            VanguardMeshPack meshes,
            Material matTrim,
            Material matProps)
        {
            var consoleGo = new GameObject("RangeControlConsole");
            consoleGo.transform.SetParent(envRoot, false);
            consoleGo.transform.localPosition = new Vector3(0f, 0f, -8.0f);

            CreateProBuilderCube("Pedestal", consoleGo.transform, new Vector3(0f, 0.43f, 0f), new Vector3(0.95f, 0.86f, 0.95f), Quaternion.identity, matTrim, addMeshCollider: true, layer: envLayer);

            if (meshes.PropSabotageTerminal != null)
            {
                var terminalGo = new GameObject("TerminalVisual");
                terminalGo.transform.SetParent(consoleGo.transform, false);
                terminalGo.transform.localPosition = new Vector3(0f, 0.86f, 0f);
                terminalGo.transform.localScale = Vector3.one * 0.72f;
                terminalGo.layer = envLayer;
                terminalGo.AddComponent<MeshFilter>().sharedMesh = meshes.PropSabotageTerminal;
                terminalGo.AddComponent<MeshRenderer>().sharedMaterial = matProps;
            }

            CreateWorldLabel(
                "ResetLabel",
                consoleGo.transform,
                new Vector3(0f, 2.15f, 0f),
                Quaternion.Euler(35f, 0f, 0f),
                "[T] RESET RANGE",
                2.2f,
                new Vector2(3.4f, 0.8f),
                Palette.C4Amber);
        }

        private static void BuildRangeTargetLanes(
            Transform envRoot,
            int envLayer,
            Material matWalls,
            Material matTrim,
            Material matPlate,
            Material matBullseye,
            Material matArmored,
            ArenaMaterialPack barrelMats,
            PhysicsMaterial bouncySteelMat,
            Material matAccent)
        {
            var lanesRoot = new GameObject("TargetLanes");
            lanesRoot.transform.SetParent(envRoot, false);

            // Lane 1 (CQB, X ~ -11) + HingeJoint Swinging Steel Pendulum
            BuildRangeTarget(lanesRoot.transform, "Lane1_CQB_A", new Vector3(-13.0f, 0f, 8f), 80f, 0f, 0f, 0f, "CQB 8M", false, matTrim, matPlate, matBullseye, matArmored);
            BuildRangeTarget(lanesRoot.transform, "Lane1_CQB_B", new Vector3(-11.0f, 0f, 12f), 80f, 0f, 0f, 0f, "CQB 12M", false, matTrim, matPlate, matBullseye, matArmored);
            BuildRangeTarget(lanesRoot.transform, "Lane1_CQB_C", new Vector3(-9.0f, 0f, 16f), 80f, 0f, 0f, 0f, "CQB 16M", false, matTrim, matPlate, matBullseye, matArmored);
            BuildRangeTarget(lanesRoot.transform, "Lane1_Mover", new Vector3(-11.0f, 0f, 14f), 100f, 2.8f, 2.3f, 0f, "MOVER", false, matTrim, matPlate, matBullseye, matArmored);
            CreateProBuilderCube("Lane1_Cover", lanesRoot.transform, new Vector3(-11.0f, 0.525f, 19.0f), new Vector3(2.8f, 1.05f, 0.45f), Quaternion.identity, matWalls, addMeshCollider: true, layer: envLayer);
            BuildRangeTarget(lanesRoot.transform, "Lane1_BehindCover", new Vector3(-11.0f, 0f, 21.2f), 100f, 0f, 0f, 0f, "PEEK", false, matTrim, matPlate, matBullseye, matArmored);
            BuildSwingingPendulum(lanesRoot.transform, new Vector3(-13.2f, 0f, 10.5f), envLayer, bouncySteelMat, matTrim, matPlate, matAccent);

            // Lane 2 (Rifle & Sustained Fire, X ~ -2)
            BuildRangeTarget(lanesRoot.transform, "Lane2_Rifle_10M", new Vector3(-3.5f, 0f, 10f), 100f, 0f, 0f, 0f, "10M", false, matTrim, matPlate, matBullseye, matArmored);
            BuildRangeTarget(lanesRoot.transform, "Lane2_Rifle_20M", new Vector3(-2.0f, 0f, 20f), 120f, 0f, 0f, 0f, "20M", false, matTrim, matPlate, matBullseye, matArmored);
            BuildRangeTarget(lanesRoot.transform, "Lane2_Rifle_30M", new Vector3(-0.5f, 0f, 30f), 150f, 0f, 0f, 0f, "30M", false, matTrim, matPlate, matBullseye, matArmored);
            BuildRangeTarget(lanesRoot.transform, "Lane2_Mover", new Vector3(-2.0f, 0f, 24f), 120f, 3.0f, 1.9f, 1.1f, "STRAFE", false, matTrim, matPlate, matBullseye, matArmored);
            BuildRangeTarget(lanesRoot.transform, "Lane2_Armored", new Vector3(-2.0f, 0f, 36f), 300f, 0f, 0f, 0f, "ARMORED 300", true, matTrim, matPlate, matBullseye, matArmored);

            // Lane 3 (Sniper & Penetration, X ~ +6.5)
            BuildRangeTarget(lanesRoot.transform, "Lane3_Pierce_1", new Vector3(6.5f, 0f, 18f), 80f, 0f, 0f, 0f, "PIERCE 1", false, matTrim, matPlate, matBullseye, matArmored);
            BuildRangeTarget(lanesRoot.transform, "Lane3_Pierce_2", new Vector3(6.5f, 0f, 22f), 80f, 0f, 0f, 0f, "PIERCE 2", false, matTrim, matPlate, matBullseye, matArmored);
            BuildRangeTarget(lanesRoot.transform, "Lane3_Pierce_3", new Vector3(6.5f, 0f, 26f), 80f, 0f, 0f, 0f, "PIERCE 3", false, matTrim, matPlate, matBullseye, matArmored);
            BuildRangeTarget(lanesRoot.transform, "Lane3_Long_38M", new Vector3(5.5f, 0f, 38f), 100f, 0f, 0f, 0f, "38M", false, matTrim, matPlate, matBullseye, matArmored);
            BuildRangeTarget(lanesRoot.transform, "Lane3_Long_48M", new Vector3(7.5f, 0f, 48f), 100f, 0f, 0f, 0f, "48M", false, matTrim, matPlate, matBullseye, matArmored);

            // Lane 4 (Ordnance / Airburst / Ricochet / Physics Pyramid, X ~ +15)
            BuildPhysicsCratePyramid(lanesRoot.transform, new Vector3(12.5f, 0f, 10.5f), bouncySteelMat, matWalls, matAccent);
            ProBuilderKitBuilder.BuildExplosiveBarrel(lanesRoot.transform, "RangeBarrel_ClusterA_1", new Vector3(13.5f, 0f, 14.0f), barrelMats);
            ProBuilderKitBuilder.BuildExplosiveBarrel(lanesRoot.transform, "RangeBarrel_ClusterA_2", new Vector3(15.0f, 0f, 14.8f), barrelMats);
            ProBuilderKitBuilder.BuildExplosiveBarrel(lanesRoot.transform, "RangeBarrel_ClusterA_3", new Vector3(16.5f, 0f, 14.0f), barrelMats);

            CreateProBuilderCube("Lane4_RicochetBaffle", lanesRoot.transform, new Vector3(18.2f, 1.1f, 21.0f), new Vector3(0.45f, 2.2f, 4.6f), Quaternion.Euler(0f, 45f, 0f), matTrim, addMeshCollider: true, layer: envLayer);
            CreateProBuilderCube("Lane4_AirburstBunker", lanesRoot.transform, new Vector3(15.0f, 0.575f, 20.0f), new Vector3(4.2f, 1.15f, 0.5f), Quaternion.identity, matWalls, addMeshCollider: true, layer: envLayer);
            BuildRangeTarget(lanesRoot.transform, "Lane4_Airburst_L", new Vector3(14.0f, 0f, 22.3f), 90f, 0f, 0f, 0f, "AIRBURST", false, matTrim, matPlate, matBullseye, matArmored);
            BuildRangeTarget(lanesRoot.transform, "Lane4_Airburst_R", new Vector3(16.0f, 0f, 22.3f), 90f, 0f, 0f, 0f, "AIRBURST", false, matTrim, matPlate, matBullseye, matArmored);

            ProBuilderKitBuilder.BuildExplosiveBarrel(lanesRoot.transform, "RangeBarrel_ClusterB_1", new Vector3(14.0f, 0f, 27.0f), barrelMats);
            ProBuilderKitBuilder.BuildExplosiveBarrel(lanesRoot.transform, "RangeBarrel_ClusterB_2", new Vector3(15.5f, 0f, 28.0f), barrelMats);
            ProBuilderKitBuilder.BuildExplosiveBarrel(lanesRoot.transform, "RangeBarrel_ClusterB_3", new Vector3(17.0f, 0f, 27.0f), barrelMats);
        }

        private static void BuildRangeTarget(
            Transform parent,
            string name,
            Vector3 pos,
            float hp,
            float moveAmp,
            float moveSpeed,
            float movePhase,
            string label,
            bool armored,
            Material steelMat,
            Material plateMat,
            Material bullseyeMat,
            Material armoredMat)
        {
            var destructibleLayer = LayerMask.NameToLayer("Destructible");
            if (destructibleLayer < 0) destructibleLayer = 11;

            var root = new GameObject(name)
            {
                tag = "Destructible",
                layer = destructibleLayer
            };
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;

            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.95f, 0f);
            box.size = new Vector3(0.82f, 1.65f, 0.30f);

            CreateProBuilderCube("BaseStand", root.transform, new Vector3(0f, 0.075f, 0f), new Vector3(0.88f, 0.15f, 0.48f), Quaternion.identity, steelMat, addMeshCollider: false, layer: destructibleLayer, isStatic: false, tag: "Destructible");

            var pivot = new GameObject("TargetPivot");
            pivot.transform.SetParent(root.transform, false);
            pivot.transform.localPosition = new Vector3(0f, 0.15f, 0f);
            pivot.layer = destructibleLayer;
            pivot.tag = "Destructible";

            var bodyMat = armored ? armoredMat : plateMat;
            var torso = CreateProBuilderCube("TorsoPlate", pivot.transform, new Vector3(0f, 0.625f, 0f), new Vector3(0.72f, 1.25f, 0.12f), Quaternion.identity, bodyMat, addMeshCollider: false, layer: destructibleLayer, isStatic: false, tag: "Destructible");
            var head = CreateProBuilderCube("HeadPlate", pivot.transform, new Vector3(0f, 1.42f, 0f), new Vector3(0.34f, 0.34f, 0.12f), Quaternion.identity, bodyMat, addMeshCollider: false, layer: destructibleLayer, isStatic: false, tag: "Destructible");
            var bullseye = CreateProBuilderCube("Bullseye", pivot.transform, new Vector3(0f, 0.72f, -0.02f), new Vector3(0.28f, 0.28f, 0.14f), Quaternion.identity, bullseyeMat, addMeshCollider: false, layer: destructibleLayer, isStatic: false, tag: "Destructible");
            var torsoLod1 = CreateProBuilderCube("TorsoLOD1", pivot.transform, new Vector3(0f, 0.72f, 0f), new Vector3(0.72f, 1.44f, 0.12f), Quaternion.identity, bodyMat, addMeshCollider: false, layer: destructibleLayer, isStatic: false, tag: "Destructible");

            var torsoMr = torso.GetComponent<MeshRenderer>();
            var headMr = head.GetComponent<MeshRenderer>();
            var bullseyeMr = bullseye.GetComponent<MeshRenderer>();
            var lod1Mr = torsoLod1.GetComponent<MeshRenderer>();
            Renderer[] lod0Renderers = { torsoMr, headMr, bullseyeMr };
            var lodGroup = pivot.AddComponent<LODGroup>();
            lodGroup.SetLODs(new[]
            {
                new LOD(0.12f, lod0Renderers),
                new LOD(0.03f, new Renderer[] { lod1Mr })
            });
            lodGroup.RecalculateBounds();

            CreateWorldLabel(
                "TargetLabel",
                root.transform,
                new Vector3(0f, 0.18f, -0.34f),
                Quaternion.Euler(65f, 0f, 0f),
                label,
                2.0f,
                new Vector2(3.0f, 0.6f),
                armored ? Palette.C4Amber : Palette.CharacterSecondary);

            var comp = root.AddComponent<ShootingRangeTarget>();
            MeshRenderer[] allPlateRenderers = { torsoMr, headMr, bullseyeMr, lod1Mr };
            comp.Configure(pivot.transform, box, allPlateRenderers, hp, 3f, moveAmp, moveSpeed, movePhase, label);
        }

        private static void BuildOrLoadRangeDataAndAssets(
            out WeaponDefinitionSO[] weaponDefs,
            out WeaponAttachmentSO[] attachments,
            out PhysicsMaterial bouncySteelMat,
            out RenderTexture previewRt)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Data")) AssetDatabase.CreateFolder("Assets", "Data");
            if (!AssetDatabase.IsValidFolder("Assets/Data/Weapons")) AssetDatabase.CreateFolder("Assets/Data", "Weapons");
            if (!AssetDatabase.IsValidFolder("Assets/Data/Attachments")) AssetDatabase.CreateFolder("Assets/Data", "Attachments");
            if (!AssetDatabase.IsValidFolder("Assets/Physics")) AssetDatabase.CreateFolder("Assets", "Physics");

            weaponDefs = new WeaponDefinitionSO[SaveManager.WeaponCount];
            int[] caps = { 30, 8, 12, 4, 30, 30, 100, 6, 30, 6 };
            float[] reloads = { 1.15f, 1.35f, 1.25f, 1.55f, 1.20f, 0.92f, 2.15f, 1.80f, 1.10f, 1.45f };
            float[] intervals = { 0.095f, 0.48f, 0.44f, 0.68f, 0.130f, 0.050f, 0.082f, 0.46f, 0.24f, 0.42f };
            float[] damages = { 22f, 21f, 102f, 155f, 24f, 18f, 27f, 108f, 34f, 94f };
            int[] pellets = { 1, 8, 1, 1, 1, 1, 1, 1, 1, 1 };
            float[] speeds = { 38f, 35f, 64f, 19f, 46f, 36f, 42f, 23f, 54f, 34f };
            float[] spreads = { 1.35f, 1.75f, 0.20f, 0.65f, 0.90f, 2.10f, 2.40f, 0.80f, 0.40f, 0.30f };
            float[] moveMults = { 1.0f, 1.02f, 1.0f, 0.94f, 1.0f, 1.14f, 0.91f, 0.95f, 1.0f, 0.96f };
            string[] calibers = { "5.56x45 NATO", "12G Buckshot", "7.62x51 AP", "85mm PG-7V", "5.45x39 2X", ".45 ACP", "5.56x45 SAW", "40mm Rotary", "5.56x45 Burst", "25mm Smart" };
            int[] costs = { 0, 150, 260, 420, 160, 220, 380, 500, 200, 460 };
            float[] blastRadii = { 0f, 0f, 0f, 3.50f, 0f, 0f, 0f, 3.65f, 0f, 3.15f };
            float[] proxRadii = { 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 2.35f };
            ReloadStyle[] styles =
            {
                ReloadStyle.DetachableBoxMag, ReloadStyle.ShellByShellShotgun, ReloadStyle.DetachableBoxMag, ReloadStyle.FrontLoadedRocket, ReloadStyle.DetachableBoxMag,
                ReloadStyle.DetachableBoxMag, ReloadStyle.BeltFedBoxLmg, ReloadStyle.SwingOutCylinder, ReloadStyle.DetachableBoxMag, ReloadStyle.DetachableBoxMag
            };

            for (var i = 0; i < SaveManager.WeaponCount; i++)
            {
                var path = $"Assets/Data/Weapons/SO_Weapon_{i}.asset";
                var def = AssetDatabase.LoadAssetAtPath<WeaponDefinitionSO>(path);
                if (def == null)
                {
                    def = ScriptableObject.CreateInstance<WeaponDefinitionSO>();
                    AssetDatabase.CreateAsset(def, path);
                }
                def.weaponId = i;
                def.weaponType = (WeaponType)i;
                def.displayName = RangeWeaponShortLabels[i];
                def.caliberLabel = calibers[i];
                def.reloadStyle = styles[i];
                def.magazineCapacity = caps[i];
                def.reloadDuration = reloads[i];
                def.fireInterval = intervals[i];
                def.damage = damages[i];
                def.projectilesPerShot = pellets[i];
                def.projectileSpeed = speeds[i];
                def.baseSpreadDeg = spreads[i];
                def.moveSpeedMultiplier = moveMults[i];
                def.unlockCostCredits = costs[i];
                def.explosionRadius = blastRadii[i];
                def.proximityAirburstRadius = proxRadii[i];
                EditorUtility.SetDirty(def);
                weaponDefs[i] = def;
            }

            (string file, string title, AttachmentKind kind, float dmg, float spr, float intv, float spd, float cap, float rel, float mov)[] attSpecs =
            {
                ("SO_Attach_Suppressor", "Tactical Suppressor", AttachmentKind.Suppressor, 0.95f, 0.72f, 1f, 1.08f, 1f, 1f, 1f),
                ("SO_Attach_HeavyBarrel", "Heavy Rifled Barrel", AttachmentKind.HeavyBarrel, 1.18f, 1.10f, 1f, 1.15f, 1f, 1f, 1f),
                ("SO_Attach_ExtendedMag", "Extended Mag Well", AttachmentKind.ExtendedMag, 1f, 1f, 1f, 1f, 1.35f, 1.10f, 1f),
                ("SO_Attach_TacticalGrip", "Vertical Angled Grip", AttachmentKind.TacticalGrip, 1f, 0.65f, 1f, 1f, 1f, 1f, 1.05f),
                ("SO_Attach_MatchTrigger", "Match Competition Trigger", AttachmentKind.MatchTrigger, 1f, 1f, 0.86f, 1f, 1f, 1f, 1f)
            };

            attachments = new WeaponAttachmentSO[attSpecs.Length];
            for (var i = 0; i < attSpecs.Length; i++)
            {
                var spec = attSpecs[i];
                var path = $"Assets/Data/Attachments/{spec.file}.asset";
                var att = AssetDatabase.LoadAssetAtPath<WeaponAttachmentSO>(path);
                if (att == null)
                {
                    att = ScriptableObject.CreateInstance<WeaponAttachmentSO>();
                    AssetDatabase.CreateAsset(att, path);
                }
                att.attachmentName = spec.title;
                att.kind = spec.kind;
                att.damageMultiplier = spec.dmg;
                att.spreadMultiplier = spec.spr;
                att.fireIntervalMultiplier = spec.intv;
                att.projectileSpeedMultiplier = spec.spd;
                att.magCapacityMultiplier = spec.cap;
                att.reloadDurationMultiplier = spec.rel;
                att.moveSpeedMultiplier = spec.mov;
                EditorUtility.SetDirty(att);
                attachments[i] = att;
            }

            const string physMatPath = "Assets/Physics/PM_BouncySteel.physicMaterial";
            bouncySteelMat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(physMatPath);
            if (bouncySteelMat == null)
            {
                bouncySteelMat = new PhysicsMaterial("PM_BouncySteel");
                AssetDatabase.CreateAsset(bouncySteelMat, physMatPath);
            }
            bouncySteelMat.bounciness = 0.52f;
            bouncySteelMat.dynamicFriction = 0.35f;
            bouncySteelMat.staticFriction = 0.40f;
            bouncySteelMat.bounceCombine = PhysicsMaterialCombine.Maximum;
            EditorUtility.SetDirty(bouncySteelMat);

            const string rtPath = TexturesDir + "/RT_WeaponPreview.renderTexture";
            previewRt = AssetDatabase.LoadAssetAtPath<RenderTexture>(rtPath);
            if (previewRt == null)
            {
                previewRt = new RenderTexture(512, 256, 16, RenderTextureFormat.ARGB32)
                {
                    name = "RT_WeaponPreview",
                    filterMode = FilterMode.Bilinear
                };
                AssetDatabase.CreateAsset(previewRt, rtPath);
            }

            AssetDatabase.SaveAssets();
        }

        private static void BuildSwingingPendulum(
            Transform parent,
            Vector3 pos,
            int envLayer,
            PhysicsMaterial bouncyMat,
            Material trimMat,
            Material plateMat,
            Material accentMat)
        {
            var destructibleLayer = LayerMask.NameToLayer("Destructible");
            if (destructibleLayer < 0) destructibleLayer = 11;

            var root = new GameObject("Lane1_PendulumAssembly");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;

            // Static support gantry
            CreateProBuilderCube("GantryPostL", root.transform, new Vector3(-0.85f, 1.65f, 0f), new Vector3(0.18f, 3.3f, 0.18f), Quaternion.identity, trimMat, addMeshCollider: true, layer: envLayer);
            CreateProBuilderCube("GantryPostR", root.transform, new Vector3(0.85f, 1.65f, 0f), new Vector3(0.18f, 3.3f, 0.18f), Quaternion.identity, trimMat, addMeshCollider: true, layer: envLayer);
            CreateProBuilderCube("GantryCrossbar", root.transform, new Vector3(0f, 3.22f, 0f), new Vector3(1.9f, 0.18f, 0.18f), Quaternion.identity, trimMat, addMeshCollider: true, layer: envLayer);

            var anchorGo = new GameObject("PendulumAnchor");
            anchorGo.transform.SetParent(root.transform, false);
            anchorGo.transform.localPosition = new Vector3(0f, 3.1f, 0f);
            var anchorRb = anchorGo.AddComponent<Rigidbody>();
            anchorRb.isKinematic = true;
            anchorRb.useGravity = false;

            var bladeGo = new GameObject("PendulumBlade")
            {
                tag = "Destructible",
                layer = destructibleLayer
            };
            bladeGo.transform.SetParent(root.transform, false);
            bladeGo.transform.localPosition = new Vector3(0f, 1.55f, 0f);

            var boxCol = bladeGo.AddComponent<BoxCollider>();
            boxCol.center = new Vector3(0f, -0.35f, 0f);
            boxCol.size = new Vector3(0.86f, 0.92f, 0.16f);
            boxCol.sharedMaterial = bouncyMat;

            var bladeRb = bladeGo.AddComponent<Rigidbody>();
            bladeRb.mass = 4.5f;
            bladeRb.linearDamping = 0.18f;
            bladeRb.angularDamping = 0.25f;

            var hinge = bladeGo.AddComponent<HingeJoint>();
            hinge.connectedBody = anchorRb;
            hinge.anchor = new Vector3(0f, 1.55f, 0f);
            hinge.axis = Vector3.right;
            hinge.useLimits = true;
            hinge.limits = new JointLimits { min = -85f, max = 85f };

            CreateProBuilderCube("PendulumRod", bladeGo.transform, new Vector3(0f, 0.65f, 0f), new Vector3(0.08f, 1.8f, 0.08f), Quaternion.identity, trimMat, addMeshCollider: false, layer: destructibleLayer, isStatic: false, tag: "Destructible");
            CreateProBuilderCube("PendulumSteelPlate", bladeGo.transform, new Vector3(0f, -0.35f, 0f), new Vector3(0.82f, 0.88f, 0.12f), Quaternion.identity, plateMat, addMeshCollider: false, layer: destructibleLayer, isStatic: false, tag: "Destructible");
            CreateProBuilderCube("PendulumStripe", bladeGo.transform, new Vector3(0f, -0.35f, -0.02f), new Vector3(0.32f, 0.32f, 0.14f), Quaternion.identity, accentMat, addMeshCollider: false, layer: destructibleLayer, isStatic: false, tag: "Destructible");

            var physProp = bladeGo.AddComponent<PhysicsRangeProp>();
            physProp.Configure(bladeRb, 12f, "PENDULUM");
        }

        private static void BuildPhysicsCratePyramid(
            Transform parent,
            Vector3 origin,
            PhysicsMaterial bouncyMat,
            Material crateMat,
            Material stripeMat)
        {
            var destructibleLayer = LayerMask.NameToLayer("Destructible");
            if (destructibleLayer < 0) destructibleLayer = 11;

            var pyramidRoot = new GameObject("Lane4_PhysicsPyramid");
            pyramidRoot.transform.SetParent(parent, false);
            pyramidRoot.transform.localPosition = origin;

            Vector3[] crateOffsets =
            {
                new(-0.44f, 0.36f, 0f),
                new(0.44f, 0.36f, 0f),
                new(0f, 1.08f, 0f)
            };

            for (var i = 0; i < crateOffsets.Length; i++)
            {
                var crateGo = CreateProBuilderCube(
                    $"RangePhysicsCrate_{i}",
                    pyramidRoot.transform,
                    crateOffsets[i],
                    new Vector3(0.72f, 0.72f, 0.72f),
                    Quaternion.identity,
                    crateMat,
                    addMeshCollider: false,
                    layer: destructibleLayer,
                    isStatic: false,
                    tag: "Destructible");

                var boxCol = crateGo.AddComponent<BoxCollider>();
                boxCol.sharedMaterial = bouncyMat;

                CreateProBuilderCube("CrateBand", crateGo.transform, Vector3.zero, new Vector3(0.74f, 0.14f, 0.74f), Quaternion.identity, stripeMat, addMeshCollider: false, layer: destructibleLayer, isStatic: false, tag: "Destructible");

                var rb = crateGo.AddComponent<Rigidbody>();
                rb.mass = 2.5f;
                rb.linearDamping = 0.25f;
                rb.angularDamping = 0.35f;

                var prop = crateGo.AddComponent<PhysicsRangeProp>();
                prop.Configure(rb, 11f, $"CRATE_{i + 1}");
            }
        }

        private static void BuildRangeLightingAndProbes(Transform envRoot)
        {
            var lightingRoot = new GameObject("RangeLightingAndProbes");
            lightingRoot.transform.SetParent(envRoot, false);

            (string name, Vector3 pos, float range, float intensity, Color col)[] bayLights =
            {
                ("RangeBayLight_Bench", new Vector3(0f, 4.5f, -5.5f), 26f, 16f, Palette.SodiumAmber),
                ("RangeBayLight_Mid", new Vector3(0f, 5.0f, 16.0f), 30f, 18f, Palette.KeyLightWarm),
                ("RangeBayLight_Long", new Vector3(0f, 5.5f, 38.0f), 32f, 18f, Palette.KeyLightWarm)
            };

            for (var i = 0; i < bayLights.Length; i++)
            {
                var b = bayLights[i];
                var lGo = new GameObject(b.name);
                lGo.transform.SetParent(lightingRoot.transform, false);
                lGo.transform.localPosition = b.pos;
                var lt = lGo.AddComponent<Light>();
                lt.type = LightType.Point;
                lt.range = b.range;
                lt.intensity = b.intensity;
                lt.color = b.col;
                lt.shadows = LightShadows.None;
            }

            var probeGroupGo = new GameObject("RangeLightProbes");
            probeGroupGo.transform.SetParent(lightingRoot.transform, false);
            var probeGroup = probeGroupGo.AddComponent<LightProbeGroup>();
            var probePositions = new List<Vector3>(24);
            float[] xs = { -16f, 0f, 16f };
            float[] ys = { 0.8f, 3.2f };
            float[] zs = { -8f, 10f, 30f, 48f };
            foreach (var z in zs)
            {
                foreach (var y in ys)
                {
                    foreach (var x in xs)
                    {
                        probePositions.Add(new Vector3(x, y, z));
                    }
                }
            }
            probeGroup.probePositions = probePositions.ToArray();

            var reflGo = new GameObject("RangeReflectionProbe");
            reflGo.transform.SetParent(lightingRoot.transform, false);
            reflGo.transform.localPosition = new Vector3(0f, 4.5f, 20f);
            var refl = reflGo.AddComponent<ReflectionProbe>();
            refl.mode = ReflectionProbeMode.Realtime;
            refl.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            refl.size = new Vector3(48f, 12f, 72f);
            refl.intensity = 0.85f;
        }

        private static void BuildWeaponPreviewStudioAndHud(
            VanguardMeshPack meshes,
            RenderTexture previewRt,
            UiSpritePack s,
            Material fallbackMat,
            UIManager ui)
        {
            var weaponPropLayer = LayerMask.NameToLayer("WeaponProp");
            if (weaponPropLayer < 0) weaponPropLayer = 13;

            var studioGo = new GameObject("WeaponPreviewStudio");
            studioGo.transform.position = new Vector3(0f, -40f, 0f);

            var pivotGo = new GameObject("TurntablePivot");
            pivotGo.transform.SetParent(studioGo.transform, false);

            var camGo = new GameObject("WeaponPreviewCamera");
            camGo.transform.SetParent(studioGo.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0.24f, -1.45f);
            camGo.transform.LookAt(pivotGo.transform.position, Vector3.up);
            var cam = camGo.AddComponent<UnityEngine.Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.FromHex("#12171D");
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 10f;
            cam.cullingMask = 1 << weaponPropLayer;
            cam.targetTexture = previewRt;
            cam.depth = -5f;
            var previewUrpCam = camGo.GetOrAddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            previewUrpCam.renderPostProcessing = false;

            var lightGo = new GameObject("PreviewStudioLight");
            lightGo.transform.SetParent(studioGo.transform, false);
            lightGo.transform.localPosition = new Vector3(1.1f, 1.4f, -1.2f);
            var lt = lightGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.range = 8f;
            lt.intensity = 12f;
            lt.color = Palette.KeyLightWarm;
            lt.cullingMask = 1 << weaponPropLayer;
            lt.shadows = LightShadows.None;

            var prefabs = meshes.EditablePrefabs.PlayerWeaponPrefabs;
            Mesh[] fallbackMeshes =
            {
                meshes.WeaponPulseRifle, meshes.WeaponShotgun, meshes.WeaponRailgun, meshes.WeaponRocket, meshes.WeaponAN94,
                meshes.WeaponVectorSMG, meshes.WeaponM249, meshes.WeaponM32, meshes.WeaponM16A4, meshes.WeaponXM25
            };

            var displayModels = new GameObject[SaveManager.WeaponCount];
            for (var i = 0; i < SaveManager.WeaponCount; i++)
            {
                var slotHolder = new GameObject($"PreviewModel_{i}_{RangeWeaponShortLabels[i]}");
                slotHolder.transform.SetParent(pivotGo.transform, false);
                slotHolder.transform.localPosition = new Vector3(-0.22f, -0.05f, 0f);
                slotHolder.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                slotHolder.transform.localScale = Vector3.one * 1.35f;

                var prefabAsset = prefabs != null && i < prefabs.Length ? prefabs[i] : null;
                InstantiateDisplayWeaponVisual(prefabAsset, fallbackMeshes[i], fallbackMat, slotHolder.transform, weaponPropLayer, slotHolder.name);
                slotHolder.SetActive(i == 0);
                displayModels[i] = slotHolder;
            }

            RawImage rawPreview = null;
            if (ui != null)
            {
                var hudPanel = ui.transform.parent != null ? GameObject.Find("GameCanvas/HUDPanel")?.transform : null;
                if (hudPanel == null) hudPanel = Object.FindAnyObjectByType<Canvas>()?.transform.Find("HUDPanel");
                if (hudPanel != null)
                {
                    var cardRt = CreateTacticalPanel(
                        "WeaponPreviewCard",
                        hudPanel,
                        new Vector2(1f, 0f),
                        new Vector2(1f, 0f),
                        new Vector2(-20f, 188f),
                        new Vector2(210f, 112f),
                        s.Chamfer,
                        s.TacticalBorder,
                        Palette.WithAlpha(Palette.PanelSurface, 0.86f),
                        Palette.WithAlpha(Palette.CharacterSecondary, 0.18f),
                        out _,
                        false);
                    cardRt.pivot = new Vector2(1f, 0f);
                    cardRt.anchoredPosition = new Vector2(-20f, 188f);

                    CreateImage("PreviewAccentTop", cardRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -1f), new Vector2(-16f, 2f), s.Solid, Palette.WithAlpha(Palette.M3HeliosCoreCyan, 0.72f), false);
                    var hdr = CreateStyledText("PreviewCardHeader", cardRt, "3D ARSENAL VIEW [RT]", 10.5f, FontStyles.Bold, 0.9f, Palette.MutedText, TextAlignmentOptions.TopLeft);
                    SetAnchoredRect(hdr.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -4f), new Vector2(-16f, 16f));

                    var maskGo = new GameObject("PreviewMaskViewport");
                    maskGo.transform.SetParent(cardRt, false);
                    var maskRt = maskGo.AddComponent<RectTransform>();
                    maskRt.anchorMin = Vector2.zero;
                    maskRt.anchorMax = Vector2.one;
                    maskRt.offsetMin = new Vector2(8f, 6f);
                    maskRt.offsetMax = new Vector2(-8f, -20f);
                    maskGo.AddComponent<RectMask2D>();

                    var rawGo = new GameObject("PreviewRawImage");
                    rawGo.transform.SetParent(maskRt, false);
                    var rawRt = rawGo.AddComponent<RectTransform>();
                    StretchRect(rawRt);
                    rawPreview = rawGo.AddComponent<RawImage>();
                    rawPreview.texture = previewRt;
                    rawPreview.raycastTarget = false;
                }
            }

            var studio = studioGo.AddComponent<WeaponPreviewStudio>();
            studio.Configure(cam, previewRt, pivotGo.transform, displayModels, rawPreview, 36f);
        }

        private static GameObject CreateProBuilderCube(
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 size,
            Quaternion localRot,
            Material mat,
            bool addMeshCollider,
            int layer,
            bool isStatic = true,
            string tag = null)
        {
            var pb = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
            pb.SetMaterial(pb.faces, mat);
            Smoothing.ApplySmoothingGroups(pb, pb.faces, 35f);
            pb.ToMesh();
            pb.Refresh();

            var go = pb.gameObject;
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.layer = layer;
            go.isStatic = isStatic;
            if (!string.IsNullOrEmpty(tag)) go.tag = tag;

            var mf = go.GetComponent<MeshFilter>();
            Mesh bakedMesh = null;
            if (mf != null && mf.sharedMesh != null)
            {
                bakedMesh = Object.Instantiate(mf.sharedMesh);
                bakedMesh.name = name + "_Mesh";
                bakedMesh.Optimize();
                mf.sharedMesh = bakedMesh;
            }
            Object.DestroyImmediate(pb);

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.On;
            }

            var mc = go.GetComponent<MeshCollider>();
            if (addMeshCollider)
            {
                if (mc == null) mc = go.AddComponent<MeshCollider>();
                if (bakedMesh != null) mc.sharedMesh = bakedMesh;
            }
            else if (mc != null)
            {
                Object.DestroyImmediate(mc);
            }
            return go;
        }

        private static void InstantiateDisplayWeaponVisual(
            GameObject prefabAsset,
            Mesh fallbackMesh,
            Material fallbackMat,
            Transform pivot,
            int weaponPropLayer,
            string displayName)
        {
            GameObject vis = null;
            if (prefabAsset != null)
            {
                vis = PrefabUtility.InstantiatePrefab(prefabAsset, pivot) as GameObject;
            }

            if (vis == null && fallbackMesh != null)
            {
                vis = new GameObject(displayName);
                vis.transform.SetParent(pivot, false);
                vis.AddComponent<MeshFilter>().sharedMesh = fallbackMesh;
                vis.AddComponent<MeshRenderer>().sharedMaterial = fallbackMat;
            }

            if (vis == null) return;
            vis.name = displayName;
            vis.transform.localPosition = Vector3.zero;
            vis.transform.localRotation = Quaternion.identity;

            vis.transform.DestroyAllColliders(immediate: true);
            vis.SetLayerRecursively(weaponPropLayer);
        }

        private static void CreateWorldLabel(
            string name,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            string text,
            float fontSize,
            Vector2 rectSize,
            Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;

            var tmp = go.AddComponent<TextMeshPro>();
            if (TMP_Settings.defaultFontAsset != null) tmp.font = TMP_Settings.defaultFontAsset;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.raycastTarget = false;
            tmp.sortingOrder = 10;
            tmp.rectTransform.sizeDelta = rectSize;
        }

        private static void DestroyAllNamed(string objectName)
        {
            var existing = GameObject.Find(objectName);
            while (existing != null)
            {
                Object.DestroyImmediate(existing);
                existing = GameObject.Find(objectName);
            }
        }

        private static void RegisterSceneInBuildSettings(string scenePath)
        {
            var current = EditorBuildSettings.scenes;
            for (var i = 0; i < current.Length; i++)
            {
                if (current[i].path == scenePath)
                {
                    if (!current[i].enabled)
                    {
                        current[i].enabled = true;
                        EditorBuildSettings.scenes = current;
                    }
                    return;
                }
            }

            var updated = new EditorBuildSettingsScene[current.Length + 1];
            for (var i = 0; i < current.Length; i++)
            {
                updated[i] = current[i];
            }
            updated[current.Length] = new EditorBuildSettingsScene(scenePath, true);
            EditorBuildSettings.scenes = updated;
        }
    }
}
