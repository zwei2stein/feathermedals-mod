using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace TribalTrophies;

public class RitualOutcomeEffectWorkerAdornTrophy : RitualOutcomeEffectWorker
{
    public RitualOutcomeEffectWorkerAdornTrophy()
    {
    }

    public RitualOutcomeEffectWorkerAdornTrophy(RitualOutcomeEffectDef def) : base(def)
    {
    }

    // normal completion reports 1, an interrupted ritual reports how far it got
    private const float MIN_PROGRESS = 0.99f;

    public override void Apply(float progress, Dictionary<Pawn, int> totalPresence, LordJob_Ritual jobRitual)
    {
        var previous = AwardedTrophyUtility.ApplyingCeremonyAdorning;
        AwardedTrophyUtility.ApplyingCeremonyAdorning = true;
        try { ApplyImpl(progress, totalPresence, jobRitual); }
        finally { AwardedTrophyUtility.ApplyingCeremonyAdorning = previous; }
    }

    private void ApplyImpl(float progress, Dictionary<Pawn, int> totalPresence, LordJob_Ritual jobRitual)
    {
        if (jobRitual.selectedTarget.Thing is not AwardedTrophy featherTrophy) return;
        var adorned = jobRitual.assignments.FirstAssignedPawn(RitualRole_Adorned.ROLE_ID);
        var presenter = jobRitual.assignments.FirstAssignedPawn("leader");
        if (adorned == null || presenter == null) return;

        if (Prefs.DevMode)
            Log.Message($"[TribalTrophies] Apply progress={progress:F3}");
        
        // Interrupted (raid, leader down...) or participants gone: no adorning, the trophy stays as it was
        if (progress < MIN_PROGRESS)
            return;

        if (featherTrophy.Destroyed)
        {
            Messages.Message(
                "TribalTrophies_AdorningCeremony_Message_TrophyLost".Translate(adorned.Named("PAWN")),
                adorned,
                MessageTypeDefOf.NegativeEvent);
            return;
        }

        if (adorned.Dead || adorned.Destroyed || presenter.Dead
            || adorned.apparel == null || adorned.story == null)
            return;

        GiveTrophy(new AdorningContext(adorned, presenter, featherTrophy, totalPresence.Keys.ToList(), jobRitual.Map, jobRitual.selectedTarget));
    }

    protected class AdorningContext(Pawn adorned, Pawn presenter, AwardedTrophy trophy, List<Pawn> attendees, Map map, TargetInfo target)
    {
        public readonly Pawn adorned = adorned;
        public readonly Pawn presenter = presenter;
        public readonly AwardedTrophy trophy = trophy;
        public readonly List<Pawn> attendees = attendees;
        public readonly Map map = map;
        public readonly TargetInfo target = target;
    }

    protected virtual void GiveTrophy(AdorningContext context)
    {
        if (TryGiveTrophy(context.adorned, context.presenter, context.trophy, out var givenText))
            CompleteAdorning(context, givenText);
    }

