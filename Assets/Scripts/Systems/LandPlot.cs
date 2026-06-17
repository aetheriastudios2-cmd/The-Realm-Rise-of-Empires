using System;
using System.Collections.Generic;
using UnityEngine;
using Titanforge.Core;
using Titanforge.Managers;

namespace Titanforge.Systems
{
    /// <summary>
    /// One territory tile on the world/conquest map. Tracks ownership,
    /// territory health (the "siege bar" that must be drained before
    /// ownership can flip), assigned defenders, and capture rewards.
    /// </summary>
    public class LandPlot : MonoBehaviour, IDamageable
    {
        [Header("Identity")]
        [SerializeField] private string plotId = "";
        [SerializeField] private string plotName = "Unnamed Territory";

        [Header("Ownership (Inspector-Friendly)")]
        [SerializeField] private TerritoryOwner owner = TerritoryOwner.Neutral;

        [Header("Territory Health")]
        [Min(1)] [SerializeField] private int maxHealth = 1000;
        [SerializeField] private int currentHealth = 1000;

        [Header("Capture")]
        [Tooltip("Resources granted to the new owner immediately after a successful capture.")]
        [SerializeField] private List<ResourceCost> captureRewards = new List<ResourceCost>();

        [Tooltip("Faction currently attempting to capture this plot, if any.")]
        [SerializeField] private bool isBeingCaptured = false;
        [SerializeField] private TerritoryOwner capturingFaction = TerritoryOwner.Neutral;

        [Header("Defenders (Inspector-Friendly Live View)")]
        [SerializeField] private List<MonoBehaviour> defendersDebugView = new List<MonoBehaviour>();

        private readonly List<IDamageable> _defenders = new List<IDamageable>();

        public string PlotId => plotId;
        public string PlotName => plotName;
        public TerritoryOwner Owner => owner;
        public int CurrentHealth => currentHealth;
        public int MaxHealth => maxHealth;
        public bool IsDead => currentHealth <= 0;
        public bool IsBeingCaptured => isBeingCaptured;
        public TerritoryOwner CapturingFaction => capturingFaction;
        public IReadOnlyList<IDamageable> Defenders => _defenders;
        public IReadOnlyList<ResourceCost> CaptureRewards => captureRewards;

        /// <summary>Raised when ownership changes: (plot, previousOwner, newOwner).</summary>
        public event Action<LandPlot, TerritoryOwner, TerritoryOwner> OnOwnerChanged;

        /// <summary>Raised when territory health changes: (current, max).</summary>
        public event Action<int, int> OnHealthChanged;

        /// <summary>Raised the moment a capture completes.</summary>
        public event Action<LandPlot> OnCaptured;

        private void Awake()
        {
            if (string.IsNullOrEmpty(plotId))
            {
                plotId = Guid.NewGuid().ToString();
            }
        }

        private void Start()
        {
            LandDefenseManager.Instance?.RegisterPlot(this);
        }

        private void OnDestroy()
        {
            LandDefenseManager.Instance?.UnregisterPlot(this);
        }

        /// <summary>Sets up a plot's identity and starting ownership. Call once after instantiation/placement.</summary>
        public void Initialize(string id, string name, TerritoryOwner startingOwner, int territoryMaxHealth)
        {
            plotId = string.IsNullOrEmpty(id) ? Guid.NewGuid().ToString() : id;
            plotName = string.IsNullOrEmpty(name) ? plotName : name;
            owner = startingOwner;
            maxHealth = Mathf.Max(1, territoryMaxHealth);
            currentHealth = maxHealth;
        }

        /// <summary>Registers a defender (Titan or Army unit) protecting this territory.</summary>
        public void AddDefender(IDamageable defender)
        {
            if (defender == null)
            {
                Debug.LogWarning($"[LandPlot:{plotName}] AddDefender called with a null defender.");
                return;
            }

            if (_defenders.Contains(defender))
            {
                return;
            }

            _defenders.Add(defender);
            RefreshDefendersDebugView();
        }

        /// <summary>Removes a defender (e.g. it died, or was reassigned elsewhere).</summary>
        public void RemoveDefender(IDamageable defender)
        {
            if (defender == null)
            {
                return;
            }

            _defenders.Remove(defender);
            RefreshDefendersDebugView();
        }

        /// <summary>True if at least one living defender is currently assigned.</summary>
        public bool HasActiveDefenders()
        {
            foreach (IDamageable defender in _defenders)
            {
                if (defender != null && !defender.IsDead)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Begins a capture attempt by <paramref name="attacker"/>. Has no effect if
        /// the attacker already owns the plot or a capture is already underway by
        /// the same faction.
        /// </summary>
        public bool StartCapture(TerritoryOwner attacker)
        {
            if (attacker == owner)
            {
                Debug.Log($"[LandPlot:{plotName}] {attacker} already owns this territory.");
                return false;
            }

            isBeingCaptured = true;
            capturingFaction = attacker;
            Debug.Log($"[LandPlot:{plotName}] Capture attempt started by {attacker}.");
            return true;
        }

        /// <summary>Cancels an in-progress capture attempt (e.g. attacker was repelled).</summary>
        public void CancelCapture()
        {
            if (!isBeingCaptured)
            {
                return;
            }

            isBeingCaptured = false;
            capturingFaction = TerritoryOwner.Neutral;
            Debug.Log($"[LandPlot:{plotName}] Capture attempt cancelled.");
        }

        /// <summary>
        /// Applies siege damage to the territory's health (only meaningful once
        /// its defenders have been cleared by the combat system). When health
        /// reaches zero and a capture is in progress, ownership flips automatically.
        /// </summary>
        public void TakeDamage(int amount)
        {
            if (amount < 0)
            {
                Debug.LogWarning($"[LandPlot:{plotName}] TakeDamage called with a negative amount. Ignoring.");
                return;
            }

            if (HasActiveDefenders())
            {
                Debug.Log($"[LandPlot:{plotName}] Territory is still defended - siege damage blocked until defenders fall.");
                return;
            }

            currentHealth = Mathf.Max(0, currentHealth - amount);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);

            if (currentHealth <= 0 && isBeingCaptured)
            {
                CompleteCapture(capturingFaction);
            }
        }

        /// <summary>Heals territory health back up, e.g. over time when not under attack.</summary>
        public void RegenerateHealth(int amount)
        {
            if (amount < 0)
            {
                return;
            }

            currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        private void CompleteCapture(TerritoryOwner newOwner)
        {
            TerritoryOwner previousOwner = owner;
            owner = newOwner;
            currentHealth = maxHealth;
            isBeingCaptured = false;
            capturingFaction = TerritoryOwner.Neutral;
            _defenders.Clear();
            RefreshDefendersDebugView();

            Debug.Log($"[LandPlot:{plotName}] Captured! {previousOwner} -> {newOwner}");
            OnOwnerChanged?.Invoke(this, previousOwner, newOwner);
            OnCaptured?.Invoke(this);
        }

        private void RefreshDefendersDebugView()
        {
            defendersDebugView.Clear();
            foreach (IDamageable defender in _defenders)
            {
                if (defender is MonoBehaviour mb)
                {
                    defendersDebugView.Add(mb);
                }
            }
        }
    }
}
