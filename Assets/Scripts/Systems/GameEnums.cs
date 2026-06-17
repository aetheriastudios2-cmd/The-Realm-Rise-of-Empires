// ============================================================
// GameEnums.cs
// Shared enum definitions used across every Titanforge system.
// Keeping these in one place avoids duplicate/conflicting
// definitions between Resources, Buildings, Titans, and Armies.
// ============================================================

namespace Titanforge.Core
{
    /// <summary>
    /// Every resource type tracked by the ResourceManager.
    /// </summary>
    public enum ResourceType
    {
        Food,
        Wood,
        Stone,
        Iron,
        Gold,
        Gems,
        Population
    }

    /// <summary>
    /// Building types available in the BuildingManager.
    /// </summary>
    public enum BuildingType
    {
        Farm,
        WoodCamp,
        StoneQuarry,
        IronMine,
        GoldMine,
        Barracks,
        TitanTemple,
        ResearchTower,
        Walls,
        Castle
    }

    /// <summary>
    /// Ownership state of a territory LandPlot.
    /// </summary>
    public enum TerritoryOwner
    {
        Neutral,
        Player,
        Enemy
    }

    /// <summary>
    /// Titan rarity tiers, lowest to highest.
    /// </summary>
    public enum TitanRarity
    {
        Common,
        Rare,
        Epic,
        Legendary,
        Mythic
    }

    /// <summary>
    /// Combat role/class of a Titan or commander.
    /// </summary>
    public enum TitanClass
    {
        Warrior,
        Tank,
        Mage,
        Assassin,
        Support,
        Ranged
    }

    /// <summary>
    /// Elemental affinity of a Titan. Drives elemental advantage
    /// calculations in the combat system.
    /// </summary>
    public enum TitanElement
    {
        Fire,
        Water,
        Earth,
        Lightning,
        Nature,
        Ice,
        Dark,
        Light
    }

    /// <summary>
    /// Recruitable army troop types.
    /// </summary>
    public enum TroopType
    {
        Swordsmen,
        Spearmen,
        Archers,
        Cavalry,
        HeavyInfantry,
        EliteGuard,
        TitanHunters
    }

    /// <summary>
    /// Side affiliation used by the battle/battlefield systems
    /// to distinguish friend from foe regardless of unit type.
    /// </summary>
    public enum Faction
    {
        Player,
        Enemy
    }
}
