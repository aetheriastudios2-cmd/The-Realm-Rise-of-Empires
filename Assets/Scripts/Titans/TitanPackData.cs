using System;
using System.Collections.Generic;
using UnityEngine;
using Titanforge.Core;

namespace Titanforge.Titans
{
    /// <summary>One rarity's odds within a pack.</summary>
    [Serializable]
    public struct RarityWeight
    {
        public TitanRarity rarity;
        [Tooltip("Relative weight - does not need to sum to 100, it's normalized automatically.")]
        [Min(0f)] public float weight;
    }

    /// <summary>
    /// Defines a purchasable Titan pack: its cost, how many Titans it grants
    /// per open, and the rarity odds used when rolling those Titans.
    /// </summary>
    [CreateAssetMenu(fileName = "NewTitanPack", menuName = "Titanforge/Titan Pack", order = 3)]
    public class TitanPackData : ScriptableObject
    {
        [Header("Identity")]
        public string packId = "pack_new";
        public string displayName = "New Pack";
        [TextArea] public string description = "";
        public Sprite icon;

        [Header("Cost")]
        public List<ResourceCost> cost = new List<ResourceCost>();

        [Header("Contents")]
        [Min(1)] public int titansPerOpen = 1;

        [Tooltip("Rarity odds for each Titan rolled from this pack.")]
        public List<RarityWeight> rarityOdds = new List<RarityWeight>
        {
            new RarityWeight { rarity = TitanRarity.Common, weight = 60f },
            new RarityWeight { rarity = TitanRarity.Rare, weight = 30f },
            new RarityWeight { rarity = TitanRarity.Epic, weight = 8f },
            new RarityWeight { rarity = TitanRarity.Legendary, weight = 1.8f },
            new RarityWeight { rarity = TitanRarity.Mythic, weight = 0.2f },
        };

        /// <summary>Rolls a single rarity according to this pack's weighted odds.</summary>
        public TitanRarity RollRarity()
        {
            if (rarityOdds == null || rarityOdds.Count == 0)
            {
                Debug.LogWarning($"[TitanPackData:{packId}] No rarity odds configured - defaulting to Common.");
                return TitanRarity.Common;
            }

            float totalWeight = 0f;
            foreach (RarityWeight entry in rarityOdds)
            {
                totalWeight += Mathf.Max(0f, entry.weight);
            }

            if (totalWeight <= 0f)
            {
                Debug.LogWarning($"[TitanPackData:{packId}] Total rarity weight is zero - defaulting to Common.");
                return TitanRarity.Common;
            }

            float roll = UnityEngine.Random.Range(0f, totalWeight);
            float cumulative = 0f;

            foreach (RarityWeight entry in rarityOdds)
            {
                cumulative += Mathf.Max(0f, entry.weight);
                if (roll <= cumulative)
                {
                    return entry.rarity;
                }
            }

            return rarityOdds[rarityOdds.Count - 1].rarity;
        }
    }
}
