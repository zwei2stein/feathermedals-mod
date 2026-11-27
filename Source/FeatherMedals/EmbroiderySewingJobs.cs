using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace TribalTrophies;

public static class SewnEmbroideryUtility
{
    
    public static readonly EmbroiderySlot[] SewSlots = [EmbroiderySlot.Front, EmbroiderySlot.Back];
    
    public static readonly HashSet<ThingDef> SewableApparelDefs = new();
    
    public static (CompSewnEmbroideries comp, EmbroiderySlot slot)? PickSlot(Pawn wearer, AwardedTrophy embroidery, Pawn owner,
        out bool poorOnly)
    {
        poorOnly = false;
        var sewing = embroidery?.Kind?.clothingSewing;
        var worn = wearer?.apparel?.WornApparel;
        if (sewing == null || worn == null)
            return null;

        CompSewnEmbroideries poorPick = null;
        for (var i = worn.Count - 1; i >= 0; i--)
        {
            var comp = worn[i].GetComp<CompSewnEmbroideries>();
            if (comp == null || !SewSlots.Any(slot => comp.CanSewFor(embroidery, slot, owner)))
                continue;

            if (!IsPoorClothing(worn[i], sewing))
                return (comp, RandomFreeSlot(comp, embroidery, owner));
            poorPick ??= comp;
        }

        if (poorPick == null)
            return null;
        poorOnly = true;
        return (poorPick, RandomFreeSlot(poorPick, embroidery, owner));
    }

    public readonly record struct SlotOption(CompSewnEmbroideries Comp, EmbroiderySlot Slot, bool Poor)
    {
        public Apparel Apparel => (Apparel)Comp.parent;
    }

    public static List<SlotOption> SlotOptions(Pawn wearer, AwardedTrophy embroidery, Pawn owner)
    {
        var options = new List<SlotOption>();
        var sewing = embroidery?.Kind?.clothingSewing;
        var worn = wearer?.apparel?.WornApparel;
        if (sewing == null || worn == null)
            return options;

        foreach (var poor in new[] { false, true })
        {
            for (var i = worn.Count - 1; i >= 0; i--)
            {
                var comp = worn[i].GetComp<CompSewnEmbroideries>();
                if (comp == null || IsPoorClothing(worn[i], sewing) != poor)
                    continue;
                foreach (var slot in SewSlots)
                {
                    if (comp.CanSewFor(embroidery, slot, owner))
                        options.Add(new SlotOption(comp, slot, poor));
                }
            }
        }
        return options;
    }

    public static bool AnySlotFor(Pawn wearer, AwardedTrophy embroidery, Pawn owner)
    {
        var worn = wearer?.apparel?.WornApparel;
        if (worn == null || embroidery?.Kind?.clothingSewing == null)
            return false;

        foreach (var apparel in worn)
        {
            var comp = apparel.GetComp<CompSewnEmbroideries>();
            if (comp == null)
                continue;
            foreach (var slot in SewSlots)
            {
                if (comp.CanSewFor(embroidery, slot, owner))
                    return true;
            }
        }
        return false;
    }

    private static EmbroiderySlot RandomFreeSlot(CompSewnEmbroideries comp, AwardedTrophy embroidery, Pawn owner) =>
        SewSlots.Where(slot => comp.CanSewFor(embroidery, slot, owner)).RandomElement();

    public static bool IsPoorClothing(Apparel apparel, TrophyClothingSewing sewing) =>
        apparel.WornByCorpse
        || apparel.def.useHitPoints && apparel.HitPoints < apparel.MaxHitPoints * sewing.poorHitPoints
        || apparel.TryGetQuality(out var quality) && quality <= sewing.poorQuality;

    public static string SlotLabel(EmbroiderySlot slot) => slot == EmbroiderySlot.Front
        ? "TribalTrophies_Embroidery_Sewing_Slot_Front".Translate()
        : "TribalTrophies_Embroidery_Sewing_Slot_Back".Translate();

    public static CompSewnEmbroideries SewnOnto(AwardedTrophy embroidery) => embroidery?.holdingOwner?.Owner as CompSewnEmbroideries;

    // "Sewn on parka (front)", null = not sewn
    public static string SewnOnLabel(AwardedTrophy embroidery)
    {
        var comp = SewnOnto(embroidery);
        if (comp == null)
            return null;

        foreach (var (slot, sewn) in comp.Sewn)
        {
            if (sewn == embroidery)
                return "TribalTrophies_Embroidery_Sewing_SewnOn".Translate(
                    comp.parent.LabelNoCount.Named("APPAREL"), SlotLabel(slot).Named("SLOT")).Resolve();
        }
        return null;
    }

