using System.Linq;
using NUnit.Framework;
using ScrapNation.Core;
using ScrapNation.Simulation;

namespace ScrapNation.Tests
{
    public sealed class LivingSessionTests
    {
        private static HaulSession New(int supply = 40, int stock = 12, int initial = 2)
        {
            var settings = LivingRules.FirstPlaytest;
            settings.startingStock = stock;
            settings.cartSearchTicks = settings.pickerSearchTicks = 3;
            settings.arrivalTicks = 14;
            settings.interactionReach = 2000;
            return new HaulSession(new HaulRules(supply, 2, 4, initial, -720, 648, 2048, settings));
        }

        [Test] public void FiniteYardDevelopsBothTradesAndRepeatsDeterministically()
        {
            var first = New();
            var repeat = New();
            foreach (var game in new[] { first, repeat })
            {
                Assert.True(game.Build(Site.Pawnshop));
                Assert.True(game.Build(Site.Metalworks));
                for (int tick = 0; tick < 3000; tick++)
                {
                    game.Step();
                    Assert.AreEqual(52, game.MaterialTotal);
                    Assert.That(game.Population, Is.InRange(2, 4));
                    for (int i = 0; i < game.Population; i++)
                    {
                        var npc = game.Read(i);
                        Assert.AreEqual(i + 1, npc.Id);
                        Assert.That(npc.Cargo, Is.InRange(0, game.Capacity(i)));
                        Assert.That(npc.Plates, Is.InRange(0, 3));
                    }
                }
                Assert.AreEqual(4, game.Population);
                Assert.Zero(game.Pile);
                Assert.Zero(game.Reservations);
                var upgrades = game.Events.Where(e => e.Kind == YardEventKind.upgrade).ToArray();
                Assert.That(upgrades.Length, Is.GreaterThanOrEqualTo(3));
                Assert.AreEqual(upgrades.Length, upgrades.Select(e => e.Id).Distinct().Count());
                foreach (var role in new[] { Trade.Harpooner, Trade.Ironworker })
                    Assert.True(game.Events.Any(e => e.Kind == YardEventKind.deposit && e.Trade == role));
                Assert.AreEqual(2 * upgrades.Length, game.GearSpend);
                Assert.AreEqual(8, game.BuildingSpend);
            }
            CollectionAssert.AreEqual(first.Events, repeat.Events);
        }

        [Test] public void RefiningAtEmptyStoreExchangesThreePiecesExactlyOnce()
        {
            var game = New(stock: 4, initial: 1);
            Assert.True(game.Build(Site.Metalworks));
            Assert.Zero(game.Stock);
            int last = 0;
            for (int i = 0; i < 500 && game.Read(0).Trade != Trade.Ironworker; i++)
            {
                game.Step();
                var npc = game.Read(0);
                Assert.AreEqual(44, game.MaterialTotal);
                if (npc.Trade == Trade.Ironworker) break;
                Assert.That(npc.Plates - last, Is.InRange(0, 1));
                last = npc.Plates;
                Assert.False(game.TryUpgrade(0));
            }
            Assert.AreEqual(3, last);
            Assert.AreEqual(1, game.Stock);
            Assert.AreEqual(Trade.Ironworker, game.Read(0).Trade);
            Assert.Zero(game.Read(0).Plates);
            Assert.False(game.TryUpgrade(0));
            Assert.AreEqual(1, game.Stock);
        }

        [Test] public void PrioritySelectsFreeResidentsAndProtectsExistingClaims()
        {
            var first = New();
            Assert.True(first.Build(Site.Pawnshop));
            first.Step();
            Assert.AreEqual(Trade.Drifter, first.Read(1).Trade);
            Assert.AreEqual(1, first.Reservations);
            first.SetPriority(Site.Metalworks);
            Assert.True(first.Read(0).Reserved);
            first.Cancel(0);
            Assert.Zero(first.Reservations);
            first.Build(Site.Metalworks);
            first.Step();
            Assert.AreEqual(Trade.Picker, first.Read(1).Trade);
            var second = New();
            second.Build(Site.Pawnshop);
            second.Build(Site.Metalworks);
            second.SetPriority(Site.Metalworks);
            second.Step();
            Assert.AreEqual(Trade.Picker, second.Read(0).Trade);
            Assert.AreEqual(Trade.Carter, first.Read(0).Trade);
        }

        [Test] public void ChangingOnlyPriorityChangesDeliveryTimingInThePlayablePreset()
        {
            int ThirdPromotion(bool switchBack)
            {
                var game = new HaulSession(new HaulRules(40, 3, 4, 2, -720, 648, 6, LivingRules.FirstPlaytest));
                for (int tick = 0; tick < 7600; tick++)
                {
                    var target = game.PawnActive ? Site.Metalworks : Site.Pawnshop;
                    bool open = tick >= (game.PawnActive ? 1160 : 240);
                    int direction = 0;
                    if (open && !game.Active(target) && !game.Build(target))
                        direction = System.Math.Sign(game.SiteX(target) - game.HeroX);
                    if (tick == 1100) game.SetPriority(Site.Metalworks);
                    if (switchBack && tick == 3000) game.SetPriority(Site.Pawnshop);
                    game.Step(direction);
                }
                return game.Events.Where(e => e.Kind == YardEventKind.upgrade).ElementAt(2).Tick;
            }
            Assert.Less(ThirdPromotion(true), ThirdPromotion(false));
        }

        [Test] public void PartialCartArrivesAfterExhaustionAndRejectedCommandsAreAtomic()
        {
            var game = New(3, 4);
            Assert.True(game.Build(Site.Pawnshop));
            Assert.False(game.Build(Site.Pawnshop));
            Assert.False(game.Build(Site.Metalworks));
            Assert.False(game.TryUpgrade(0));
            Assert.AreEqual(4, game.BuildingSpend);
            Assert.Zero(game.Stock);
            for (int i = 0; i < 100 && game.Read(0).Cargo == 0; i++) game.Step();
            Assert.Zero(game.Pile);
            Assert.AreEqual(3, game.Read(0).Cargo);
            game.SetPriority(Site.Metalworks);
            game.Cancel(0);
            Assert.AreEqual(3, game.Read(0).Cargo);
            for (int i = 0; i < 200; i++) game.Step();
            Assert.AreEqual(3, game.Stock);
            Assert.AreEqual(3, game.Read(0).Delivered);
            Assert.False(game.TryDeposit(0));
            Assert.AreEqual(7, game.MaterialTotal);
        }
    }
}
