using Combat;
using Core;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FPS.Tests.EditMode
{
    public sealed class ExpandedContentAndMeshesEditModeTests
    {
        [Test]
        public void Arsenal_IntelCatalog_AndProBuilderHardSurfaceAssets_AreComplete()
        {
            Assert.AreEqual(7, SaveManager.WeaponCount, "Expected 7 tactical JSOC weapons.");
            Assert.AreEqual(5, StoryDirector.CampaignMissionCount, "Expected 5-Act campaign progression.");
            Assert.AreEqual(8, StoryDirector.FinalCampaignStage, "Expected 8 tactical stages per campaign act.");
            Assert.AreEqual(15, StoryDirector.IntelCatalog.Length, "Expected 15 campaign blackbox logs (3 per act across 5 acts).");
            Assert.AreEqual(4, (int)BossBehaviorKind.ChenOverwatch);
            Assert.AreEqual(0, (int)WeaponType.M4A1);
            Assert.AreEqual(1, (int)WeaponType.M870);
            Assert.AreEqual(2, (int)WeaponType.Mk14Ebr);
            Assert.AreEqual(3, (int)WeaponType.CarlGustaf);
            Assert.AreEqual(4, (int)WeaponType.KrissVector);
            Assert.AreEqual(5, (int)WeaponType.M249Saw);
            Assert.AreEqual(6, (int)WeaponType.M32Mgl);

            string[] requiredMeshes =
            {
                "Assets/Models/ProBuilder/PB_Weapon_M249.asset",
                "Assets/Models/ProBuilder/PB_Weapon_M32.asset",
                "Assets/Models/ProBuilder/PB_DroppedMagazine.asset",
                "Assets/Models/ProBuilder/PB_RiotShield.asset",
                "Assets/Models/ProBuilder/PB_SniperOpticRifle.asset",
                "Assets/Models/ProBuilder/PB_FieldPack.asset",
                "Assets/Models/ProBuilder/PB_ArmorPauldron.asset",
                "Assets/Models/ProBuilder/PB_MunitionCrate.asset",
                "Assets/Models/ProBuilder/PB_SabotageTerminal.asset",
                "Assets/Models/ProBuilder/PB_C4Charge.asset"
            };

            foreach (var assetPath in requiredMeshes)
            {
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
                Assert.IsNotNull(mesh, $"Missing ProBuilder hard-surface asset: {assetPath}");
                Assert.Greater(mesh.vertexCount, 24, $"Expected beveled multi-part mesh geometry in {assetPath}");
            }

            string[] forwardFacingWeapons =
            {
                "Assets/Models/ProBuilder/PB_Weapon_M249.asset",
                "Assets/Models/ProBuilder/PB_Weapon_M32.asset",
                "Assets/Models/ProBuilder/PB_SniperOpticRifle.asset"
            };
            foreach (var weaponPath in forwardFacingWeapons)
            {
                var wMesh = AssetDatabase.LoadAssetAtPath<Mesh>(weaponPath);
                var sz = wMesh.bounds.size;
                Assert.Greater(sz.z, sz.y, $"{weaponPath} should align barrel forward along +Z, not upright +Y (size={sz}).");
                Assert.Greater(sz.z, sz.x, $"{weaponPath} should have length along Z greater than width X (size={sz}).");
            }

            // Verify Blender hero character/vehicle/pickup meshes exist in SM_Vanguard_Assets.fbx (all 13 firearms use unified ProBuilder PB_Weapon_* below)
            var fbxAssets = AssetDatabase.LoadAllAssetsAtPath("Assets/Models/SM_Vanguard_Assets.fbx");
            Mesh FindFbxMesh(string meshName)
            {
                foreach (var obj in fbxAssets)
                {
                    if (obj is Mesh m && m.name == meshName) return m;
                }
                return null;
            }

            string[] requiredFbxHeroMeshes =
            {
                "Mesh_PlayerTorso",
                "Mesh_PlayerHelmet",
                "Mesh_Head_BoonieHat",
                "Mesh_Head_SkullMask",
                "Mesh_ChaserTorso",
                "Mesh_HeavyTorso",
                "Mesh_BossTorso",
                "Mesh_BossTurret",
                "Mesh_Vehicle_Blackhawk",
                "Mesh_Env_HMMWV",
                "Mesh_Pickup_Medkit",
                "Mesh_Pickup_CreditCoin"
            };
            foreach (var fbxName in requiredFbxHeroMeshes)
            {
                var m = FindFbxMesh(fbxName);
                Assert.IsNotNull(m, $"Missing Blender hero/vehicle FBX mesh {fbxName}");
                Assert.Greater(m.vertexCount, 24, $"Expected sculpted geometry in {fbxName}");
            }

            var m249Mesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/ProBuilder/PB_Weapon_M249.asset");
            var m32Mesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/ProBuilder/PB_Weapon_M32.asset");
            var sniperMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/ProBuilder/PB_SniperOpticRifle.asset");
            Assert.LessOrEqual(m249Mesh.bounds.max.y, 0.140f, "M249 SAW should use iron sights / carry handle without scope.");
            Assert.GreaterOrEqual(m249Mesh.bounds.min.y, -0.185f, "M249 SAW bipod legs should fold tucked under handguard rather than sticking down awkwardly.");
            Assert.LessOrEqual(m32Mesh.bounds.max.y, 0.156f, "M32 MGL should not carry the tall OpticReflexPod box.");
            Assert.GreaterOrEqual(sniperMesh.bounds.max.y, 0.145f, "Enemy Sniper rifle should keep its telescopic optic.");

            string[] unifiedProBuilderWeapons =
            {
                "Assets/Models/ProBuilder/PB_Weapon_M4A1.asset",
                "Assets/Models/ProBuilder/PB_Weapon_M870.asset",
                "Assets/Models/ProBuilder/PB_Weapon_MK14.asset",
                "Assets/Models/ProBuilder/PB_Weapon_CarlGustaf.asset",
                "Assets/Models/ProBuilder/PB_Weapon_Vector.asset",
                "Assets/Models/ProBuilder/PB_Weapon_M249.asset",
                "Assets/Models/ProBuilder/PB_Weapon_M32.asset",
                "Assets/Models/ProBuilder/PB_Weapon_AK74.asset",
                "Assets/Models/ProBuilder/PB_Weapon_PKM.asset",
                "Assets/Models/ProBuilder/PB_SniperOpticRifle.asset"
            };
            foreach (var pbPath in unifiedProBuilderWeapons)
            {
                var pm = AssetDatabase.LoadAssetAtPath<Mesh>(pbPath);
                Assert.IsNotNull(pm, $"Missing unified ProBuilder weapon mesh {pbPath}");
                Assert.AreEqual(pm.vertexCount, pm.colors.Length, $"Unified weapon {pbPath} must include vertex color tones.");
                Assert.Greater(pm.bounds.size.z, pm.bounds.size.y, $"Unified weapon {pbPath} must orient barrel forward along +Z.");
            }

            var pbMk14 = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/ProBuilder/PB_Weapon_MK14.asset");
            var pbM4 = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/ProBuilder/PB_Weapon_M4A1.asset");
            var pbM870 = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/ProBuilder/PB_Weapon_M870.asset");
            var pbVector = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/ProBuilder/PB_Weapon_Vector.asset");
            var pbCarlGustaf = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/ProBuilder/PB_Weapon_CarlGustaf.asset");
            Assert.GreaterOrEqual(pbMk14.bounds.max.y, 0.145f, "Unified PB_Weapon_MK14 must have telescopic optic.");
            Assert.LessOrEqual(pbM4.bounds.max.y, 0.120f, "Unified PB_Weapon_M4A1 must use iron sights only.");
            Assert.LessOrEqual(pbM870.bounds.max.y, 0.105f, "Unified PB_Weapon_M870 must use iron sights only.");
            Assert.LessOrEqual(pbVector.bounds.max.y, 0.115f, "Unified PB_Weapon_Vector must use iron sights only.");
            Assert.LessOrEqual(pbCarlGustaf.bounds.max.y, 0.125f, "Unified PB_Weapon_CarlGustaf must use iron sights only.");

            string[] detachableMags =
            {
                "Assets/Models/ProBuilder/PB_Mag_Stanag.asset",
                "Assets/Models/ProBuilder/PB_Mag_DmrBox.asset",
                "Assets/Models/ProBuilder/PB_Mag_AkCurved.asset",
                "Assets/Models/ProBuilder/PB_Mag_VectorStick.asset",
                "Assets/Models/ProBuilder/PB_Mag_M249Box.asset",
                "Assets/Models/ProBuilder/PB_Mag_CarlGustafHeat.asset",
                "Assets/Models/ProBuilder/PB_Mag_M32Cylinder.asset",
                "Assets/Models/ProBuilder/PB_Mag_ShotgunShell.asset"
            };
            foreach (var magPath in detachableMags)
            {
                var mm = AssetDatabase.LoadAssetAtPath<Mesh>(magPath);
                Assert.IsNotNull(mm, $"Missing detachable ordnance/magazine mesh {magPath}");
                Assert.Greater(mm.vertexCount, 24, $"Expected beveled multi-part geometry in {magPath}");
                Assert.AreEqual(mm.vertexCount, mm.colors.Length, $"Detachable magazine {magPath} must include vertex color tones.");
            }

            string[] requiredMaterials =
            {
                "Assets/Materials/Mat_WeaponSteel.mat",
                "Assets/Materials/Mat_WeaponPolymerDark.mat",
                "Assets/Materials/Mat_WeaponCoyoteTan.mat",
                "Assets/Materials/Mat_WeaponOliveDrab.mat",
                "Assets/Materials/Mat_WeaponWood.mat",
                "Assets/Materials/Mat_ShotgunShellRed.mat"
            };
            foreach (var matPath in requiredMaterials)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                Assert.IsNotNull(mat, $"Missing editable weapon material at {matPath}");
            }

            string[] editableWeaponPrefabs =
            {
                "Assets/Prefabs/Weapons/Prefab_Weapon_M4A1.prefab",
                "Assets/Prefabs/Weapons/Prefab_Weapon_M870.prefab",
                "Assets/Prefabs/Weapons/Prefab_Weapon_MK14.prefab",
                "Assets/Prefabs/Weapons/Prefab_Weapon_CarlGustaf.prefab",
                "Assets/Prefabs/Weapons/Prefab_Weapon_Vector.prefab",
                "Assets/Prefabs/Weapons/Prefab_Weapon_M249.prefab",
                "Assets/Prefabs/Weapons/Prefab_Weapon_M32.prefab"
            };
            Assert.AreEqual(10, LayerMask.NameToLayer("Pickup"), "Expected Pickup layer in slot 10.");
            Assert.AreEqual(12, LayerMask.NameToLayer("Projectile"), "Expected Projectile layer in slot 12.");
            Assert.AreEqual(13, LayerMask.NameToLayer("WeaponProp"), "Expected WeaponProp layer in slot 13.");

            foreach (var prefabPath in editableWeaponPrefabs)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                Assert.IsNotNull(prefab, $"Missing editable weapon prefab at {prefabPath}");
                Assert.IsTrue(prefab.CompareTag("Weapon"), $"Expected Weapon tag on {prefabPath}");
                Assert.AreEqual(LayerMask.NameToLayer("WeaponProp"), prefab.layer, $"Expected WeaponProp layer on {prefabPath}");
                var modularRoot = prefab.transform.Find("ModularParts");
                Assert.IsNotNull(modularRoot, $"Expected ModularParts child hierarchy inside {prefabPath}");
                Assert.GreaterOrEqual(modularRoot.childCount, 4, $"Expected individual editable sub-parts inside {prefabPath}");
            }

            string[] editableMagPrefabs =
            {
                "Assets/Prefabs/Magazines/Prefab_Mag_Stanag.prefab",
                "Assets/Prefabs/Magazines/Prefab_Mag_ShotgunShell.prefab",
                "Assets/Prefabs/Magazines/Prefab_Mag_DmrBox.prefab",
                "Assets/Prefabs/Magazines/Prefab_Mag_CarlGustafHeat.prefab",
                "Assets/Prefabs/Magazines/Prefab_Mag_VectorStick.prefab",
                "Assets/Prefabs/Magazines/Prefab_Mag_M249Box.prefab",
                "Assets/Prefabs/Magazines/Prefab_Mag_M32Cylinder.prefab"
            };
            foreach (var prefabPath in editableMagPrefabs)
            {
                var magPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                Assert.IsNotNull(magPrefab, $"Missing editable magazine prefab at {prefabPath}");
                Assert.IsTrue(magPrefab.CompareTag("Magazine"), $"Expected Magazine tag on {prefabPath}");
                Assert.AreEqual(LayerMask.NameToLayer("WeaponProp"), magPrefab.layer, $"Expected WeaponProp layer on {prefabPath}");
                var modularRoot = magPrefab.transform.Find("ModularParts");
                Assert.IsNotNull(modularRoot, $"Expected ModularParts child hierarchy inside {prefabPath}");
                Assert.GreaterOrEqual(modularRoot.childCount, 2, $"Expected individual editable sub-parts inside {prefabPath}");
                var mf = magPrefab.GetComponentInChildren<MeshFilter>();
                var mr = magPrefab.GetComponentInChildren<MeshRenderer>();
                Assert.IsNotNull(mf?.sharedMesh, $"Expected MeshFilter mesh on {prefabPath}");
                Assert.IsNotNull(mr?.sharedMaterial, $"Expected MeshRenderer material on {prefabPath}");
            }

            string[] unifiedProBuilderCharsAndVehicles =
            {
                "Assets/Models/ProBuilder/PB_Char_Torso.asset",
                "Assets/Models/ProBuilder/PB_Char_ChestRig.asset",
                "Assets/Models/ProBuilder/PB_Char_Helmet.asset",
                "Assets/Models/ProBuilder/PB_Char_Visor.asset",
                "Assets/Models/ProBuilder/PB_Char_BoonieHat.asset",
                "Assets/Models/ProBuilder/PB_Char_SkullMask.asset",
                "Assets/Models/ProBuilder/PB_Char_Limb.asset",
                "Assets/Models/ProBuilder/PB_Char_UpperArm.asset",
                "Assets/Models/ProBuilder/PB_Char_Forearm.asset",
                "Assets/Models/ProBuilder/PB_Enemy_ChaserTorso.asset",
                "Assets/Models/ProBuilder/PB_Enemy_ChaserHead.asset",
                "Assets/Models/ProBuilder/PB_Enemy_HeavyTorso.asset",
                "Assets/Models/ProBuilder/PB_Enemy_HeavyCrown.asset",
                "Assets/Models/ProBuilder/PB_Enemy_BossTorso.asset",
                "Assets/Models/ProBuilder/PB_Enemy_BossTurret.asset",
                "Assets/Models/ProBuilder/PB_Vehicle_HMMWV.asset",
                "Assets/Models/ProBuilder/PB_Vehicle_Blackhawk.asset",
                "Assets/Models/ProBuilder/PB_Vehicle_BlackhawkRotor.asset",
                "Assets/Models/ProBuilder/PB_Pickup_Medkit.asset",
                "Assets/Models/ProBuilder/PB_Pickup_CreditCoin.asset"
            };
            foreach (var pbPath in unifiedProBuilderCharsAndVehicles)
            {
                var pm = AssetDatabase.LoadAssetAtPath<Mesh>(pbPath);
                Assert.IsNotNull(pm, $"Missing ProBuilder character/vehicle/pickup mesh {pbPath}");
                Assert.Greater(pm.vertexCount, 120, $"Expected multi-part sculpted ProBuilder geometry (>120 verts) in {pbPath}, got {pm.vertexCount}");
                Assert.AreEqual(pm.vertexCount, pm.colors.Length, $"ProBuilder mesh {pbPath} must include vertex color tones.");
            }

            var prevMission = StoryDirector.ActiveMissionIndex;
            try
            {
                StoryDirector.ActiveMissionIndex = 4;
                Assert.AreEqual("SOUTH BRIDGE BLAST GATE C4", StoryDirector.GetObjectiveNodeTitle(4, 0));
                Assert.IsTrue(StoryDirector.GetSectorObjective(3).Contains("Breach SOUTH BRIDGE BLAST GATE C4"), "Act 4 Stage 3 must instruct breaching Gate 1.");
                Assert.IsTrue(StoryDirector.GetSectorObjective(4).Contains("Capacitor Pylons"), "Act 4 Stage 4 must instruct overloading Capacitor Pylons.");
            }
            finally
            {
                StoryDirector.ActiveMissionIndex = prevMission;
            }
        }

        [Test]
        public void Tactical_And_Weapon_Icon_Sprites_Exist_And_Are_Valid()
        {
            for (var i = 0; i < SaveManager.WeaponCount; i++)
            {
                var wpnPath = $"Assets/Textures/Tex_Icon_Weapon_{i}.png";
                var spr = AssetDatabase.LoadAssetAtPath<Sprite>(wpnPath);
                Assert.IsNotNull(spr, $"Expected generated weapon silhouette icon sprite at {wpnPath}");
            }

            string[] requiredIcons =
            {
                "Assets/Textures/Tex_Icon_Speaker.png",
                "Assets/Textures/Tex_Icon_Frag.png",
                "Assets/Textures/Tex_Icon_Artillery.png",
                "Assets/Textures/Tex_Icon_Medal.png",
                "Assets/Textures/Tex_Icon_Intel.png",
                "Assets/Textures/Tex_Icon_Broadcast.png",
                "Assets/Textures/Tex_Icon_Lock.png",
                "Assets/Textures/Tex_Icon_Credits.png",
                "Assets/Textures/Tex_Icon_Play.png",
                "Assets/Textures/Tex_Icon_Restart.png",
                "Assets/Textures/Tex_Icon_Home.png"
            };
            foreach (var path in requiredIcons)
            {
                var spr = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                Assert.IsNotNull(spr, $"Expected generated tactical UI icon sprite at {path}");
            }

            var medal = UISpriteFactory.GetMedalIcon();
            Assert.IsNotNull(medal);
            var tex = medal.texture;
            var centerAlpha = tex.GetPixel(tex.width / 2, tex.height / 2 + 2).a;
            var cornerAlpha = tex.GetPixel(0, 0).a;
            Assert.Greater(centerAlpha, 0.85f, "Medal star center must be opaque white, not inverted.");
            Assert.Less(cornerAlpha, 0.05f, "Medal outer corners must be transparent.");
        }

        [Test]
        public void FloorMaterials_HaveTacticalGridTexture_And_SceneLightsExist()
        {
            var floorTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Tex_TacticalFloorGrid.png");
            Assert.IsNotNull(floorTex, "Expected procedural floor grid texture at Assets/Textures/Tex_TacticalFloorGrid.png.");

            for (var m = 1; m <= StoryDirector.CampaignMissionCount; m++)
            {
                var floorMat = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Materials/Mat_Floor_M{m}.mat");
                var roadMat = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Materials/Mat_RoadAsphalt_M{m}.mat");
                Assert.IsNotNull(floorMat, $"Missing Mat_Floor_M{m}.mat");
                Assert.IsNotNull(roadMat, $"Missing Mat_RoadAsphalt_M{m}.mat");
                Assert.IsNotNull(floorMat.mainTexture, $"Mat_Floor_M{m} must have Tex_TacticalFloorGrid assigned.");
                Assert.IsNotNull(roadMat.mainTexture, $"Mat_RoadAsphalt_M{m} must have Tex_TacticalFloorGrid assigned.");
            }

            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Mission04_BlackcrestSummit.unity", OpenSceneMode.Single);
            var lights = Object.FindObjectsByType<Light>();
            var pointCount = 0;
            foreach (var l in lights)
            {
                if (l.type == LightType.Point) pointCount++;
            }
            Assert.GreaterOrEqual(pointCount, 4, "Mission 4 should contain local URP Point lights on towers/pylons/floodlights.");
            EditorSceneManager.OpenScene("Assets/Scenes/Mission01_BorderOutpost.unity", OpenSceneMode.Single);
        }
    }
}
