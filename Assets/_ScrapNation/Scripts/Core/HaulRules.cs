using System;

namespace ScrapNation.Core
{
    public enum HaulTask { Waiting, Approach, PickUp, Lift, Carry, Deposit }
    public enum WaitReason { None, SlotBusy, PileEmpty }

    public struct Collector
    {
        public int Id, X, Travel, Age, Cargo, Delivered;
        public bool Reserved, Left;
        public HaulTask Task;
        public WaitReason Wait;
    }

    public readonly struct HaulRules
    {
        public const int Hz = 20, UnitsPerMetre = 360;
        public const int PickupTicks = 50, GraspTick = 22, DepositTicks = 12;
        public readonly int Supply, Slots, Capacity, Workers, PileX, DepotX, Speed;

        // Both ends of a route share an offset. Stagger the first approach so loaded silhouettes stay distinct.
        public static int Lane(int index) => index % 2 * 196;
        public int StartX(int index) => PileX + Lane(index) + 240 + index % 2 * 504;

        public HaulRules(int supply, int slots, int capacity, int workers, int pileX, int depotX, int speed)
        {
            if (supply < 0 || slots < 1 || capacity < 1 || workers < 1 || speed < 1 || depotX <= pileX)
                throw new ArgumentOutOfRangeException(nameof(supply), "Invalid haul scenario");
            Supply = supply;
            Slots = slots;
            Capacity = capacity;
            Workers = workers;
            PileX = pileX;
            DepotX = depotX;
            Speed = speed;
        }
    }
}
