using System;
using Combat;
using Core;
using Data;
using NUnit.Framework;
using UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.Tests.EditMode
{
    public sealed class AdvancedUnitySkillsEditModeTests
    {
        private sealed class DummyContext
        {
            public int TickCount;
        }

        private sealed class DummyState : IState<DummyContext>
        {
            public string StateName { get; }
            public int EnterCount { get; private set; }
            public int ExitCount { get; private set; }

            public DummyState(string name)
            {
                StateName = name;
            }

            public void Enter(DummyContext context)
            {
                EnterCount++;
            }

            public void Tick(DummyContext context, float dt)
            {
                context.TickCount++;
            }

            public void Exit(DummyContext context)
            {
                ExitCount++;
            }
        }

        [Test]
        public void GameExtensions_FlatXZ_And_ComponentHelpers_WorkCleanly()
        {
            var flat = new Vector3(3f, 12.5f, -4f).FlatXZ();
            Assert.AreEqual(0f, flat.y, 0.0001f);
            Assert.AreEqual(3f, flat.x, 0.0001f);
            Assert.AreEqual(-4f, flat.z, 0.0001f);

            var dir = new Vector3(0f, 100f, 0f).FlatDirectionTo(new Vector3(0f, -50f, 5f));
            Assert.AreEqual(Vector3.forward, dir);

            var root = new GameObject("ExtRoot");
            var child = new GameObject("ExtChild");
            child.transform.SetParent(root.transform);

            try
            {
                var cg1 = root.GetOrAddComponent<CanvasGroup>();
                var cg2 = root.transform.GetOrAddComponent<CanvasGroup>();
                Assert.AreSame(cg1, cg2, "GetOrAddComponent should return the existing component instead of duplicating it.");

                root.SetLayerRecursively(2);
                Assert.AreEqual(2, root.layer);
                Assert.AreEqual(2, child.layer);

                cg1.SetVisible(false, blocksRaycasts: false);
                Assert.AreEqual(0f, cg1.alpha, 0.0001f);
                Assert.IsFalse(cg1.interactable);
                Assert.IsFalse(cg1.blocksRaycasts);

                cg1.SetVisible(true, blocksRaycasts: true);
                Assert.AreEqual(1f, cg1.alpha, 0.0001f);
                Assert.IsTrue(cg1.interactable);
                Assert.IsTrue(cg1.blocksRaycasts);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void GenericStateMachine_Lifecycle_EnterTickExitAndEvent_WorkCleanly()
        {
            var ctx = new DummyContext();
            var fsm = new StateMachine<DummyContext>(ctx);
            var ready = new DummyState("Ready");
            var firing = new DummyState("Firing");
            var transitions = 0;
            IState<DummyContext> lastPrev = null;
            IState<DummyContext> lastNext = null;

            fsm.OnStateChanged += (prev, next) =>
            {
                transitions++;
                lastPrev = prev;
                lastNext = next;
            };

            Assert.AreEqual("None", fsm.CurrentStateName);

            fsm.ChangeState(ready);
            Assert.AreEqual("Ready", fsm.CurrentStateName);
            Assert.AreEqual(1, ready.EnterCount);
            Assert.AreEqual(1, transitions);
            Assert.IsNull(lastPrev);
            Assert.AreSame(ready, lastNext);

            fsm.ChangeState(ready);
            Assert.AreEqual(1, ready.EnterCount, "Transitioning to the active state should be ignored.");
            Assert.AreEqual(1, transitions);

            fsm.Tick(0.016f);
            Assert.AreEqual(1, ctx.TickCount);

            fsm.ChangeState(firing);
            Assert.AreEqual(1, ready.ExitCount);
            Assert.AreEqual(1, firing.EnterCount);
            Assert.AreEqual("Firing", fsm.CurrentStateName);
            Assert.AreEqual(2, transitions);
            Assert.AreSame(ready, lastPrev);
            Assert.AreSame(firing, lastNext);
        }

        [Test]
        public void DecoratorPattern_ChainsAttachmentModifiersCorrectly()
        {
            var def = ScriptableObject.CreateInstance<WeaponDefinitionSO>();
            try
            {
                def.displayName = "Test Carbine";
                def.caliberLabel = "5.56 NATO";
                def.damage = 25f;
                def.fireInterval = 0.10f;
                def.baseSpreadDeg = 2.0f;
                def.projectileSpeed = 40f;
                def.magazineCapacity = 20;
                def.reloadDuration = 1.0f;
                def.moveSpeedMultiplier = 1.0f;

                Assert.IsTrue(def.Validate(out var report), $"Expected test WeaponDefinitionSO to validate cleanly: {report}");

                IWeaponStats stats = new BaseWeaponStats(def);
                stats = new SuppressorDecorator(stats);
                stats = new HeavyBarrelDecorator(stats);
                stats = new ExtendedMagDecorator(stats);
                stats = new TacticalGripDecorator(stats);
                stats = new MatchTriggerDecorator(stats);

                Assert.Greater(stats.MagazineCapacity, 20);
                Assert.Less(stats.FireInterval, 0.10f);
                Assert.Less(stats.BaseSpreadDeg, 2.0f);
                Assert.Greater(stats.ProjectileSpeed, 40f);
                Assert.Greater(stats.Damage, 25f);
                Assert.Greater(stats.MoveSpeedMultiplier, 1.0f);

                var summary = stats.BuildSummary();
                StringAssert.Contains("Suppressor", summary);
                StringAssert.Contains("HeavyBarrel", summary);
                StringAssert.Contains("ExtendedMag", summary);
                StringAssert.Contains("TacticalGrip", summary);
                StringAssert.Contains("MatchTrigger", summary);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(def);
            }
        }

        [Test]
        public void PersistedAssets_DataConfig_PhysicsMaterial_RenderTexture_Compression_And_ShootingRangeScene_AreValid()
        {
            for (var i = 0; i < SaveManager.WeaponCount; i++)
            {
                var path = $"Assets/Data/Weapons/SO_Weapon_{i}.asset";
                var weaponSo = AssetDatabase.LoadAssetAtPath<WeaponDefinitionSO>(path);
                Assert.IsNotNull(weaponSo, $"Missing WeaponDefinitionSO asset at {path}");
                Assert.IsTrue(weaponSo.Validate(out var report), $"WeaponDefinitionSO failed validation at {path}: {report}");
            }

            string[] attachmentPaths =
            {
                "Assets/Data/Attachments/SO_Attach_Suppressor.asset",
                "Assets/Data/Attachments/SO_Attach_HeavyBarrel.asset",
                "Assets/Data/Attachments/SO_Attach_ExtendedMag.asset",
                "Assets/Data/Attachments/SO_Attach_TacticalGrip.asset",
                "Assets/Data/Attachments/SO_Attach_MatchTrigger.asset"
            };
            foreach (var attachPath in attachmentPaths)
            {
                var attachSo = AssetDatabase.LoadAssetAtPath<WeaponAttachmentSO>(attachPath);
                Assert.IsNotNull(attachSo, $"Missing WeaponAttachmentSO asset at {attachPath}");
            }

            var physMat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Physics/PM_BouncySteel.physicMaterial");
            Assert.IsNotNull(physMat, "Missing PM_BouncySteel.physicMaterial");
            Assert.Greater(physMat.bounciness, 0f, "Expected PM_BouncySteel to have positive bounciness.");

            var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>("Assets/Textures/RT_WeaponPreview.renderTexture");
            Assert.IsNotNull(rt, "Missing RT_WeaponPreview.renderTexture");
            Assert.GreaterOrEqual(rt.width, 256);
            Assert.GreaterOrEqual(rt.height, 256);

            var floorImporter = AssetImporter.GetAtPath("Assets/Textures/Tex_TacticalFloorGrid.png") as TextureImporter;
            Assert.IsNotNull(floorImporter, "Expected TextureImporter for Assets/Textures/Tex_TacticalFloorGrid.png");
            var standalone = floorImporter.GetPlatformTextureSettings("Standalone");
            Assert.IsTrue(standalone.overridden, "Expected Standalone platform override on Tex_TacticalFloorGrid.png");
            Assert.AreEqual(TextureImporterFormat.DXT5, standalone.format, "Expected PC DXT5 texture compression on Tex_TacticalFloorGrid.png");
            Assert.IsTrue(standalone.crunchedCompression, "Expected Crunch compression enabled on Tex_TacticalFloorGrid.png");

            EditorSceneManager.OpenScene("Assets/Scenes/ShootingRange.unity", OpenSceneMode.Single);

            Assert.GreaterOrEqual(UnityEngine.Object.FindObjectsByType<HingeJoint>(FindObjectsInactive.Include).Length, 1, "Expected HingeJoint pendulum in ShootingRange.");
            Assert.GreaterOrEqual(UnityEngine.Object.FindObjectsByType<PhysicsRangeProp>(FindObjectsInactive.Include).Length, 4, "Expected at least 4 PhysicsRangeProp instances (pendulum + pyramid crates).");
            Assert.GreaterOrEqual(UnityEngine.Object.FindObjectsByType<LightProbeGroup>(FindObjectsInactive.Include).Length, 1, "Expected LightProbeGroup in ShootingRange.");
            Assert.GreaterOrEqual(UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include).Length, 1, "Expected ReflectionProbe in ShootingRange.");
            Assert.GreaterOrEqual(UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Include).Length, 1, "Expected LODGroup on ShootingRange targets.");
            Assert.GreaterOrEqual(UnityEngine.Object.FindObjectsByType<WeaponPreviewStudio>(FindObjectsInactive.Include).Length, 1, "Expected WeaponPreviewStudio in ShootingRange.");
            Assert.GreaterOrEqual(UnityEngine.Object.FindObjectsByType<PerformanceMonitorHud>(FindObjectsInactive.Include).Length, 1, "Expected PerformanceMonitorHud in ShootingRange.");
            Assert.GreaterOrEqual(UnityEngine.Object.FindObjectsByType<Mask>(FindObjectsInactive.Include).Length, 1, "Expected UI Mask (RadarField) in ShootingRange.");
            Assert.GreaterOrEqual(UnityEngine.Object.FindObjectsByType<RectMask2D>(FindObjectsInactive.Include).Length, 1, "Expected RectMask2D (WeaponPreviewCard) in ShootingRange.");
        }
    }
}