    public static IEnumerable<AwardedTrophy> SewnOnWorn(Pawn pawn)
    {
        var worn = pawn?.apparel?.WornApparel;
        if (worn == null || SewableApparelDefs.Count == 0)
            yield break;

        for (var i = 0; i < worn.Count; i++)
        {
            if (!SewableApparelDefs.Contains(worn[i].def))
                continue;
            var comp = worn[i].GetComp<CompSewnEmbroideries>();
            if (comp == null)
                continue;
            foreach (var (_, embroidery) in comp.Sewn)
                yield return embroidery;
        }
    }

    public static IEnumerable<AwardedTrophy> CandidatesOnMap(Map map)
    {
        var apparel = map.listerThings.ThingsInGroup(ThingRequestGroup.Apparel);
        for (var i = 0; i < apparel.Count; i++)
        {
            if (apparel[i] is AwardedTrophy trophy && trophy.Spawned && trophy.IsAdorned && trophy.Kind?.clothingSewing != null)
                yield return trophy;
        }
    }

    public static List<FloatMenuOption> SewCandidateOptions(CompSewnEmbroideries comp, Pawn pawn, Thing bench,
        EmbroiderySlot slot, List<AwardedTrophy> candidates)
    {
        var options = new List<FloatMenuOption>();
        foreach (var embroidery in candidates)
        {
            var label = embroidery.LabelCap.ToString();
            var reason = ThingReason(pawn, embroidery);
            if (reason != null)
            {
                options.Add(new FloatMenuOption($"{label}: {reason}", null, embroidery.def));
                continue;
            }

            var embroideryLocal = embroidery;
            options.Add(FloatMenuUtility.DecoratePrioritizedTask(new FloatMenuOption(label, () =>
            {
                comp.SetPending(embroideryLocal, slot);
                OrderJob(pawn, TribalTrophiesDefOf.TribalTrophies_Embroidery_Job_Sew, bench, comp.parent, embroideryLocal);
            }, embroidery.def), pawn, comp.parent));
        }
        return options;
    }

    public static void OrderJob(Pawn pawn, JobDef def, Thing bench, Thing clothing, Thing embroidery)
    {
        var job = JobMaker.MakeJob(def, bench, clothing, embroidery);
        job.count = 1;
        job.playerForced = true;
        pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
    }

    public static string PawnReason(Pawn pawn, TrophyClothingSewing sewing, Thing clothing, out Thing bench)
    {
        bench = null;

        if (!pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation))
            return "CannotMissingHealthActivities".Translate(PawnCapacityDefOf.Manipulation.label);

        var workType = sewing.workType;
        if (pawn.WorkTypeIsDisabled(workType))
            return "CannotPrioritizeWorkTypeDisabled".Translate(workType.gerundLabel);
        if (pawn.workSettings.GetPriority(workType) == 0)
            return "CannotPrioritizeNotAssignedToWorkType".Translate(workType.gerundLabel);

        var clothingReason = ThingReason(pawn, clothing);
        if (clothingReason != null)
            return clothingReason;

        bench = FindBench(pawn);
        if (bench == null)
            return "TribalTrophies_Embroidery_Sewing_NoBench".Translate();

