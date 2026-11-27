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

    protected override bool TryGiveTrophy(Pawn adorned, Pawn presenter, AwardedTrophy featherTrophy, out string givenText)
    {
        givenText = null;
        var sewing = featherTrophy.Kind?.clothingSewing;
        var target = sewing == null ? null : SewnEmbroideryUtility.PickSlot(adorned, featherTrophy, adorned, out _);
        if (target == null)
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
