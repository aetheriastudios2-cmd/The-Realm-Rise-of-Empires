using System;
using System.Collections.Generic;
using UnityEngine;
using Titanforge.Core;
using Titanforge.Save;

namespace Titanforge.Managers
{
    /// <summary>
    /// Central authority for every economy resource in Titanforge:
    /// Food, Wood, Stone, Iron, Gold, Gems and Population.
    ///
    /// Other systems (BuildingManager, TitanPackManager, ArmyManager, ...)
    /// should never mutate resource totals directly - they call into this
    /// manager so that UI, save data and validation always stay in sync.
    /// </summary>
    public class ResourceManager : MonoBehaviour
    {
        // ------------------------------------------------------------
        // Singleton
        // ------------------------------------------------------------

        /// <summary>Global access point. Null until Awake() has run.</summary>
        public static ResourceManager Instance { get; private set; }

        [Header("Debug")]
        [Tooltip("If enabled, every resource change is written to the Console.")]
        [SerializeField] private bool enableDebugLogs = true;

        [Header("Starting Resources")]
        [Tooltip("Resource values a brand-new game (no save file) starts with.")]
        [SerializeField]
        private List<ResourceCost> startingResources = new List<ResourceCost>
        {
            new ResourceCost(ResourceType.Food, 500),
            new ResourceCost(ResourceType.Wood, 500),
            new ResourceCost(ResourceType.Stone, 300),
            new ResourceCost(ResourceType.Iron, 100),
            new ResourceCost(ResourceType.Gold, 1000),
            new ResourceCost(ResourceType.Gems, 50),
            new ResourceCost(ResourceType.Population, 10),
        };

        [Header("Inspector-Friendly Live Values")]
        [Tooltip("Read-only snapshot of current resources for quick inspection while playing in the Editor. Do not edit at runtime - use AddResource/SpendResource instead.")]
        [SerializeField] private List<ResourceCost> currentResourcesDebugView = new List<ResourceCost>();

        [Header("Save Data")]
        [Tooltip("File name (without extension) used when saving/loading resources.")]
        [SerializeField] private string saveFileName = "resources";

        [Tooltip("Optional cap per resource type. Leave at 0 for a given type to mean 'no cap'.")]
        [SerializeField]
        private List<ResourceCost> resourceCaps = new List<ResourceCost>();

        /// <summary>Raised whenever a single resource amount changes. Used by UI to refresh.</summary>
        public event Action<ResourceType, int> OnResourceChanged;

        /// <summary>Raised after all resources have been loaded or reset, so UI can do a full refresh.</summary>
        public event Action OnResourcesRefreshed;

        private readonly Dictionary<ResourceType, int> _resources = new Dictionary<ResourceType, int>();
        private readonly Dictionary<ResourceType, int> _caps = new Dictionary<ResourceType, int>();

        // ------------------------------------------------------------
        // Unity lifecycle
        // ------------------------------------------------------------

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[ResourceManager] Duplicate ResourceManager detected in scene. Destroying the new one.");
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            BuildCapsLookup();
            InitializeDefaults();
        }

        private void Start()
        {
            // Try to load a previous save; if none exists we simply keep
            // the defaults that InitializeDefaults() already populated.
            LoadResources();
            UpdateUI();
        }

        // ------------------------------------------------------------
        // Setup helpers
        // ------------------------------------------------------------

        private void BuildCapsLookup()
        {
            _caps.Clear();
            if (resourceCaps == null)
            {
                return;
            }

            foreach (ResourceCost cap in resourceCaps)
            {
                _caps[cap.resourceType] = cap.amount;
            }
        }

        private void InitializeDefaults()
        {
            _resources.Clear();

            // Make sure every enum value has an entry, even if the
            // designer-configured startingResources list misses one.
            foreach (ResourceType type in Enum.GetValues(typeof(ResourceType)))
            {
                _resources[type] = 0;
            }

            if (startingResources != null)
            {
                foreach (ResourceCost cost in startingResources)
                {
                    _resources[cost.resourceType] = Mathf.Max(0, cost.amount);
                }
            }

            RefreshDebugView();
        }

        // ------------------------------------------------------------
        // Public API
        // ------------------------------------------------------------

        /// <summary>
        /// Adds <paramref name="amount"/> of <paramref name="type"/>, clamped to
        /// the configured cap (if any) and never below zero. Negative amounts
        /// are rejected - use SpendResource for deductions.
        /// </summary>
        public void AddResource(ResourceType type, int amount)
        {
            if (amount < 0)
            {
                Debug.LogWarning($"[ResourceManager] AddResource called with negative amount ({amount}) for {type}. Ignoring - use SpendResource instead.");
                return;
            }

            if (amount == 0)
            {
                return;
            }

            int current = _resources.TryGetValue(type, out int value) ? value : 0;
            int newAmount = current + amount;

            if (_caps.TryGetValue(type, out int cap) && cap > 0)
            {
                newAmount = Mathf.Min(newAmount, cap);
            }

            _resources[type] = newAmount;

            if (enableDebugLogs)
            {
                Debug.Log($"[ResourceManager] +{amount} {type} (now {newAmount})");
            }

            RefreshDebugView();
            OnResourceChanged?.Invoke(type, newAmount);
            UpdateUI();
        }

