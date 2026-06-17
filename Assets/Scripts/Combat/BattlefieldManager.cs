using System.Collections.Generic;
using UnityEngine;
using Titanforge.Core;

namespace Titanforge.Combat
{
    /// <summary>
    /// Registry of every active combat target on the current battlefield
    /// (Titans, and later Army units). TitanCombatController queries this
    /// to find the nearest enemy in range instead of every unit doing its
    /// own expensive FindObjectsOfType scan.
    /// </summary>
    public class BattlefieldManager : MonoBehaviour
    {
        public static BattlefieldManager Instance { get; private set; }

        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = false;

        [Header("Inspector-Friendly Live State")]
        [SerializeField] private List<MonoBehaviour> registeredTargetsDebugView = new List<MonoBehaviour>();

        private readonly List<ICombatTarget> _targets = new List<ICombatTarget>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[BattlefieldManager] Duplicate BattlefieldManager detected. Destroying the new one.");
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        /// <summary>Registers a combat target so it can be found by enemy units. Safe to call multiple times.</summary>
        public void Register(ICombatTarget target)
        {
            if (target == null || _targets.Contains(target))
            {
                return;
            }

            _targets.Add(target);
            RefreshDebugView();

            if (enableDebugLogs)
            {
                Debug.Log($"[BattlefieldManager] Registered {target.TargetFaction} target.");
            }
        }

        /// <summary>Removes a target (on death/despawn).</summary>
        public void Unregister(ICombatTarget target)
        {
            if (target == null)
            {
                return;
            }

            _targets.Remove(target);
            RefreshDebugView();
        }

        /// <summary>
        /// Finds the closest living target belonging to a faction other than
        /// <paramref name="myFaction"/>, within <paramref name="maxRange"/> of
        /// <paramref name="position"/>. Returns null if none are found.
        /// </summary>
        public ICombatTarget FindNearestEnemy(Faction myFaction, Vector3 position, float maxRange)
        {
            ICombatTarget nearest = null;
            float nearestSqrDistance = maxRange * maxRange;

            foreach (ICombatTarget target in _targets)
            {
                if (target == null || target.IsDead || target.TargetFaction == myFaction || target.TargetTransform == null)
                {
                    continue;
                }

                float sqrDistance = (target.TargetTransform.position - position).sqrMagnitude;
                if (sqrDistance <= nearestSqrDistance)
                {
                    nearestSqrDistance = sqrDistance;
                    nearest = target;
                }
            }

            return nearest;
        }

        private void RefreshDebugView()
        {
            registeredTargetsDebugView.Clear();
            foreach (ICombatTarget target in _targets)
            {
                if (target is MonoBehaviour mb)
                {
                    registeredTargetsDebugView.Add(mb);
                }
            }
        }
    }
}
