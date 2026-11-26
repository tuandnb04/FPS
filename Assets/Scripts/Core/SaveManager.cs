using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Core
{
    [Serializable]
    public sealed class GameSaveData
    {
        public int credits = 200;
        public int highScore;
        public int highestWave = 1;
        public int highestMissionCompleted;
        public int totalKills;

        public int armorRank;
        public int firepowerRank;
        public int thrusterRank;
        public int greedRank;

        public int selectedWeapon;
        public int secondaryWeapon = 3;
        public int selectedSkin;
        public int muzzleMod;
        public int opticMod;
        public int underbarrelMod;
        public int magazineMod;
        public int ammoMod;
        public int rigKit;

        public List<int> unlockedWeapons = new() { 0, 1, 2, 3, 4, 5, 6 };
        public List<int> unlockedSkins = new() { 0, 1, 2 };
        public List<string> discoveredIntelIds = new();
        public List<string> kiaOperators = new();
        public int lastEndingChoice;
        public int act1Choice;
        public int act2Choice;
        public int act3Choice;
        public int act4Choice;
        public bool danielAliveRevealed;

        public string checksum = string.Empty;
    }

    /// <summary>
    /// Store-ready encrypted JSON persistence with checksum integrity verification
    /// and atomic temp-file swap under Application.persistentDataPath.
    /// </summary>
    public sealed class SaveManager : MonoBehaviour
    {
        private static SaveManager Instance { get; set; }

        public const int MaxUpgradeRank = 5;
        public const int WeaponCount = 7;
        private const string SaveFileName = "vanguard_save.dat";
        private const string EncryptionKey = "VANGUARD_NEON_STORE_2026_KEY!";

        private GameSaveData _data = new();
        private bool _isLoaded;
        private bool _saveDirty;
        private float _dirtySaveTimer;

        public GameSaveData Data
        {
            get
            {
                if (!_isLoaded) Load();
                return _data;
            }
        }

        private static string SaveFilePath => Path.Combine(Application.persistentDataPath, SaveFileName);

        public static SaveManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            Instance = FindAnyObjectByType<SaveManager>(FindObjectsInactive.Include);
            if (Instance != null) return Instance;
            var go = GameObject.Find("GameSystems");
            if (go == null) go = new GameObject("GameSystems");
            var mgr = go.GetComponent<SaveManager>();
            if (mgr == null) mgr = go.AddComponent<SaveManager>();
            return mgr;
        }

        public static bool PendingAutoDeploy { get; set; }
        public static int SelectedMissionIndex { get; set; } = 1;
        public static int PendingCarryScore { get; set; }
        public static int PendingCarryKills { get; set; }
        public static int PendingCarryCredits { get; set; }

        public void RecordMissionCompleted(int missionIndex)
        {
            var clamped = Mathf.Clamp(missionIndex, 1, StoryDirector.CampaignMissionCount);
            if (clamped > Data.highestMissionCompleted)
            {
                Data.highestMissionCompleted = clamped;
                Save();
            }
        }

        public bool IsIntelDiscovered(string intelId)
        {
            return !string.IsNullOrEmpty(intelId) && Data.discoveredIntelIds != null && Data.discoveredIntelIds.Contains(intelId);
        }

        public bool UnlockIntelLog(string intelId)
        {
            if (string.IsNullOrEmpty(intelId)) return false;
            Data.discoveredIntelIds ??= new List<string>();
            if (Data.discoveredIntelIds.Contains(intelId)) return false;
            Data.discoveredIntelIds.Add(intelId);
            Save();
            return true;
        }

        public int DiscoveredIntelCount => Data.discoveredIntelIds != null ? Data.discoveredIntelIds.Count : 0;

        public bool IsOperatorKia(string roleTag)
        {
            return !string.IsNullOrEmpty(roleTag) && Data.kiaOperators != null && Data.kiaOperators.Contains(roleTag);
        }

        public bool MarkOperatorKia(string roleTag)
        {
            if (string.IsNullOrEmpty(roleTag)) return false;
            Data.kiaOperators ??= new List<string>();
            if (Data.kiaOperators.Contains(roleTag)) return false;
            Data.kiaOperators.Add(roleTag);
            Save();
            return true;
        }

        public int KiaCount => Data.kiaOperators != null ? Data.kiaOperators.Count : 0;

        public CampaignEndingKind LastEndingChoice => (CampaignEndingKind)Mathf.Clamp(Data.lastEndingChoice, 0, 4);

        public void RecordEndingChoice(CampaignEndingKind choice)
        {
            Data.lastEndingChoice = (int)choice;
            Save();
        }

        public bool IsDanielAliveRevealed => Data.danielAliveRevealed;

        public void MarkDanielAliveRevealed()
        {
            if (Data.danielAliveRevealed) return;
            Data.danielAliveRevealed = true;
            Save();
        }

        public int GetActChoice(int missionIndex)
        {
            return missionIndex switch
            {
                1 => Data.act1Choice,
                2 => Data.act2Choice,
                3 => Data.act3Choice,
                4 => Data.act4Choice,
                _ => 0
            };
        }

        public void RecordActChoice(int missionIndex, int optionIndex)
        {
            switch (missionIndex)
            {
                case 1: Data.act1Choice = optionIndex; break;
                case 2: Data.act2Choice = optionIndex; break;
                case 3: Data.act3Choice = optionIndex; break;
                case 4: Data.act4Choice = optionIndex; break;
            }
            Save();
        }

        public bool IsOperatorSavedByChoice(string roleTag)
        {
            if (roleTag == SquadCallsigns.Recon) return Data.act1Choice == 1;
            if (roleTag == SquadCallsigns.Breacher) return Data.act2Choice == 1;
            if (roleTag == SquadCallsigns.Officer) return Data.act3Choice == 1;
            return false;
        }

        public void SyncRosterForActEntry(int missionIndex, bool preserveExistingLosses)
        {
            Data.kiaOperators ??= new List<string>();
            if (!preserveExistingLosses)
            {
                Data.kiaOperators.Clear();
            }
            if (missionIndex >= 2 && Data.act1Choice != 1 && !Data.kiaOperators.Contains(SquadCallsigns.Recon))
                Data.kiaOperators.Add(SquadCallsigns.Recon);
            if (missionIndex >= 3 && Data.act2Choice != 1 && !Data.kiaOperators.Contains(SquadCallsigns.Breacher))
                Data.kiaOperators.Add(SquadCallsigns.Breacher);
            if (missionIndex >= 4 && Data.act3Choice != 1 && !Data.kiaOperators.Contains(SquadCallsigns.Officer))
                Data.kiaOperators.Add(SquadCallsigns.Officer);
            Save();
        }

        public void ResetCampaignRoster()
        {
            Data.kiaOperators ??= new List<string>();
            Data.kiaOperators.Clear();
            Data.lastEndingChoice = 0;
            Data.act1Choice = 0;
            Data.act2Choice = 0;
            Data.act3Choice = 0;
            Data.act4Choice = 0;
            Data.danielAliveRevealed = false;
            Save();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Load();
        }

        private void Update()
        {
            if (!_saveDirty) return;
            _dirtySaveTimer -= Time.unscaledDeltaTime;
            if (_dirtySaveTimer <= 0f)
            {
                Save();
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) FlushIfDirty();
        }

        private void OnApplicationQuit()
        {
            FlushIfDirty();
        }

        public void FlushIfDirty()
        {
            if (_saveDirty) Save();
        }

        private void OnDestroy()
        {
            FlushIfDirty();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Load()
        {
            var mainPath = SaveFilePath;
            var bakPath = mainPath + ".bak";

            if (TryReadValidatedFile(mainPath, out var loaded))
            {
                _data = loaded;
            }
            else if (TryReadValidatedFile(bakPath, out var backupLoaded))
            {
                _data = backupLoaded;
            }
            else
            {
                _data = CreateFreshData();
            }

            NormalizeLists(_data);
            _isLoaded = true;
        }

        public void Save()
        {
            _saveDirty = false;
            _dirtySaveTimer = 0f;
            if (!_isLoaded && _data == null) _data = CreateFreshData();
            NormalizeLists(_data);
            _data.checksum = ComputeChecksum(_data);

            var json = JsonUtility.ToJson(_data, false);
            var plainBytes = Encoding.UTF8.GetBytes(json);
            var cipherBytes = XorBytes(plainBytes, EncryptionKey);
            var encodedPayload = Convert.ToBase64String(cipherBytes);

            var mainPath = SaveFilePath;
            var tmpPath = mainPath + ".tmp";
            var bakPath = mainPath + ".bak";

            var dir = Path.GetDirectoryName(mainPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllText(tmpPath, encodedPayload, Encoding.UTF8);

            if (File.Exists(bakPath))
            {
                File.Delete(bakPath);
            }
            if (File.Exists(mainPath))
            {
                File.Move(mainPath, bakPath);
            }
            File.Move(tmpPath, mainPath);
            PlayerPrefs.SetInt("Vanguard_HighScore", _data.highScore);
            PlayerPrefs.Save();
        }

        public void AddCredits(int amount)
        {
            if (amount <= 0) return;
            Data.credits += amount;
            _saveDirty = true;
            _dirtySaveTimer = 1.5f;
        }

        public static int GetUpgradeCost(int currentRank)
        {
            if (currentRank >= MaxUpgradeRank) return 0;
            return 100 + currentRank * 75;
        }

        public int GetUpgradeRank(string statKey)
        {
            var d = Data;
            return statKey switch
            {
                "armor" => d.armorRank,
                "firepower" => d.firepowerRank,
                "thruster" => d.thrusterRank,
                "greed" => d.greedRank,
                _ => 0
            };
        }

        public bool TryUpgradeStat(string statKey)
        {
            var rank = GetUpgradeRank(statKey);
            if (rank >= MaxUpgradeRank) return false;
            var cost = GetUpgradeCost(rank);
            if (Data.credits < cost) return false;

            _data.credits -= cost;
            switch (statKey)
            {
                case "armor": _data.armorRank++; break;
                case "firepower": _data.firepowerRank++; break;
                case "thruster": _data.thrusterRank++; break;
                case "greed": _data.greedRank++; break;
                default:
                    _data.credits += cost;
                    return false;
            }
            Save();
            return true;
        }

        public bool IsWeaponUnlocked(int id)
        {
            return id is >= 0 and < WeaponCount;
        }

        public bool TryUnlockOrEquipWeapon(int id, int cost)
        {
            if (id is < 0 or >= WeaponCount) return false;
            Data.unlockedWeapons ??= new List<int>();
            if (!Data.unlockedWeapons.Contains(id)) Data.unlockedWeapons.Add(id);
            Data.selectedWeapon = id;
            Save();
            return true;
        }

        public bool IsSkinUnlocked(int id)
        {
            return id is >= 0 and <= 2;
        }

        public bool TryUnlockOrEquipSkin(int id, int cost)
        {
            if (id is < 0 or > 2) return false;
            Data.unlockedSkins ??= new List<int>();
            if (!Data.unlockedSkins.Contains(id)) Data.unlockedSkins.Add(id);
            Data.selectedSkin = id;
            Save();
            return true;
        }

        public int GetLoadoutSlot(int slotIndex)
        {
            var d = Data;
            return slotIndex switch
            {
                0 => Mathf.Clamp(d.muzzleMod, 0, 2),
                1 => Mathf.Clamp(d.opticMod, 0, 2),
                2 => Mathf.Clamp(d.underbarrelMod, 0, 2),
                3 => Mathf.Clamp(d.magazineMod, 0, 2),
                4 => Mathf.Clamp(d.ammoMod, 0, 2),
                5 => Mathf.Clamp(d.rigKit, 0, 2),
                _ => 0
            };
        }

        public void SetLoadoutSlot(int slotIndex, int value)
        {
            var clamped = Mathf.Clamp(value, 0, 2);
            switch (slotIndex)
            {
                case 0: Data.muzzleMod = clamped; break;
                case 1: Data.opticMod = clamped; break;
                case 2: Data.underbarrelMod = clamped; break;
                case 3: Data.magazineMod = clamped; break;
                case 4: Data.ammoMod = clamped; break;
                case 5: Data.rigKit = clamped; break;
                default: return;
            }
            Save();
        }

        public bool TrySetSecondaryWeapon(int id)
        {
            if (id is < 0 or >= WeaponCount) return false;
            Data.unlockedWeapons ??= new List<int>();
            if (!Data.unlockedWeapons.Contains(id)) Data.unlockedWeapons.Add(id);
            Data.secondaryWeapon = id;
            Save();
            return true;
        }

        public int CycleLoadoutSlot(int slotIndex)
        {
            var next = (GetLoadoutSlot(slotIndex) + 1) % 3;
            SetLoadoutSlot(slotIndex, next);
            return next;
        }

        public void RecordRunResult(int runScore, int runKills, int waveReached)
        {
            var d = Data;
            if (runScore > d.highScore) d.highScore = runScore;
            if (waveReached > d.highestWave) d.highestWave = waveReached;
            d.totalKills += Mathf.Max(0, runKills);
            Save();
        }

        private static GameSaveData CreateFreshData()
        {
            return new GameSaveData
            {
                credits = 200,
                highScore = 0,
                highestWave = 1,
                totalKills = 0,
                armorRank = 0,
                firepowerRank = 0,
                thrusterRank = 0,
                greedRank = 0,
                selectedWeapon = 0,
                secondaryWeapon = 3,
                selectedSkin = 0,
                muzzleMod = 0,
                opticMod = 0,
                underbarrelMod = 0,
                magazineMod = 0,
                ammoMod = 0,
                rigKit = 0,
                unlockedWeapons = new List<int> { 0, 1, 2, 3, 4, 5, 6 },
                unlockedSkins = new List<int> { 0, 1, 2 },
                discoveredIntelIds = new List<string>(),
                kiaOperators = new List<string>()
            };
        }

        private static void NormalizeLists(GameSaveData d)
        {
            d.highestMissionCompleted = Mathf.Clamp(d.highestMissionCompleted, 0, StoryDirector.CampaignMissionCount);
            d.unlockedWeapons ??= new List<int>();
            d.unlockedWeapons.RemoveAll(id => id < 0 || id >= WeaponCount);
            for (var i = 0; i < WeaponCount; i++)
            {
                if (!d.unlockedWeapons.Contains(i)) d.unlockedWeapons.Add(i);
            }
            d.unlockedSkins ??= new List<int>();
            for (var i = 0; i <= 2; i++)
            {
                if (!d.unlockedSkins.Contains(i)) d.unlockedSkins.Add(i);
            }
            d.discoveredIntelIds ??= new List<string>();
            d.kiaOperators ??= new List<string>();
            d.muzzleMod = Mathf.Clamp(d.muzzleMod, 0, 2);
            d.opticMod = Mathf.Clamp(d.opticMod, 0, 2);
            d.underbarrelMod = Mathf.Clamp(d.underbarrelMod, 0, 2);
            d.magazineMod = Mathf.Clamp(d.magazineMod, 0, 2);
            d.ammoMod = Mathf.Clamp(d.ammoMod, 0, 2);
            d.rigKit = Mathf.Clamp(d.rigKit, 0, 2);
            if (!d.unlockedWeapons.Contains(d.selectedWeapon)) d.selectedWeapon = 0;
            d.secondaryWeapon = Mathf.Clamp(d.secondaryWeapon, 0, WeaponCount - 1);
            if (d.secondaryWeapon == d.selectedWeapon) d.secondaryWeapon = d.selectedWeapon == 3 ? 0 : 3;
            if (!d.unlockedSkins.Contains(d.selectedSkin)) d.selectedSkin = 0;
        }

        private static bool TryReadValidatedFile(string path, out GameSaveData loaded)
        {
            loaded = null;
            if (!File.Exists(path)) return false;

            try
            {
                var encoded = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrEmpty(encoded)) return false;
                var cipherBytes = Convert.FromBase64String(encoded);
                var plainBytes = XorBytes(cipherBytes, EncryptionKey);
                var json = Encoding.UTF8.GetString(plainBytes);
                var parsed = JsonUtility.FromJson<GameSaveData>(json);
                if (parsed == null) return false;

                var expected = ComputeChecksum(parsed);
                if (!string.Equals(parsed.checksum, expected, StringComparison.Ordinal))
                {
                    return false;
                }

                loaded = parsed;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static string ComputeChecksum(GameSaveData d)
        {
            var sb = new StringBuilder();
            sb.Append(d.credits).Append('|')
              .Append(d.highScore).Append('|')
              .Append(d.highestWave).Append('|')
              .Append(d.highestMissionCompleted).Append('|')
              .Append(d.totalKills).Append('|')
              .Append(d.armorRank).Append('|')
              .Append(d.firepowerRank).Append('|')
              .Append(d.thrusterRank).Append('|')
              .Append(d.greedRank).Append('|')
              .Append(d.selectedWeapon).Append('|')
              .Append(d.selectedSkin).Append('|');

            if (d.unlockedWeapons != null)
            {
                foreach (var t in d.unlockedWeapons)
                    sb.Append(t).Append(',');
            }
            sb.Append('|');
            if (d.unlockedSkins != null)
            {
                foreach (var t in d.unlockedSkins)
                    sb.Append(t).Append(',');
            }
            if (d.discoveredIntelIds is { Count: > 0 })
            {
                sb.Append('|');
                foreach (var id in d.discoveredIntelIds)
                    sb.Append(id).Append(',');
            }
            if (d.kiaOperators is { Count: > 0 } || d.lastEndingChoice != 0)
            {
                sb.Append('|').Append(d.lastEndingChoice).Append(':');
                if (d.kiaOperators != null)
                {
                    foreach (var op in d.kiaOperators)
                        sb.Append(op).Append(',');
                }
            }
            if (d.muzzleMod != 0 || d.underbarrelMod != 0 || d.magazineMod != 0 || d.rigKit != 0)
            {
                sb.Append("|G:").Append(d.muzzleMod).Append(',').Append(d.underbarrelMod).Append(',')
                  .Append(d.magazineMod).Append(',').Append(d.rigKit);
            }
            if (d.opticMod != 0 || d.ammoMod != 0 || d.secondaryWeapon != 3)
            {
                sb.Append("|G2:").Append(d.opticMod).Append(',').Append(d.ammoMod).Append(',').Append(d.secondaryWeapon);
            }

            var hash = 2166136261u;
            var raw = sb.ToString();
            foreach (var t in raw)
            {
                hash ^= t;
                hash *= 16777619u;
            }
            return hash.ToString("X8");
        }

        private static byte[] XorBytes(byte[] input, string key)
        {
            var keyBytes = Encoding.UTF8.GetBytes(key);
            var result = new byte[input.Length];
            for (var i = 0; i < input.Length; i++)
            {
                result[i] = (byte)(input[i] ^ keyBytes[i % keyBytes.Length]);
            }
            return result;
        }
    }
}
