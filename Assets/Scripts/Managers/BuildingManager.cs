using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Titanforge.Core;
using Titanforge.Buildings;
using Titanforge.Save;

namespace Titanforge.Managers
{
    /// <summary>
    /// Central authority for constructing, upgrading, repairing and
    /// destroying buildings, and for ticking their resource production
    /// into the ResourceManager every interval.
    /// </summary>
    public class BuildingManager : MonoBehaviour
    {
        public static BuildingManager Instance { get; private set; }

        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = true;

        [Header("Building Registry")]
        [Tooltip("One BuildingData asset per BuildingType. Drag every building template here in the Inspector.")]
        [SerializeField] private List<BuildingData> buildingRegistry = new List<BuildingData>();

        [Header("Production")]
        [Tooltip("How often (seconds) production is paid out. 60 = once per in-game minute.")]
        [Min(1f)] [SerializeField] private float productionTickInterval = 60f;

        [Header("Repair Economy")]
        [Tooltip("Gold cost to repair one point of building health.")]
        [Min(0f)] [SerializeField] private float goldCostPerHealthPoint = 0.5f;

        [Header("Save Data")]
        [SerializeField] private string saveFileName = "buildings";

        [Header("Inspector-Friendly Live State")]
        [SerializeField] private List<Building> activeBuildingsDebugView = new List<Building>();

        /// <summary>Raised whenever a building finishes construction or is upgraded/destroyed.</summary>
        public event Action<Building> OnBuildingChanged;

        private readonly Dictionary<BuildingType, BuildingData> _registryLookup = new Dictionary<BuildingType, BuildingData>();
        private readonly Dictionary<string, Building> _activeBuildings = new Dictionary<string, Building>();
        private float _productionTimer;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[BuildingManager] Duplicate BuildingManager detected. Destroying the new one.");
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            BuildRegistryLookup();
        }

        private void Start()
        {
            LoadBuildingData();
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;

            foreach (Building building in _activeBuildings.Values)
            {
                if (building != null && building.IsUnderConstruction)
                {
                    building.TickConstruction(deltaTime);
                }
            }

            _productionTimer += deltaTime;
            if (_productionTimer >= productionTickInterval)
            {
                _productionTimer = 0f;
                ProcessProduction();
            }
        }

        private void BuildRegistryLookup()
        {
            _registryLookup.Clear();

            if (buildingRegistry == null)
            {
                Debug.LogWarning("[BuildingManager] buildingRegistry is null - no buildings can be constructed.");
                return;
            }

            foreach (BuildingData data in buildingRegistry)
            {
                if (data == null)
                {
                    Debug.LogWarning("[BuildingManager] Null entry found in buildingRegistry. Skipping.");
                    continue;
                }

                if (_registryLookup.ContainsKey(data.buildingType))
                {
                    Debug.LogWarning($"[BuildingManager] Duplicate BuildingData for type {data.buildingType}. Keeping the first one found.");
                    continue;
                }

                _registryLookup.Add(data.buildingType, data);
            }
        }

        // ------------------------------------------------------------
        // Construction
        // ------------------------------------------------------------

        /// <summary>
        /// Spends resources and constructs a new level-1 building of <paramref name="type"/>
        /// at <paramref name="position"/>. Returns null if the type isn't registered or the
        /// player can't afford it.
        /// </summary>
        public Building ConstructBuilding(BuildingType type, Vector3 position, Quaternion rotation)
        {
            if (!_registryLookup.TryGetValue(type, out BuildingData data))
            {
                Debug.LogError($"[BuildingManager] No BuildingData registered for {type}. Did you forget to add it to buildingRegistry?");
                return null;
            }

            if (ResourceManager.Instance == null)
            {
                Debug.LogError("[BuildingManager] ResourceManager.Instance is null - cannot validate or spend build cost.");
                return null;
            }

            List<ResourceCost> cost = data.GetCostForLevel(1);

            if (!ResourceManager.Instance.SpendResources(cost))
            {
                if (enableDebugLogs)
                {
                    Debug.Log($"[BuildingManager] Cannot afford to build {data.displayName}.");
                }
                return null;
            }

            Building building = SpawnBuildingInstance(data, position, rotation);
            building.Initialize(data, 1);
            building.StartConstruction();
            RegisterBuilding(building);

            if (enableDebugLogs)
            {
                Debug.Log($"[BuildingManager] Started construction of {data.displayName} at {position}.");
            }

            return building;
        }