        return null;
    }

    private static string ThingReason(Pawn pawn, Thing thing)
    {
        if (thing.IsForbidden(pawn))
            return "CannotPrioritizeForbidden".Translate(thing.Label, thing);

        if (!pawn.CanReserve(thing))
        {
            var reserver = pawn.Map.reservationManager.FirstRespectedReserver(thing, pawn);
            return reserver != null ? "ReservedBy".Translate(reserver.LabelShort, reserver) : "Reserved".Translate();
        }

        if (!pawn.CanReach(thing, PathEndMode.ClosestTouch, Danger.Deadly))
            return "NoPath".Translate().CapitalizeFirst();

        return null;
    }

    // closest free tailoring bench
    public static Thing FindBench(Pawn pawn)
    {
        return GenClosest.ClosestThingReachable(pawn.Position, pawn.Map,
            ThingRequest.ForGroup(ThingRequestGroup.PotentialBillGiver),
            PathEndMode.InteractionCell,
            TraverseParms.For(pawn, Danger.Some),
            validator: thing => thing.def.GetModExtension<EmbroiderySewingBenchExtension>() != null
                                && !thing.IsForbidden(pawn)
                                && !thing.IsBurning()
                                && pawn.CanReserve(thing));
    }

    // ===== god mode =====

    public static List<FloatMenuOption> InstantSewOptions(CompSewnEmbroideries comp)
    {
        var options = new List<FloatMenuOption>();
        foreach (var slot in SewSlots)
        {
            foreach (var trophy in CandidatesOnMap(comp.parent.Map))
            {
                if (!comp.CanSew(trophy, slot))
                    continue;
                var slotLocal = slot;
                var trophyLocal = trophy;
                options.Add(new FloatMenuOption($"{trophy.LabelCap} ({SlotLabel(slot)})", () => comp.Sew(trophyLocal, slotLocal), trophy.def));
            }
        }
        if (options.Count == 0)
            options.Add(new FloatMenuOption("TribalTrophies_Embroidery_Sewing_NoCandidates".Translate(), null));
        return options;
    }

    public static List<FloatMenuOption> InstantUnstitchOptions(CompSewnEmbroideries comp)
    {
        var options = new List<FloatMenuOption>();
        foreach (var (slot, embroidery) in comp.Sewn)
        {
            var slotLocal = slot;
            options.Add(new FloatMenuOption($"{embroidery.LabelCap} ({SlotLabel(slot)})", () =>
            {
                var taken = comp.Unstitch(slotLocal);
                if (taken != null)
                    GenPlace.TryPlaceThing(taken, comp.parent.Position, comp.parent.Map, ThingPlaceMode.Near);
            }, embroidery.def));
        }
        return options;
    }
}

public abstract class JobDriver_EmbroiderySewingBase : JobDriver
{
    protected const TargetIndex BenchInd = TargetIndex.A;
    protected const TargetIndex ClothingInd = TargetIndex.B;
    protected const TargetIndex EmbroideryInd = TargetIndex.C;

    protected EmbroiderySlot slot;
    protected AwardedTrophy ordered;
    protected bool orderTaken;
    // sewn or unstitched, checks on the slot no longer apply
    protected bool done;

    protected Thing Bench => job.GetTarget(BenchInd).Thing;
    protected Thing Clothing => job.GetTarget(ClothingInd).Thing;
    protected CompSewnEmbroideries Comp => Clothing?.TryGetComp<CompSewnEmbroideries>();

    protected abstract TrophyClothingSewing Sewing { get; }
    protected abstract int WorkTicks { get; }

    // the order still matches this job and the slot can still be worked on
    protected abstract bool OrderValid();

    public override void Notify_Starting()
    {
        base.Notify_Starting();
        if (orderTaken)
            return;
        var comp = Comp;
        if (comp != null)
            slot = comp.TakePending(out ordered);
        orderTaken = true;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref slot, "slot");
        Scribe_References.Look(ref ordered, "ordered");
        Scribe_Values.Look(ref orderTaken, "orderTaken");
        Scribe_Values.Look(ref done, "done");
    }

    public override bool ModifyCarriedThingDrawPos(ref Vector3 drawPos, ref bool flip)
    {
        if (pawn.pather.Moving || pawn.carryTracker.CarriedThing == null || Bench is not { Spawned: true } bench)
            return false;

        var placeCell = bench.OccupiedRect().ClosestCellTo(pawn.Position);
        if (!placeCell.AdjacentToCardinal(pawn.Position))
            return false;

        drawPos = new Vector3(placeCell.x + 0.5f, drawPos.y, placeCell.z + 0.5f);
        return true;
    }

    protected void FailOnInvalidOrder()
    {
        this.FailOnDespawnedNullOrForbidden(BenchInd);
        this.FailOnBurningImmobile(BenchInd);
        this.FailOn(() => Comp == null || !done && !OrderValid());
    }

    protected IEnumerable<Toil> FetchClothingAndWork()
    {
        yield return Toils_Goto.GotoThing(ClothingInd, PathEndMode.ClosestTouch)
            .FailOnDespawnedNullOrForbidden(ClothingInd)
            .FailOnSomeonePhysicallyInteracting(ClothingInd);
        yield return Toils_Haul.StartCarryThing(ClothingInd, subtractNumTakenFromJobCount: false)
            .FailOnDestroyedNullOrForbidden(ClothingInd);
        yield return Toils_Goto.GotoThing(BenchInd, PathEndMode.InteractionCell);

        var sewing = Sewing;
        var work = Toils_General.Wait(WorkTicks, BenchInd)
            .FailOnDestroyedNullOrForbidden(ClothingInd)
            .FailOnDestroyedNullOrForbidden(BenchInd)
            .FailOnCannotTouch(BenchInd, PathEndMode.InteractionCell)
            .WithProgressBarToilDelay(BenchInd);
        if (sewing?.sound != null)
            work.PlaySustainerOrSound(sewing.sound);
        if (sewing?.effecter != null)
            work.WithEffect(() => sewing.effecter, BenchInd);
        work.activeSkill = () => sewing?.skill;
        yield return work;
    }

    protected void Learn(TrophyClothingSewing sewing)
    {
        if (sewing?.skill != null && sewing.skillXp > 0f)
            pawn.skills?.Learn(sewing.skill, sewing.skillXp);
    }

    protected Toil DropCarriedThingNear()
    {
        var toil = ToilMaker.MakeToil(nameof(DropCarriedThingNear));
        toil.initAction = () =>
        {
            if (pawn.carryTracker.CarriedThing == null)
                return;
            if (!pawn.carryTracker.TryDropCarriedThing(pawn.Position, ThingPlaceMode.Near, out _))
                pawn.jobs.EndCurrentJob(JobCondition.Incompletable);
        };
        return toil;
    }
}

