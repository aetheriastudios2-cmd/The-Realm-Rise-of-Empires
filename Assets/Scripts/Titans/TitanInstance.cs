using System;
using System.Collections.Generic;
using UnityEngine;

namespace Titanforge.Titans
{
    /// <summary>
    /// A single Titan owned by the player. Plain serializable data (not a
    /// MonoBehaviour/ScriptableObject) so it can live inside the collection
    /// save file and be passed around freely. References its TitanData
    /// template by id rather than by direct asset reference, since
    /// JsonUtility cannot serialize ScriptableObject asset links.
    /// </summary>
    [Serializable]
    public class TitanInstance
    {
        public string instanceId;
        public string titanId;
        public int level = 1;
        public int experience = 0;

        [Tooltip("Equipment ids currently equipped, one per slot at most.")]
        public List<string> equippedEquipmentIds = new List<string>();

        public TitanInstance()
        {
        }

        public TitanInstance(string titanId)
        {
            this.instanceId = Guid.NewGuid().ToString();
            this.titanId = titanId;
            this.level = 1;
            this.experience = 0;
            this.equippedEquipmentIds = new List<string>();
        }
    }
}
