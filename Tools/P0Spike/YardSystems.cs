using ScrapNation.Core;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace ScrapNation.Spike
{
    public struct Agent : IComponentData
    {
        public Collector Npc;
        public HaulTask Prior;
    }

    public struct Supply : IComponentData
    {
        public int Pile, Stock, SlotsUsed;
    }

    // The manually updated world exists only in the comparison project.
    public abstract partial class YardSystem : SystemBase
    {
        internal NativeArray<Entity> Order;
        internal HaulRules Rules;
        internal Entity Store;

        protected static void Begin(ref Collector npc, HaulTask task)
        {
            npc.Task = task;
            npc.Wait = WaitReason.None;
            npc.Age = npc.Travel = 0;
        }
    }

    [DisableAutoCreation] public partial class JobSelectionSystem : YardSystem
    {
        protected override void OnUpdate()
        {
            var agents = GetComponentLookup<Agent>();
            var supply = EntityManager.GetComponentData<Supply>(Store);
            foreach (var id in Order)
            {
                ref var a = ref agents.GetRefRW(id).ValueRW;
                ref var npc = ref a.Npc;
                a.Prior = npc.Task;
                npc.Age++;
                if (a.Prior != HaulTask.Waiting) continue;
                if (supply.Pile == 0) npc.Wait = WaitReason.PileEmpty;
                else if (supply.SlotsUsed >= Rules.Slots) npc.Wait = WaitReason.SlotBusy;
                else
                {
                    npc.Reserved = true;
                    supply.SlotsUsed++;
                    Begin(ref npc, HaulTask.Approach);
                }
            }
            EntityManager.SetComponentData(Store, supply);
        }
    }

    [DisableAutoCreation] public partial class MovementSystem : YardSystem
    {
        protected override void OnUpdate()
        {
            var agents = GetComponentLookup<Agent>();
            foreach (var id in Order)
            {
                ref var a = ref agents.GetRefRW(id).ValueRW;
                ref var npc = ref a.Npc;
                bool approach = a.Prior == HaulTask.Approach;
                if (!approach && a.Prior != HaulTask.Carry) continue;
                int target = (approach ? Rules.PileX : Rules.DepotX) + (npc.Id - 1) % 2 * 196;
                int dx = target - npc.X;
                int step = math.min(math.abs(dx), Rules.Speed);
                if (dx != 0) npc.Left = dx < 0;
                npc.X += System.Math.Sign(dx) * step;
                npc.Travel += step;
                if (npc.X != target) continue;
                int travel = npc.Travel;
                Begin(ref npc, approach ? HaulTask.PickUp : HaulTask.Deposit);
                npc.Travel = approach ? 0 : travel;
                npc.Left = false;
            }
        }
    }

    [DisableAutoCreation] public partial class ScavengingSystem : YardSystem
    {
        protected override void OnUpdate()
        {
            var agents = GetComponentLookup<Agent>();
            var supply = EntityManager.GetComponentData<Supply>(Store);
            foreach (var id in Order)
            {
                ref var a = ref agents.GetRefRW(id).ValueRW;
                ref var npc = ref a.Npc;
                if (a.Prior == HaulTask.Lift && npc.Age >= HaulRules.PickupTicks - HaulRules.GraspTick)
                    Begin(ref npc, HaulTask.Carry);
                if (a.Prior != HaulTask.PickUp || npc.Age < HaulRules.GraspTick || !npc.Reserved) continue;
                int take = math.min(supply.Pile, Rules.Capacity - npc.Cargo);
                supply.Pile -= take;
                npc.Cargo += take;
                npc.Reserved = false;
                supply.SlotsUsed--;
                Begin(ref npc, take == 0 ? HaulTask.Waiting : HaulTask.Lift);
                if (take == 0 && supply.Pile == 0) npc.Wait = WaitReason.PileEmpty;
            }
            EntityManager.SetComponentData(Store, supply);
        }
    }

    [DisableAutoCreation] public partial class DepositSystem : YardSystem
    {
        protected override void OnUpdate()
        {
            var agents = GetComponentLookup<Agent>();
            var supply = EntityManager.GetComponentData<Supply>(Store);
            foreach (var id in Order)
            {
                ref var a = ref agents.GetRefRW(id).ValueRW;
                ref var npc = ref a.Npc;
                if (a.Prior != HaulTask.Deposit || npc.Age < HaulRules.DepositTicks || npc.Cargo == 0) continue;
                supply.Stock += npc.Cargo;
                npc.Delivered += npc.Cargo;
                npc.Cargo = 0;
                Begin(ref npc, HaulTask.Waiting);
                if (supply.Pile == 0) npc.Wait = WaitReason.PileEmpty;
            }
            EntityManager.SetComponentData(Store, supply);
        }
    }

    public sealed class EntitiesYard : System.IDisposable
    {
        private readonly World _world = new World("Isolated haul spike");
        private readonly EntityManager _manager;
        private readonly NativeArray<Entity> _order;
        private readonly Entity _store;
        private readonly YardSystem[] _systems;
        public Supply Ledger => _manager.GetComponentData<Supply>(_store);
        public Collector Read(int i) => _manager.GetComponentData<Agent>(_order[i]).Npc;

        public EntitiesYard(HaulRules rules)
        {
            _manager = _world.EntityManager;
            _store = _manager.CreateEntity(typeof(Supply));
            _manager.SetComponentData(_store, new Supply { Pile = rules.Supply });
            _order = new NativeArray<Entity>(rules.Workers, Allocator.Persistent);
            _manager.CreateEntity(_manager.CreateArchetype(typeof(Agent)), _order);
            for (int i = 0; i < _order.Length; i++)
                _manager.SetComponentData(_order[i], new Agent { Npc = new Collector {
                    Id = i + 1, X = rules.PileX + i % 2 * 196 + 240 + i % 2 * 180 } });
            _systems = new YardSystem[] { _world.GetOrCreateSystemManaged<JobSelectionSystem>(),
                _world.GetOrCreateSystemManaged<MovementSystem>(), _world.GetOrCreateSystemManaged<ScavengingSystem>(),
                _world.GetOrCreateSystemManaged<DepositSystem>() };
            foreach (var system in _systems)
            {
                system.Order = _order;
                system.Rules = rules;
                system.Store = _store;
            }
        }

        public void Cancel(int index)
        {
            var id = _order[index];
            var a = _manager.GetComponentData<Agent>(id);
            var supply = Ledger;
            if (a.Npc.Reserved)
            {
                a.Npc.Reserved = false;
                supply.SlotsUsed--;
            }
            if (a.Npc.Task != HaulTask.Carry && a.Npc.Task != HaulTask.Deposit)
            {
                a.Npc.Task = a.Npc.Cargo == 0 ? HaulTask.Waiting : HaulTask.Carry;
                a.Npc.Age = a.Npc.Travel = 0;
                a.Npc.Wait = a.Npc.Cargo == 0 && supply.Pile == 0 ? WaitReason.PileEmpty : WaitReason.None;
            }
            _manager.SetComponentData(id, a);
            _manager.SetComponentData(_store, supply);
        }

        public void Step()
        {
            foreach (var system in _systems) system.Update();
        }

        public void Dispose()
        {
            _world.Dispose();
            _order.Dispose();
        }
    }
}
