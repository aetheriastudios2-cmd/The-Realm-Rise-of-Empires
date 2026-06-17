using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Titanforge.Core;
using Titanforge.Systems;
using Titanforge.Save;

namespace Titanforge.Managers
{
    /// <summary>
    /// Tracks every LandPlot on the map: ownership, capture attempts,
    /// and the resource rewards paid out when the player successfully
    /// takes a territory. Also serves as the data source for the
    /// territory information UI panel.
    /// </summary>
    public class LandDefenseManager : MonoBehaviour
    {
        public static LandDefenseManager Instance { get; private set; }

        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = true;

        [Header("Save Data")]
        [SerializeField] private string saveFileName = "territories";

        [Header("Inspector-Friendly Live State")]
        [SerializeField] private List<LandPlot> registeredPlotsDebugView = new List<LandPlot>();

        /// <summary>Raised whenever the currently-selected plot changes, for the info panel to bind to.</summary>
        public event Action<LandPlot> OnPlotSelected;

        private readonly Dictionary<string, LandPlot> _plots = new Dictionary<string, LandPlot>();
        private LandPlot _selectedPlot;

        public LandPlot SelectedPlot => _selectedPlot;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[LandDefenseManager] Duplicate LandDefenseManager detected. Destroying the new one.");
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Start()
        {
            LoadTerritoryData();
        }

        // ------------------------------------------------------------
        // Registration
        // ------------------------------------------------------------

        /// <summary>Called by a LandPlot when it spawns/enables, so the manager always has a full registry.</summary>
        public void RegisterPlot(LandPlot plot)
        {
            if (plot == null)
            {
                Debug.LogWarning("[LandDefenseManager] RegisterPlot called with a null plot.");
                return;
            }

            if (_plots.ContainsKey(plot.PlotId))
            {
                return;
            }

            _plots.Add(plot.PlotId, plot);
            plot.OnCaptured += HandlePlotCaptured;
            RefreshDebugView();

            if (enableDebugLogs)
            {
                Debug.Log($"[LandDefenseManager] Registered territory '{plot.PlotName}' ({plot.PlotId}).");
            }
        }

        /// <summary>Removes a plot from tracking (e.g. it was unloaded with its scene/region).</summary>
        public void UnregisterPlot(LandPlot plot)
        {
            if (plot == null)
            {
                return;
            }

            plot.OnCaptured -= HandlePlotCaptured;
            _plots.Remove(plot.PlotId);
            RefreshDebugView();
        }

        // ------------------------------------------------------------
        // Queries
        // ------------------------------------------------------------

        public LandPlot GetPlotById(string plotId)
        {
            if (string.IsNullOrEmpty(plotId))
            {
                return null;
            }

            return _plots.TryGetValue(plotId, out LandPlot plot) ? plot : null;
        }

        public List<LandPlot> GetPlotsByOwner(TerritoryOwner owner)
        {
            return _plots.Values.Where(p => p != null && p.Owner == owner).ToList();
        }

        public IReadOnlyCollection<LandPlot> GetAllPlots()
        {
            return _plots.Values;
        }

        /// <summary>Marks a plot as selected, notifying the territory info panel.</summary>
        public void SelectPlot(LandPlot plot)
        {
            _selectedPlot = plot;
            OnPlotSelected?.Invoke(plot);
        }

        // ------------------------------------------------------------
        // Capture
        // ------------------------------------------------------------

        /// <summary>Begins a capture attempt against <paramref name="plot"/> by <paramref name="attacker"/>.</summary>
        public bool AttemptCapture(LandPlot plot, TerritoryOwner attacker)
        {
            if (plot == null)
            {
                Debug.LogWarning("[LandDefenseManager] AttemptCapture called with a null plot.");
                return false;
            }

            return plot.StartCapture(attacker);
        }

        /// <summary>
        /// Applies siege damage toward capturing a contested plot. No-ops if the
        /// plot still has living defenders - those must be cleared by the combat
        /// system first.
        /// </summary>
        public void ApplySiegeDamage(LandPlot plot, int damage)
        {
            if (plot == null)
            {
                Debug.LogWarning("[LandDefenseManager] ApplySiegeDamage called with a null plot.");
                return;
            }

            plot.TakeDamage(damage);
        }

        private void HandlePlotCaptured(LandPlot plot)
        {
            if (plot == null)
            {
                return;
            }

            if (plot.Owner == TerritoryOwner.Player)
            {
                GrantCaptureRewards(plot);
            }

            if (enableDebugLogs)
            {
                Debug.Log($"[LandDefenseManager] Territory '{plot.PlotName}' is now owned by {plot.Owner}.");
            }
        }

        private void GrantCaptureRewards(LandPlot plot)
        {
            if (ResourceManager.Instance == null)
            {
                Debug.LogWarning("[LandDefenseManager] Cannot grant capture rewards - ResourceManager.Instance is null.");
                return;
            }

            foreach (ResourceCost reward in plot.CaptureRewards)
            {
                ResourceManager.Instance.AddResource(reward.resourceType, reward.amount);
            }

            if (enableDebugLogs)
            {
                Debug.Log($"[LandDefenseManager] Granted capture rewards for '{plot.PlotName}'.");
            }
        }

        // ------------------------------------------------------------
        // Save / Load
        // ------------------------------------------------------------

        [Serializable]
        private class TerritorySaveEntry
        {
            public string id;
            public TerritoryOwner owner;
            public int health;
        }

        [Serializable]
        private class TerritorySaveData
        {
            public List<TerritorySaveEntry> entries = new List<TerritorySaveEntry>();
        }

        /// <summary>Persists current ownership/health for every registered plot.</summary>
        public void SaveTerritoryData()
        {
            var saveData = new TerritorySaveData();

            foreach (LandPlot plot in _plots.Values)
            {
                if (plot == null)
                {
                    continue;
                }

                saveData.entries.Add(new TerritorySaveEntry
                {
                    id = plot.PlotId,
                    owner = plot.Owner,
                    health = plot.CurrentHealth,
                });
            }

            bool success = SaveSystem.Save(saveFileName, saveData);

            if (enableDebugLogs)
            {
                Debug.Log(success
                    ? $"[LandDefenseManager] Saved {saveData.entries.Count} territories."
                    : "[LandDefenseManager] Territory save FAILED.");
            }
        }

        /// <summary>
        /// Restores ownership/health for plots already present in the scene.
        /// Territories are expected to exist as scene objects (unlike buildings,
        /// they are not dynamically instantiated), so this only updates state
        /// on already-registered plots that match a saved id.
        /// </summary>
        public void LoadTerritoryData()
        {
            if (!SaveSystem.Load(saveFileName, out TerritorySaveData saveData) || saveData?.entries == null)
            {
                if (enableDebugLogs)
                {
                    Debug.Log("[LandDefenseManager] No territory save found - using scene default ownership.");
                }
                return;
            }

            foreach (TerritorySaveEntry entry in saveData.entries)
            {
                LandPlot plot = GetPlotById(entry.id);
                if (plot == null)
                {
                    continue;
                }

                plot.Initialize(plot.PlotId, plot.PlotName, entry.owner, plot.MaxHealth);
            }

            if (enableDebugLogs)
            {
                Debug.Log($"[LandDefenseManager] Loaded {saveData.entries.Count} territory records.");
            }
        }

        private void RefreshDebugView()
        {
            registeredPlotsDebugView.Clear();
            registeredPlotsDebugView.AddRange(_plots.Values);
        }

        private void OnApplicationQuit()
        {
            SaveTerritoryData();
        }
    }
}