public class JobDriver_SewEmbroidery : JobDriver_EmbroiderySewingBase
{
    private AwardedTrophy Embroidery => job.GetTarget(EmbroideryInd).Thing as AwardedTrophy;

    protected override TrophyClothingSewing Sewing => Embroidery?.Kind?.clothingSewing;

    protected override int WorkTicks => Sewing?.sewTicks ?? 1;

    protected override bool OrderValid() => ordered == Embroidery && Comp.CanSew(Embroidery, slot);

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        return pawn.Reserve(job.GetTarget(BenchInd), job, errorOnFailed: errorOnFailed)
               && pawn.Reserve(job.GetTarget(ClothingInd), job, errorOnFailed: errorOnFailed)
               && pawn.Reserve(job.GetTarget(EmbroideryInd), job, errorOnFailed: errorOnFailed);
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        FailOnInvalidOrder();

        yield return Toils_Goto.GotoThing(EmbroideryInd, PathEndMode.ClosestTouch)
            .FailOnDespawnedNullOrForbidden(EmbroideryInd)
            .FailOnSomeonePhysicallyInteracting(EmbroideryInd);
        yield return Toils_Haul.StartCarryThing(EmbroideryInd, subtractNumTakenFromJobCount: false)
            .FailOnDestroyedNullOrForbidden(EmbroideryInd);
        yield return Toils_Goto.GotoThing(BenchInd, PathEndMode.InteractionCell);
        yield return DropCarriedThingNear();

        foreach (var toil in FetchClothingAndWork())
            yield return toil.FailOnDestroyedOrNull(EmbroideryInd);

        yield return Toils_General.Do(() =>
        {
            var embroidery = Embroidery;
            if (embroidery is not { Spawned: true } || !Comp.CanSew(embroidery, slot))
                return;
            var sewing = Sewing;
            Comp.Sew(embroidery, slot);
            done = true;
            Learn(sewing);
        });
        yield return DropCarriedThingNear();
    }
}

public class JobDriver_UnstitchEmbroidery : JobDriver_EmbroiderySewingBase
{
    protected override TrophyClothingSewing Sewing => Comp?.EmbroideryIn(slot)?.Kind?.clothingSewing;

    protected override int WorkTicks => Sewing?.unstitchTicks ?? 1;

    // an unstitch order has no trophy; the slot still holds one
    protected override bool OrderValid() => ordered == null && Comp.EmbroideryIn(slot) != null;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        return pawn.Reserve(job.GetTarget(BenchInd), job, errorOnFailed: errorOnFailed)
               && pawn.Reserve(job.GetTarget(ClothingInd), job, errorOnFailed: errorOnFailed);
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        FailOnInvalidOrder();

        foreach (var toil in FetchClothingAndWork())
            yield return toil;

        yield return Toils_General.Do(() =>
        {
            // the kind goes with the trophy
            var sewing = Sewing;
            var embroidery = Comp.Unstitch(slot);
            done = true;
            Learn(sewing);
            if (embroidery != null)
                GenPlace.TryPlaceThing(embroidery, pawn.Position, pawn.Map, ThingPlaceMode.Near);
        });
        yield return DropCarriedThingNear();
    }
}
