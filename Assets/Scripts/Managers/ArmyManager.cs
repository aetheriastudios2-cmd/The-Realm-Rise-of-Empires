using System;
using System.Collections.Generic;
using UnityEngine;
using Titanforge.Core;
using Titanforge.Armies;
using Titanforge.Save;

namespace Titanforge.Managers
{
    /// <summary>
    /// Tracks the player's standing army: how many soldiers of each
    /// TroopType they have recruited and each troop type's upgrade
    /// level. ArmySpawner reads from here to know what to deploy
    /// into a battle.
    /// </summary>
    public class ArmyManager : MonoBehaviour
    {
        public static ArmyManager Instance { get; private set; }

        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = true;

        [Header("Troop Registry")]
        [Tooltip("One TroopData asset per TroopType. Drag every troop template here.")]
        [SerializeField] private List<TroopData> troopRegistry = new List<TroopData>();

        [Header("Save Data")]
        [SerializeField] private string saveFileName = "army";

        [Serializable]
        public class Regiment
        {
            public TroopType troopType;
            public int soldierCount;
            public int level = 1;
        }

        [Header("Inspector-Friendly Live State")]
        [SerializeField] private List<Regiment> regimentsDebugView = new List<Regiment>();

        /// <summary>Raised whenever a regiment's soldier count or level changes.</summary>
        public event Action<Regiment> OnRegimentChanged;

        private readonly Dictionary<TroopType, TroopData> _registryLookup = new Dictionary<TroopType, TroopData>();
        private readonly Dictionary<TroopType, Regiment> _regiments = new Dictionary<TroopType, Regiment>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[ArmyManager] Duplicate ArmyManager detected. Destroying the new one.");
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            BuildRegistryLookup();
            InitializeRegiments();
        }

        private void Start()
        {
            LoadArmyData();
        }

        private void BuildRegistryLookup()
        {
            _registryLookup.Clear();

            foreach (TroopData data in troopRegistry)
            {
                if (data == null)
                {
                    Debug.LogWarning("[ArmyManager] Null entry found in troopRegistry. Skipping.");
                    continue;
                }

                if (_registryLookup.ContainsKey(data.troopType))
                {
                    Debug.LogWarning($"[ArmyManager] Duplicate TroopData for type {data.troopType}. Keeping the first one found.");
                    continue;
                }

                _registryLookup.Add(data.troopType, data);
            }
        }

        private void InitializeRegiments()
        {
            _regiments.Clear();
            foreach (TroopType type in Enum.GetValues(typeof(TroopType)))
            {
                _regiments[type] = new Regiment { troopType = type, soldierCount = 0, level = 1 };
            }
            RefreshDebugView();
        }

        public TroopData GetTroopData(TroopType type)
        {
            return _registryLookup.TryGetValue(type, out TroopData data) ? data : null;
        }

        public int GetSoldierCount(TroopType type) => _regiments.TryGetValue(type, out Regiment r) ? r.soldierCount : 0;

        public int GetRegimentLevel(TroopType type) => _regiments.TryGetValue(type, out Regiment r) ? r.level : 1;

        public IReadOnlyCollection<Regiment> GetAllRegiments() => _regiments.Values;

        // ------------------------------------------------------------
        // Recruitment
        // ------------------------------------------------------------

        /// <summary>Spends resources and adds <paramref name="amount"/> soldiers of <paramref name="type"/> to the standing army.</summary>
        public bool RecruitTroops(TroopType type, int amount)
        {
            if (amount <= 0)
            {
                Debug.LogWarning("[ArmyManager] RecruitTroops called with a non-positive amount.");
                return false;
            }

            TroopData data = GetTroopData(type);
            if (data == null)
            {
                Debug.LogError($"[ArmyManager] No TroopData registered for {type}. Did you forget to add it to troopRegistry?");
                return false;
            }

            if (ResourceManager.Instance == null)
            {
                Debug.LogError("[ArmyManager] ResourceManager.Instance is null - cannot validate or spend recruit cost.");
                return false;
            }

            List<ResourceCost> cost = data.GetRecruitCost(amount);
            if (!ResourceManager.Instance.SpendResources(cost))
            {
                if (enableDebugLogs)
                {
                    Debug.Log($"[ArmyManager] Cannot afford to recruit {amount}x {data.displayName}.");
                }
                return false;
            }

            Regiment regiment = _regiments[type];
            regiment.soldierCount += amount;
            RefreshDebugView();
            OnRegimentChanged?.Invoke(regiment);

            if (enableDebugLogs)
            {
                Debug.Log($"[ArmyManager] Recruited {amount}x {data.displayName} (total {regiment.soldierCount}).");
            }

            return true;
        }

