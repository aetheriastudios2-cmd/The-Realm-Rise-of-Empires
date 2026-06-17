using System.Collections.Generic;
using UnityEngine;
using Titanforge.Core;

namespace Titanforge.Armies
{
    /// <summary>
    /// Static template for a recruitable troop type (Swordsmen, Archers,
    /// Cavalry, ...). Authored as a ScriptableObject asset. Per-player
    /// progress (regiment size, upgrade level) lives in ArmyManager, not here.
    /// </summary>
    [CreateAssetMenu(fileName = "NewTroopData", menuName = "Titanforge/Troop Data", order = 4)]
    public class TroopData : ScriptableObject
    {
        [Header("Identity")]
        public TroopType troopType = TroopType.Swordsmen;
        public string displayName = "New Troop";
        [TextArea] public string description = "";
        public Sprite icon;
        public GameObject worldPrefab;

        [Header("Per-Soldier Base Stats (Level 1)")]
        [Min(1)] public int baseHealthPerSoldier = 50;
        [Min(0)] public int baseAttackPerSoldier = 10;
        [Min(0)] public int baseDefensePerSoldier = 5;
        [Min(0.1f)] public float attackRange = 1.5f;
        [Min(0.1f)] public float attackCooldownSeconds = 1.5f;
        [Min(0f)] public float moveSpeed = 3f;

        [Header("Charge (Cavalry-style bonus)")]
        [Tooltip("Damage multiplier applied to this troop's first attack after a successful charge. 1 = no bonus.")]
        [Min(1f)] public float chargeDamageMultiplier = 1f;

        [Tooltip("Minimum distance a unit must travel toward its target, uninterrupted, to trigger a charge bonus.")]
        [Min(0f)] public float chargeDistanceThreshold = 6f;

        [Header("Leveling")]
        [Min(1)] public int maxLevel = 20;
        [Min(1f)] public float statGrowthPerLevel = 1.1f;

        [Header("Recruitment")]
        [Tooltip("Resource cost to recruit ONE soldier of this type at level 1.")]
        public List<ResourceCost> recruitCostPerSoldier = new List<ResourceCost>();

        [Tooltip("Seconds of training time per soldier recruited.")]
        [Min(0f)] public float recruitTimePerSoldierSeconds = 5f;

        [Header("Upgrades")]
        [Tooltip("Resource cost to upgrade this troop type by one level (affects the whole regiment).")]
        public List<ResourceCost> baseUpgradeCost = new List<ResourceCost>();

        public int GetHealthPerSoldierAtLevel(int level) => ScaleStat(baseHealthPerSoldier, level);
        public int GetAttackPerSoldierAtLevel(int level) => ScaleStat(baseAttackPerSoldier, level);
        public int GetDefensePerSoldierAtLevel(int level) => ScaleStat(baseDefensePerSoldier, level);

        private int ScaleStat(int baseValue, int level)
        {
            float multiplier = Mathf.Pow(statGrowthPerLevel, Mathf.Max(0, level - 1));
            return Mathf.CeilToInt(baseValue * multiplier);
        }

        public List<ResourceCost> GetRecruitCost(int soldierCount)
        {
            var result = new List<ResourceCost>();
            foreach (ResourceCost baseCost in recruitCostPerSoldier)
            {
                result.Add(new ResourceCost(baseCost.resourceType, baseCost.amount * Mathf.Max(0, soldierCount)));
            }
            return result;
        }

        public List<ResourceCost> GetUpgradeCostForLevel(int currentLevel)
        {
            var result = new List<ResourceCost>();
            float multiplier = Mathf.Pow(statGrowthPerLevel, Mathf.Max(0, currentLevel - 1));

            foreach (ResourceCost baseCost in baseUpgradeCost)
            {
                result.Add(new ResourceCost(baseCost.resourceType, Mathf.CeilToInt(baseCost.amount * multiplier)));
            }
            return result;
        }
    }
}
