using System;
using UnityEngine;
using Titanforge.Core;
using Titanforge.Combat;

namespace Titanforge.Armies
{
    /// <summary>
    /// In-world runtime representation of one army regiment (a squad of
    /// identical soldiers acting as a single combat entity) during battle.
    /// Health and attack scale with soldier count and level. Morale drops
    /// as the squad takes damage and reduces its damage output, modeling
    /// a regiment "breaking" under sustained losses without simulating
    /// individual soldiers.
    /// </summary>
    public class ArmyUnit : MonoBehaviour, ICombatTarget
    {
        [Header("Configuration")]
        [SerializeField] private TroopData data;
        [SerializeField] private Faction faction = Faction.Player;

        [Header("Live State (Inspector-Friendly)")]
        [SerializeField] private int level = 1;
        [SerializeField] private int soldierCount = 1;
        [SerializeField] private int maxHealth = 1;
        [SerializeField] private int currentHealth = 1;
        [SerializeField] private int attack = 1;
        [SerializeField] private int defense = 0;
        [Range(0f, 100f)] [SerializeField] private float morale = 100f;
        [SerializeField] private bool isDead = false;

        [Tooltip("Distance traveled toward the current target since the last attack, used to detect charges.")]
        [SerializeField] private float distanceTraveledSinceLastAttack = 0f;

        public TroopData Data => data;
        public Faction TargetFaction => faction;
        public Transform TargetTransform => transform;
        public int Level => level;
        public int SoldierCount => soldierCount;
        public int CurrentHealth => currentHealth;
        public int MaxHealth => maxHealth;
        public int Attack => attack;
        public int Defense => defense;
        public float Morale => morale;
        public bool IsDead => isDead;
        public float AttackRange => data != null ? data.attackRange : 1.5f;
        public float AttackCooldownSeconds => data != null ? data.attackCooldownSeconds : 1.5f;
        public float MoveSpeed => data != null ? data.moveSpeed : 3f;

        /// <summary>Raised on every health change: (current, max).</summary>
        public event Action<int, int> OnHealthChanged;

        /// <summary>Raised when morale changes: (current morale 0-100).</summary>
        public event Action<float> OnMoraleChanged;

        /// <summary>Raised the moment this regiment is wiped out.</summary>
        public event Action<ArmyUnit> OnDied;

        private void OnEnable()
        {
            BattlefieldManager.Instance?.Register(this);
        }

        private void OnDisable()
        {
            BattlefieldManager.Instance?.Unregister(this);
        }

        /// <summary>Configures this regiment for battle. Must be called by ArmySpawner right after instantiation.</summary>
        public void Initialize(TroopData troopData, int unitLevel, int unitSoldierCount, Faction unitFaction)
        {
            if (troopData == null)
            {
                Debug.LogError("[ArmyUnit] Initialize called with null TroopData. Aborting setup.");
                return;
            }

            data = troopData;
            level = Mathf.Clamp(unitLevel, 1, data.maxLevel);
            soldierCount = Mathf.Max(1, unitSoldierCount);
            faction = unitFaction;

            maxHealth = data.GetHealthPerSoldierAtLevel(level) * soldierCount;
            attack = data.GetAttackPerSoldierAtLevel(level) * soldierCount;
            defense = data.GetDefensePerSoldierAtLevel(level);
            currentHealth = maxHealth;
            morale = 100f;
            isDead = false;
            distanceTraveledSinceLastAttack = 0f;

            gameObject.name = $"{data.displayName}_{faction}_x{soldierCount}";
        }

        /// <summary>
        /// Applies incoming damage after defense mitigation, and reduces morale
        /// proportionally to the fraction of max health lost. Effective soldier
        /// count (used for attack scaling) is implicitly proportional to remaining
        /// health, since attack is derived from maxHealth's per-soldier baseline.
        /// </summary>
        public void TakeDamage(int amount)
        {
            if (isDead)
            {
                return;
            }

            if (amount < 0)
            {
                Debug.LogWarning($"[ArmyUnit:{name}] TakeDamage called with a negative amount. Ignoring.");
                return;
            }

            int mitigated = Mathf.Max(1, amount - defense);
            currentHealth = Mathf.Max(0, currentHealth - mitigated);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);

            float healthRatio = maxHealth > 0 ? (float)currentHealth / maxHealth : 0f;
            SetMorale(Mathf.Min(morale, healthRatio * 100f));

            if (currentHealth <= 0)
            {
                Die();
            }
        }

        /// <summary>Current attack, scaled down as morale drops below 50 (a "wavering" regiment hits softer).</summary>
        public int GetEffectiveAttack()
        {
            float moraleMultiplier = morale >= 50f ? 1f : Mathf.Lerp(0.4f, 1f, morale / 50f);
            return Mathf.CeilToInt(attack * moraleMultiplier);
        }

        public void SetMorale(float newMorale)
        {
            morale = Mathf.Clamp(newMorale, 0f, 100f);
            OnMoraleChanged?.Invoke(morale);
        }

        /// <summary>Accumulates distance moved toward a target; used by ArmyChargeManager to detect a valid charge.</summary>
        public void AddTraveledDistance(float distance)
        {
            distanceTraveledSinceLastAttack += Mathf.Max(0f, distance);
        }

        /// <summary>True if this unit has moved far enough uninterrupted to qualify for a charge bonus.</summary>
        public bool HasChargeDistance()
        {
            return data != null && distanceTraveledSinceLastAttack >= data.chargeDistanceThreshold;
        }

        /// <summary>Resets the charge-distance tracker, e.g. after an attack consumes the charge bonus.</summary>
        public void ResetChargeDistance()
        {
            distanceTraveledSinceLastAttack = 0f;
        }

        private void Die()
        {
            if (isDead)
            {
                return;
            }

            isDead = true;
            Debug.Log($"[ArmyUnit:{name}] regiment was wiped out.");
            OnDied?.Invoke(this);
        }
    }
}
