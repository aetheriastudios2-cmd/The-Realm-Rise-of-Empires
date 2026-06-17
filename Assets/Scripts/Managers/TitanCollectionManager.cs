using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Titanforge.Core;
using Titanforge.Titans;
using Titanforge.Save;

namespace Titanforge.Managers
{
    /// <summary>
    /// Owns the player's persistent Titan collection: which Titans they
    /// have, their level/experience, and equipped gear. Combat-facing
    /// systems (TitanSpawner) read from here to know what stats to give
    /// a TitanUnit when it enters battle.
    /// </summary>
    public class TitanCollectionManager : MonoBehaviour
    {
        public static TitanCollectionManager Instance { get; private set; }

        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = true;

        [Header("Data Sources")]
        [Tooltip("Master list of every Titan species. Used to resolve titanId references.")]
        [SerializeField] private TitanDatabase titanDatabase;

        [Tooltip("Every equippable item in the game. Used to resolve equipmentId references.")]
        [SerializeField] private List<TitanEquipment> equipmentRegistry = new List<TitanEquipment>();

        [Header("Save Data")]
        [SerializeField] private string saveFileName = "titan_collection";

        [Header("Inspector-Friendly Live State")]
        [SerializeField] private List<TitanInstance> ownedTitansDebugView = new List<TitanInstance>();

        /// <summary>Raised whenever a Titan is added, leveled up, or has equipment changed.</summary>
        public event Action<TitanInstance> OnCollectionChanged;

        private readonly List<TitanInstance> _ownedTitans = new List<TitanInstance>();
        private Dictionary<string, TitanEquipment> _equipmentLookup;

        public TitanDatabase Database => titanDatabase;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[TitanCollectionManager] Duplicate TitanCollectionManager detected. Destroying the new one.");
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            BuildEquipmentLookup();

            if (titanDatabase == null)
            {
                Debug.LogError("[TitanCollectionManager] No TitanDatabase assigned in the Inspector - collection features will not work.");
            }
        }

        private void Start()
        {
            LoadCollection();
        }

        private void BuildEquipmentLookup()
        {
            _equipmentLookup = new Dictionary<string, TitanEquipment>();

            foreach (TitanEquipment equipment in equipmentRegistry)
            {
                if (equipment == null)
                {
                    continue;
                }

                if (_equipmentLookup.ContainsKey(equipment.equipmentId))
                {
                    Debug.LogWarning($"[TitanCollectionManager] Duplicate equipmentId '{equipment.equipmentId}'. Keeping the first one.");
                    continue;
                }

                _equipmentLookup.Add(equipment.equipmentId, equipment);
            }
        }

        // ------------------------------------------------------------
        // Collection management
        // ------------------------------------------------------------

        /// <summary>Adds a brand-new level-1 Titan of the given species to the collection (e.g. from a pack opening).</summary>
        public TitanInstance AddTitanToCollection(TitanData data)
        {
            if (data == null)
            {
                Debug.LogError("[TitanCollectionManager] AddTitanToCollection called with null TitanData.");
                return null;
            }

            var instance = new TitanInstance(data.titanId);
            _ownedTitans.Add(instance);
            RefreshDebugView();

            if (enableDebugLogs)
            {
                Debug.Log($"[TitanCollectionManager] Added new Titan '{data.displayName}' (instance {instance.instanceId}) to collection.");
            }

            OnCollectionChanged?.Invoke(instance);
            return instance;
        }

        public TitanInstance GetInstanceById(string instanceId)
        {
            if (string.IsNullOrEmpty(instanceId))
            {
                return null;
            }

            return _ownedTitans.FirstOrDefault(t => t.instanceId == instanceId);
        }

        public IReadOnlyList<TitanInstance> GetOwnedTitans() => _ownedTitans;

        /// <summary>Resolves a TitanInstance's species template. Null-safe.</summary>
        public TitanData GetTitanData(TitanInstance instance)
        {
            if (instance == null || titanDatabase == null)
            {
                return null;
            }

            return titanDatabase.GetById(instance.titanId);
        }

