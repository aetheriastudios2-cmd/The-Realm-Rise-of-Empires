using System.Collections.Generic;
using UnityEngine;

namespace Titanforge.Armies
{
    /// <summary>Battlefield arrangement patterns available for a roster of regiments.</summary>
    public enum FormationType
    {
        Line,
        Wedge,
        Box,
        Skirmish
    }

    /// <summary>
    /// Computes world-space slot positions for a roster of ArmyUnits relative
    /// to an anchor point and forward direction, and moves units into place
    /// before a battle starts. Stateless math, kept on a MonoBehaviour so it
    /// can be dragged into a scene and configured per-encounter.
    /// </summary>
    public class FormationManager : MonoBehaviour
    {
        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = true;

        [Header("Formation Spacing")]
        [Min(0.1f)] [SerializeField] private float unitSpacing = 2.5f;
        [Min(0.1f)] [SerializeField] private float rowSpacing = 2.5f;
        [Tooltip("How many units sit in a single row before wrapping to the next row (Line and Box formations).")]
        [Min(1)] [SerializeField] private int unitsPerRow = 6;

        /// <summary>Computes slot positions for every roster entry, then snaps each ArmyUnit's transform into place.</summary>
        public void ApplyFormation(IReadOnlyList<ArmyUnit> roster, FormationType formation, Vector3 anchor, Vector3 forward)
        {
            if (roster == null || roster.Count == 0)
            {
                return;
            }

            List<Vector3> slots = GetFormationSlots(roster.Count, formation, anchor, forward);

            for (int i = 0; i < roster.Count; i++)
            {
                ArmyUnit unit = roster[i];
                if (unit == null)
                {
                    continue;
                }

                unit.transform.position = slots[i];
                unit.transform.rotation = Quaternion.LookRotation(forward.sqrMagnitude > 0f ? forward.normalized : Vector3.forward);
            }

            if (enableDebugLogs)
            {
                Debug.Log($"[FormationManager] Applied {formation} formation to {roster.Count} regiment(s) at {anchor}.");
            }
        }

        /// <summary>Returns one world-space slot position per unit, in the same order as the roster, without moving anything.</summary>
        public List<Vector3> GetFormationSlots(int unitCount, FormationType formation, Vector3 anchor, Vector3 forward)
        {
            var slots = new List<Vector3>(unitCount);

            Vector3 forwardDir = forward.sqrMagnitude > 0f ? forward.normalized : Vector3.forward;
            Vector3 rightDir = Vector3.Cross(Vector3.up, forwardDir).normalized;
            if (rightDir.sqrMagnitude < 0.001f)
            {
                rightDir = Vector3.right;
            }

            switch (formation)
            {
                case FormationType.Line:
                    BuildLineSlots(slots, unitCount, anchor, forwardDir, rightDir);
                    break;
                case FormationType.Wedge:
                    BuildWedgeSlots(slots, unitCount, anchor, forwardDir, rightDir);
                    break;
                case FormationType.Box:
                    BuildBoxSlots(slots, unitCount, anchor, forwardDir, rightDir);
                    break;
                case FormationType.Skirmish:
                    BuildSkirmishSlots(slots, unitCount, anchor, rightDir, forwardDir);
                    break;
                default:
                    Debug.LogWarning($"[FormationManager] Unhandled formation type {formation}. Defaulting to Line.");
                    BuildLineSlots(slots, unitCount, anchor, forwardDir, rightDir);
                    break;
            }

            return slots;
        }

        private void BuildLineSlots(List<Vector3> slots, int unitCount, Vector3 anchor, Vector3 forwardDir, Vector3 rightDir)
        {
            for (int i = 0; i < unitCount; i++)
            {
                int row = i / unitsPerRow;
                int column = i % unitsPerRow;
                int countInRow = Mathf.Min(unitsPerRow, unitCount - row * unitsPerRow);

                float rowOffset = (countInRow - 1) * 0.5f;
                Vector3 offset = rightDir * ((column - rowOffset) * unitSpacing) + forwardDir * (row * rowSpacing);
                slots.Add(anchor + offset);
            }
        }

        private void BuildWedgeSlots(List<Vector3> slots, int unitCount, Vector3 anchor, Vector3 forwardDir, Vector3 rightDir)
        {
            int placed = 0;
            int row = 0;

            while (placed < unitCount)
            {
                int countInRow = Mathf.Min(row + 1, unitCount - placed);
                float rowOffset = (countInRow - 1) * 0.5f;

                for (int column = 0; column < countInRow; column++)
                {
                    Vector3 offset = rightDir * ((column - rowOffset) * unitSpacing) + forwardDir * (-row * rowSpacing);
                    slots.Add(anchor + offset);
                }

                placed += countInRow;
                row++;
            }
        }

        private void BuildBoxSlots(List<Vector3> slots, int unitCount, Vector3 anchor, Vector3 forwardDir, Vector3 rightDir)
        {
            int side = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(unitCount)));

            for (int i = 0; i < unitCount; i++)
            {
                int row = i / side;
                int column = i % side;
                float rowOffset = (side - 1) * 0.5f;
                float columnOffset = (side - 1) * 0.5f;

                Vector3 offset = rightDir * ((column - columnOffset) * unitSpacing) + forwardDir * ((row - rowOffset) * rowSpacing);
                slots.Add(anchor + offset);
            }
        }

        private void BuildSkirmishSlots(List<Vector3> slots, int unitCount, Vector3 anchor, Vector3 rightDir, Vector3 forwardDir)
        {
            for (int i = 0; i < unitCount; i++)
            {
                Vector2 jitter = Random.insideUnitCircle * unitSpacing;
                Vector3 baseOffset = rightDir * (i * unitSpacing * 0.75f);
                Vector3 randomOffset = rightDir * jitter.x + forwardDir * jitter.y;
                slots.Add(anchor + baseOffset + randomOffset);
            }
        }
    }
}
