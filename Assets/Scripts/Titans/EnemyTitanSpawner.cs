using UnityEngine;
using Titanforge.Core;

namespace Titanforge.Titans
{
    /// <summary>
    /// Spawns enemy Titans directly from a TitanData template and level,
    /// bypassing the player collection entirely (used by EnemyAI,
    /// territory defenders, and campaign boss encounters). Reuses
    /// TitanSpawner's instantiation logic so both spawners stay consistent.
    /// </summary>
    public class EnemyTitanSpawner : TitanSpawner
    {
        [Header("Enemy Scaling")]
        [Tooltip("Multiplier applied to enemy Titan stats on top of normal level scaling, to tune difficulty without new data assets.")]
        [Min(0.1f)] [SerializeField] private float enemyStatMultiplier = 1f;

        [SerializeField] private bool enableEnemyDebugLogs = true;

        /// <summary>
        /// Spawns an enemy Titan of <paramref name="data"/> at <paramref name="level"/>.
        /// Returns null if data is missing.
        /// </summary>
        public TitanUnit SpawnEnemyTitan(TitanData data, int level, Vector3 position, Quaternion rotation)
        {
            if (data == null)
            {
                Debug.LogError("[EnemyTitanSpawner] SpawnEnemyTitan called with null TitanData.");
                return null;
            }

            int clampedLevel = Mathf.Clamp(level, 1, data.maxLevel);

            var stats = new TitanStats
            {
                maxHealth = Mathf.CeilToInt(data.GetHealthAtLevel(clampedLevel) * enemyStatMultiplier),
                attack = Mathf.CeilToInt(data.GetAttackAtLevel(clampedLevel) * enemyStatMultiplier),
                defense = Mathf.CeilToInt(data.GetDefenseAtLevel(clampedLevel) * enemyStatMultiplier),
                critChance = data.baseCritChance,
                critDamageMultiplier = data.critDamageMultiplier,
                attackCooldownSeconds = data.attackCooldownSeconds,
                attackRange = data.attackRange,
                moveSpeed = data.moveSpeed,
            };

            TitanUnit unit = SpawnUnit(data, position, rotation);
            unit.Initialize(data, stats, Faction.Enemy);

            if (enableEnemyDebugLogs)
            {
                Debug.Log($"[EnemyTitanSpawner] Spawned enemy Titan '{data.displayName}' (Lv.{clampedLevel}) at {position}.");
            }

            return unit;
        }
    }
}
