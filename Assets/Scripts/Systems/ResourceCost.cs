using System;

namespace Titanforge.Core
{
    /// <summary>
    /// A single resource amount pairing (e.g. "200 Wood"). Used by
    /// Buildings, Titans, and Armies to describe costs in a way that
    /// is editable directly in the Unity Inspector.
    /// </summary>
    [Serializable]
    public struct ResourceCost
    {
        public ResourceType resourceType;
        public int amount;

        public ResourceCost(ResourceType resourceType, int amount)
        {
            this.resourceType = resourceType;
            this.amount = amount;
        }
    }
}