        // ------------------------------------------------------------
        // Leveling / Experience
        // ------------------------------------------------------------

        /// <summary>
        /// Grants experience to a Titan, automatically applying any level-ups
        /// that the gained experience covers (capped at the species' maxLevel).
        /// </summary>
        public void AddExperience(string instanceId, int amount)
        {
            if (amount < 0)
            {
                Debug.LogWarning("[TitanCollectionManager] AddExperience called with a negative amount. Ignoring.");
                return;
            }

            TitanInstance instance = GetInstanceById(instanceId);
            if (instance == null)
            {
                Debug.LogWarning($"[TitanCollectionManager] AddExperience: no Titan instance with id '{instanceId}'.");
                return;
            }

            TitanData data = GetTitanData(instance);
            if (data == null)
            {
                Debug.LogError($"[TitanCollectionManager] AddExperience: could not resolve TitanData for instance '{instanceId}'.");
                return;
            }

            instance.experience += amount;

            while (instance.level < data.maxLevel)
            {
                int required = data.GetExperienceToNextLevel(instance.level);
                if (instance.experience < required)
                {
                    break;
                }

                instance.experience -= required;
                instance.level++;

                if (enableDebugLogs)
                {
                    Debug.Log($"[TitanCollectionManager] {data.displayName} ({instanceId}) leveled up to {instance.level}!");
                }
            }

            if (instance.level >= data.maxLevel)
            {
                instance.experience = 0;
            }

            OnCollectionChanged?.Invoke(instance);
        }

        /// <summary>
        /// Spends resources to immediately upgrade a Titan by one level
        /// (an alternative progression path to battle experience).
        /// </summary>
        public bool UpgradeTitan(string instanceId)
        {
            TitanInstance instance = GetInstanceById(instanceId);
            if (instance == null)
            {
                Debug.LogWarning($"[TitanCollectionManager] UpgradeTitan: no Titan instance with id '{instanceId}'.");
                return false;
            }

            TitanData data = GetTitanData(instance);
            if (data == null)
            {
                Debug.LogError($"[TitanCollectionManager] UpgradeTitan: could not resolve TitanData for instance '{instanceId}'.");
                return false;
            }

            if (instance.level >= data.maxLevel)
            {
                Debug.Log($"[TitanCollectionManager] {data.displayName} is already at max level.");
                return false;
            }

            if (ResourceManager.Instance == null)
            {
                Debug.LogError("[TitanCollectionManager] ResourceManager.Instance is null - cannot validate or spend upgrade cost.");
                return false;
            }

            List<ResourceCost> cost = data.GetUpgradeCostForLevel(instance.level);
            if (!ResourceManager.Instance.SpendResources(cost))
            {
                if (enableDebugLogs)
                {
                    Debug.Log($"[TitanCollectionManager] Cannot afford to upgrade {data.displayName}.");
                }
                return false;
            }

            instance.level++;
            OnCollectionChanged?.Invoke(instance);

            if (enableDebugLogs)
            {
                Debug.Log($"[TitanCollectionManager] Upgraded {data.displayName} to level {instance.level}.");
            }

            return true;
        }

        // ------------------------------------------------------------
        // Equipment
        // ------------------------------------------------------------

        /// <summary>Equips an item, replacing anything already in that slot.</summary>
        public bool EquipItem(string instanceId, string equipmentId)
        {
            TitanInstance instance = GetInstanceById(instanceId);
            if (instance == null)
            {
                Debug.LogWarning($"[TitanCollectionManager] EquipItem: no Titan instance with id '{instanceId}'.");
                return false;
            }

            if (_equipmentLookup == null || !_equipmentLookup.TryGetValue(equipmentId, out TitanEquipment equipment))
            {
                Debug.LogWarning($"[TitanCollectionManager] EquipItem: no equipment registered with id '{equipmentId}'.");
                return false;
            }

            // Remove anything currently in the same slot before equipping the new item.
            instance.equippedEquipmentIds.RemoveAll(id =>
                _equipmentLookup.TryGetValue(id, out TitanEquipment existing) && existing.slot == equipment.slot);

            instance.equippedEquipmentIds.Add(equipmentId);
            OnCollectionChanged?.Invoke(instance);

            if (enableDebugLogs)
            {
                Debug.Log($"[TitanCollectionManager] Equipped '{equipment.displayName}' on instance '{instanceId}'.");
            }

            return true;
        }

