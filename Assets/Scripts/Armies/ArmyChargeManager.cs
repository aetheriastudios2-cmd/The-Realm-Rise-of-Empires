using System;
using UnityEngine;

namespace Titanforge.Armies
{
    /// <summary>
    /// Centralizes the cavalry-style "charge" bonus: when a regiment has
    /// traveled far enough uninterrupted toward its target (tracked on
    /// ArmyUnit itself), its next attack deals bonus damage defined by
    /// TroopData.chargeDamageMultiplier. Combat/movement controllers call
    /// into this manager instead of duplicating the charge math themselves.
    /// </summary>
    public class ArmyChargeManager : MonoBehaviour
    {
        public static ArmyChargeManager Instance { get; private set; }

        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = true;

        /// <summary>Raised whenever a charge bonus is actually consumed on an attack: (attacker, finalDamage).</summary>
        public event Action<ArmyUnit, int> OnChargeAttackLanded;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[ArmyChargeManager] Duplicate ArmyChargeManager detected. Destroying the new one.");
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        /// <summary>Forwards movement progress to the unit's own charge-distance tracker.</summary>
        public void RegisterMovement(ArmyUnit unit, float distanceMoved)
        {
            if (unit == null)
            {
                return;
            }

            unit.AddTraveledDistance(distanceMoved);
        }

        /// <summary>
        /// Computes the damage <paramref name="attacker"/> should deal on its next attack,
        /// applying the charge multiplier and consuming the charge if the unit qualifies.
        /// Resets the attacker's traveled distance afterwards regardless of outcome, since
        /// every attack (charged or not) ends the current approach.
        /// </summary>
        public int ComputeAttackDamage(ArmyUnit attacker)
        {
            if (attacker == null)
            {
                Debug.LogWarning("[ArmyChargeManager] ComputeAttackDamage called with a null attacker.");
                return 0;
            }

            int baseDamage = attacker.GetEffectiveAttack();

            if (!attacker.HasChargeDistance())
            {
                attacker.ResetChargeDistance();
                return baseDamage;
            }

            float multiplier = attacker.Data != null ? attacker.Data.chargeDamageMultiplier : 1f;
            int chargedDamage = Mathf.CeilToInt(baseDamage * multiplier);
            attacker.ResetChargeDistance();

            if (enableDebugLogs)
            {
                Debug.Log($"[ArmyChargeManager] {attacker.name} landed a charge attack for {chargedDamage} (base {baseDamage} x{multiplier}).");
            }

            OnChargeAttackLanded?.Invoke(attacker, chargedDamage);
            return chargedDamage;
        }

        /// <summary>Applies a fully-resolved charge/basic attack from one regiment onto another.</summary>
        public void ExecuteAttack(ArmyUnit attacker, ArmyUnit defender)
        {
            if (attacker == null || defender == null)
            {
                Debug.LogWarning("[ArmyChargeManager] ExecuteAttack called with a null attacker or defender.");
                return;
            }

            if (attacker.IsDead || defender.IsDead)
            {
                return;
            }

            int damage = ComputeAttackDamage(attacker);
            defender.TakeDamage(damage);
        }
    }
}
