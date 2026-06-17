using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Titanforge.Core;
using Titanforge.Managers;
using Titanforge.Systems;

namespace Titanforge.UI
{
    /// <summary>
    /// World/HUD panel that displays details for whichever LandPlot is
    /// currently selected (via LandDefenseManager.SelectPlot). Designed
    /// to be a child of a Canvas; assign every field in the Inspector.
    /// </summary>
    public class TerritoryInfoPanel : MonoBehaviour
    {
        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = true;

        [Header("Panel Root")]
        [Tooltip("The root GameObject to show/hide. If null, this component's own GameObject is used.")]
        [SerializeField] private GameObject panelRoot;

        [Header("UI References")]
        [SerializeField] private TextMeshProUGUI plotNameText;
        [SerializeField] private TextMeshProUGUI ownerText;
        [SerializeField] private TextMeshProUGUI healthText;
        [SerializeField] private TextMeshProUGUI defenderCountText;
        [SerializeField] private Slider healthSlider;
        [SerializeField] private Button captureButton;
        [SerializeField] private Button closeButton;

        private LandPlot _boundPlot;

        private void Awake()
        {
            if (panelRoot == null)
            {
                panelRoot = gameObject;
            }

            if (captureButton != null)
            {
                captureButton.onClick.AddListener(HandleCaptureButtonClicked);
            }

            if (closeButton != null)
            {
                closeButton.onClick.AddListener(ClosePanel);
            }
        }

        private void OnEnable()
        {
            if (LandDefenseManager.Instance != null)
            {
                LandDefenseManager.Instance.OnPlotSelected += HandlePlotSelected;
            }
            else if (enableDebugLogs)
            {
                Debug.LogWarning("[TerritoryInfoPanel] LandDefenseManager.Instance is null on enable - panel will not receive selection events until it exists.");
            }
        }

        private void OnDisable()
        {
            if (LandDefenseManager.Instance != null)
            {
                LandDefenseManager.Instance.OnPlotSelected -= HandlePlotSelected;
            }

            UnbindPlot();
        }

        private void HandlePlotSelected(LandPlot plot)
        {
            UnbindPlot();

            if (plot == null)
            {
                ClosePanel();
                return;
            }

            _boundPlot = plot;
            _boundPlot.OnHealthChanged += HandleHealthChanged;
            _boundPlot.OnOwnerChanged += HandleOwnerChanged;

            ShowPanel();
            RefreshAllFields();
        }

        private void UnbindPlot()
        {
            if (_boundPlot == null)
            {
                return;
            }

            _boundPlot.OnHealthChanged -= HandleHealthChanged;
            _boundPlot.OnOwnerChanged -= HandleOwnerChanged;
            _boundPlot = null;
        }

        private void HandleHealthChanged(int current, int max)
        {
            RefreshHealthFields(current, max);
        }

        private void HandleOwnerChanged(LandPlot plot, TerritoryOwner previous, TerritoryOwner next)
        {
            RefreshAllFields();
        }

        private void RefreshAllFields()
        {
            if (_boundPlot == null)
            {
                return;
            }

            if (plotNameText != null)
            {
                plotNameText.text = _boundPlot.PlotName;
            }

            if (ownerText != null)
            {
                ownerText.text = $"Owner: {_boundPlot.Owner}";
            }

            if (defenderCountText != null)
            {
                int activeDefenders = 0;
                foreach (var defender in _boundPlot.Defenders)
                {
                    if (defender != null && !defender.IsDead)
                    {
                        activeDefenders++;
                    }
                }
                defenderCountText.text = $"Defenders: {activeDefenders}";
            }

            RefreshHealthFields(_boundPlot.CurrentHealth, _boundPlot.MaxHealth);

            if (captureButton != null)
            {
                captureButton.interactable = _boundPlot.Owner != TerritoryOwner.Player;
            }
        }

        private void RefreshHealthFields(int current, int max)
        {
            if (healthText != null)
            {
                healthText.text = $"{current} / {max}";
            }

            if (healthSlider != null)
            {
                healthSlider.maxValue = max;
                healthSlider.value = current;
            }
        }

        private void HandleCaptureButtonClicked()
        {
            if (_boundPlot == null)
            {
                Debug.LogWarning("[TerritoryInfoPanel] Capture button clicked but no plot is bound.");
                return;
            }

            if (LandDefenseManager.Instance == null)
            {
                Debug.LogError("[TerritoryInfoPanel] Cannot start capture - LandDefenseManager.Instance is null.");
                return;
            }

            bool started = LandDefenseManager.Instance.AttemptCapture(_boundPlot, TerritoryOwner.Player);

            if (enableDebugLogs)
            {
                Debug.Log(started
                    ? $"[TerritoryInfoPanel] Capture started on '{_boundPlot.PlotName}'."
                    : $"[TerritoryInfoPanel] Capture could not be started on '{_boundPlot.PlotName}'.");
            }
        }

        private void ShowPanel()
        {
            if (panelRoot != null)
            {
                panelRoot.SetActive(true);
            }
        }

        private void ClosePanel()
        {
            UnbindPlot();

            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
        }
    }
}
