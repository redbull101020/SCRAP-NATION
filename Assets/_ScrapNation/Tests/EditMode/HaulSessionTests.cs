using NUnit.Framework;
using ScrapNation.Core;
using ScrapNation.Simulation;

namespace ScrapNation.Tests
{
    public sealed class HaulSessionTests
    {
        private static HaulSession New(int supply = 1, int slots = 2, int capacity = 1) =>
            new HaulSession(new HaulRules(supply, slots, capacity, 2, -720, 648, 2048));

        [Test] public void SimultaneousClaimAndRepeatedDepositAreAtomic()
        {
            var game = New();
            game.Step();
            game.Step();
            Assert.AreEqual(HaulTask.PickUp, game.Read(0).Task);
            Assert.AreEqual(HaulTask.PickUp, game.Read(1).Task);
            Assert.AreEqual(2, game.Reservations);
            for (int i = 0; i < HaulRules.GraspTick; i++) game.Step();
            Assert.AreEqual(1, game.Read(0).Cargo);
            Assert.AreEqual(0, game.Read(1).Cargo);
            Assert.AreEqual(0, game.Reservations);
            Assert.Zero(game.Pile);
            Assert.False(game.Complete);
            var before = game.Read(0);
            Assert.False(game.TryCollect(0));
            Assert.False(game.TryDeposit(0));
            Assert.AreEqual(before, game.Read(0));
            Assert.Zero(game.Stock);
            while (game.Tick < 90 && !game.Complete) game.Step();
            Assert.True(game.Complete);
            Assert.AreEqual(1, game.Stock);
            Assert.AreEqual(1, game.Read(0).Delivered);
            Assert.False(game.TryDeposit(0));
            Assert.AreEqual(1, game.Stock);
            Assert.AreEqual(1, game.Read(0).Delivered);
        }

        [Test] public void CancellationReleasesSlotAndPreservesOwnedScrap()
        {
            var game = New(4, 1, 2);
            game.Step();
            Assert.AreEqual(WaitReason.SlotBusy, game.Read(1).Wait);
            game.Cancel(0);
            Assert.Zero(game.Reservations);
            Assert.AreEqual(4, game.Pile);
            while (game.Tick < 40 && game.Read(0).Cargo == 0) game.Step();
            Assert.AreEqual(2, game.Read(0).Cargo);
            game.Cancel(0);
            Assert.AreEqual(2, game.Read(0).Cargo);
            Assert.AreEqual(HaulTask.Carry, game.Read(0).Task);
        }

        [Test] public void EveryTickConservesMaterialWithOrWithoutViews()
        {
            var a = New(7, 2, 2);
            var b = New(7, 2, 2);
            for (int tick = 0; tick < 400; tick++)
            {
                int input = tick % 3 - 1;
                a.Step(input);
                b.Step(input);
                int total = a.Stock + a.Pile;
                Assert.GreaterOrEqual(a.Pile, 0);
                Assert.AreEqual(a.HeroX, b.HeroX);
                for (int i = 0; i < 2; i++)
                {
                    var npc = a.Read(i);
                    Assert.AreEqual(npc, b.Read(i));
                    Assert.That(npc.Cargo, Is.InRange(0, 2));
                    total += npc.Cargo;
                }
                Assert.AreEqual(7, total);
            }
            Assert.AreEqual(7, a.Stock);
            Assert.AreEqual(7, a.Read(0).Delivered + a.Read(1).Delivered);
            Assert.Zero(a.Reservations);
        }
    }
}
