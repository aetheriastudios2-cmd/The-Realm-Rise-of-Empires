using UnityEngine;
using Titanforge.Core;
using Titanforge.Titans;

namespace Titanforge.Combat
{
    /// <summary>
    /// Pure damage-calculation helper for Titan combat: elemental advantage,
    /// critical hits, and armor mitigation. Stateless by design so any
    /// caller (TitanCombatController, ability effects, AI) gets identical
    /// math.
    /// </summary>
    public static class TitanBattleCombat
    {
        /// <summary>
        /// Cyclic elemental advantage chain. Each element deals bonus damage to
        /// the element that follows it, and takes bonus damage from the one
        /// before it (Fire > Nature > Earth > Lightning > Water > Ice > Dark > Light > Fire).
        /// </summary>
        private static readonly TitanElement[] ElementalChain =
        {
            TitanElement.Fire,
            TitanElement.Nature,
            TitanElement.Earth,
            TitanElement.Lightning,
            TitanElement.Water,
            TitanElement.Ice,
            TitanElement.Dark,
            TitanElement.Light,
        };

        private const float AdvantageMultiplier = 1.25f;
        private const float DisadvantageMultiplier = 0.8f;

        /// <summary>Damage multiplier for <paramref name="attacker"/>'s element hitting <paramref name="defender"/>'s element.</summary>
        public static float GetElementalMultiplier(TitanElement attacker, TitanElement defender)
        {
            int attackerIndex = System.Array.IndexOf(ElementalChain, attacker);
            int defenderIndex = System.Array.IndexOf(ElementalChain, defender);

            if (attackerIndex < 0 || defenderIndex < 0)
            {
                return 1f;
            }

            int chainLength = ElementalChain.Length;
            int forward = (defenderIndex - attackerIndex + chainLength) % chainLength;

            if (forward == 1)
            {
                return AdvantageMultiplier;
            }

            if (forward == chainLength - 1)
            {
                return DisadvantageMultiplier;
            }

            return 1f;
        }

        /// <summary>
        /// Computes the final damage of a basic attack from <paramref name="attacker"/>
        /// against a Titan with element <paramref name="defenderElement"/>, including
        /// elemental advantage and a critical-hit roll. Armor/defense mitigation is
        /// applied separately by the target's own TakeDamage.
        /// </summary>
        public static int CalculateBasicAttackDamage(TitanUnit attacker, TitanElement defenderElement, out bool wasCritical)
        {
            wasCritical = false;

            if (attacker == null)
            {
                Debug.LogWarning("[TitanBattleCombat] CalculateBasicAttackDamage called with a null attacker.");
                return 0;
            }

            float damage = attacker.Stats.attack;
            damage *= GetElementalMultiplier(attacker.Element, defenderElement);

            if (attacker.RollCriticalHit())
            {
                wasCritical = true;
                damage *= attacker.Stats.critDamageMultiplier;
            }

            return Mathf.Max(1, Mathf.RoundToInt(damage));
        }

        /// <summary>
        /// Computes the damage of an ability cast by <paramref name="attacker"/>,
        /// using the ability's power multiplier instead of a flat 1.0x attack.
        /// Abilities can still crit.
        /// </summary>
        public static int CalculateAbilityDamage(TitanUnit attacker, TitanElement defenderElement, TitanAbility ability, out bool wasCritical)
        {
            wasCritical = false;

            if (attacker == null || ability == null)
            {
                Debug.LogWarning("[TitanBattleCombat] CalculateAbilityDamage called with a null attacker or ability.");
                return 0;
            }

            float damage = attacker.Stats.attack * ability.powerMultiplier;
            damage *= GetElementalMultiplier(attacker.Element, defenderElement);

            if (attacker.RollCriticalHit())
            {
                wasCritical = true;
                damage *= attacker.Stats.critDamageMultiplier;
            }

            return Mathf.Max(1, Mathf.RoundToInt(damage));
        }
    }
}
