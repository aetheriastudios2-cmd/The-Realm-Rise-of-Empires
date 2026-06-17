using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Titanforge.Core;
using Titanforge.Titans;
using Titanforge.Managers;

namespace Titanforge.Combat
{
    /// <summary>
    /// Orchestrates a single battle instance: tracks which Titans are
    /// fighting on each side, detects victory/defeat the moment one side
    /// is wiped out, and pays out rewards. One BattleManager exists per
    /// active battle scene/encounter.
    /// </summary>
    public class BattleManager : MonoBehaviour
    {
        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = true;

        [Header("Rewards")]
        [Tooltip("Resources granted to the player on victory.")]
        [SerializeField] private List<ResourceCost> victoryRewards = new List<ResourceCost>();

        [Tooltip("Experience granted to each surviving player Titan on victory.")]
        [Min(0)] [SerializeField] private int victoryExperiencePerTitan = 50;

        [Header("Live State (Inspector-Friendly)")]
        [SerializeField] private bool battleActive = false;
        [SerializeField] private bool battleEndedInVictory = false;
        [SerializeField] private List<TitanUnit> playerUnitsDebugView = new List<TitanUnit>();
        [SerializeField] private List<TitanUnit> enemyUnitsDebugView = new List<TitanUnit>();

        /// <summary>Raised once the battle ends: true for victory, false for defeat.</summary>
        public event Action<bool> OnBattleEnded;

        private readonly List<TitanUnit> _playerUnits = new List<TitanUnit>();
        private readonly List<TitanUnit> _enemyUnits = new List<TitanUnit>();

        public bool BattleActive => battleActive;

        /// <summary>Begins tracking a fresh battle between the given rosters.</summary>
        public void StartBattle(List<TitanUnit> playerTitans, List<TitanUnit> enemyTitans)
        {
            if (playerTitans == null || enemyTitans == null)
            {
                Debug.LogError("[BattleManager] StartBattle called with a null roster.");
                return;
            }

            ClearBattle();

            foreach (TitanUnit titan in playerTitans)
            {
                RegisterUnit(titan, _playerUnits);
            }

            foreach (TitanUnit titan in enemyTitans)
            {
                RegisterUnit(titan, _enemyUnits);
            }

            battleActive = true;
            battleEndedInVictory = false;
            RefreshDebugViews();

            if (enableDebugLogs)
            {
                Debug.Log($"[BattleManager] Battle started: {_playerUnits.Count} player Titan(s) vs {_enemyUnits.Count} enemy Titan(s).");
            }
        }

        private void RegisterUnit(TitanUnit unit, List<TitanUnit> roster)
        {
            if (unit == null)
            {
                Debug.LogWarning("[BattleManager] Skipped a null unit in StartBattle roster.");
                return;
            }

            roster.Add(unit);
            unit.OnDied += HandleUnitDied;
        }

        private void HandleUnitDied(TitanUnit unit)
        {
            if (!battleActive)
            {
                return;
            }

            if (enableDebugLogs)
            {
                Debug.Log($"[BattleManager] {unit.name} ({unit.UnitFaction}) died.");
            }

            CheckBattleEndCondition();
        }

        private void CheckBattleEndCondition()
        {
            bool allEnemiesDead = _enemyUnits.Count > 0 && _enemyUnits.All(u => u == null || u.IsDead);
            bool allPlayersDead = _playerUnits.Count > 0 && _playerUnits.All(u => u == null || u.IsDead);

            if (allEnemiesDead)
            {
                EndBattle(true);
            }
            else if (allPlayersDead)
            {
                EndBattle(false);
            }
        }

        /// <summary>
        /// Ends the battle immediately, applying victory rewards/experience if
        /// <paramref name="victory"/> is true. Safe to call directly for
        /// scripted outcomes (e.g. a player forfeits).
        /// </summary>
        public void EndBattle(bool victory)
        {
            if (!battleActive)
            {
                return;
            }

            battleActive = false;
            battleEndedInVictory = victory;

            if (enableDebugLogs)
            {
                Debug.Log(victory ? "[BattleManager] VICTORY!" : "[BattleManager] DEFEAT.");
            }

            if (victory)
            {
                GrantVictoryRewards();
            }

            OnBattleEnded?.Invoke(victory);
        }

        private void GrantVictoryRewards()
        {
            if (ResourceManager.Instance != null)
            {
                foreach (ResourceCost reward in victoryRewards)
                {
                    ResourceManager.Instance.AddResource(reward.resourceType, reward.amount);
                }
            }
            else if (enableDebugLogs)
            {
                Debug.LogWarning("[BattleManager] ResourceManager.Instance is null - victory resource rewards were skipped.");
            }

            if (TitanCollectionManager.Instance != null)
            {
                foreach (TitanUnit unit in _playerUnits)
                {
                    if (unit == null || unit.IsDead || string.IsNullOrEmpty(unit.SourceInstanceId))
                    {
                        continue;
                    }

                    TitanCollectionManager.Instance.AddExperience(unit.SourceInstanceId, victoryExperiencePerTitan);
                }
            }
            else if (enableDebugLogs)
            {
                Debug.LogWarning("[BattleManager] TitanCollectionManager.Instance is null - victory experience was skipped.");
            }
        }

        private void ClearBattle()
        {
            foreach (TitanUnit unit in _playerUnits)
            {
                if (unit != null)
                {
                    unit.OnDied -= HandleUnitDied;
                }
            }

            foreach (TitanUnit unit in _enemyUnits)
            {
                if (unit != null)
                {
                    unit.OnDied -= HandleUnitDied;
                }
            }

            _playerUnits.Clear();
            _enemyUnits.Clear();
        }

        private void RefreshDebugViews()
        {
            playerUnitsDebugView.Clear();
            playerUnitsDebugView.AddRange(_playerUnits);
            enemyUnitsDebugView.Clear();
            enemyUnitsDebugView.AddRange(_enemyUnits);
        }

        private void OnDestroy()
        {
            ClearBattle();
        }
    }
}
