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
