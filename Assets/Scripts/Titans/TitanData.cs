using System.Collections.Generic;
using UnityEngine;
using Titanforge.Core;

namespace Titanforge.Titans
{
    /// <summary>
    /// Static template for a Titan species (e.g. "Stone Golem", "Emberwing").
    /// Authored as a ScriptableObject asset. Per-player progress (level,
    /// experience, equipped gear) lives in TitanInstance, never here.
    /// </summary>
    [CreateAssetMenu(fileName = "NewTitanData", menuName = "Titanforge/Titan Data", order = 1)]
    public class TitanData : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Stable unique id used in save files - do not change after release.")]
        public string titanId = "titan_new";
        public string displayName = "New Titan";
        [TextArea] public string flavorText = "";
        public Sprite icon;
        public GameObject worldPrefab;

        [Header("Classification")]
        public TitanRarity rarity = TitanRarity.Common;
        public TitanClass titanClass = TitanClass.Warrior;
        public TitanElement element = TitanElement.Fire;

        [Header("Base Stats (Level 1)")]
        [Min(1)] public int baseHealth = 500;
        [Min(0)] public int baseAttack = 100;
        [Min(0)] public int baseDefense = 50;
        [Range(0f, 1f)] public float baseCritChance = 0.05f;
        [Min(1f)] public float critDamageMultiplier = 1.5f;
        [Tooltip("Seconds between basic attacks.")]
        [Min(0.1f)] public float attackCooldownSeconds = 2f;
        [Tooltip("Distance at which this Titan can engage a target.")]
        [Min(0.1f)] public float attackRange = 3f;
        [Tooltip("Movement speed in units/second while approaching a target.")]
        [Min(0f)] public float moveSpeed = 3.5f;

        [Header("Leveling")]
        [Min(1)] public int maxLevel = 50;
        [Tooltip("Stat growth multiplier applied per level beyond 1.")]
        [Min(1f)] public float statGrowthPerLevel = 1.08f;
        [Tooltip("Experience required to reach level 2 from level 1. Scales by experienceGrowthPerLevel thereafter.")]
        [Min(1)] public int baseExperienceToLevel = 100;
        [Min(1f)] public float experienceGrowthPerLevel = 1.15f;

        [Header("Abilities")]
        public List<TitanAbility> abilities = new List<TitanAbility>();

        [Header("Pack Economy")]
        [Tooltip("Resource cost to summon this Titan directly (used by some packs/shop offers).")]
        public List<ResourceCost> summonCost = new List<ResourceCost>();

        [Tooltip("Resource cost to upgrade this Titan by one level.")]
        public List<ResourceCost> baseUpgradeCost = new List<ResourceCost>();

        /// <summary>Max health at <paramref name="level"/>, before equipment bonuses.</summary>
        public int GetHealthAtLevel(int level) => ScaleStat(baseHealth, level);

        /// <summary>Attack at <paramref name="level"/>, before equipment bonuses.</summary>
        public int GetAttackAtLevel(int level) => ScaleStat(baseAttack, level);

        /// <summary>Defense at <paramref name="level"/>, before equipment bonuses.</summary>
        public int GetDefenseAtLevel(int level) => ScaleStat(baseDefense, level);

        private int ScaleStat(int baseValue, int level)
        {
            float multiplier = Mathf.Pow(statGrowthPerLevel, Mathf.Max(0, level - 1));
            return Mathf.CeilToInt(baseValue * multiplier);
        }

        /// <summary>Total experience required to go from <paramref name="level"/> to level+1.</summary>
        public int GetExperienceToNextLevel(int level)
        {
            float multiplier = Mathf.Pow(experienceGrowthPerLevel, Mathf.Max(0, level - 1));
            return Mathf.CeilToInt(baseExperienceToLevel * multiplier);
        }

        /// <summary>Resource cost to upgrade from <paramref name="currentLevel"/> to currentLevel+1.</summary>
        public List<ResourceCost> GetUpgradeCostForLevel(int currentLevel)
        {
            var result = new List<ResourceCost>();
            float multiplier = Mathf.Pow(statGrowthPerLevel, Mathf.Max(0, currentLevel - 1));

            foreach (ResourceCost baseCost in baseUpgradeCost)
            {
                int scaledAmount = Mathf.CeilToInt(baseCost.amount * multiplier);
                result.Add(new ResourceCost(baseCost.resourceType, scaledAmount));
            }

            return result;
        }
    }
}
