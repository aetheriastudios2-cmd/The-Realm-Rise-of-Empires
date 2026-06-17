using UnityEngine;
using Titanforge.Core;

namespace Titanforge.Combat
{
    /// <summary>
    /// Anything that can be targeted, approached and fought by the combat
    /// system (TitanUnit, ArmyUnit). Extends IDamageable with the faction
    /// and transform info that target-detection and movement need.
    /// </summary>
    public interface ICombatTarget : IDamageable
    {
        Faction TargetFaction { get; }
        Transform TargetTransform { get; }
    }
}
