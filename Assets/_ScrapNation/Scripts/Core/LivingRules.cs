using System;

namespace ScrapNation.Core
{
    public enum Trade { Drifter, Carter, Picker, Harpooner, Ironworker }
    public enum Site { Pawnshop, Metalworks }
    public enum BuildStatus { Available, Active, InsufficientStock, OutOfReach, Invalid }
    public enum YardEventKind { spawn_npc, job, item_collected, deposit, upgrade, build, priority_change }
    public readonly struct YardEvent
    {
        public readonly int Tick, Id, Amount;
        public readonly YardEventKind Kind;
        public readonly Trade Trade;
        public readonly Site Site;
        public YardEvent(int tick, int id, YardEventKind kind, int amount, Trade trade, Site site)
        {
            Tick = tick; Id = id; Kind = kind; Amount = amount; Trade = trade; Site = site;
        }
    }

    [Serializable]
    public struct LivingRules
    {
        public int startingStock, populationLimit, arrivalTicks, trainingPlaces;
        public int pawnPrice, metalPrice, kitPrice, harpoonProgress, metalX, interactionReach;
        public int cartSearchTicks, pickerSearchTicks;

        public static LivingRules FirstPlaytest => new LivingRules {
            startingStock = 12, populationLimit = 4, arrivalTicks = 500, trainingPlaces = 1,
            pawnPrice = 4, metalPrice = 4, kitPrice = 2, harpoonProgress = 8,
            metalX = -1340, interactionReach = 400, cartSearchTicks = 760, pickerSearchTicks = 640
        };

        public void Validate(int initialWorkers)
        {
            if (populationLimit < initialWorkers || populationLimit > 4 || arrivalTicks < 1 || trainingPlaces < 1 ||
                startingStock < 0 || pawnPrice < 0 || metalPrice < 0 || kitPrice < 0 || harpoonProgress < 1 ||
                interactionReach < 1 || cartSearchTicks < 1 || pickerSearchTicks < 1)
                throw new ArgumentOutOfRangeException(nameof(LivingRules));
        }
    }
}