    protected void CompleteAdorning(AdorningContext context, string givenText)
    {
        var featherTrophy = context.trophy;
        var adorned = context.adorned;
        var presenter = context.presenter;

        featherTrophy.adornedBy = new RememberedPawn(presenter);
        featherTrophy.adorned = EventTime.Now(context.map);

        TrophyCeremonyLedger.Instance?.Record(featherTrophy.adorned.tick);

        var attendees = AdorningQuality.CountAttendees(context.attendees, adorned);
        var totalColonists = AdorningQuality.CountPossibleAttendees(context.map, adorned);
        var roomImpressiveness = AdorningQuality.GetRoomImpressiveness(context.target);
        var trophyQualityBonus = AdorningQuality.GetTrophyQualityBonus(featherTrophy);
        
        var qualityScore = AdorningQuality.GetQualityScore(
            attendees,
            totalColonists,
            roomImpressiveness,
            featherTrophy.HasTale,
            trophyQualityBonus);
        
        var stageIndex = AdorningQuality.GetStageIndex(qualityScore);
        var qualityLabel = AdorningQuality.GetQualityLabel(stageIndex);

        featherTrophy.ceremonyQuality = stageIndex;

        var kind = featherTrophy.Kind;

        var memory = (Thought_Memory)ThoughtMaker.MakeThought(kind.adornedThought, stageIndex);
        adorned.needs?.mood?.thoughts.memories.TryGainMemory(memory);

        foreach (var pawn in context.attendees)
        {
            if (pawn == adorned) continue;
            pawn.needs?.mood?.thoughts.memories.TryGainMemory(kind.witnessedThought);
        }

        if (TribalTrophiesMod.Settings.TrophyDynamicTraits)
        {
            RitualOutcomeTraitUtility.UpdateDecoratedTrait(adorned, featherTrophy);
            RitualOutcomeTraitUtility.GiveRandomTrait(adorned, featherTrophy);
        }

        TrophyHonorUtility.AwardHonor(adorned, featherTrophy, stageIndex);
        
        var letterLabel = "TribalTrophies_AdorningCeremony_Letter_Label".Translate(featherTrophy.TrophyLabel.Named("TROPHY"));
        var letterText = "TribalTrophies_AdorningCeremony_Letter_Adorned".Translate(
            adorned.Named("PAWN"),
            featherTrophy.TrophyLabel.Named("TROPHY"),
            presenter.Named("PRESENTER"));
        if (!givenText.NullOrEmpty())
        {
            letterText += "\n\n";
            letterText += givenText;
        }
        letterText += "\n\n";
        letterText += "TribalTrophies_AdorningCeremony_Letter_Attendance"
            .Translate(adorned.Named("PAWN"), qualityLabel.Named("QUALITY"), attendees.Named("ATTENDEES"), kind.communityLabel.Named("COMMUNITY"));
            
        if (featherTrophy.HasTale)
        {
            letterText += "\n\n";
            letterText += "TribalTrophies_AdorningCeremony_Letter_Tale".Translate(featherTrophy.tale);
        }
        
        var traitText = featherTrophy.GetTraitChangeText();
        if (!traitText.NullOrEmpty())
        {
            letterText += "\n\n";
            letterText += traitText;
        }

        var honorText = featherTrophy.GetHonorGrantedText();
        if (!honorText.NullOrEmpty())
        {
            letterText += "\n\n";
            letterText += honorText.Colorize(TrophyUIStyle.PaleGoldColor);
        }

        Find.LetterStack.ReceiveLetter(
            label: letterLabel,
            text: letterText,
            LetterDefOf.PositiveEvent,
            lookTargets: adorned
        );

        TaleRecorder.RecordTale(kind.adornedTale, presenter, adorned);

        Find.WindowStack.Add(new Dialog_TrophyAdorned(featherTrophy));
    }

    protected virtual bool TryGiveTrophy(Pawn adorned, Pawn presenter, AwardedTrophy featherTrophy, out string givenText)
    {
        givenText = null;
        if (!AwardedTrophyUtility.CanWearTrophy(adorned, featherTrophy))
        {
            Messages.Message(
                "TribalTrophies_AdorningCeremony_Message_CannotWear".Translate(adorned.Named("PAWN"), featherTrophy.TrophyLabel.Named("TROPHY")),
                adorned,
                MessageTypeDefOf.NegativeEvent);
            return false;
        }

        if (presenter.carryTracker?.CarriedThing == featherTrophy)
            presenter.carryTracker.innerContainer.Remove(featherTrophy);

        adorned.apparel.Wear(featherTrophy, false, TribalTrophiesMod.Settings.LockTrophyUponAdorning);
        
        if (!adorned.apparel.Wearing(featherTrophy))
        {
            if (!featherTrophy.Spawned && featherTrophy.holdingOwner == null)
                GenPlace.TryPlaceThing(featherTrophy, adorned.PositionHeld, adorned.MapHeld, ThingPlaceMode.Near);
            Messages.Message(
                "TribalTrophies_AdorningCeremony_Message_CannotWear".Translate(adorned.Named("PAWN"), featherTrophy.TrophyLabel.Named("TROPHY")),
                adorned,
                MessageTypeDefOf.NegativeEvent);
            return false;
        }

        featherTrophy.SetAdornedPawn(adorned);
        return true;
    }
}