        /// <summary>Spends resources to upgrade an entire troop type by one level.</summary>
        public bool UpgradeTroopType(TroopType type)
        {
            TroopData data = GetTroopData(type);
            if (data == null)
            {
                Debug.LogError($"[ArmyManager] No TroopData registered for {type}.");
                return false;
            }

            Regiment regiment = _regiments[type];
            if (regiment.level >= data.maxLevel)
            {
                Debug.Log($"[ArmyManager] {data.displayName} is already at max level.");
                return false;
            }

            if (ResourceManager.Instance == null)
            {
                Debug.LogError("[ArmyManager] ResourceManager.Instance is null - cannot validate or spend upgrade cost.");
                return false;
            }

            List<ResourceCost> cost = data.GetUpgradeCostForLevel(regiment.level);
            if (!ResourceManager.Instance.SpendResources(cost))
            {
                if (enableDebugLogs)
                {
                    Debug.Log($"[ArmyManager] Cannot afford to upgrade {data.displayName}.");
                }
                return false;
            }

            regiment.level++;
            RefreshDebugView();
            OnRegimentChanged?.Invoke(regiment);

            if (enableDebugLogs)
            {
                Debug.Log($"[ArmyManager] Upgraded {data.displayName} to level {regiment.level}.");
            }

            return true;
        }

        /// <summary>Removes soldiers from a regiment (e.g. battle losses are reconciled after combat).</summary>
        public void RemoveSoldiers(TroopType type, int amount)
        {
            if (amount <= 0 || !_regiments.TryGetValue(type, out Regiment regiment))
            {
                return;
            }

            regiment.soldierCount = Mathf.Max(0, regiment.soldierCount - amount);
            RefreshDebugView();
            OnRegimentChanged?.Invoke(regiment);
        }

        // ------------------------------------------------------------
        // Save / Load
        // ------------------------------------------------------------

        [Serializable]
        private class ArmySaveData
        {
            public List<Regiment> regiments = new List<Regiment>();
        }

        public void SaveArmyData()
        {
            var saveData = new ArmySaveData();
            foreach (Regiment regiment in _regiments.Values)
            {
                saveData.regiments.Add(regiment);
            }

            bool success = SaveSystem.Save(saveFileName, saveData);

            if (enableDebugLogs)
            {
                Debug.Log(success
                    ? "[ArmyManager] Army data saved successfully."
                    : "[ArmyManager] Army save FAILED.");
            }
        }

        public void LoadArmyData()
        {
            if (!SaveSystem.Load(saveFileName, out ArmySaveData saveData) || saveData?.regiments == null)
            {
                if (enableDebugLogs)
                {
                    Debug.Log("[ArmyManager] No army save found - starting with an empty standing army.");
                }
                return;
            }

            foreach (Regiment savedRegiment in saveData.regiments)
            {
                if (_regiments.ContainsKey(savedRegiment.troopType))
                {
                    _regiments[savedRegiment.troopType] = savedRegiment;
                }
            }

            RefreshDebugView();

            if (enableDebugLogs)
            {
                Debug.Log("[ArmyManager] Army data loaded.");
            }
        }

        private void RefreshDebugView()
        {
            regimentsDebugView.Clear();
            regimentsDebugView.AddRange(_regiments.Values);
        }

        private void OnApplicationQuit()
        {
            SaveArmyData();
        }
    }
}