        /// <summary>Unequips whatever is in the given slot, if anything.</summary>
        public void UnequipSlot(string instanceId, EquipmentSlot slot)
        {
            TitanInstance instance = GetInstanceById(instanceId);
            if (instance == null || _equipmentLookup == null)
            {
                return;
            }

            instance.equippedEquipmentIds.RemoveAll(id =>
                _equipmentLookup.TryGetValue(id, out TitanEquipment existing) && existing.slot == slot);

            OnCollectionChanged?.Invoke(instance);
        }

        /// <summary>
        /// Computes the fully-resolved stats (level scaling + equipment bonuses)
        /// for an owned Titan. Used by TitanSpawner to configure a TitanUnit.
        /// </summary>
        public TitanStats GetEffectiveStats(TitanInstance instance)
        {
            TitanData data = GetTitanData(instance);
            if (data == null || instance == null)
            {
                Debug.LogError("[TitanCollectionManager] GetEffectiveStats: instance or its TitanData is null - returning zeroed stats.");
                return new TitanStats();
            }

            var stats = new TitanStats
            {
                maxHealth = data.GetHealthAtLevel(instance.level),
                attack = data.GetAttackAtLevel(instance.level),
                defense = data.GetDefenseAtLevel(instance.level),
                critChance = data.baseCritChance,
                critDamageMultiplier = data.critDamageMultiplier,
                attackCooldownSeconds = data.attackCooldownSeconds,
                attackRange = data.attackRange,
                moveSpeed = data.moveSpeed,
            };

            if (_equipmentLookup != null)
            {
                foreach (string equipmentId in instance.equippedEquipmentIds)
                {
                    if (!_equipmentLookup.TryGetValue(equipmentId, out TitanEquipment equipment) || equipment == null)
                    {
                        continue;
                    }

                    stats.maxHealth += equipment.bonusHealth;
                    stats.attack += equipment.bonusAttack;
                    stats.defense += equipment.bonusDefense;
                    stats.critChance = Mathf.Clamp01(stats.critChance + equipment.bonusCritChance);
                }
            }

            return stats;
        }

        // ------------------------------------------------------------
        // Save / Load
        // ------------------------------------------------------------

        [Serializable]
        private class CollectionSaveData
        {
            public List<TitanInstance> titans = new List<TitanInstance>();
        }

        public void SaveCollection()
        {
            var saveData = new CollectionSaveData { titans = _ownedTitans };
            bool success = SaveSystem.Save(saveFileName, saveData);

            if (enableDebugLogs)
            {
                Debug.Log(success
                    ? $"[TitanCollectionManager] Saved {_ownedTitans.Count} Titans."
                    : "[TitanCollectionManager] Titan collection save FAILED.");
            }
        }

        public void LoadCollection()
        {
            if (!SaveSystem.Load(saveFileName, out CollectionSaveData saveData) || saveData?.titans == null)
            {
                if (enableDebugLogs)
                {
                    Debug.Log("[TitanCollectionManager] No Titan collection save found - starting empty.");
                }
                return;
            }

            _ownedTitans.Clear();
            _ownedTitans.AddRange(saveData.titans);
            RefreshDebugView();

            if (enableDebugLogs)
            {
                Debug.Log($"[TitanCollectionManager] Loaded {_ownedTitans.Count} Titans.");
            }
        }

        private void RefreshDebugView()
        {
            ownedTitansDebugView.Clear();
            ownedTitansDebugView.AddRange(_ownedTitans);
        }

        private void OnApplicationQuit()
        {
            SaveCollection();
        }
    }
}
