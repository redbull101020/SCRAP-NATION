using System;
using ScrapNation.Core;

namespace ScrapNation.Simulation
{
    public sealed class HaulSession
    {
        public readonly HaulRules Rules;
        private readonly Collector[] _collectors;
        public int Tick { get; private set; }
        public int Pile { get; private set; }
        public int Stock { get; private set; }
        public int Reservations { get; private set; }
        public int HeroX { get; private set; }
        public bool Complete => Stock == Rules.Supply;
        public Collector Read(int index) => _collectors[index];

        public HaulSession(HaulRules rules)
        {
            Rules = rules;
            Pile = rules.Supply;
            _collectors = new Collector[rules.Workers];
            for (int i = 0; i < rules.Workers; i++)
                _collectors[i] = new Collector { Id = i + 1, X = rules.PileX + Lane(i) + 240 + (i % 2) * 180 };
        }

        // Parallel lanes have matching approach and arrival offsets.
        private static int Lane(int i) => i % 2 * 196;
        public void Step(int heroDirection = 0)
        {
            Tick++;
            HeroX = Math.Max(-1800, Math.Min(1800, HeroX + Math.Sign(heroDirection) * 24));
            // Increasing stable IDs arbitrate simultaneous claims on the final unit.
            for (int i = 0; i < _collectors.Length; i++)
            {
                ref var npc = ref _collectors[i];
                npc.Age++;
                switch (npc.Task)
                {
                    case HaulTask.Waiting:
                        if (Pile == 0) npc.Wait = WaitReason.PileEmpty;
                        else if (Reservations >= Rules.Slots) npc.Wait = WaitReason.SlotBusy;
                        else
                        {
                            Reservations++;
                            npc.Reserved = true;
                            Begin(ref npc, HaulTask.Approach);
                        }
                        break;
                    case HaulTask.Approach:
                        if (Move(ref npc, Rules.PileX + Lane(i)))
                        {
                            npc.Left = false;
                            Begin(ref npc, HaulTask.PickUp);
                        }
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
                        if (Move(ref npc, Rules.DepotX + Lane(i)))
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
            ref var npc = ref _collectors[index];
            if (npc.Task != HaulTask.PickUp || !npc.Reserved || npc.Age < HaulRules.GraspTick) return false;
            int amount = Math.Min(Pile, Rules.Capacity - npc.Cargo);
            if (amount <= 0) return false;
            Pile -= amount;
            npc.Cargo += amount;
            Release(ref npc);
            Begin(ref npc, HaulTask.Lift);
            return true;
        }

        public bool TryDeposit(int index)
        {
            ref var npc = ref _collectors[index];
            if (npc.Task != HaulTask.Deposit || npc.Age < HaulRules.DepositTicks || npc.Cargo == 0) return false;
            Stock += npc.Cargo;
            npc.Delivered += npc.Cargo;
            npc.Cargo = 0;
            Begin(ref npc, HaulTask.Waiting);
            if (Pile == 0) npc.Wait = WaitReason.PileEmpty;
            return true;
        }

        public void Cancel(int index)
        {
            ref var npc = ref _collectors[index];
            Release(ref npc);
            if (npc.Task == HaulTask.Carry || npc.Task == HaulTask.Deposit) return;
            Begin(ref npc, npc.Cargo > 0 ? HaulTask.Carry : HaulTask.Waiting);
            if (npc.Cargo == 0 && Pile == 0) npc.Wait = WaitReason.PileEmpty;
        }
    }
}
