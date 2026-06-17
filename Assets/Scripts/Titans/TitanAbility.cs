using System;
using UnityEngine;

namespace Titanforge.Titans
{
    /// <summary>
    /// What an ability does when it triggers. Kept as a simple enum so
    /// the combat system can branch on it without needing per-ability
    /// subclasses.
    /// </summary>
    public enum AbilityEffectType
    {
        Damage,
        Heal,
        BuffAttack,
        BuffDefense,
        Stun
    }

    /// <summary>
    /// Designer-authored ability definition for a Titan. Plain serializable
    /// data (not a ScriptableObject) since abilities are always embedded
    /// inside a TitanData asset rather than shared/reused across Titans.
    /// </summary>
    [Serializable]
    public class TitanAbility
    {
        public string abilityName = "New Ability";
        [TextArea] public string description = "";
        public AbilityEffectType effectType = AbilityEffectType.Damage;

        [Tooltip("Multiplier applied to the Titan's Attack stat when this ability resolves. Ignored for Stun.")]
        public float powerMultiplier = 1.5f;

        [Tooltip("Seconds before this ability can be used again.")]
        public float cooldownSeconds = 8f;

        [Tooltip("Chance (0-1) for Stun/secondary effects to apply, e.g. a 50% stun chance.")]
        [Range(0f, 1f)] public float secondaryEffectChance = 0f;

        [Tooltip("Duration in seconds for Stun/Buff effects.")]
        public float effectDurationSeconds = 0f;
    }
}
