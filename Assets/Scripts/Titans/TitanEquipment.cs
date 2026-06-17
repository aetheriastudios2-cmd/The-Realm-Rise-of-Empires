using UnityEngine;

namespace Titanforge.Titans
{
    /// <summary>Equipment slot a TitanEquipment item can occupy.</summary>
    public enum EquipmentSlot
    {
        Weapon,
        Armor,
        Accessory
    }

    /// <summary>
    /// Gear that can be equipped on a Titan to boost its stats. Authored as
    /// ScriptableObject assets so the same sword/armor/relic can be shared
    /// across multiple Titans in the collection.
    /// </summary>
    [CreateAssetMenu(fileName = "NewTitanEquipment", menuName = "Titanforge/Titan Equipment", order = 2)]
    public class TitanEquipment : ScriptableObject
    {
        [Header("Identity")]
        public string equipmentId = "equip_new";
        public string displayName = "New Equipment";
        public EquipmentSlot slot = EquipmentSlot.Weapon;
        public Sprite icon;

        [Header("Stat Bonuses")]
        [Tooltip("Flat bonus added to the Titan's max health while equipped.")]
        public int bonusHealth = 0;

        [Tooltip("Flat bonus added to the Titan's attack while equipped.")]
        public int bonusAttack = 0;

        [Tooltip("Flat bonus added to the Titan's defense (armor) while equipped.")]
        public int bonusDefense = 0;

        [Tooltip("Additional crit chance (0-1) while equipped.")]
        [Range(0f, 1f)] public float bonusCritChance = 0f;
    }
}