        private Building SpawnBuildingInstance(BuildingData data, Vector3 position, Quaternion rotation)
        {
            GameObject instance;

            if (data.worldPrefab != null)
            {
                instance = Instantiate(data.worldPrefab, position, rotation);
            }
            else
            {
                Debug.LogWarning($"[BuildingManager] {data.displayName} has no worldPrefab assigned - spawning an empty placeholder GameObject instead.");
                instance = new GameObject(data.displayName);
                instance.transform.SetPositionAndRotation(position, rotation);
            }

            Building building = instance.GetComponent<Building>();
            if (building == null)
            {
                building = instance.AddComponent<Building>();
            }

            return building;
        }

        private void RegisterBuilding(Building building)
        {
            if (building == null)
            {
                return;
            }

            _activeBuildings[building.BuildingId] = building;
            building.OnConstructionComplete += HandleBuildingChanged;
            building.OnLevelChanged += (b, lvl) => HandleBuildingChanged(b);
            building.OnDestroyed += HandleBuildingDestroyed;
            RefreshDebugView();
        }

        private void HandleBuildingChanged(Building building)
        {
            OnBuildingChanged?.Invoke(building);
            RefreshDebugView();
        }

        private void HandleBuildingDestroyed(Building building)
        {
            if (building == null)
            {
                return;
            }

            _activeBuildings.Remove(building.BuildingId);
            OnBuildingChanged?.Invoke(building);
            RefreshDebugView();
        }

        // ------------------------------------------------------------
        // Upgrade / Repair / Destroy
        // ------------------------------------------------------------

        /// <summary>Spends the next-level cost and upgrades <paramref name="building"/> if affordable.</summary>
        public bool UpgradeBuilding(Building building)
        {
            if (building == null)
            {
                Debug.LogWarning("[BuildingManager] UpgradeBuilding called with a null building.");
                return false;
            }

            if (building.IsUnderConstruction)
            {
                Debug.Log("[BuildingManager] Cannot upgrade a building that is still under construction.");
                return false;
            }

            if (building.Data == null)
            {
                Debug.LogError("[BuildingManager] Building has no BuildingData assigned.");
                return false;
            }

            if (ResourceManager.Instance == null)
            {
                Debug.LogError("[BuildingManager] ResourceManager.Instance is null - cannot validate or spend upgrade cost.");
                return false;
            }

            int nextLevel = building.Level + 1;
            if (nextLevel > building.Data.maxLevel)
            {
                Debug.Log($"[BuildingManager] {building.Data.displayName} is already at max level.");
                return false;
            }

            List<ResourceCost> cost = building.Data.GetCostForLevel(nextLevel);

            if (!ResourceManager.Instance.SpendResources(cost))
            {
                if (enableDebugLogs)
                {
                    Debug.Log($"[BuildingManager] Cannot afford to upgrade {building.Data.displayName} to level {nextLevel}.");
                }
                return false;
            }

            bool upgraded = building.Upgrade();

            if (upgraded && enableDebugLogs)
            {
                Debug.Log($"[BuildingManager] Upgraded {building.Data.displayName} to level {nextLevel}.");
            }

            return upgraded;
        }

        /// <summary>Repairs missing health on <paramref name="building"/>, spending gold proportional to the amount healed.</summary>
        public bool RepairBuilding(Building building, int healthAmount)
        {
            if (building == null)
            {
                Debug.LogWarning("[BuildingManager] RepairBuilding called with a null building.");
                return false;
            }

            if (building.IsDestroyed)
            {
                Debug.Log("[BuildingManager] Cannot repair a fully destroyed building - rebuild it instead.");
                return false;
            }

            int missingHealth = building.MaxHealth - building.CurrentHealth;
            if (missingHealth <= 0)
            {
                return true;
            }

            int amountToRepair = Mathf.Min(healthAmount, missingHealth);
            int goldCost = Mathf.CeilToInt(amountToRepair * goldCostPerHealthPoint);

            if (ResourceManager.Instance == null)
            {
                Debug.LogError("[BuildingManager] ResourceManager.Instance is null - cannot validate or spend repair cost.");
                return false;
            }

            if (!ResourceManager.Instance.SpendResource(ResourceType.Gold, goldCost))
            {
                if (enableDebugLogs)
                {
                    Debug.Log($"[BuildingManager] Cannot afford to repair {building.Data?.displayName} ({goldCost} gold needed).");
                }
                return false;
            }

            building.Repair(amountToRepair);

            if (enableDebugLogs)
            {
                Debug.Log($"[BuildingManager] Repaired {building.Data?.displayName} for {amountToRepair} HP ({goldCost} gold).");
            }

            return true;
        }

        /// <summary>Immediately removes a building (player-initiated demolition - no refund).</summary>
        public void DemolishBuilding(Building building)
        {
            if (building == null)
            {
                Debug.LogWarning("[BuildingManager] DemolishBuilding called with a null building.");
                return;
            }

            string id = building.BuildingId;
            _activeBuildings.Remove(id);

            if (building.gameObject != null)
            {
                Destroy(building.gameObject);
            }

            if (enableDebugLogs)
            {
                Debug.Log($"[BuildingManager] Demolished building {id}.");
            }

            RefreshDebugView();
        }

