using System;
using ScrapNation.Core;

namespace ScrapNation.Simulation
{
    public sealed partial class HaulSession
    {
        public readonly HaulRules Rules;
        private readonly Collector[] _collectors;
        public int Tick { get; private set; }
        public int Pile { get; private set; }
        public int Stock { get; private set; }
        public int Reservations { get; private set; }
        public int HeroX { get; private set; }
        public bool Complete => !Rules.Living.HasValue && Stock == Rules.Supply;
        public Collector Read(int index) => _collectors[index];

        public HaulSession(HaulRules rules)
        {
            Rules = rules;
            Pile = rules.Supply;
            Stock = rules.Living?.startingStock ?? 0;
            _collectors = new Collector[rules.Living?.populationLimit ?? rules.Workers];
            for (int i = 0; i < rules.Workers; i++)
                Spawn();
        }

        public void Step(int heroDirection = 0)
        {
            Tick++;
            HeroX = Math.Max(-1800, Math.Min(1800, HeroX + Math.Sign(heroDirection) * 24));
            if (Rules.Living.HasValue) AdmitResident();
            // Increasing stable IDs arbitrate simultaneous claims on the final unit.
            for (int i = 0; i < Population; i++)
            {
                ref var npc = ref _collectors[i];
                npc.Age++;
                switch (npc.Task)
                {
                    case HaulTask.Waiting:
                        if (Rules.Living.HasValue && !ChooseWork(i)) break;
                        if (Pile == 0) npc.Wait = WaitReason.PileEmpty;
                        else if (!CanReserve(i)) npc.Wait = WaitReason.SlotBusy;
                        else
                        {
                            Reservations++;
                            npc.Reserved = true;
                            Begin(ref npc, HaulTask.Approach);
                        }
                        break;
                    case HaulTask.Approach:
                        if (Move(ref npc, Rules.PileX + HaulRules.Lane(i)))
                        {
                            npc.Left = false;
                            Begin(ref npc, Rules.Living.HasValue ? HaulTask.Search : HaulTask.PickUp);
                        }
                        break;
                    case HaulTask.Search:
                        int duration = npc.Trade == Trade.Picker ? Rules.Living.Value.pickerSearchTicks : Rules.Living.Value.cartSearchTicks;
                        if (npc.Age >= duration) Begin(ref npc, HaulTask.PickUp);
                        break;
                    case HaulTask.PickUp:
                        if (npc.Age >= HaulRules.GraspTick)
                        {
                            if (!TryCollect(i)) Cancel(i);
                        }
                        break;
                    case HaulTask.Lift:
                        if (npc.Age >= HaulRules.PickupTicks - HaulRules.GraspTick)
                            Begin(ref npc, HaulTask.Carry);
                        break;
                    case HaulTask.Carry:
                        if (Move(ref npc, Destination(i)))
                        {
                            // Preserve exact path distance for the final animated stance.
                            int distance = npc.Travel;
                            Begin(ref npc, HaulTask.Deposit);
                            npc.Travel = distance;
                        }
                        break;
                    case HaulTask.Deposit:
                        TryDeposit(i);
                        break;
                }
            }
        }

        private static void Begin(ref Collector npc, HaulTask task)
        {
            npc.Task = task;
            npc.Age = npc.Travel = 0;
            npc.Wait = WaitReason.None;
        }

        private bool Move(ref Collector npc, int target)
        {
            int dx = target - npc.X;
            int step = Math.Min(Math.Abs(dx), Rules.Speed);
            if (dx != 0) npc.Left = dx < 0;
            npc.X += Math.Sign(dx) * step;
            npc.Travel += step;
            return npc.X == target;
        }

        private void Release(ref Collector npc)
        {
            if (!npc.Reserved) return;
            Reservations--;
            npc.Reserved = false;
        }

        public bool TryCollect(int index)
        {
            if (index < 0 || index >= Population) return false;
            ref var npc = ref _collectors[index];
            if (npc.Task != HaulTask.PickUp || !npc.Reserved || npc.Age < HaulRules.GraspTick) return false;
            bool fitting = npc.Trade == Trade.Picker;
            int room = fitting ? Math.Min(1, 3 - npc.Plates) : Capacity(index) - npc.Cargo;
            int amount = Math.Min(Pile, room);
            if (amount <= 0) return false;
            Pile -= amount;
            if (fitting) npc.Plates += amount;
            else npc.Cargo += amount;
            Record(YardEventKind.item_collected, npc, amount);
            Release(ref npc);
            Begin(ref npc, HaulTask.Lift);
            return true;
        }

        public bool TryDeposit(int index)
        {
            if (index < 0 || index >= Population) return false;
            ref var npc = ref _collectors[index];
            if (npc.Task != HaulTask.Deposit || npc.Age < HaulRules.DepositTicks) return false;
            if (npc.Trade == Trade.Picker)
            {
                if (!MetalActive || npc.Plates == 0) return false;
                Begin(ref npc, HaulTask.Waiting);
                TryUpgrade(index);
                return true;
            }
            if (npc.Cargo == 0) return false;
            Stock += npc.Cargo;
            npc.Delivered += npc.Cargo;
            Record(YardEventKind.deposit, npc, npc.Cargo);
            npc.Cargo = 0;
            Begin(ref npc, HaulTask.Waiting);
            if (Pile == 0) npc.Wait = WaitReason.PileEmpty;
            TryUpgrade(index);
            return true;
        }

        public void Cancel(int index)
        {
            ref var npc = ref _collectors[index];
            Release(ref npc);
            if (npc.Task == HaulTask.Carry || npc.Task == HaulTask.Deposit) return;
            Begin(ref npc, npc.Cargo > 0 || npc.Trade == Trade.Picker && npc.Task == HaulTask.Lift ? HaulTask.Carry : HaulTask.Waiting);
            if (npc.Cargo == 0 && Pile == 0) npc.Wait = WaitReason.PileEmpty;
        }
    }
}
