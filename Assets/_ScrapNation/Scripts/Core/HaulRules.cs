using System;

namespace ScrapNation.Core
{
    public enum HaulTask { Waiting, Approach, PickUp, Lift, Carry, Deposit, Search }
    public enum WaitReason { None, SlotBusy, PileEmpty, NoOpening, NeedStock }

    public struct Collector
    {
        public int Id, X, Travel, Age, Cargo, Delivered;
        public string Name => Id switch { 1 => "Марта", 2 => "Рыжий", 3 => "Клёпа", 4 => "Седой", _ => $"#{Id}" };
        public Trade Trade;
        public int Plates; // Fixed fitting order: shoulder, forearm, chest.
        public bool Reserved, Left;
        public HaulTask Task;
        public WaitReason Wait;
    }

    public readonly struct HaulRules
    {
        public const int Hz = 20, UnitsPerMetre = 360;
        public const int PickupTicks = 50, GraspTick = 22, DepositTicks = 12;
        public readonly int Supply, Slots, Capacity, Workers, PileX, DepotX, Speed;

        public readonly LivingRules? Living;

        // Both ends of a route share an offset. Stagger the first approach so loaded silhouettes stay distinct.
        public static int Lane(int index) => index % 2 * 196;
        public int StartX(int index) => PileX + Lane(index) + 240 + index % 2 * 504;

        public HaulRules(int supply, int slots, int capacity, int workers, int pileX, int depotX, int speed, LivingRules? living = null)
        {
            if (supply < 0 || slots < 1 || capacity < 1 || workers < 1 || speed < 1 || depotX <= pileX)
                throw new ArgumentOutOfRangeException(nameof(supply), "Invalid haul scenario");
            living?.Validate(workers);
            Living = living;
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
