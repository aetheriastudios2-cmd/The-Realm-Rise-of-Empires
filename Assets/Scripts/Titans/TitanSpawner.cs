using UnityEngine;
using Titanforge.Core;
using Titanforge.Managers;

namespace Titanforge.Titans
{
    /// <summary>
    /// Spawns player-owned Titans (from the collection) into the world for
    /// battle. Resolves the Titan's effective stats (level + equipment)
    /// through TitanCollectionManager before configuring the TitanUnit.
    /// </summary>
    public class TitanSpawner : MonoBehaviour
    {
        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = true;

        [Tooltip("Used only if a Titan's TitanData has no worldPrefab assigned.")]
        [SerializeField] private GameObject fallbackPrefab;

        /// <summary>
        /// Spawns <paramref name="instance"/> (an owned Titan) at <paramref name="position"/>
        /// fighting for <paramref name="faction"/>. Returns null if the instance or its
        /// template can't be resolved.
        /// </summary>
        public TitanUnit SpawnPlayerTitan(TitanInstance instance, Vector3 position, Quaternion rotation, Faction faction = Faction.Player)
        {
            if (instance == null)
            {
                Debug.LogError("[TitanSpawner] SpawnPlayerTitan called with a null TitanInstance.");
                return null;
            }

            if (TitanCollectionManager.Instance == null)
            {
                Debug.LogError("[TitanSpawner] TitanCollectionManager.Instance is null - cannot resolve Titan data/stats.");
                return null;
            }

            TitanData data = TitanCollectionManager.Instance.GetTitanData(instance);
            if (data == null)
            {
                Debug.LogError($"[TitanSpawner] Could not resolve TitanData for instance '{instance.instanceId}'.");
                return null;
            }

            TitanStats stats = TitanCollectionManager.Instance.GetEffectiveStats(instance);
            TitanUnit unit = SpawnUnit(data, position, rotation);
            unit.Initialize(data, stats, faction, instance.instanceId);

            if (enableDebugLogs)
            {
                Debug.Log($"[TitanSpawner] Spawned player Titan '{data.displayName}' (Lv.{instance.level}) at {position}.");
            }

            return unit;
        }

        protected TitanUnit SpawnUnit(TitanData data, Vector3 position, Quaternion rotation)
        {
            GameObject prefab = data.worldPrefab != null ? data.worldPrefab : fallbackPrefab;
            GameObject instanceObject;

            if (prefab != null)
            {
                instanceObject = Instantiate(prefab, position, rotation);
            }
            else
            {
                Debug.LogWarning($"[TitanSpawner] {data.displayName} has no worldPrefab and no fallbackPrefab is assigned - spawning an empty placeholder GameObject.");
                instanceObject = new GameObject(data.displayName);
                instanceObject.transform.SetPositionAndRotation(position, rotation);
            }

            TitanUnit unit = instanceObject.GetComponent<TitanUnit>();
            if (unit == null)
            {
                unit = instanceObject.AddComponent<TitanUnit>();
            }

            return unit;
        }
    }
}
