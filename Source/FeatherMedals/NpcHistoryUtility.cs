using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace TribalTrophies;

public static class NpcHistoryUtility
{
    public static EventTime RandomPastEvent(Faction placeFaction, params Pawn[] pawns) =>
        RandomPastEvent(placeFaction, false, pawns);

    public static EventTime RandomPastEvent(Faction placeFaction, bool fromChildhood, params Pawn[] pawns)
    {
        var tick = RandomPastTick(fromChildhood, pawns);
        var settlements = Settlements(placeFaction);

        if (settlements.Count == 0)
            return new EventTime(tick, FallbackTile(), null);

        var settlement = settlements.RandomElement();
        return new EventTime(tick, settlement.Tile, settlement);
    }

    public static int RandomPastTick(bool fromChildhood, params Pawn[] pawns)
    {
        var nowAbs = (long)GenTicks.TicksAbs;
        var nowGame = GenTicks.TicksGame;

        // the latest adulthood (or childhood) start of the given pawns; a missing pawn does not limit it
        long? startAbs = null;
        foreach (var pawn in pawns)
        {
            if (pawn?.ageTracker == null)
                continue;
            var started = pawn.ageTracker.BirthAbsTicks + (fromChildhood ? ChildStartAgeTicks(pawn) : pawn.ageTracker.AdultMinAgeTicks);
            if (startAbs == null || started > startAbs.Value)
                startAbs = started;
        }
        if (startAbs == null)
            return nowGame;

        var pickedAbs = startAbs.Value >= nowAbs
            ? nowAbs
            : startAbs.Value + (long)(Rand.Value * (nowAbs - startAbs.Value));

        return (int)(nowGame - (nowAbs - pickedAbs));
    }

    public static List<Settlement> Settlements(Faction faction)
    {
        var result = new List<Settlement>();
        if (faction == null || Current.Game == null)
            return result;

        var settlements = Find.WorldObjects.Settlements;
        for (var i = 0; i < settlements.Count; i++)
        {
            if (settlements[i].Faction == faction)
                result.Add(settlements[i]);
        }
        return result;
    }

    public static PlanetTile FallbackTile()
    {
        if (Current.Game == null)
            return PlanetTile.Invalid;

        var map = Find.CurrentMap ?? Find.AnyPlayerHomeMap;
        return map != null ? map.Tile : PlanetTile.Invalid;
    }
    
    // a random historical moment of the pawn's childhood or adulthood
    public static long RandomPastAbsTickIn(Pawn pawn, BackstorySlot slot)
    {
        var nowAbs = (long)GenTicks.TicksAbs;
        var birthAbs = pawn.ageTracker.BirthAbsTicks;
        var adultAbs = birthAbs + pawn.ageTracker.AdultMinAgeTicks;

        long fromAbs;
        long toAbs;
        if (slot == BackstorySlot.Childhood)
        {
            fromAbs = birthAbs + ChildStartAgeTicks(pawn);
            toAbs = Math.Min(adultAbs, nowAbs);
        }
        else
        {
            fromAbs = adultAbs;
            toAbs = nowAbs;
        }

        if (fromAbs >= toAbs)
            return Math.Min(fromAbs, nowAbs);
        return fromAbs + (long)(Rand.Value * (toAbs - fromAbs));
    }

    public static bool WasAdultAt(Pawn pawn, long absTick)
    {
        return pawn.ageTracker.BirthAbsTicks + pawn.ageTracker.AdultMinAgeTicks <= absTick;
    }

    private static long ChildStartAgeTicks(Pawn pawn)
    {
        foreach (var stage in pawn.RaceProps.lifeStageAges)
        {
            if (stage.def.developmentalStage.Child())
                return (long)(stage.minAge * GenDate.TicksPerYear);
        }
        return 0;
    }
}