using System.Collections;
using System.Collections.Generic;
using Audio;
using Character;
using Combat;
using Core;
using NUnit.Framework;
using UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FPS.Tests.PlayMode
{
    public sealed class ShootingRangePlayModeTests
    {
        private int _savedCredits;
        private int _savedSelectedWeapon;
        private List<int> _savedUnlockedWeapons;

        [TearDown]
        public void RestoreSaveAndCleanup()
        {
            AudioManager.Instance?.StopRadioVoice();
            DroppedMagazine.ReturnAllActive();
            var save = SaveManager.EnsureInstance();
            if (_savedUnlockedWeapons != null)
            {
                save.Data.credits = _savedCredits;
                save.Data.selectedWeapon = _savedSelectedWeapon;
                save.Data.unlockedWeapons = new List<int>(_savedUnlockedWeapons);
                save.Save();
            }
        }

        [UnityTest]
        public IEnumerator ShootingRange_LoadsImmediately_UnlocksAllTenWeapons_AndSupportsTargetsAndReset()
        {
            var preSave = SaveManager.EnsureInstance();
            _savedCredits = preSave.Data.credits;
            _savedSelectedWeapon = preSave.Data.selectedWeapon;
            _savedUnlockedWeapons = new List<int>(preSave.Data.unlockedWeapons);
            var unlockedBefore = _savedUnlockedWeapons.Count;

            var loadOp = SceneManager.LoadSceneAsync("ShootingRange", LoadSceneMode.Single);
            Assert.IsNotNull(loadOp, "Expected ShootingRange scene to be loadable from Build Settings.");
            while (!loadOp.isDone)
            {
                yield return null;
            }

            yield return null;
            yield return null;

            Assert.IsNotNull(GameManager.Instance, "Expected GameManager in ShootingRange scene.");
            Assert.AreEqual(GameState.Playing, GameManager.Instance.CurrentState, "ShootingRange should enter Playing state immediately without title screen.");
            Assert.IsTrue(ShootingRangeController.IsShootingRangeActive, "Expected active ShootingRangeController.");

            Assert.AreEqual(SaveManager.WeaponCount, WeaponPickupStand.ActiveStands.Count, "Expected all 10 interactive weapon pickup stands.");
            var standIndices = new HashSet<int>();
            foreach (var stand in WeaponPickupStand.ActiveStands)
            {
                standIndices.Add(stand.WeaponIndex);
            }
            Assert.AreEqual(SaveManager.WeaponCount, standIndices.Count, "Expected unique weapon indices 0..9 across pickup stands.");

            Assert.GreaterOrEqual(ShootingRangeTarget.ActiveTargets.Count, 12, "Expected shooting range targets across all 4 lanes.");

            var player = PlayerController.Instance;
            Assert.IsNotNull(player, "Expected PlayerController in ShootingRange scene.");
            Assert.IsNotNull(player.Weapon, "Expected WeaponController on ShootingRange player.");

            for (var i = 0; i < SaveManager.WeaponCount; i++)
            {
                var switched = player.TrySwitchWeapon(i);
                Assert.IsTrue(switched, $"Expected weapon index {i} to be immediately unlocked in ShootingRange.");
                Assert.AreEqual((WeaponType)i, player.Weapon.CurrentWeapon, $"Expected weapon {i} to be equipped.");

                player.Weapon.TryFire(false, Vector3.forward);
                yield return new WaitForSeconds(0.08f);

                var shotsBefore = player.Weapon.TotalShotsFired;
                var fired = player.Weapon.TryFire(true, Vector3.forward, player.transform.position + Vector3.forward * 15f);
                Assert.IsTrue(fired, $"Expected weapon {i} ({(WeaponType)i}) to fire cleanly in ShootingRange.");
                Assert.Greater(player.Weapon.TotalShotsFired, shotsBefore, $"Expected TotalShotsFired to increment for weapon {i}.");
                player.Weapon.TryFire(false, Vector3.forward);
            }

            Assert.AreEqual(unlockedBefore, SaveManager.EnsureInstance().Data.unlockedWeapons.Count, "ShootingRange weapon switching must not overwrite campaign save unlocks.");

            var target = ShootingRangeTarget.ActiveTargets[0];
            Assert.IsNotNull(target);
            Assert.IsFalse(target.IsKnockedDown, "Expected first range target to start upright.");

            var downed = target.ApplyDamage(target.MaxHp + 50f, target.transform.position + Vector3.up * 0.8f, isCrit: true);
            Assert.IsTrue(downed, "Expected fatal hit to knock down ShootingRangeTarget.");
            Assert.IsTrue(target.IsKnockedDown, "Expected IsKnockedDown to become true after fatal hit.");
            Assert.GreaterOrEqual(ShootingRangeController.Instance.TotalHits, 1, "Expected ShootingRangeController telemetry to record the hit.");

            ShootingRangeController.Instance.ResetRange();
            Assert.IsFalse(target.IsKnockedDown, "ResetRange should immediately restore knocked-down targets.");
            Assert.AreEqual(0, ShootingRangeController.Instance.TotalHits, "ResetRange should clear hit counter.");
        }

        [UnityTest]
        public IEnumerator ShootingRange_Decorators_WeaponFSM_PhysicsProps_RenderTexture_And_PerfMonitor_Work()
        {
            var preSave = SaveManager.EnsureInstance();
            _savedCredits = preSave.Data.credits;
            _savedSelectedWeapon = preSave.Data.selectedWeapon;
            _savedUnlockedWeapons = new List<int>(preSave.Data.unlockedWeapons);

            var loadOp = SceneManager.LoadSceneAsync("ShootingRange", LoadSceneMode.Single);
            Assert.IsNotNull(loadOp, "Expected ShootingRange scene to be loadable.");
            while (!loadOp.isDone)
            {
                yield return null;
            }

            yield return null;
            yield return null;

            var player = PlayerController.Instance;
            var range = ShootingRangeController.Instance;
            Assert.IsNotNull(player);
            Assert.IsNotNull(player.Weapon);
            Assert.IsNotNull(range);

            // Switch to AN-94 (slot 4) and verify 3D RenderTexture studio tracks weapon switch
            Assert.IsTrue(player.TrySwitchWeapon(4), "Expected AN-94 (slot 4) switch to succeed.");
            yield return null;

            Assert.IsNotNull(WeaponPreviewStudio.Instance, "Expected WeaponPreviewStudio singleton in ShootingRange.");
            Assert.IsNotNull(WeaponPreviewStudio.Instance.ActiveRenderTexture, "Expected valid RenderTexture target on WeaponPreviewStudio.");
            Assert.AreEqual(4, WeaponPreviewStudio.Instance.ActiveWeaponIndex, "Expected WeaponPreviewStudio to match active weapon slot 4.");

            // Weapon Finite State Machine transitions: Ready -> ADS -> Ready -> Firing/Reloading
            Assert.AreEqual("Ready", player.Weapon.ActiveStateName, "Expected Weapon FSM to begin in Ready state.");
            player.Weapon.SetAimDownSights(true);
            Assert.AreEqual("ADS", player.Weapon.ActiveStateName, "Expected Weapon FSM to enter ADS state when aiming.");
            player.Weapon.SetAimDownSights(false);
            Assert.AreEqual("Ready", player.Weapon.ActiveStateName, "Expected Weapon FSM to return to Ready state.");

            player.Weapon.TryFire(false, Vector3.forward);
            yield return new WaitForSeconds(0.1f);
            player.Weapon.TryFire(true, Vector3.forward, player.transform.position + Vector3.forward * 15f);
            yield return null;
            player.Weapon.TryFire(false, Vector3.forward);
            Assert.IsTrue(player.Weapon.StartReload(quiet: true), "Expected StartReload to begin after expending a round.");
            Assert.AreEqual("Reloading", player.Weapon.ActiveStateName, "Expected Weapon FSM to enter Reloading state.");

            // Decorator attachment preset cycling modifies live stats and resets cleanly to STOCK
            Assert.AreEqual("STOCK", player.Weapon.ActiveAttachmentPresetName);
            var stockStats = player.Weapon.GetActiveWeaponStats();
            var stockSpread = stockStats.BaseSpreadDeg;
            var stockDmg = stockStats.Damage;
            var stockCap = stockStats.MagazineCapacity;

            range.CycleAttachmentPreset();
            Assert.AreEqual("SPEC-OPS", player.Weapon.ActiveAttachmentPresetName);
            var specOpsStats = player.Weapon.GetActiveWeaponStats();
            Assert.Less(specOpsStats.BaseSpreadDeg, stockSpread, "Expected SPEC-OPS Suppressor+Grip to tighten spread.");

            range.CycleAttachmentPreset();
            Assert.AreEqual("HEAVY ASSAULT", player.Weapon.ActiveAttachmentPresetName);
            var heavyStats = player.Weapon.GetActiveWeaponStats();
            Assert.Greater(heavyStats.Damage, stockDmg, "Expected HEAVY ASSAULT HeavyBarrel to increase damage.");
            Assert.Greater(heavyStats.MagazineCapacity, stockCap, "Expected HEAVY ASSAULT ExtendedMag to increase capacity.");

            range.CycleAttachmentPreset();
            Assert.AreEqual("COMPETITION", player.Weapon.ActiveAttachmentPresetName);
            range.CycleAttachmentPreset();
            Assert.AreEqual("STOCK", player.Weapon.ActiveAttachmentPresetName);

            // Physics 3D prop impulse and ResetRange pose restoration
            Assert.GreaterOrEqual(PhysicsRangeProp.ActiveProps.Count, 4, "Expected at least 4 PhysicsRangeProps.");
            var prop = PhysicsRangeProp.ActiveProps[PhysicsRangeProp.ActiveProps.Count - 1];
            Assert.IsNotNull(prop);
            Assert.IsNotNull(prop.Body);
            var initialPos = prop.transform.position;

            prop.ApplyBallisticImpulse(initialPos, Vector3.forward, 80f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.Greater(prop.Body.linearVelocity.sqrMagnitude + (prop.transform.position - initialPos).sqrMagnitude, 0.001f, "Expected ballistic impulse to move PhysicsRangeProp.");

            range.ResetRange();
            yield return new WaitForFixedUpdate();
            Assert.Less((prop.transform.position - initialPos).sqrMagnitude, 0.002f, "Expected ResetRange to restore PhysicsRangeProp spawn position.");

            // PerformanceMonitorHud toggles cleanly
            Assert.IsNotNull(PerformanceMonitorHud.Instance, "Expected PerformanceMonitorHud in ShootingRange.");
            PerformanceMonitorHud.Instance.SetVisible(false);
            Assert.IsFalse(PerformanceMonitorHud.Instance.IsOverlayVisible);
            PerformanceMonitorHud.Instance.SetVisible(true);
            Assert.IsTrue(PerformanceMonitorHud.Instance.IsOverlayVisible);
        }
    }
}
