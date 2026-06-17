using System;
using UnityEngine;
using Titanforge.Core;

namespace Titanforge.Buildings
{
    /// <summary>
    /// Runtime instance of a placed building. Holds the mutable state
    /// (level, health, construction progress) that BuildingData (the
    /// ScriptableObject template) does not.
    /// </summary>
    public class Building : MonoBehaviour, IDamageable
    {
        [Header("Configuration")]
        [Tooltip("Static template describing costs, production and health for this building type.")]
        [SerializeField] private BuildingData data;

        [Header("Live State (Inspector-Friendly)")]
        [SerializeField] private string buildingId = "";
        [SerializeField] private int level = 1;
        [SerializeField] private int currentHealth = 1;
        [SerializeField] private bool isUnderConstruction = true;
        [SerializeField] private float constructionTimeRemaining = 0f;
        [SerializeField] private bool isDestroyed = false;

        public BuildingData Data => data;
        public string BuildingId => buildingId;
        public int Level => level;
        public int CurrentHealth => currentHealth;
        public int MaxHealth => data != null ? data.GetMaxHealthForLevel(level) : 1;
        public bool IsUnderConstruction => isUnderConstruction;
        public bool IsDestroyed => isDestroyed;
        public bool IsDead => isDestroyed;
        public float ConstructionProgress01 =>
            data == null || data.GetBuildTimeForLevel(level) <= 0f
                ? 1f
                : 1f - Mathf.Clamp01(constructionTimeRemaining / data.GetBuildTimeForLevel(level));

        /// <summary>Raised when health changes (current, max). Used by world-space health bars and repair UI.</summary>
        public event Action<int, int> OnHealthChanged;

        /// <summary>Raised when construction finishes and the building becomes active.</summary>
        public event Action<Building> OnConstructionComplete;

        /// <summary>Raised when this building's level changes.</summary>
        public event Action<Building, int> OnLevelChanged;

        /// <summary>Raised when health hits zero.</summary>
        public event Action<Building> OnDestroyed;

        /// <summary>
        /// Initializes a freshly-placed building. Must be called by
        /// BuildingManager immediately after instantiating the prefab.
        /// </summary>
        public void Initialize(BuildingData buildingData, int startingLevel)
        {
            if (buildingData == null)
            {
                Debug.LogError("[Building] Initialize called with null BuildingData. Aborting setup.");
                return;
            }

            data = buildingData;
            level = Mathf.Clamp(startingLevel, 1, data.maxLevel);
            buildingId = Guid.NewGuid().ToString();
            currentHealth = data.GetMaxHealthForLevel(level);
            isDestroyed = false;
            gameObject.name = $"{data.displayName}_{buildingId.Substring(0, 8)}";
        }

        /// <summary>
        /// Restores a building from save data (skips the normal "new building" defaults).
        /// </summary>
        public void RestoreFromSave(BuildingData buildingData, string id, int savedLevel, int savedHealth, bool wasUnderConstruction, float remainingConstructionTime)
        {
            if (buildingData == null)
            {
                Debug.LogError("[Building] RestoreFromSave called with null BuildingData. Aborting restore.");
                return;
            }

            data = buildingData;
            buildingId = string.IsNullOrEmpty(id) ? Guid.NewGuid().ToString() : id;
            level = Mathf.Clamp(savedLevel, 1, data.maxLevel);
            currentHealth = Mathf.Clamp(savedHealth, 0, data.GetMaxHealthForLevel(level));
            isUnderConstruction = wasUnderConstruction;
            constructionTimeRemaining = Mathf.Max(0f, remainingConstructionTime);
            isDestroyed = currentHealth <= 0;
            gameObject.name = $"{data.displayName}_{buildingId.Substring(0, Math.Min(8, buildingId.Length))}";
        }

        /// <summary>Begins (or resumes) the construction/upgrade timer for the current level.</summary>
        public void StartConstruction()
        {
            if (data == null)
            {
                Debug.LogError("[Building] Cannot start construction: BuildingData is null.");
                return;
            }

            isUnderConstruction = true;
            constructionTimeRemaining = data.GetBuildTimeForLevel(level);
        }

        /// <summary>
        /// Advances construction by deltaTime. Should be driven by BuildingManager's
        /// Update loop rather than the building's own Update, so the manager has a
        /// single authoritative tick for save/load consistency.
        /// </summary>
        public void TickConstruction(float deltaTime)
        {
            if (!isUnderConstruction || data == null)
            {
                return;
            }

            constructionTimeRemaining -= deltaTime;

            if (constructionTimeRemaining <= 0f)
            {
                constructionTimeRemaining = 0f;
                isUnderConstruction = false;
                currentHealth = data.GetMaxHealthForLevel(level);
                OnConstructionComplete?.Invoke(this);
            }
        }

        /// <summary>
        /// Applies an already-paid-for upgrade: increments level, rescales health
        /// proportionally so a half-damaged building stays half-damaged, and
        /// restarts the construction timer.
        /// </summary>
        public bool Upgrade()
        {
            if (data == null)
            {
                Debug.LogError("[Building] Cannot upgrade: BuildingData is null.");
                return false;
            }

            if (level >= data.maxLevel)
            {
                Debug.Log($"[Building] {data.displayName} is already at max level ({data.maxLevel}).");
                return false;
            }

            float healthRatio = MaxHealth > 0 ? (float)currentHealth / MaxHealth : 1f;
            level++;
            currentHealth = Mathf.CeilToInt(MaxHealth * healthRatio);
            OnLevelChanged?.Invoke(this, level);
            StartConstruction();
            return true;
        }

        /// <summary>Applies damage (from raids/territory combat). Clamped to zero, triggers destruction at zero.</summary>
        public void TakeDamage(int amount)
        {
            if (isDestroyed)
            {
                return;
            }

            if (amount < 0)
            {
                Debug.LogWarning("[Building] TakeDamage called with a negative amount. Ignoring.");
                return;
            }

            currentHealth = Mathf.Max(0, currentHealth - amount);
            OnHealthChanged?.Invoke(currentHealth, MaxHealth);

            if (currentHealth <= 0)
            {
                DestroyBuilding();
            }
        }

        /// <summary>Restores health, capped at the level's max health.</summary>
        public void Repair(int amount)
        {
            if (isDestroyed)
            {
                Debug.LogWarning("[Building] Cannot repair a destroyed building - it must be rebuilt instead.");
                return;
            }

            if (amount < 0)
            {
                Debug.LogWarning("[Building] Repair called with a negative amount. Ignoring.");
                return;
            }

            currentHealth = Mathf.Min(MaxHealth, currentHealth + amount);
            OnHealthChanged?.Invoke(currentHealth, MaxHealth);
        }

        /// <summary>Fully restores health to the current level's max.</summary>
        public void RepairFully()
        {
            Repair(MaxHealth - currentHealth);
        }

        /// <summary>Marks the building destroyed. The GameObject itself is left for BuildingManager to remove/rebuild.</summary>
        public void DestroyBuilding()
        {
            if (isDestroyed)
            {
                return;
            }

            isDestroyed = true;
            currentHealth = 0;
            Debug.Log($"[Building] {(data != null ? data.displayName : "Unknown")} ({buildingId}) was destroyed.");
            OnDestroyed?.Invoke(this);
        }
    }
}
