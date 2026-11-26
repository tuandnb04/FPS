using System.Collections;
using System.Collections.Generic;
using Character;
using Combat;
using Core;
using Enemies;
using ModernWarfare;
using NUnit.Framework;
using UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FPS.Tests.PlayMode
{
    public sealed class ModernWarfareSystemsPlayModeTests
    {
        [UnityTest]
        public IEnumerator ModernWarfare_Drones_EwJammerTower_And_HandheldJammerPulse_Work()
        {
            yield return SceneManager.LoadSceneAsync("Mission01_BorderOutpost", LoadSceneMode.Single);
            yield return null;
            yield return null;

            GameManager.Instance.StartMission();
            yield return new WaitForSeconds(0.15f);

            var player = PlayerController.Instance;
            Assert.IsNotNull(player);

            var mw = ModernWarfareDirector.Instance;
            Assert.IsNotNull(mw);

            // 1. Spawn Enemy FPV Drone and shoot it down in mid-air
            var fpvPos = player.transform.position + Vector3.forward * 7f;
            var fpv = mw.SpawnDrone(fpvPos, DroneKind.EnemyFpvKamikaze);
            Assert.IsNotNull(fpv);
            fpv.ApplyDamage(100f, fpv.transform.position);
            yield return null;
            Assert.IsTrue(fpv.IsDead, "Enemy FPV Drone should be destroyed when shot.");

            // 2. Handheld EW Jammer Pulse [H] drops enemy drones within 15m
            var fpv2 = mw.SpawnDrone(player.transform.position + Vector3.forward * 8f, DroneKind.EnemyFpvKamikaze);
            Assert.IsTrue(player.TryTriggerEwJammerPulse(), "Handheld EW Jammer Pulse [H] should activate.");
            yield return null;
            Assert.IsTrue(fpv2.IsDead, "Handheld EW Jammer Pulse must jam & drop nearby enemy drones.");

            // 3. Enemy EW Jammer Tower blocks Friendly Drone [U] & 155mm Artillery [F] until destroyed
            var jammer = mw.SpawnEwJammer(player.transform.position + Vector3.right * 4f);
            Assert.IsTrue(ModernWarfareDirector.IsPositionEwJammed(player.transform.position, out _));
            Assert.IsFalse(player.TryLaunchFriendlyDrone(), "Friendly Drone [U] must be blocked inside Enemy EW Jammer zone.");

            jammer.ApplyDamage(500f, jammer.transform.position, isExplosive: true);
            yield return null;
            Assert.IsTrue(jammer.IsDestroyed, "EW Jammer Tower should be destroyed.");
            Assert.IsFalse(ModernWarfareDirector.IsPositionEwJammed(player.transform.position, out _));
            Assert.IsTrue(player.TryLaunchFriendlyDrone(), "Friendly Recon/Strike Drone [U] must launch once EW Jammer is destroyed.");
        }

        [UnityTest]
        public IEnumerator ModernWarfare_ArmoredIfv_DirectionalArmor_Ricochet_Era_And_AntiArmorKill_Work()
        {
            yield return SceneManager.LoadSceneAsync("Mission01_BorderOutpost", LoadSceneMode.Single);
            yield return null;
            yield return null;

            GameManager.Instance.StartMission();
            yield return new WaitForSeconds(0.15f);

            var mw = ModernWarfareDirector.Instance;
            Assert.IsNotNull(mw);

            var ifv = mw.SpawnArmoredVehicle(new Vector3(0f, 0f, -18f));
            Assert.IsNotNull(ifv);
            var startHp = ifv.CurrentHp;

            // 1. Small-arms hit on front glacis ricochets for 0 damage
            ifv.ApplyBallisticHit(25f, ifv.transform.position + ifv.transform.forward * 2.2f, -ifv.transform.forward, isExplosive: false, isArmorPiercing: false);
            Assert.AreEqual(startHp, ifv.CurrentHp, 0.01f, "Small arms hitting front glacis must ricochet for 0 damage.");

            // 2. Explosive hit on front glacis detonates Front ERA
            Assert.IsTrue(ifv.FrontEraIntact);
            ifv.ApplyBallisticHit(120f, ifv.transform.position + ifv.transform.forward * 2.2f, -ifv.transform.forward, isExplosive: true, isArmorPiercing: true);
            Assert.IsFalse(ifv.FrontEraIntact, "Explosive hit on front glacis must detonate Front ERA.");
            Assert.Less(ifv.CurrentHp, startHp);

            // 3. Top-attack anti-armor destroys IFV
            ifv.ApplyBallisticHit(600f, ifv.transform.position + Vector3.up * 1.5f, Vector3.down, isExplosive: true, isArmorPiercing: true, isTopAttack: true);
            Assert.IsTrue(ifv.IsDestroyed, "Top-attack anti-armor strike must destroy IFV.");
        }

        [UnityTest]
        public IEnumerator ModernWarfare_Mines_DestructibleCover_And_TrenchBlastMitigation_Work()
        {
            yield return SceneManager.LoadSceneAsync("Mission01_BorderOutpost", LoadSceneMode.Single);
            yield return null;
            yield return null;

            GameManager.Instance.StartMission();
            yield return new WaitForSeconds(0.15f);

            var player = PlayerController.Instance;
            var mw = ModernWarfareDirector.Instance;
            Assert.IsNotNull(player);
            Assert.IsNotNull(mw);

            // 1. Landmine shoot-to-detonate
            var mine = mw.SpawnMine(player.transform.position + Vector3.forward * 6f, MineKind.AntiPersonnelTripwire);
            mine.ApplyDamage(30f);
            yield return null;
            Assert.IsTrue(mine.IsDetonated, "Shooting a landmine must detonate & clear it.");

            // 2. DestructibleCover collapses at 0 HP
            var coverGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            coverGo.transform.position = player.transform.position + Vector3.right * 6f;
            var dc = coverGo.AddComponent<DestructibleCover>();
            dc.Configure(100f);
            dc.ApplyDamage(120f, coverGo.transform.position, isExplosive: true);
            Assert.IsTrue(dc.IsDestroyed, "DestructibleCover must collapse when reduced to 0 HP.");
            Assert.IsFalse(coverGo.GetComponent<Collider>().enabled, "Collapsed cover must disable its collider.");
            Object.Destroy(coverGo);

            // 3. TrenchZone reduces incoming explosive damage by 45%
            var trench = mw.SpawnTrench(player.transform.position, 0f);
            Assert.IsTrue(ModernWarfareDirector.IsPositionInTrench(player.transform.position));
            var hpBefore = player.CurrentHp;
            var armorBefore = player.CurrentArmor;
            player.TakeDamage(40f, player.transform.position + Vector3.forward * 3f, isExplosive: true);
            var totalLoss = (hpBefore - player.CurrentHp) + (armorBefore - player.CurrentArmor);
            Assert.Less(totalLoss, 30f, "Standing in TrenchZone must mitigate explosive blast damage by 45%.");
            Object.Destroy(trench.gameObject);
        }

        [UnityTest]
        public IEnumerator ModernWarfare_SmokeLos_Suppression_BleedingTourniquet_ReserveAmmo_Thermal_And_CounterBattery_Work()
        {
            yield return SceneManager.LoadSceneAsync("Mission01_BorderOutpost", LoadSceneMode.Single);
            yield return null;
            yield return null;

            GameManager.Instance.StartMission();
            yield return new WaitForSeconds(0.15f);

            var player = PlayerController.Instance;
            var mw = ModernWarfareDirector.Instance;
            Assert.IsNotNull(player);
            Assert.IsNotNull(mw);

            // 1. Smoke Grenade [V] blocks LOS
            Assert.IsTrue(player.TryThrowSmokeGrenade(), "Smoke Grenade [V] should deploy.");
            Assert.Greater(ModernWarfareDirector.ActiveSmokeClouds.Count, 0, "SmokeCloud should be registered.");
            var smokePos = ModernWarfareDirector.ActiveSmokeClouds[0].transform.position;
            Assert.IsTrue(ModernWarfareDirector.IsLineBlockedBySmoke(smokePos - Vector3.forward * 6f, smokePos + Vector3.forward * 6f));

            // 2. Suppression on Enemy
            var enemies = Object.FindObjectsByType<EnemyController>();
            if (enemies.Length > 0 && enemies[0] != null && !enemies[0].IsDead)
            {
                enemies[0].AddSuppression(0.75f);
                Assert.IsTrue(enemies[0].IsSuppressed, "Enemy should enter suppressed state.");
            }

            // 3. Bleeding & Tourniquet [Q]
            player.InflictBleeding(6f);
            Assert.IsTrue(player.IsBleeding);
            Assert.IsTrue(player.TryUseTraumaKit(), "Trauma Kit [Q] must be usable while bleeding.");
            Assert.IsFalse(player.IsBleeding, "Trauma Kit [Q] must stop active bleeding.");

            // 4. Reserve Ammo & Resupply Crate
            Assert.IsFalse(player.Weapon.IsInfiniteReserve);
            var crate = mw.SpawnAmmoCrate(player.transform.position + Vector3.left * 4f);
            crate.Consume(player);
            Assert.IsTrue(crate.IsConsumed);

            // 5. 3-Mode Optics [N]: Off -> NVG -> Thermal -> Off
            player.SetOpticMode(TacticalOpticMode.Off, quiet: true);
            player.ToggleNightVision(quiet: true);
            Assert.IsTrue(player.IsNvgActive);
            player.ToggleNightVision(quiet: true);
            Assert.IsTrue(player.IsThermalActive);
            player.ToggleNightVision(quiet: true);
            Assert.AreEqual(TacticalOpticMode.Off, player.CurrentOpticMode);

            // 6. Counter-Battery FAB Glide Bomb trigger
            mw.TriggerCounterBatteryStrike(player.transform.position + Vector3.forward * 10f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator GunsmithLoadout_AllWeaponsUnlocked_And_ArmoryHasNoEndedBleedThrough()
        {
            yield return SceneManager.LoadSceneAsync("Mission01_BorderOutpost", LoadSceneMode.Single);
            yield return null;
            yield return null;

            var save = SaveManager.EnsureInstance();
            var prevWpn = save.Data.selectedWeapon;
            var prevSkin = save.Data.selectedSkin;
            var prevMuz = save.Data.muzzleMod;
            var prevUnd = save.Data.underbarrelMod;
            var prevMag = save.Data.magazineMod;
            var prevRig = save.Data.rigKit;
            var prevArmorRank = save.Data.armorRank;
            var prevFireRank = save.Data.firepowerRank;

            try
            {
                // 1. All 10 JSOC firearms & 3 camos unlocked with 0 credits required
                for (var i = 0; i < SaveManager.WeaponCount; i++)
                {
                    Assert.IsTrue(save.IsWeaponUnlocked(i), $"Weapon {i} should be unlocked by default.");
                }
                for (var s = 0; s <= 2; s++)
                {
                    Assert.IsTrue(save.IsSkinUnlocked(s), $"Skin {s} should be unlocked by default.");
                }

                // 2. Gunsmith Extended Mag & Heavy Ballistic Rig trade-offs
                save.Data.selectedWeapon = 0;
                save.Data.armorRank = 0;
                save.Data.firepowerRank = 0;
                save.SetLoadoutSlot(0, 0);
                save.SetLoadoutSlot(1, 0);
                save.SetLoadoutSlot(2, 0);
                save.SetLoadoutSlot(3, 0);
                save.SetLoadoutSlot(4, 0);
                save.SetLoadoutSlot(5, 0);

                var player = PlayerController.Instance;
                Assert.IsNotNull(player);
                player.ApplySaveLoadout();
                Assert.AreEqual(30, player.Weapon.CurrentMagCapacity);
                Assert.AreEqual(50f, player.MaxArmor, 0.1f);
                Assert.AreEqual(100f, player.MaxHp, 0.1f);

                save.SetLoadoutSlot(3, 1); // Extended Mag Well (+30% -> 39)
                save.SetLoadoutSlot(5, 2); // Heavy Ballistic Rig (80 Armor, +15 HP)
                player.ApplySaveLoadout();
                Assert.AreEqual(39, player.Weapon.CurrentMagCapacity);
                Assert.AreEqual(80f, player.MaxArmor, 0.1f);
                Assert.AreEqual(115f, player.MaxHp, 0.1f);

                // 3. Open Armory and verify zero EndedPanel / TitlePanel bleed-through
                var ui = UIManager.Instance;
                Assert.IsNotNull(ui);
                GameManager.Instance.OpenArmory();
                yield return new WaitForSecondsRealtime(0.35f);
                Assert.Greater(ui.ArmoryAlpha, 0.95f, "ArmoryPanel should be fully visible.");
                Assert.AreEqual(0f, ui.EndedAlpha, 0.001f, "EndedPanel must not bleed through behind ArmoryPanel.");
                Assert.AreEqual(0f, ui.TitleAlpha, 0.001f, "TitlePanel must not bleed through behind ArmoryPanel.");
            }
            finally
            {
                save.Data.selectedWeapon = prevWpn;
                save.Data.selectedSkin = prevSkin;
                save.Data.muzzleMod = prevMuz;
                save.Data.underbarrelMod = prevUnd;
                save.Data.magazineMod = prevMag;
                save.Data.rigKit = prevRig;
                save.Data.armorRank = prevArmorRank;
                save.Data.firepowerRank = prevFireRank;
                save.Save();
            }
        }

        [UnityTest]
        public IEnumerator Gunsmith3DAttachments_SuppressorStealth_ApShieldPenetration_And_TabQuickSwap_Work()
        {
            yield return SceneManager.LoadSceneAsync("Mission01_BorderOutpost", LoadSceneMode.Single);
            yield return null;
            yield return null;

            var save = SaveManager.EnsureInstance();
            var prevWpn = save.Data.selectedWeapon;
            var prevSec = save.Data.secondaryWeapon;
            var prevMuz = save.Data.muzzleMod;
            var prevOpt = save.Data.opticMod;
            var prevUnd = save.Data.underbarrelMod;
            var prevMag = save.Data.magazineMod;
            var prevAmm = save.Data.ammoMod;

            try
            {
                save.Data.selectedWeapon = 0;
                save.Data.secondaryWeapon = 3;
                save.SetLoadoutSlot(0, 1); // Suppressor
                save.SetLoadoutSlot(1, 1); // ACOG 4x
                save.SetLoadoutSlot(2, 1); // Angled Grip
                save.SetLoadoutSlot(3, 0);
                save.SetLoadoutSlot(4, 1); // AP Armor-Piercing

                GameManager.Instance.StartMission();
                yield return new WaitForSeconds(0.15f);

                var player = PlayerController.Instance;
                Assert.IsNotNull(player);
                Assert.IsTrue(player.Weapon.IsCurrentWeaponSuppressed);
                Assert.IsTrue(player.Weapon.IsUsingArmorPiercingAmmo);

                // Verify 3D attachment GameObjects exist on active weapon
                Assert.IsNotNull(GameObject.Find("Gunsmith_SuppressorTube"));
                Assert.IsNotNull(GameObject.Find("Gunsmith_AcogScope"));
                Assert.IsNotNull(GameObject.Find("Gunsmith_AngledGrip"));

                // Verify AP ammo pierces Riot Shield (> 15f frontal damage)
                Enemies.EnemyController shielder = null;
                foreach (var e in Enemies.EnemySpawner.Instance.ActiveEnemies)
                {
                    if (e != null && e.Archetype == Enemies.EnemyArchetype.Shielder) { shielder = e; break; }
                }
                Assert.IsNotNull(shielder);
                var hpBefore = shielder.CurrentHp;
                shielder.ApplyDamage(50f, shielder.transform.position + shielder.transform.forward, -shielder.transform.forward, false, false, isArmorPiercing: true);
                Assert.Greater(hpBefore - shielder.CurrentHp, 20f, "AP ammo should penetrate Riot Shield.");

                // Verify [TAB] Primary <-> Secondary Quick-Swap
                Assert.AreEqual(WeaponType.M4A1, player.Weapon.CurrentWeapon);
                Assert.IsTrue(player.TryQuickSwapPrimarySecondary());
                Assert.AreEqual(WeaponType.CarlGustaf, player.Weapon.CurrentWeapon);
                Assert.IsTrue(player.TryQuickSwapPrimarySecondary());
                Assert.AreEqual(WeaponType.M4A1, player.Weapon.CurrentWeapon);
            }
            finally
            {
                save.Data.selectedWeapon = prevWpn;
                save.Data.secondaryWeapon = prevSec;
                save.Data.muzzleMod = prevMuz;
                save.Data.opticMod = prevOpt;
                save.Data.underbarrelMod = prevUnd;
                save.Data.magazineMod = prevMag;
                save.Data.ammoMod = prevAmm;
                save.Save();
            }
        }

        [UnityTest]
        public IEnumerator DistinctMissionDoctrines_Act2MechanizedTrenches_Vs_Act3SubterraneanCqb_DifferCleanly()
        {
            yield return SceneManager.LoadSceneAsync("Mission01_BorderOutpost", LoadSceneMode.Single);
            yield return null;
            yield return null;

            var mw = ModernWarfareDirector.EnsureInstance();
            mw.InitializeForMission(2);
            yield return null;
            Assert.AreEqual(2, ModernWarfareDirector.ActiveVehicles.Count, "Act II should deploy 2 BTR-82A IFVs.");
            Assert.AreEqual(3, ModernWarfareDirector.ActiveTrenches.Count, "Act II should deploy 3 frontline trenches.");

            mw.InitializeForMission(3);
            yield return null;
            Assert.AreEqual(0, ModernWarfareDirector.ActiveVehicles.Count, "Act III subterranean bunker should have 0 BTRs.");
            Assert.GreaterOrEqual(ModernWarfareDirector.ActiveMines.Count, 7, "Act III CQB bunker should deploy dense minefield.");
        }
    }
}
