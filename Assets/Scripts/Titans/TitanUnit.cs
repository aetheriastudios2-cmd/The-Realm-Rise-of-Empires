using System;
using System.Collections;
using UnityEngine;
using Titanforge.Core;
using Titanforge.Combat;

namespace Titanforge.Titans
{
    /// <summary>
    /// In-world runtime representation of a Titan during battle. Holds
    /// resolved combat stats (from TitanData + level + equipment) and
    /// current health. Movement/targeting/attacking is driven externally
    /// by TitanCombatController so this class stays a pure data + health
    /// component that any combat system can target via IDamageable.
    /// </summary>
    public class TitanUnit : MonoBehaviour, ICombatTarget
    {
        [Header("Configuration")]
        [SerializeField] private TitanData data;
        [SerializeField] private Faction faction = Faction.Player;

        [Tooltip("If this Titan belongs to the player's collection, the source instance id. Null/empty for enemy-only Titans.")]
        [SerializeField] private string sourceInstanceId = "";

        [Header("Live Combat Stats (Inspector-Friendly)")]
        [SerializeField] private TitanStats stats;
        [SerializeField] private int currentHealth = 1;
        [SerializeField] private bool isDead = false;

        [Header("Respawn")]
        [Tooltip("Seconds before Respawn() may be called again to revive this unit. 0 disables auto-respawn handling.")]
        [Min(0f)] [SerializeField] private float respawnDelaySeconds = 0f;

        public TitanData Data => data;
        public Faction UnitFaction => faction;
        public string SourceInstanceId => sourceInstanceId;
        public TitanClass TitanClass => data != null ? data.titanClass : TitanClass.Warrior;
        public TitanElement Element => data != null ? data.element : TitanElement.Fire;
        public TitanStats Stats => stats;

        public int CurrentHealth => currentHealth;
        public int MaxHealth => stats.maxHealth;
        public bool IsDead => isDead;
        public Faction TargetFaction => faction;
        public Transform TargetTransform => transform;

        /// <summary>Raised on every health change: (current, max).</summary>
        public event Action<int, int> OnHealthChanged;

        /// <summary>Raised the moment this Titan dies.</summary>
        public event Action<TitanUnit> OnDied;

        /// <summary>Raised when this Titan revives via Respawn().</summary>
        public event Action<TitanUnit> OnRespawned;

        private void OnEnable()
        {
            BattlefieldManager.Instance?.Register(this);
        }

        private void OnDisable()
        {
            BattlefieldManager.Instance?.Unregister(this);
        }

        /// <summary>
        /// Configures this unit for battle. Must be called by the spawner
        /// immediately after instantiation.
        /// </summary>
        public void Initialize(TitanData titanData, TitanStats resolvedStats, Faction unitFaction, string instanceId = "")
        {
            if (titanData == null)
            {
                Debug.LogError("[TitanUnit] Initialize called with null TitanData. Aborting setup.");
                return;
            }

            data = titanData;
            stats = resolvedStats;
            faction = unitFaction;
            sourceInstanceId = instanceId;
            currentHealth = Mathf.Max(1, stats.maxHealth);
            isDead = false;
            gameObject.name = $"{data.displayName}_{faction}";
        }

        /// <summary>
        /// Applies incoming damage after this Titan's own defense mitigation.
        /// Defense reduces damage on a flat basis, floored at 1 so high-defense
        /// targets are never fully immune to chip damage.
        /// </summary>
        public void TakeDamage(int amount)
        {
            if (isDead)
            {
                return;
            }

            if (amount < 0)
            {
                Debug.LogWarning($"[TitanUnit:{name}] TakeDamage called with a negative amount. Ignoring.");
                return;
            }

            int mitigated = Mathf.Max(1, amount - stats.defense);
            currentHealth = Mathf.Max(0, currentHealth - mitigated);
            OnHealthChanged?.Invoke(currentHealth, MaxHealth);

            if (currentHealth <= 0)
            {
                Die();
            }
        }

        /// <summary>
        /// Overwrites this unit's resolved combat stats (e.g. from a
        /// TitanCommander aura or a temporary buff/debuff). Current health
        /// is rescaled proportionally so a half-health Titan stays half-health
        /// when its max health changes.
        /// </summary>
        public void ApplyStatOverride(TitanStats newStats)
        {
            float healthRatio = stats.maxHealth > 0 ? (float)currentHealth / stats.maxHealth : 1f;
            stats = newStats;
            currentHealth = Mathf.Clamp(Mathf.CeilToInt(stats.maxHealth * healthRatio), isDead ? 0 : 1, stats.maxHealth);
            OnHealthChanged?.Invoke(currentHealth, MaxHealth);
        }

        /// <summary>Restores health, capped at MaxHealth. Used by Support-class abilities.</summary>
        public void Heal(int amount)
        {
            if (isDead || amount < 0)
            {
                return;
            }

            currentHealth = Mathf.Min(MaxHealth, currentHealth + amount);
            OnHealthChanged?.Invoke(currentHealth, MaxHealth);
        }

        /// <summary>
        /// Rolls whether this Titan's next attack is a critical hit, based on
        /// its resolved crit chance.
        /// </summary>
        public bool RollCriticalHit()
        {
            return UnityEngine.Random.value <= stats.critChance;
        }

        private void Die()
        {
            if (isDead)
            {
                return;
            }

            isDead = true;
            Debug.Log($"[TitanUnit:{name}] has died.");
            OnDied?.Invoke(this);

            if (respawnDelaySeconds > 0f)
            {
                StartCoroutine(RespawnAfterDelay(respawnDelaySeconds));
            }
        }

        private IEnumerator RespawnAfterDelay(float delaySeconds)
        {
            yield return new WaitForSeconds(delaySeconds);
            Respawn(transform.position);
        }

        /// <summary>Revives this Titan at full health at the given position.</summary>
        public void Respawn(Vector3 position)
        {
            transform.position = position;
            currentHealth = MaxHealth;
            isDead = false;
            OnHealthChanged?.Invoke(currentHealth, MaxHealth);
            OnRespawned?.Invoke(this);
            Debug.Log($"[TitanUnit:{name}] respawned at {position}.");
        }
    }
}
