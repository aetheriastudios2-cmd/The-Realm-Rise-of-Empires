using System.Collections.Generic;
using UnityEngine;
using Titanforge.Core;
using Titanforge.Managers;

namespace Titanforge.Armies
{
    /// <summary>
    /// Spawns ArmyUnit regiments into the world for battle, reading
    /// recruited soldier counts and levels from ArmyManager. Mirrors the
    /// TitanSpawner/EnemyTitanSpawner pattern used for Titans.
    /// </summary>
    public class ArmySpawner : MonoBehaviour
    {
        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = true;

        [Header("Spawn Configuration")]
        [Tooltip("Maximum soldiers placed into a single ArmyUnit regiment. Larger regiments are split into multiple units.")]
        [Min(1)] [SerializeField] private int maxSoldiersPerUnit = 50;

        /// <summary>
        /// Spawns every regiment with at least one soldier from the player's
        /// standing army (as tracked by ArmyManager) at the given anchor,
        /// offsetting each regiment along <paramref name="spacing"/>.
        /// </summary>
        public List<ArmyUnit> SpawnPlayerArmy(Vector3 anchor, Quaternion rotation, Vector3 spacing)
        {
            var spawned = new List<ArmyUnit>();

            if (ArmyManager.Instance == null)
            {
                Debug.LogError("[ArmySpawner] ArmyManager.Instance is null - cannot spawn player army.");
                return spawned;
            }

            int slot = 0;
            foreach (ArmyManager.Regiment regiment in ArmyManager.Instance.GetAllRegiments())
            {
                if (regiment.soldierCount <= 0)
                {
                    continue;
                }

                TroopData data = ArmyManager.Instance.GetTroopData(regiment.troopType);
                if (data == null)
                {
                    Debug.LogWarning($"[ArmySpawner] No TroopData for {regiment.troopType}. Skipping spawn.");
                    continue;
                }

                int remaining = regiment.soldierCount;
                while (remaining > 0)
                {
                    int unitSize = Mathf.Min(maxSoldiersPerUnit, remaining);
                    Vector3 position = anchor + spacing * slot;

                    ArmyUnit unit = SpawnUnit(data, regiment.level, unitSize, position, rotation, Faction.Player);
                    if (unit != null)
                    {
                        spawned.Add(unit);
                    }

                    remaining -= unitSize;
                    slot++;
                }
            }

            if (enableDebugLogs)
            {
                Debug.Log($"[ArmySpawner] Spawned {spawned.Count} player regiment(s) into the battlefield.");
            }

            return spawned;
        }

        /// <summary>Spawns a single enemy regiment of the given troop type/level/size for an encounter.</summary>
        public ArmyUnit SpawnEnemyRegiment(TroopData data, int level, int soldierCount, Vector3 position, Quaternion rotation)
        {
            return SpawnUnit(data, level, soldierCount, position, rotation, Faction.Enemy);
        }

        private ArmyUnit SpawnUnit(TroopData data, int level, int soldierCount, Vector3 position, Quaternion rotation, Faction faction)
        {
            if (data == null)
            {
                Debug.LogError("[ArmySpawner] SpawnUnit called with null TroopData.");
                return null;
            }

            GameObject instance = data.worldPrefab != null
                ? Instantiate(data.worldPrefab, position, rotation)
                : new GameObject($"ArmyUnit_{data.troopType}");

            if (data.worldPrefab == null)
            {
                instance.transform.SetPositionAndRotation(position, rotation);
                Debug.LogWarning($"[ArmySpawner] {data.displayName} has no worldPrefab assigned. Spawning an empty placeholder GameObject.");
            }

            ArmyUnit unit = instance.GetComponent<ArmyUnit>();
            if (unit == null)
            {
                unit = instance.AddComponent<ArmyUnit>();
            }

            unit.Initialize(data, level, soldierCount, faction);

            if (enableDebugLogs)
            {
                Debug.Log($"[ArmySpawner] Spawned {soldierCount}x {data.displayName} (level {level}, {faction}).");
            }

            return unit;
        }
    }
}