        /// <summary>
        /// Attempts to spend <paramref name="amount"/> of <paramref name="type"/>.
        /// Returns false (and makes no change) if the player doesn't have enough.
        /// </summary>
        public bool SpendResource(ResourceType type, int amount)
        {
            if (amount < 0)
            {
                Debug.LogWarning($"[ResourceManager] SpendResource called with negative amount ({amount}) for {type}. Ignoring.");
                return false;
            }

            int current = _resources.TryGetValue(type, out int value) ? value : 0;

            if (current < amount)
            {
                if (enableDebugLogs)
                {
                    Debug.Log($"[ResourceManager] Not enough {type}: need {amount}, have {current}.");
                }
                return false;
            }

            int newAmount = current - amount;
            _resources[type] = newAmount;

            if (enableDebugLogs)
            {
                Debug.Log($"[ResourceManager] -{amount} {type} (now {newAmount})");
            }

            RefreshDebugView();
            OnResourceChanged?.Invoke(type, newAmount);
            UpdateUI();
            return true;
        }

        /// <summary>Checks a single resource requirement without spending it.</summary>
        public bool HasEnoughResources(ResourceType type, int amount)
        {
            int current = _resources.TryGetValue(type, out int value) ? value : 0;
            return current >= amount;
        }

        /// <summary>
        /// Checks a full cost list (e.g. a building or titan pack cost) without
        /// spending anything. Returns true only if every entry can be afforded.
        /// </summary>
        public bool HasEnoughResources(IEnumerable<ResourceCost> costs)
        {
            if (costs == null)
            {
                Debug.LogWarning("[ResourceManager] HasEnoughResources called with a null cost list.");
                return false;
            }

            foreach (ResourceCost cost in costs)
            {
                if (!HasEnoughResources(cost.resourceType, cost.amount))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Spends every entry in <paramref name="costs"/> atomically: either all
        /// resources are deducted, or (if anything is unaffordable) nothing is.
        /// </summary>
        public bool SpendResources(IEnumerable<ResourceCost> costs)
        {
            if (costs == null)
            {
                Debug.LogWarning("[ResourceManager] SpendResources called with a null cost list.");
                return false;
            }

            if (!HasEnoughResources(costs))
            {
                return false;
            }

            foreach (ResourceCost cost in costs)
            {
                SpendResource(cost.resourceType, cost.amount);
            }

            return true;
        }

        /// <summary>Current amount of a single resource type.</summary>
        public int GetAmount(ResourceType type)
        {
            return _resources.TryGetValue(type, out int value) ? value : 0;
        }

        /// <summary>
        /// Notifies listeners (HUD, resource bar, etc.) that resource values may
        /// have changed. Manager methods call this automatically; exposed publicly
        /// so other systems can force a UI refresh after a batch operation.
        /// </summary>
        public void UpdateUI()
        {
            OnResourcesRefreshed?.Invoke();
        }

        // ------------------------------------------------------------
        // Save / Load
        // ------------------------------------------------------------

        [Serializable]
        private class ResourceSaveData
        {
            public List<ResourceType> types = new List<ResourceType>();
            public List<int> amounts = new List<int>();
        }

        /// <summary>Serializes current resource totals to disk.</summary>
        public void SaveResources()
        {
            var saveData = new ResourceSaveData();

            foreach (var pair in _resources)
            {
                saveData.types.Add(pair.Key);
                saveData.amounts.Add(pair.Value);
            }

            bool success = SaveSystem.Save(saveFileName, saveData);

            if (enableDebugLogs)
            {
                Debug.Log(success
                    ? "[ResourceManager] Resources saved successfully."
                    : "[ResourceManager] Resource save FAILED.");
            }
        }

        /// <summary>
        /// Loads resource totals from disk. If no save exists, the defaults
        /// configured in the Inspector remain untouched.
        /// </summary>
        public void LoadResources()
        {
            if (!SaveSystem.Load(saveFileName, out ResourceSaveData saveData) || saveData == null)
            {
                if (enableDebugLogs)
                {
                    Debug.Log("[ResourceManager] No resource save found - using starting defaults.");
                }
                RefreshDebugView();
                OnResourcesRefreshed?.Invoke();
                return;
            }

            if (saveData.types == null || saveData.amounts == null || saveData.types.Count != saveData.amounts.Count)
            {
                Debug.LogWarning("[ResourceManager] Resource save data is malformed - using starting defaults instead.");
                RefreshDebugView();
                OnResourcesRefreshed?.Invoke();
                return;
            }

            for (int i = 0; i < saveData.types.Count; i++)
            {
                _resources[saveData.types[i]] = Mathf.Max(0, saveData.amounts[i]);
            }

            if (enableDebugLogs)
            {
                Debug.Log("[ResourceManager] Resources loaded from save file.");
            }

            RefreshDebugView();
            OnResourcesRefreshed?.Invoke();
        }

        private void RefreshDebugView()
        {
            currentResourcesDebugView.Clear();
            foreach (var pair in _resources)
            {
                currentResourcesDebugView.Add(new ResourceCost(pair.Key, pair.Value));
            }
        }

        private void OnApplicationQuit()
        {
            SaveResources();
        }
    }
}
