using System.Collections;
using Core;
using ModernWarfare;
using NUnit.Framework;
using UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FPS.Tests.PlayMode
{
    public sealed class StoryCampaignBranchingPlayModeTests
    {
        [UnityTest]
        public IEnumerator Story_Act1To4_MoralDilemmas_SaveSquadmates_AndRevealDanielTwist()
        {
            yield return SceneManager.LoadSceneAsync("Mission01_BorderOutpost", LoadSceneMode.Single);
            yield return null;
            yield return null;

            var save = SaveManager.EnsureInstance();
            save.ResetCampaignRoster();

            GameManager.Instance.StartMission();
            yield return new WaitForSeconds(0.10f);

            // Act I Dilemma: Choose Option A to save Kozlowski
            var d1 = StoryDirector.GetActMoralDilemma(1);
            Assert.IsTrue(d1.Header.Contains("WRAITH-2"));
            GameManager.Instance.PresentActMoralDilemma(1);
            Assert.AreEqual(GameState.Decision, GameManager.Instance.CurrentState);
            GameManager.Instance.ResolveActMoralDilemma(1, choseOptionA: true);
            Assert.AreEqual(1, save.GetActChoice(1));

            // Act II & III: Choose Option A to save Reyes & forgive Rourke
            GameManager.Instance.PresentActMoralDilemma(2);
            GameManager.Instance.ResolveActMoralDilemma(2, choseOptionA: true);
            GameManager.Instance.PresentActMoralDilemma(3);
            GameManager.Instance.ResolveActMoralDilemma(3, choseOptionA: true);

            // Syncing into Act IV must preserve all 3 saved squadmates!
            save.SyncRosterForActEntry(4, preserveExistingLosses: true);
            Assert.AreEqual(0, save.KiaCount, "Saving Kozlowski, Reyes, and Rourke must keep all 3 alive into Act IV.");

            // Act IV Dilemma reveals Cpl. Daniel Vance is alive in Sub-Cell 04
            var d4 = StoryDirector.GetActMoralDilemma(4);
            Assert.IsTrue(d4.ContextBody.Contains("Daniel Vance"));
            GameManager.Instance.PresentActMoralDilemma(4);
            GameManager.Instance.ResolveActMoralDilemma(4, choseOptionA: true);
            Assert.IsTrue(save.IsDanielAliveRevealed, "Resolving Act IV dilemma must reveal Daniel Vance is alive.");

            save.ResetCampaignRoster();
        }

        [UnityTest]
        public IEnumerator Story_AllFourEndings_ResolveDeterministically_AndUpdateDossierAndDebrief()
        {
            yield return SceneManager.LoadSceneAsync("Mission01_BorderOutpost", LoadSceneMode.Single);
            yield return null;
            yield return null;

            var save = SaveManager.EnsureInstance();
            save.ResetCampaignRoster();

            // 1. Golden True Ending C: All 3 squadmates saved + Act 4 Sub-Cell 04 route + Broadcast
            save.RecordActChoice(1, 1);
            save.RecordActChoice(2, 1);
            save.RecordActChoice(3, 1);
            save.RecordActChoice(4, 1);
            save.MarkDanielAliveRevealed();
            save.SyncRosterForActEntry(5, preserveExistingLosses: false);

            var golden = StoryDirector.ResolveAct5Ending(CampaignEndingKind.BroadcastBlackout);
            Assert.AreEqual(CampaignEndingKind.VanguardUnbroken, golden);
            save.RecordEndingChoice(golden);
            StoryDirector.ActiveMissionIndex = 5;
            Assert.IsTrue(StoryDirector.GetEndedDebrief(true, 8, 50).Contains("VANGUARD UNBROKEN"));
            Assert.IsTrue(StoryDirector.BuildMemorialRollText(true).Contains("RESCUED ALIVE"));
            Assert.IsTrue(StoryDirector.BuildIntelDossierTabText(1, 8).Contains("RESCUED ALIVE"));

            // 2. Dark Ending D: All 3 squadmates KIA + Silent Kill-Switch
            save.ResetCampaignRoster();
            save.SyncRosterForActEntry(5, preserveExistingLosses: false);
            var dark = StoryDirector.ResolveAct5Ending(CampaignEndingKind.SilentKillSwitch);
            Assert.AreEqual(CampaignEndingKind.GhostOfKarst4, dark);
            save.RecordEndingChoice(dark);
            Assert.IsTrue(StoryDirector.GetEndedDebrief(true, 8, 50).Contains("GHOST OF KARST-4"));

            // 3. Ending A (BroadcastBlackout) when not all 3 saved
            var endingA = StoryDirector.ResolveAct5Ending(CampaignEndingKind.BroadcastBlackout);
            Assert.AreEqual(CampaignEndingKind.BroadcastBlackout, endingA);

            save.ResetCampaignRoster();
        }

        [UnityTest]
        public IEnumerator Story_ReactiveModernWarfareComms_AndSquadReviveBanter_FireCleanly()
        {
            yield return SceneManager.LoadSceneAsync("Mission01_BorderOutpost", LoadSceneMode.Single);
            yield return null;
            yield return null;

            GameManager.Instance.StartMission();
            yield return new WaitForSeconds(0.10f);

            StoryDirector.NotifyFpvDroneSpotted();
            StoryDirector.NotifyArmoredIfvSpotted();
            StoryDirector.NotifyEwJammerDestroyed();
            StoryDirector.NotifyCounterBatteryIncoming();
            StoryDirector.NotifySquadMemberRevived("KOZLOWSKI");
            StoryDirector.NotifyMidMissionBanter(1, 3);
            yield return null;

            Assert.IsNotNull(UIManager.Instance);
            Assert.IsFalse(string.IsNullOrEmpty(StoryDirector.LastCallsign));
        }

        [UnityTest]
        public IEnumerator Story_RuntimeCutscenesReflectSavedSquad_And_Act5SpawnsRescuedDanielNpc()
        {
            yield return SceneManager.LoadSceneAsync("Mission05_AegisCitadel", LoadSceneMode.Single);
            yield return null;
            yield return null;

            var save = SaveManager.EnsureInstance();
            save.ResetCampaignRoster();
            save.RecordActChoice(1, 1);
            save.RecordActChoice(2, 1);
            save.RecordActChoice(3, 1);
            save.RecordActChoice(4, 1);
            save.MarkDanielAliveRevealed();

            var act2Beats = StoryDirector.GetRuntimeIntroCutsceneBeats(2);
            Assert.IsTrue(act2Beats[2].Caption.Contains("alive"), "Saving Marek in Act I must update Act II intro dialogue.");

            var d4 = StoryDirector.GetActMoralDilemma(4);
            Assert.IsFalse(d4.ContextBody.Contains("TWIST:"), "Act IV dilemma must not spoil itself with 'TWIST:' label.");

            GameManager.Instance.StartMission();
            yield return new WaitForSeconds(0.15f);
            Enemies.EnemySpawner.Instance.BeginWave(7);
            yield return null;
            GameManager.Instance.PresentAct4CoreChoice();
            GameManager.Instance.ResolveAct4CoreChoice(CampaignEndingKind.VanguardUnbroken);
            yield return null;

            Assert.IsNotNull(Enemies.EnemySpawner.Instance.RescuedDanielNpc, "Act V Stage 8 must spawn real physical Cpl. Daniel Vance NPC.");
            save.ResetCampaignRoster();
        }
    }
}