        // ------------------------------------------------------------
        // Production
        // ------------------------------------------------------------

        private void ProcessProduction()
        {
            if (ResourceManager.Instance == null)
            {
                Debug.LogWarning("[BuildingManager] Cannot process production - ResourceManager.Instance is null.");
                return;
            }

            foreach (Building building in _activeBuildings.Values)
            {
                if (building == null || building.IsUnderConstruction || building.IsDestroyed || building.Data == null)
                {
                    continue;
                }

                List<ResourceCost> production = building.Data.GetProductionForLevel(building.Level);
                foreach (ResourceCost cost in production)
                {
                    ResourceManager.Instance.AddResource(cost.resourceType, cost.amount);
                }
            }
        }

        // ------------------------------------------------------------
        // Save / Load
        // ------------------------------------------------------------

        [Serializable]
        private class BuildingSaveEntry
        {
            public string id;
            public BuildingType type;
            public int level;
            public int health;
            public bool underConstruction;
            public float constructionTimeRemaining;
            public float posX, posY, posZ;
            public float rotX, rotY, rotZ, rotW;
        }

        [Serializable]
        private class BuildingSaveData
        {
            public List<BuildingSaveEntry> entries = new List<BuildingSaveEntry>();
        }

        /// <summary>Serializes every active building's state to disk.</summary>
        public void SaveBuildingData()
        {
            var saveData = new BuildingSaveData();

            foreach (Building building in _activeBuildings.Values)
            {
                if (building == null || building.Data == null)
                {
                    continue;
                }

                Transform t = building.transform;
                saveData.entries.Add(new BuildingSaveEntry
                {
                    id = building.BuildingId,
                    type = building.Data.buildingType,
                    level = building.Level,
                    health = building.CurrentHealth,
                    underConstruction = building.IsUnderConstruction,
                    constructionTimeRemaining = 0f,
                    posX = t.position.x,
                    posY = t.position.y,
                    posZ = t.position.z,
                    rotX = t.rotation.x,
                    rotY = t.rotation.y,
                    rotZ = t.rotation.z,
                    rotW = t.rotation.w,
                });
            }

            bool success = SaveSystem.Save(saveFileName, saveData);

            if (enableDebugLogs)
            {
                Debug.Log(success
                    ? $"[BuildingManager] Saved {saveData.entries.Count} buildings."
                    : "[BuildingManager] Building save FAILED.");
            }
        }

        /// <summary>Loads and rebuilds all buildings from disk. Clears any existing active buildings first.</summary>
        public void LoadBuildingData()
        {
            if (!SaveSystem.Load(saveFileName, out BuildingSaveData saveData) || saveData?.entries == null)
            {
                if (enableDebugLogs)
                {
                    Debug.Log("[BuildingManager] No building save found - starting with an empty kingdom.");
                }
                return;
            }

            foreach (Building existing in _activeBuildings.Values.ToList())
            {
                if (existing != null && existing.gameObject != null)
                {
                    Destroy(existing.gameObject);
                }
            }
            _activeBuildings.Clear();

            foreach (BuildingSaveEntry entry in saveData.entries)
            {
                if (!_registryLookup.TryGetValue(entry.type, out BuildingData data))
                {
                    Debug.LogWarning($"[BuildingManager] Skipping save entry for unregistered type {entry.type}.");
                    continue;
                }

                Vector3 position = new Vector3(entry.posX, entry.posY, entry.posZ);
                Quaternion rotation = new Quaternion(entry.rotX, entry.rotY, entry.rotZ, entry.rotW);

                Building building = SpawnBuildingInstance(data, position, rotation);
                building.RestoreFromSave(data, entry.id, entry.level, entry.health, entry.underConstruction, entry.constructionTimeRemaining);
                RegisterBuilding(building);
            }

            if (enableDebugLogs)
            {
                Debug.Log($"[BuildingManager] Loaded {saveData.entries.Count} buildings.");
            }

            RefreshDebugView();
        }

        public IReadOnlyCollection<Building> GetAllBuildings()
        {
            return _activeBuildings.Values;
        }

        public List<Building> GetBuildingsOfType(BuildingType type)
        {
            return _activeBuildings.Values.Where(b => b != null && b.Data != null && b.Data.buildingType == type).ToList();
        }

        private void RefreshDebugView()
        {
            activeBuildingsDebugView.Clear();
            activeBuildingsDebugView.AddRange(_activeBuildings.Values);
        }

        private void OnApplicationQuit()
        {
            SaveBuildingData();
        }
    }
}
