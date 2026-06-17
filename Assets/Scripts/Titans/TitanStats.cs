using System;

namespace Titanforge.Titans
{
    /// <summary>
    /// Fully-resolved combat stats for a Titan at a given level with
    /// equipment bonuses applied. Computed on demand by
    /// TitanCollectionManager.GetEffectiveStats / TitanUnit.Initialize -
    /// never stored directly, so changing level or gear is always
    /// reflected immediately.
    /// </summary>
    [Serializable]
    public struct TitanStats
    {
        public int maxHealth;
        public int attack;
        public int defense;
        public float critChance;
        public float critDamageMultiplier;
        public float attackCooldownSeconds;
        public float attackRange;
        public float moveSpeed;
    }
}
