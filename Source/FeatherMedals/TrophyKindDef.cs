using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace TribalTrophies;

// A family of awarded trophies (Feather, Embroidery...)
public class TrophyKindDef : Def
{
    // short name, trophy tab header ("feather")
    public string labelShort;

    // order of kinds in the pawn's trophies tab
    public int uiOrder;

    // ceremony
    public PreceptDef ceremonyPrecept;
    public InteractionDef speechInteraction;
    public ThoughtDef adornedThought;
    public ThoughtDef witnessedThought;
    public TaleDef adornedTale;
    public RulePackDef taleOfHonorRulePack;

    // wording
    public string communityLabel;
    public string honoreeLabel;

    // ideo roles that can present the trophy in the ceremony
    public List<PreceptDef> presenterRoles;

    // title trait
    public TraitDef decoratedTrait;
    public List<int> decoratedThresholds;

    public float honorCeremonyBonus = 0.25f;
    public float honorTrophyQualityBonus = 0.25f;

    // drawing on pawns
    public Type layoutWorkerClass;

    // NPC pawns spawning with this kind, none = never
    public TrophyNpcGeneration npcGeneration;

    // adorned trophies can be sewn onto clothing at a tailoring bench, none = never
    public TrophyClothingSewing clothingSewing;

    [Unsaved] private TrophyLayoutWorker layoutWorkerInt;

    public TrophyLayoutWorker LayoutWorker
    {
        get
        {
            if (layoutWorkerInt == null)
            {
                layoutWorkerInt = (TrophyLayoutWorker)Activator.CreateInstance(layoutWorkerClass);
                layoutWorkerInt.def = this;
            }
            return layoutWorkerInt;
        }
    }

    public static List<TrophyKindDef> AllInUiOrder => field ??=
        DefDatabase<TrophyKindDef>.AllDefsListForReading.OrderBy(kind => kind.uiOrder).ThenBy(kind => kind.defName).ToList();

    public string HonoreeIndefinite => Find.ActiveLanguageWorker.WithIndefiniteArticle(honoreeLabel);

    public string PresenterRolesLabel => field ??=
        string.Join(", ", presenterRoles.Select(role => role.LabelCap.Resolve()));

    public bool IsPresenter(Pawn pawn)
    {
        var role = pawn.Ideo?.GetRole(pawn);
        if (role == null)
            return false;

        return presenterRoles.Contains(role.def);
    }

    // highest degree reached, -1 = none
    public int DecoratedDegreeFor(int trophyCount)
    {
        var degree = -1;
        if (decoratedTrait == null || decoratedThresholds == null)
            return degree;

        for (var i = 0; i < decoratedThresholds.Count; i++)
        {
            if (trophyCount >= decoratedThresholds[i])
                degree = i;
        }
        return degree;
    }

    public override IEnumerable<string> ConfigErrors()
    {
        foreach (var error in base.ConfigErrors())
            yield return error;

        if (ceremonyPrecept == null)
            yield return $"{nameof(ceremonyPrecept)} is missing";
        else if (ceremonyPrecept.ritualPatternBase == null)
            yield return $"{nameof(ceremonyPrecept)} {ceremonyPrecept.defName} has no ritualPatternBase";

        if (speechInteraction == null)
            yield return $"{nameof(speechInteraction)} is missing";
        if (adornedThought == null)
            yield return $"{nameof(adornedThought)} is missing";
        if (witnessedThought == null)
            yield return $"{nameof(witnessedThought)} is missing";
        if (adornedTale == null)
            yield return $"{nameof(adornedTale)} is missing";
        if (taleOfHonorRulePack == null)
            yield return $"{nameof(taleOfHonorRulePack)} is missing";

        if (labelShort.NullOrEmpty())
            yield return $"{nameof(labelShort)} is missing";

        if (communityLabel.NullOrEmpty())
            yield return $"{nameof(communityLabel)} is missing";
        if (honoreeLabel.NullOrEmpty())
            yield return $"{nameof(honoreeLabel)} is missing";

        if (presenterRoles.NullOrEmpty())
            yield return $"{nameof(presenterRoles)} is missing";
        else
        {
            foreach (var role in presenterRoles)
            {
                if (role?.preceptClass == null || !typeof(Precept_Role).IsAssignableFrom(role.preceptClass))
                    yield return $"{nameof(presenterRoles)}: {role?.defName} is not an ideo role";
            }
        }

        if (layoutWorkerClass == null || !typeof(TrophyLayoutWorker).IsAssignableFrom(layoutWorkerClass))
            yield return $"{nameof(layoutWorkerClass)} {layoutWorkerClass} is not a {nameof(TrophyLayoutWorker)}";

        if (npcGeneration != null)
        {
            foreach (var error in npcGeneration.ConfigErrors())
                yield return $"{nameof(npcGeneration)}: {error}";
        }

        if (clothingSewing != null)
        {
            foreach (var error in clothingSewing.ConfigErrors())
                yield return $"{nameof(clothingSewing)}: {error}";
        }

        if (honorCeremonyBonus < 0f)
            yield return $"{nameof(honorCeremonyBonus)} {honorCeremonyBonus} is negative";
        if (honorTrophyQualityBonus < 0f)
            yield return $"{nameof(honorTrophyQualityBonus)} {honorTrophyQualityBonus} is negative";

        foreach (var trophy in DefDatabase<ThingDef>.AllDefsListForReading)
        {
            if (trophy.apparel == null || AwardedTrophyUtility.KindOf(trophy) != this)
                continue;

            var stages = trophy.apparel.developmentalStageFilter;
            if ((stages & DevelopmentalStage.Baby) != 0)
                yield return $"{trophy.defName}: developmentalStageFilter has Baby, babies are never adorned";
            if ((stages & DevelopmentalStage.Child) != 0 && (stages & DevelopmentalStage.Adult) == 0)
                yield return $"{trophy.defName}: developmentalStageFilter has Child without Adult, it must stay wearable when the child grows up";
        }

        if (decoratedTrait != null && decoratedThresholds.NullOrEmpty())
            yield return $"{nameof(decoratedTrait)} {decoratedTrait.defName} has no {nameof(decoratedThresholds)}";

        if (decoratedThresholds != null)
        {
            if (decoratedTrait == null)
                yield return $"{nameof(decoratedThresholds)} without {nameof(decoratedTrait)}";

            for (var i = 0; i < decoratedThresholds.Count; i++)
            {
                if (i > 0 && decoratedThresholds[i] <= decoratedThresholds[i - 1])
                    yield return $"{nameof(decoratedThresholds)} must rise, [{i}] {decoratedThresholds[i]} <= [{i - 1}] {decoratedThresholds[i - 1]}";

                var degree = i;
                if (decoratedTrait?.degreeDatas != null && !decoratedTrait.degreeDatas.Any(d => d.degree == degree))
                    yield return $"{nameof(decoratedThresholds)}[{i}]: trait {decoratedTrait.defName} has no degree {i}";
            }
        }
    }
}

// ThingDef.ConfigErrors runs before our Harmony patches, so awarded trophies are checked once after loading
[StaticConstructorOnStartup]
public static class TrophyKindCheck
{
    static TrophyKindCheck()
    {
        var all = DefDatabase<ThingDef>.AllDefsListForReading;
        for (var i = 0; i < all.Count; i++)
        {
            var def = all[i];
            if (AwardedTrophyUtility.IsAwardedTrophyDef(def) && AwardedTrophyUtility.KindOf(def) == null)
                Log.Error($"Config error in {def.defName}: awarded trophy without {nameof(TrophyExtension)} {nameof(TrophyExtension.kind)}");
        }
    }
}
