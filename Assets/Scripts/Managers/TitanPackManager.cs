using System;
using System.Collections.Generic;
using UnityEngine;
using Titanforge.Core;
using Titanforge.Titans;

namespace Titanforge.Managers
{
    /// <summary>
    /// Handles the economy and rolling logic for opening Titan packs.
    /// Spends resources via ResourceManager, rolls Titans via the
    /// configured TitanDatabase, and deposits the results into
    /// TitanCollectionManager.
    /// </summary>
    public class TitanPackManager : MonoBehaviour
    {
        public static TitanPackManager Instance { get; private set; }

        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = true;

        [Header("Data Sources")]
        [Tooltip("Every purchasable pack. Drag every TitanPackData asset here.")]
        [SerializeField] private List<TitanPackData> availablePacks = new List<TitanPackData>();

        [Tooltip("Database used to resolve rolled rarities into actual Titans.")]
        [SerializeField] private TitanDatabase titanDatabase;

        /// <summary>Raised after a pack is opened with the list of Titans obtained.</summary>
        public event Action<TitanPackData, List<TitanData>> OnPackOpened;

        private Dictionary<string, TitanPackData> _packLookup;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[TitanPackManager] Duplicate TitanPackManager detected. Destroying the new one.");
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            BuildPackLookup();
        }

        private void BuildPackLookup()
        {
            _packLookup = new Dictionary<string, TitanPackData>();

            foreach (TitanPackData pack in availablePacks)
            {
                if (pack == null)
                {
                    continue;
                }

                if (_packLookup.ContainsKey(pack.packId))
                {
                    Debug.LogWarning($"[TitanPackManager] Duplicate packId '{pack.packId}'. Keeping the first one.");
                    continue;
                }

                _packLookup.Add(pack.packId, pack);
            }
        }

        public TitanPackData GetPackById(string packId)
        {
            if (string.IsNullOrEmpty(packId) || _packLookup == null)
            {
                return null;
            }

            return _packLookup.TryGetValue(packId, out TitanPackData pack) ? pack : null;
        }

        public IReadOnlyList<TitanPackData> GetAvailablePacks() => availablePacks;

        /// <summary>
        /// Spends the pack's cost and grants its Titans to the collection.
        /// Returns the list of Titans obtained, or null if the pack couldn't
        /// be opened (missing dependencies or insufficient resources).
        /// </summary>
        public List<TitanData> OpenPack(string packId)
        {
            TitanPackData pack = GetPackById(packId);
            if (pack == null)
            {
                Debug.LogError($"[TitanPackManager] OpenPack: no pack registered with id '{packId}'.");
                return null;
            }

            if (titanDatabase == null)
            {
                Debug.LogError("[TitanPackManager] No TitanDatabase assigned - cannot roll Titans.");
                return null;
            }

            if (ResourceManager.Instance == null)
            {
                Debug.LogError("[TitanPackManager] ResourceManager.Instance is null - cannot validate or spend pack cost.");
                return null;
            }

            if (TitanCollectionManager.Instance == null)
            {
                Debug.LogError("[TitanPackManager] TitanCollectionManager.Instance is null - cannot grant rolled Titans.");
                return null;
            }

            if (!ResourceManager.Instance.SpendResources(pack.cost))
            {
                if (enableDebugLogs)
                {
                    Debug.Log($"[TitanPackManager] Cannot afford pack '{pack.displayName}'.");
                }
                return null;
            }

            var rolledTitans = new List<TitanData>();

            for (int i = 0; i < pack.titansPerOpen; i++)
            {
                TitanRarity rarity = pack.RollRarity();
                TitanData rolled = titanDatabase.GetRandomByRarity(rarity);

                if (rolled == null)
                {
                    Debug.LogWarning($"[TitanPackManager] Rolled rarity {rarity} but no Titan exists for it - skipping this roll.");
                    continue;
                }

                rolledTitans.Add(rolled);
                TitanCollectionManager.Instance.AddTitanToCollection(rolled);
            }

            if (enableDebugLogs)
            {
                Debug.Log($"[TitanPackManager] Opened '{pack.displayName}' - obtained {rolledTitans.Count} Titan(s).");
            }

            OnPackOpened?.Invoke(pack, rolledTitans);
            return rolledTitans;
        }
    }
}
