namespace Titanforge.Core
{
    /// <summary>
    /// Common contract for anything that can take damage and die:
    /// Buildings, Titans, Army units, and Territory (LandPlot) defenses.
    /// Lets the combat system target any of them through one interface
    /// instead of duplicating combat logic per system.
    /// </summary>
    public interface IDamageable
    {
        int CurrentHealth { get; }
        int MaxHealth { get; }
        bool IsDead { get; }

        void TakeDamage(int amount);
    }
}
