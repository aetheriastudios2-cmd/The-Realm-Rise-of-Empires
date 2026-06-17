using System;
using System.Collections.Generic;
using UnityEngine;
using Titanforge.Core;

namespace Titanforge.Buildings
{
    /// <summary>
    /// Static configuration for one building type (Farm, Barracks, Castle, ...).
    /// Authored as a ScriptableObject asset so designers can tune economy
    /// numbers in the Inspector without touching code.
    /// </summary>
    [CreateAssetMenu(fileName = "NewBuildingData", menuName = "Titanforge/Building Data", order = 0)]
    public class BuildingData : ScriptableObject
    {
        [Header("Identity")]
        public BuildingType buildingType = BuildingType.Farm;
        public string displayName = "New Building";
        [TextArea] public string description = "";
        public Sprite icon;
        public GameObject worldPrefab;

        [Header("Leveling")]
        [Tooltip("Highest level this building can be upgraded to.")]
        [Min(1)] public int maxLevel = 10;

        [Header("Construction")]
        [Tooltip("Resource cost to construct this building at level 1.")]
        public List<ResourceCost> baseBuildCost = new List<ResourceCost>();

        [Tooltip("Multiplier applied to baseBuildCost for each upgrade level beyond 1. E.g. 1.5 = +50% cost per level.")]
        [Min(1f)] public float costMultiplierPerLevel = 1.5f;

        [Tooltip("Seconds required to construct this building at level 1.")]
        [Min(0f)] public float baseBuildTimeSeconds = 30f;

        [Tooltip("Multiplier applied to build time for each level beyond 1.")]
        [Min(0.1f)] public float buildTimeMultiplierPerLevel = 1.25f;

        [Header("Production")]
        [Tooltip("Resources produced per minute at level 1. Leave empty for non-producing buildings (Barracks, Walls, Castle).")]
        public List<ResourceCost> baseProductionPerMinute = new List<ResourceCost>();

        [Tooltip("Multiplier applied to production for each level beyond 1.")]
        [Min(1f)] public float productionMultiplierPerLevel = 1.2f;

        [Header("Health")]
        [Tooltip("Maximum building health at level 1. Used by raids/territory combat.")]
        [Min(1)] public int baseMaxHealth = 500;

        [Tooltip("Multiplier applied to max health for each level beyond 1.")]
        [Min(1f)] public float healthMultiplierPerLevel = 1.3f;

        /// <summary>Build/upgrade cost to reach <paramref name="targetLevel"/> from scratch.</summary>
        public List<ResourceCost> GetCostForLevel(int targetLevel)
        {
            var result = new List<ResourceCost>();
            float multiplier = Mathf.Pow(costMultiplierPerLevel, Mathf.Max(0, targetLevel - 1));

            foreach (ResourceCost baseCost in baseBuildCost)
            {
                int scaledAmount = Mathf.CeilToInt(baseCost.amount * multiplier);
                result.Add(new ResourceCost(baseCost.resourceType, scaledAmount));
            }

            return result;
        }

        /// <summary>Production per minute at <paramref name="level"/>.</summary>
        public List<ResourceCost> GetProductionForLevel(int level)
        {
            var result = new List<ResourceCost>();
            float multiplier = Mathf.Pow(productionMultiplierPerLevel, Mathf.Max(0, level - 1));

            foreach (ResourceCost baseProduction in baseProductionPerMinute)
            {
                int scaledAmount = Mathf.CeilToInt(baseProduction.amount * multiplier);
                result.Add(new ResourceCost(baseProduction.resourceType, scaledAmount));
            }

            return result;
        }

        /// <summary>Max health at <paramref name="level"/>.</summary>
        public int GetMaxHealthForLevel(int level)
        {
            float multiplier = Mathf.Pow(healthMultiplierPerLevel, Mathf.Max(0, level - 1));
            return Mathf.CeilToInt(baseMaxHealth * multiplier);
        }

        /// <summary>Build/upgrade time (seconds) at <paramref name="level"/>.</summary>
        public float GetBuildTimeForLevel(int level)
        {
            float multiplier = Mathf.Pow(buildTimeMultiplierPerLevel, Mathf.Max(0, level - 1));
            return baseBuildTimeSeconds * multiplier;
        }
    }
}
