using System;
using System.Collections.Generic;
using ScrapNation.Core;

namespace ScrapNation.Simulation
{
    public sealed partial class HaulSession
    {
        private readonly List<YardEvent> _events = new List<YardEvent>();
        private int _lastArrival;
        public IReadOnlyList<YardEvent> Events => _events;
        public int Population { get; private set; }
        public bool PawnActive { get; private set; }
        public bool MetalActive { get; private set; }
        public Site Priority { get; private set; }
        public int BuildingSpend { get; private set; }
        public int GearSpend { get; private set; }

        public int MaterialTotal
        {
            get
            {
                int total = Pile + Stock + BuildingSpend + GearSpend;
                for (int i = 0; i < Population; i++) total += _collectors[i].Cargo + _collectors[i].Plates;
                return total;
            }
        }

        private void Spawn()
        {
            int index = Population++;
            _collectors[index] = new Collector { Id = index + 1, X = Rules.StartX(index) };
            _lastArrival = Tick;
            Record(YardEventKind.spawn_npc, _collectors[index], 1);
        }

        private void Record(YardEventKind kind, Collector npc, int amount = 0, Site? site = null)
        {
            if (Rules.Living.HasValue) _events.Add(new YardEvent(Tick, npc.Id, kind, amount, npc.Trade, site ?? Workplace(npc.Trade)));
        }

        public int SiteX(Site site) => site == Site.Pawnshop ? Rules.DepotX : Rules.Living.Value.metalX;
        public int Price(Site site) => site == Site.Pawnshop ? Rules.Living.Value.pawnPrice : Rules.Living.Value.metalPrice;
        public bool Active(Site site) => site == Site.Pawnshop ? PawnActive : MetalActive;
        public BuildStatus CheckBuild(Site site)
        {
            if (!Rules.Living.HasValue || (site != Site.Pawnshop && site != Site.Metalworks)) return BuildStatus.Invalid;
            if (Active(site)) return BuildStatus.Active;
            if (Stock < Price(site)) return BuildStatus.InsufficientStock;
            if (Math.Abs(HeroX - SiteX(site)) > Rules.Living.Value.interactionReach) return BuildStatus.OutOfReach;
            return BuildStatus.Available;
        }

        public bool Build(Site site)
        {
            if (CheckBuild(site) != BuildStatus.Available) return false;
            int price = Price(site);
            Stock -= price;
            BuildingSpend += price;
            if (site == Site.Pawnshop) PawnActive = true;
            else MetalActive = true;
            Record(YardEventKind.build, default, price, site);
            return true;
        }

        public void SetPriority(Site site)
        {
            if (!Rules.Living.HasValue || site == Priority || (site != Site.Pawnshop && site != Site.Metalworks)) return;
            Priority = site;
            Record(YardEventKind.priority_change, default, 0, site);
        }

        private static Site Workplace(Trade trade) =>
            trade == Trade.Picker || trade == Trade.Ironworker ? Site.Metalworks : Site.Pawnshop;
        public int Destination(int i) => (Rules.Living.HasValue ? SiteX(Workplace(_collectors[i].Trade)) : Rules.DepotX) + HaulRules.Lane(i);
        public int Capacity(int i) => _collectors[i].Trade == Trade.Ironworker ? 1 : Rules.Capacity;

        private bool CanReserve(int i)
        {
            if (Reservations >= Rules.Slots) return false;
            if (!Rules.Living.HasValue || !PawnActive || !MetalActive || Rules.Slots < 2) return true;
            var site = Workplace(_collectors[i].Trade);
            int sameLine = 0;
            bool hasOtherLine = false;
            for (int j = 0; j < Population; j++)
            {
                var other = _collectors[j];
                if (other.Trade == Trade.Drifter) continue;
                if (Workplace(other.Trade) != site) hasOtherLine = true;
                else if (other.Reserved) sameLine++;
            }
            // Each staffed line can work. The favored line gets any additional pile slots.
            return !hasOtherLine || sameLine < (Priority == site ? Rules.Slots - 1 : 1);
        }

        private bool Opening(Site site)
        {
            if (!Active(site) || Pile == 0) return false;
            var trainee = site == Site.Pawnshop ? Trade.Carter : Trade.Picker;
            int taken = 0;
            for (int i = 0; i < Population; i++)
                if (_collectors[i].Trade == trainee) taken++;
            return taken < Rules.Living.Value.trainingPlaces;
        }

        private void AdmitResident()
        {
            if (Population >= _collectors.Length || Tick - _lastArrival < Rules.Living.Value.arrivalTicks) return;
            for (int i = 0; i < Population; i++)
                if (_collectors[i].Trade == Trade.Drifter) return;
            if (Opening(Site.Pawnshop) || Opening(Site.Metalworks)) Spawn();
        }

        private bool ChooseWork(int i)
        {
            ref var npc = ref _collectors[i];
            if (npc.Trade == Trade.Drifter)
            {
                Site site = Priority;
                if (!Opening(site)) site = site == Site.Pawnshop ? Site.Metalworks : Site.Pawnshop;
                if (!Opening(site))
                {
                    npc.Wait = Pile == 0 ? WaitReason.PileEmpty : WaitReason.NoOpening;
                    return false;
                }
                npc.Trade = site == Site.Pawnshop ? Trade.Carter : Trade.Picker;
                Record(YardEventKind.job, npc, 0, site);
            }
            TryUpgrade(i);
            if (npc.Trade == Trade.Picker && npc.Plates == 3)
            {
                npc.Wait = WaitReason.NeedStock;
                return false;
            }
            return true;
        }

        public bool TryUpgrade(int i)
        {
            if (!Rules.Living.HasValue || i < 0 || i >= Population) return false;
            ref var npc = ref _collectors[i];
            if (npc.Task != HaulTask.Waiting || npc.X != Destination(i)) return false;
            var config = Rules.Living.Value;
            bool cart = npc.Trade == Trade.Carter && PawnActive && npc.Delivered >= config.harpoonProgress;
            bool iron = npc.Trade == Trade.Picker && MetalActive && npc.Plates == 3;
            if (!cart && !iron) return false;
            int recovered = iron ? npc.Plates : 0;
            if (Stock + recovered < config.kitPrice) return false;
            Stock += recovered - config.kitPrice;
            GearSpend += config.kitPrice;
            npc.Plates -= recovered;
            npc.Trade = cart ? Trade.Harpooner : Trade.Ironworker;
            Record(YardEventKind.upgrade, npc, config.kitPrice, Workplace(npc.Trade));
            return true;
        }
    }
}
