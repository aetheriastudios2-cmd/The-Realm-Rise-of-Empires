using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Titanforge.Core;

namespace Titanforge.Titans
{
    /// <summary>
    /// Master list of every Titan species in the game. Authored as a single
    /// ScriptableObject asset so designers can add new Titans without
    /// touching code, and so runtime systems (packs, spawners, save/load)
    /// have one place to resolve a titanId back to its TitanData.
    /// </summary>
    [CreateAssetMenu(fileName = "TitanDatabase", menuName = "Titanforge/Titan Database", order = 0)]
    public class TitanDatabase : ScriptableObject
    {
        [Tooltip("Every Titan species available in the game.")]
        [SerializeField] private List<TitanData> allTitans = new List<TitanData>();

        private Dictionary<string, TitanData> _lookup;

        private void BuildLookupIfNeeded()
        {
            if (_lookup != null)
            {
                return;
            }

            _lookup = new Dictionary<string, TitanData>();

            foreach (TitanData data in allTitans)
            {
                if (data == null)
                {
                    Debug.LogWarning("[TitanDatabase] Null entry found in allTitans. Skipping.");
                    continue;
                }

                if (_lookup.ContainsKey(data.titanId))
                {
                    Debug.LogWarning($"[TitanDatabase] Duplicate titanId '{data.titanId}' found. Keeping the first one.");
                    continue;
                }

                _lookup.Add(data.titanId, data);
            }
        }

        /// <summary>Looks up a Titan template by its stable id. Returns null (with a warning) if not found.</summary>
        public TitanData GetById(string titanId)
        {
            if (string.IsNullOrEmpty(titanId))
            {
                Debug.LogWarning("[TitanDatabase] GetById called with a null/empty id.");
                return null;
            }

            BuildLookupIfNeeded();

            if (_lookup.TryGetValue(titanId, out TitanData data))
            {
                return data;
            }

            Debug.LogWarning($"[TitanDatabase] No Titan registered with id '{titanId}'.");
            return null;
        }

        /// <summary>All Titans of a given rarity.</summary>
        public List<TitanData> GetByRarity(TitanRarity rarity)
        {
            return allTitans.Where(t => t != null && t.rarity == rarity).ToList();
        }

        /// <summary>Picks a uniformly-random Titan of the given rarity. Returns null if none exist for that rarity.</summary>
        public TitanData GetRandomByRarity(TitanRarity rarity)
        {
            List<TitanData> candidates = GetByRarity(rarity);

            if (candidates.Count == 0)
            {
                Debug.LogWarning($"[TitanDatabase] No Titans registered for rarity {rarity}.");
                return null;
            }

            int index = Random.Range(0, candidates.Count);
            return candidates[index];
        }

        public IReadOnlyList<TitanData> GetAllTitans() => allTitans;
    }
}
