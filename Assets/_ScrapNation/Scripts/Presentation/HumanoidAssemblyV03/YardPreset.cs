using ScrapNation.Core;
using UnityEngine;

namespace ScrapNation.Presentation
{
    public sealed class YardPreset : ScriptableObject
    {
        [Min(0)] public int supply = 12;
        [Min(1)] public int slots = 2, capacity = 1;
        public int pileX = -720, depotX = 648, speed = 12;

        public HaulRules Copy() => new HaulRules(supply, slots, capacity, 2, pileX, depotX, speed);
    }
}
