using System;
using TroopCompositionPlanner.Core.Models;

namespace TroopCompositionPlanner.Core.Calculations
{
    public sealed class CapacityResult
    {
        public int GameLimit { get; }
        public int PlannedCapacity { get; }
        public int HeroCount { get; }
        public int SoldierCapacity { get; }
        public int HeroOverflow { get; }
        public bool PlannedAboveGameLimit => PlannedCapacity > GameLimit;

        internal CapacityResult(int gameLimit, int plannedCapacity, int heroCount)
        {
            GameLimit = gameLimit;
            PlannedCapacity = plannedCapacity;
            HeroCount = heroCount;
            SoldierCapacity = Math.Max(0, plannedCapacity - heroCount);
            HeroOverflow = Math.Max(0, heroCount - plannedCapacity);
        }
    }

    public static class CapacityCalculator
    {
        public static CapacityResult Calculate(CapacityMode mode, int gameLimit, int heroCount, int manualCapacity = 0)
        {
            if (!Enum.IsDefined(typeof(CapacityMode), mode)) throw new ArgumentOutOfRangeException(nameof(mode));
            if (gameLimit < 0) throw new ArgumentOutOfRangeException(nameof(gameLimit));
            if (heroCount < 0) throw new ArgumentOutOfRangeException(nameof(heroCount));
            if (manualCapacity < 0) throw new ArgumentOutOfRangeException(nameof(manualCapacity));
            return new CapacityResult(gameLimit, mode == CapacityMode.Automatic ? gameLimit : manualCapacity, heroCount);
        }
    }
}
