using System;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using Titanforge.Core;
using Titanforge.Managers;

namespace Titanforge.UI
{
    /// <summary>
    /// HUD resource bar. Binds one TextMeshProUGUI label per ResourceType
    /// and keeps them in sync with ResourceManager via its change events.
    /// </summary>
    public class ResourceUIDisplay : MonoBehaviour
    {
        [Serializable]
        public struct ResourceLabelBinding
        {
            public ResourceType resourceType;
            public TextMeshProUGUI label;
        }

        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = false;

        [Header("Label Bindings")]
        [Tooltip("Map each ResourceType you want displayed to a TextMeshProUGUI label.")]
        [SerializeField] private List<ResourceLabelBinding> bindings = new List<ResourceLabelBinding>();

        private void OnEnable()
        {
            if (ResourceManager.Instance == null)
            {
                Debug.LogWarning("[ResourceUIDisplay] ResourceManager.Instance is null on enable - HUD will not update until it exists.");
                return;
            }

            ResourceManager.Instance.OnResourceChanged += HandleResourceChanged;
            ResourceManager.Instance.OnResourcesRefreshed += RefreshAll;
            RefreshAll();
        }

        private void OnDisable()
        {
            if (ResourceManager.Instance == null)
            {
                return;
            }

            ResourceManager.Instance.OnResourceChanged -= HandleResourceChanged;
            ResourceManager.Instance.OnResourcesRefreshed -= RefreshAll;
        }

        private void HandleResourceChanged(ResourceType type, int newAmount)
        {
            SetLabel(type, newAmount);
        }

        private void RefreshAll()
        {
            if (ResourceManager.Instance == null)
            {
                return;
            }

            foreach (ResourceLabelBinding binding in bindings)
            {
                SetLabel(binding.resourceType, ResourceManager.Instance.GetAmount(binding.resourceType));
            }
        }

        private void SetLabel(ResourceType type, int amount)
        {
            for (int i = 0; i < bindings.Count; i++)
            {
                if (bindings[i].resourceType != type)
                {
                    continue;
                }

                if (bindings[i].label == null)
                {
                    if (enableDebugLogs)
                    {
                        Debug.LogWarning($"[ResourceUIDisplay] No label assigned for {type}.");
                    }
                    continue;
                }

                bindings[i].label.text = FormatAmount(amount);
            }
        }

        private static string FormatAmount(int amount)
        {
            if (amount >= 1000000)
            {
                return (amount / 1000000f).ToString("0.#") + "M";
            }

            if (amount >= 1000)
            {
                return (amount / 1000f).ToString("0.#") + "K";
            }

            return amount.ToString();
        }
    }
}
