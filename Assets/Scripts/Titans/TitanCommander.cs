using System.Collections.Generic;
using UnityEngine;
using Titanforge.Core;

namespace Titanforge.Titans
{
    /// <summary>
    /// Leads a squad of Titans into battle, granting them a passive aura
    /// buff while they remain assigned. A commander does not fight
    /// directly - it has no health of its own and exists purely to
    /// organize and empower a squad (assign via AssignTitan/RemoveTitan).
    /// </summary>
    public class TitanCommander : MonoBehaviour
    {
        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = true;

        [Header("Identity")]
        [SerializeField] private string commanderName = "Unnamed Commander";
        [SerializeField] private Faction faction = Faction.Player;

        [Header("Aura Bonuses")]
        [Tooltip("Percent attack bonus applied to every assigned Titan (0.1 = +10%).")]
        [Min(0f)] [SerializeField] private float attackBonusPercent = 0.1f;

        [Tooltip("Percent defense bonus applied to every assigned Titan.")]
        [Min(0f)] [SerializeField] private float defenseBonusPercent = 0.1f;

        [Tooltip("Percent max health bonus applied to every assigned Titan.")]
        [Min(0f)] [SerializeField] private float healthBonusPercent = 0f;

        [Header("Squad (Inspector-Friendly)")]
        [SerializeField] private List<TitanUnit> assignedTitansDebugView = new List<TitanUnit>();

        private readonly List<TitanUnit> _assignedTitans = new List<TitanUnit>();
        private readonly Dictionary<TitanUnit, TitanStats> _originalStats = new Dictionary<TitanUnit, TitanStats>();

        public string CommanderName => commanderName;
        public Faction CommanderFaction => faction;
        public IReadOnlyList<TitanUnit> AssignedTitans => _assignedTitans;

        /// <summary>Adds a Titan to this commander's squad and applies the aura buff immediately.</summary>
        public void AssignTitan(TitanUnit titan)
        {
            if (titan == null)
            {
                Debug.LogWarning($"[TitanCommander:{commanderName}] AssignTitan called with a null Titan.");
                return;
            }

            if (titan.UnitFaction != faction)
            {
                Debug.LogWarning($"[TitanCommander:{commanderName}] Cannot assign a {titan.UnitFaction} Titan to a {faction} commander.");
                return;
            }

            if (_assignedTitans.Contains(titan))
            {
                return;
            }

            _assignedTitans.Add(titan);
            ApplyAuraToTitan(titan);
            RefreshDebugView();

            if (enableDebugLogs)
            {
                Debug.Log($"[TitanCommander:{commanderName}] Assigned '{titan.Data?.displayName}' to the squad.");
            }
        }

        /// <summary>Removes a Titan from the squad and strips the aura buff.</summary>
        public void RemoveTitan(TitanUnit titan)
        {
            if (titan == null || !_assignedTitans.Contains(titan))
            {
                return;
            }

            RemoveAuraFromTitan(titan);
            _assignedTitans.Remove(titan);
            RefreshDebugView();
        }

        /// <summary>Clears the entire squad, restoring every Titan's original stats.</summary>
        public void DisbandSquad()
        {
            foreach (TitanUnit titan in new List<TitanUnit>(_assignedTitans))
            {
                RemoveTitan(titan);
            }
        }

        private void ApplyAuraToTitan(TitanUnit titan)
        {
            TitanStats original = titan.Stats;
            _originalStats[titan] = original;

            TitanStats buffed = original;
            buffed.attack = Mathf.CeilToInt(original.attack * (1f + attackBonusPercent));
            buffed.defense = Mathf.CeilToInt(original.defense * (1f + defenseBonusPercent));
            buffed.maxHealth = Mathf.CeilToInt(original.maxHealth * (1f + healthBonusPercent));

            titan.ApplyStatOverride(buffed);
        }

        private void RemoveAuraFromTitan(TitanUnit titan)
        {
            if (_originalStats.TryGetValue(titan, out TitanStats original))
            {
                titan.ApplyStatOverride(original);
                _originalStats.Remove(titan);
            }
        }

        private void RefreshDebugView()
        {
            assignedTitansDebugView.Clear();
            assignedTitansDebugView.AddRange(_assignedTitans);
        }

        private void OnDestroy()
        {
            DisbandSquad();
        }
    }
}
