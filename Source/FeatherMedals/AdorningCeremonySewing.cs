using RimWorld;
using Verse;

namespace TribalTrophies;

public class RitualRole_PresenterTailor : RitualRole_Presenter
{
    public override bool AppliesToPawn(Pawn p, out string reason, TargetInfo selectedTarget, LordJob_Ritual ritual = null, RitualRoleAssignments assignments = null, Precept_Ritual precept = null, bool skipReason = false)
    {
        if (!base.AppliesToPawn(p, out reason, selectedTarget, ritual, assignments, precept, skipReason))
            return false;

        var sewing = (selectedTarget.Thing as AwardedTrophy ?? ritual?.selectedTarget.Thing as AwardedTrophy)?.Kind?.clothingSewing;
        if (sewing == null)
            return false;

        if (p.WorkTypeIsDisabled(sewing.workType))
        {
            if (!skipReason) reason = "TribalTrophies_AdorningCeremony_RitualDialog_RoleMustTailor".Translate(
                p.Named("PAWN"), sewing.workType.gerundLabel.Named("WORK"));
            return false;
        }
        return true;
    }
}

public class RitualRole_AdornedSewing : RitualRole_Adorned
{
    protected override bool CanReceive(Pawn pawn, AwardedTrophy trophy) =>
        SewnEmbroideryUtility.AnySlotFor(pawn, trophy, pawn);

    protected override string CannotReceiveKey => "TribalTrophies_AdorningCeremony_RitualDialog_RoleNoClothingSlot";
}

public class StageFailTrigger_NoClothingSlot : StageFailTrigger
{
    public override bool Failed(LordJob_Ritual ritual, TargetInfo spot, TargetInfo focus)
    {
        if (ritual.GetRole(RitualRole_Adorned.ROLE_ID) is not RitualRole_AdornedSewing)
            return false;

        var adorned = ritual.PawnWithRole(RitualRole_Adorned.ROLE_ID);
        if (adorned == null || ritual.selectedTarget.Thing is not AwardedTrophy trophy)
            return false;

        return !SewnEmbroideryUtility.AnySlotFor(adorned, trophy, adorned);
    }
}

public class RitualOutcomeEffectWorkerAdornTrophySewing : RitualOutcomeEffectWorkerAdornTrophy
{
    public RitualOutcomeEffectWorkerAdornTrophySewing()
    {
    }

    public RitualOutcomeEffectWorkerAdornTrophySewing(RitualOutcomeEffectDef def) : base(def)
    {
    }

    protected override void GiveTrophy(AdorningContext context)
    {
        var trophy = context.trophy;
        var adorned = context.adorned;
        var pick = SewnEmbroideryUtility.PickSlot(adorned, trophy, adorned, out _);
        var options = SewnEmbroideryUtility.SlotOptions(adorned, trophy, adorned);
        if (pick == null || !TribalTrophiesMod.Settings.ChooseSewingSlot || options.Count < 2)
        {
            FinishSewing(context, pick);
            return;
        }

        var presenterChoice = options.Find(option => option.Comp == pick.Value.comp && option.Slot == pick.Value.slot);
        Find.WindowStack.Add(new Dialog_ChooseEmbroiderySlot(trophy, options, presenterChoice,
            chosen => FinishSewing(context, (chosen.Comp, chosen.Slot))));
    }

    private void FinishSewing(AdorningContext context, (CompSewnEmbroideries comp, EmbroiderySlot slot)? target)
    {
        var previous = AwardedTrophyUtility.ApplyingCeremonyAdorning;
        AwardedTrophyUtility.ApplyingCeremonyAdorning = true;
        try
        {
            if (target != null && !target.Value.comp.CanSewFor(context.trophy, target.Value.slot, context.adorned))
                target = SewnEmbroideryUtility.PickSlot(context.adorned, context.trophy, context.adorned, out _);

            if (TrySew(context.adorned, context.presenter, context.trophy, target, out var givenText))
                CompleteAdorning(context, givenText);
        }
        finally { AwardedTrophyUtility.ApplyingCeremonyAdorning = previous; }
    }

    private static bool TrySew(Pawn adorned, Pawn presenter, AwardedTrophy featherTrophy, (CompSewnEmbroideries comp, EmbroiderySlot slot)? target,
        out string givenText)
    {
        givenText = null;
        var sewing = featherTrophy.Kind?.clothingSewing;
        if (sewing == null || target == null)
        {
            // the trophy stays as it was, put down where the presenter stands
            if (presenter.carryTracker?.CarriedThing == featherTrophy)
                presenter.carryTracker.TryDropCarriedThing(presenter.PositionHeld, ThingPlaceMode.Near, out _);
            Messages.Message(
                "TribalTrophies_AdorningCeremony_Message_CannotSew".Translate(adorned.Named("PAWN"), featherTrophy.TrophyLabel.Named("TROPHY")),
                adorned,
                MessageTypeDefOf.NegativeEvent);
            return false;
        }

        if (presenter.carryTracker?.CarriedThing == featherTrophy)
            presenter.carryTracker.innerContainer.Remove(featherTrophy);

        // sewing needs the honoree
        featherTrophy.SetAdornedPawn(adorned);
        var (comp, slot) = target.Value;
        comp.Sew(featherTrophy, slot);

        // not expected after the pick, but the trophy must not get lost
        if (comp.EmbroideryIn(slot) != featherTrophy)
        {
            if (!featherTrophy.Spawned && featherTrophy.holdingOwner == null)
                GenPlace.TryPlaceThing(featherTrophy, adorned.PositionHeld, adorned.MapHeld, ThingPlaceMode.Near);
            Messages.Message(
                "TribalTrophies_AdorningCeremony_Message_CannotSew".Translate(adorned.Named("PAWN"), featherTrophy.TrophyLabel.Named("TROPHY")),
                adorned,
                MessageTypeDefOf.NegativeEvent);
            return false;
        }

        presenter.skills?.Learn(sewing.skill, sewing.skillXp);

        givenText = "TribalTrophies_AdorningCeremony_Letter_SewnOnto".Translate(
            comp.parent.LabelShort.Named("APPAREL"), SewnEmbroideryUtility.SlotLabel(slot).Named("SLOT")).Resolve();
        return true;
    }
}
