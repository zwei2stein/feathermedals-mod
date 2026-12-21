using System.Collections.Generic;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace TribalTrophies;

// Adorned trophies of a kind can be sewn onto clothing, at a tailoring bench, see TrophyKindDef.clothingSewing.
public class TrophyClothingSewing
{
    public WorkTypeDef workType;
    public SkillDef skill;

    public int sewTicks = 1500;
    public int unstitchTicks = 600;
    public float skillXp = 100f;

    public float apparelScoreOffset = 1f;

    public EffecterDef effecter;
    public SoundDef sound;

    // adorning ceremony that sews the trophy onto the honoree's clothing; none = only the worn ceremony
    public PreceptDef ceremonyPrecept;

    // clothing picked last: tainted, below this share of hit points, or this quality or worse
    public float poorHitPoints = 0.5f;
    public QualityCategory poorQuality = QualityCategory.Poor;

    public IEnumerable<string> ConfigErrors()
    {
        if (workType == null)
            yield return $"{nameof(workType)} is missing";
        if (skill == null)
            yield return $"{nameof(skill)} is missing";
        if (sewTicks <= 0)
            yield return $"{nameof(sewTicks)} {sewTicks} must be positive";
        if (unstitchTicks <= 0)
            yield return $"{nameof(unstitchTicks)} {unstitchTicks} must be positive";
        if (skillXp < 0f)
            yield return $"{nameof(skillXp)} {skillXp} is negative";
        if (ceremonyPrecept != null && ceremonyPrecept.ritualPatternBase == null)
            yield return $"{nameof(ceremonyPrecept)} {ceremonyPrecept.defName} has no ritualPatternBase";
        if (poorHitPoints < 0f || poorHitPoints > 1f)
            yield return $"{nameof(poorHitPoints)} {poorHitPoints} must be between 0 and 1";
    }
}

public enum EmbroiderySlot
{
    Front,
    Back
}

// Clothing that accepts sewn trophies: which slots it has and where they are drawn.
// front/back are for unstyled clothing; styled clothing uses its styles entry, see PropsFor.
public class EmbroiderySewnToClothing : DefModExtension
{
    public EmbroiderySlotProperties front;
    public EmbroiderySlotProperties back;

    public List<EmbroiderySlotStyle> styles;

    // Slot definition, taking into account item style if any.
    public EmbroiderySlotProperties PropsFor(EmbroiderySlot slot, ThingStyleDef style)
    {
        if (style == null)
            return BasePropsFor(slot);

        var entry = EntryFor(style);
        if (entry != null)
            return entry.PropsFor(slot) ?? (entry.inheritDefault ? BasePropsFor(slot) : null);
        return style.wornGraphicPath.NullOrEmpty() ? BasePropsFor(slot) : null;
    }

    public bool HasSlot(EmbroiderySlot slot, ThingStyleDef style) => PropsFor(slot, style) != null;

    // the slot comes from the style's own entry, not from front/back
    public bool HasOwnStyleSlot(EmbroiderySlot slot, ThingStyleDef style) => style != null && EntryFor(style)?.PropsFor(slot) != null;

    private EmbroiderySlotProperties BasePropsFor(EmbroiderySlot slot) => slot == EmbroiderySlot.Front ? front : back;

    private EmbroiderySlotStyle EntryFor(ThingStyleDef style)
    {
        if (styles == null)
            return null;
        
        for (var i = 0; i < styles.Count; i++)
        {
            if (styles[i].style == style)
                return styles[i];
        }
        return null;
    }

    public bool HasEntryFor(ThingStyleDef style) => EntryFor(style) != null;

    public override IEnumerable<string> ConfigErrors()
    {
        foreach (var error in base.ConfigErrors())
            yield return error;

        if (!AnySlot())
            yield return $"no slot, needs {nameof(front)} and/or {nameof(back)}, here or in {nameof(styles)}";

        foreach (var error in SlotErrors(front, nameof(front)))
            yield return error;
        foreach (var error in SlotErrors(back, nameof(back)))
            yield return error;

        if (styles == null)
            yield break;
        
        for (var i = 0; i < styles.Count; i++)
        {
            var entry = styles[i];
            if (entry.style == null)
            {
                yield return $"{nameof(styles)}: entry {i} has no {nameof(EmbroiderySlotStyle.style)}";
                continue;
            }

            var name = $"{nameof(styles)} {entry.style.defName}";
            for (var j = 0; j < i; j++)
            {
                if (styles[j].style == entry.style)
                {
                    yield return $"{name}: listed more than once";
                    break;
                }
            }
            foreach (var error in SlotErrors(entry.front, $"{name} {nameof(front)}"))
                yield return error;
            foreach (var error in SlotErrors(entry.back, $"{name} {nameof(back)}"))
                yield return error;
        }
    }

    private bool AnySlot()
    {
        if (front != null || back != null)
            return true;
        if (styles == null)
            return false;
        foreach (var entry in styles)
        {
            if (entry.front != null || entry.back != null)
                return true;
        }
        return false;
    }

    private static IEnumerable<string> SlotErrors(EmbroiderySlotProperties props, string name)
    {
        if (props == null)
            yield break;
        foreach (var error in props.ConfigErrors())
            yield return $"{name}: {error}";
    }
}

public class EmbroiderySlotStyle
{
    public ThingStyleDef style;
    public bool inheritDefault;
    public EmbroiderySlotProperties front;
    public EmbroiderySlotProperties back;

    public EmbroiderySlotProperties PropsFor(EmbroiderySlot slot) => slot == EmbroiderySlot.Front ? front : back;
}

// size and place of a sewn trophy, offset from the body center (body mesh units, y unused)
public class EmbroiderySlotProperties
{
    public float scale = 1f;
    public Vector3 offset;

    // body types that need their own size or place
    public List<EmbroiderySlotBodyType> bodyTypes;

    public float ScaleFor(BodyTypeDef bodyType) => BodyTypeOf(bodyType)?.scale ?? scale;

    public Vector3 OffsetFor(BodyTypeDef bodyType) => BodyTypeOf(bodyType)?.offset ?? offset;

    public float RotationFor(BodyTypeDef bodyType) => BodyTypeOf(bodyType)?.rotation ?? 0f;

    private EmbroiderySlotBodyType BodyTypeOf(BodyTypeDef bodyType)
    {
        if (bodyTypes == null || bodyType == null)
            return null;
        for (var i = 0; i < bodyTypes.Count; i++)
        {
            if (bodyTypes[i].bodyType == bodyType)
                return bodyTypes[i];
        }
        return null;
    }

    public IEnumerable<string> ConfigErrors()
    {
        if (scale <= 0f)
            yield return $"{nameof(scale)} {scale} must be positive";
        if (bodyTypes == null)
            yield break;
        foreach (var entry in bodyTypes)
        {
            if (entry.bodyType == null)
                yield return $"{nameof(bodyTypes)}: {nameof(EmbroiderySlotBodyType.bodyType)} is missing";
            if (entry.scale is <= 0f)
                yield return $"{nameof(bodyTypes)}: {entry.bodyType?.defName} {nameof(EmbroiderySlotBodyType.scale)} {entry.scale} must be positive";
        }
    }
}

public class EmbroiderySlotBodyType
{
    public BodyTypeDef bodyType;
    public float? scale;
    public Vector3? offset;
    public float rotation;
}

public class EmbroiderySewingBenchExtension : DefModExtension
{
}

public class CompProperties_SewnEmbroideries : CompProperties
{
    public CompProperties_SewnEmbroideries()
    {
        compClass = typeof(CompSewnEmbroideries);
    }
}

public class CompSewnEmbroideries : ThingComp, IThingHolder
{
    private ThingOwner<Thing> innerContainer;
    private AwardedTrophy front;
    private AwardedTrophy back;
    private bool biocodedBySewing;

    private AwardedTrophy pendingEmbroidery;
    private EmbroiderySlot pendingSlot;

    public CompSewnEmbroideries()
    {
        innerContainer = new ThingOwner<Thing>(this);
    }

    public EmbroiderySewnToClothing Extension => field ??= parent.def.GetModExtension<EmbroiderySewnToClothing>();

    private CompBiocodable Biocode => parent.GetComp<CompBiocodable>();

    public AwardedTrophy EmbroideryIn(EmbroiderySlot slot) => slot == EmbroiderySlot.Front ? front : back;

    public bool HasSlot(EmbroiderySlot slot) => Extension?.HasSlot(slot, parent.StyleDef) ?? false;

    public bool AnySewn => front != null || back != null;

    public IEnumerable<(EmbroiderySlot slot, AwardedTrophy embroidery)> Sewn
    {
        get
        {
            if (front != null)
                yield return (EmbroiderySlot.Front, front);
            if (back != null)
                yield return (EmbroiderySlot.Back, back);
        }
    }

    public ThingOwner GetDirectlyHeldThings() => innerContainer;

    public void GetChildHolders(List<IThingHolder> outChildren)
    {
        ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());
    }

    public bool CanSew(AwardedTrophy embroidery, EmbroiderySlot slot) =>
        embroidery is { IsAdorned: true } && CanSewFor(embroidery, slot, embroidery.AdornedPawn.Pawn);

    public bool CanSewFor(AwardedTrophy embroidery, EmbroiderySlot slot, Pawn owner)
    {
        if (embroidery == null || !HasSlot(slot) || EmbroideryIn(slot) != null)
            return false;
        if (embroidery.Kind?.clothingSewing == null)
            return false;

        // biocoded to a living honoree only; adult, nothing is sewn onto clothing for children
        if (owner == null || owner.Dead || owner.Discarded || !owner.DevelopmentalStage.Adult())
            return false;

        var biocode = Biocode;
        if (biocode == null || biocode.Biocoded && biocode.CodedPawn != owner)
            return false;

        foreach (var (_, other) in Sewn)
        {
            if (other.AdornedPawn?.Pawn != owner)
                return false;
        }
        return true;
    }

    public void Sew(AwardedTrophy embroidery, EmbroiderySlot slot)
    {
        if (!CanSew(embroidery, slot))
            return;

        if (embroidery.Spawned)
            embroidery.DeSpawn();
        else
            embroidery.holdingOwner?.Remove(embroidery);
        if (!innerContainer.TryAdd(embroidery, canMergeWithExistingStacks: false))
            return;

        if (slot == EmbroiderySlot.Front)
            front = embroidery;
        else
            back = embroidery;

        var biocode = Biocode;
        if (!biocode.Biocoded)
        {
            biocode.CodeFor(embroidery.AdornedPawn.Pawn);
            biocodedBySewing = true;
        }

        RefreshWearerGraphics();
    }

    private void RefreshWearerGraphics()
    {
        if (parent is Apparel { Wearer: { } wearer })
            wearer.Drawer.renderer.SetAllGraphicsDirty();
    }

    // taken out of the clothing, not placed anywhere; null = slot was empty
    public AwardedTrophy Unstitch(EmbroiderySlot slot)
    {
        var embroidery = EmbroideryIn(slot);
        if (embroidery == null)
            return null;

        innerContainer.Remove(embroidery);
        if (slot == EmbroiderySlot.Front)
            front = null;
        else
            back = null;

        if (!AnySewn && biocodedBySewing)
        {
            Biocode?.UnCode();
            biocodedBySewing = false;
        }

        RefreshWearerGraphics();
        return embroidery;
    }

    public void SetPending(AwardedTrophy embroidery, EmbroiderySlot slot)
    {
        pendingEmbroidery = embroidery;
        pendingSlot = slot;
    }

    public EmbroiderySlot TakePending(out AwardedTrophy embroidery)
    {
        embroidery = pendingEmbroidery;
        pendingEmbroidery = null;
        return pendingSlot;
    }

    public override void PostDestroy(DestroyMode mode, Map previousMap)
    {
        base.PostDestroy(mode, previousMap);
        innerContainer.ClearAndDestroyContents();
        front = null;
        back = null;
    }

    public override float CompGetSpecialApparelScoreOffset()
    {
        var offset = 0f;
        foreach (var (_, embroidery) in Sewn)
            offset += embroidery.Kind?.clothingSewing?.apparelScoreOffset ?? 0f;
        return offset;
    }

    public override string CompInspectStringExtra()
    {
        if (!AnySewn)
            return null;

        var sb = new StringBuilder();
        foreach (var (slot, embroidery) in Sewn)
        {
            if (sb.Length > 0)
                sb.AppendLine();
            sb.Append("TribalTrophies_Embroidery_Sewing_Inspect_Slot".Translate(
                SewnEmbroideryUtility.SlotLabel(slot).CapitalizeFirst().Named("SLOT"),
                embroidery.LabelCap.Named("EMBROIDERY")).Resolve());
        }
        return sb.ToString();
    }

    public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn pawn)
    {
        
        var clothing = this.parent;
        if (!clothing.Spawned || pawn?.workSettings == null || !pawn.RaceProps.Humanlike)
            yield break;

        foreach (var slot in SewnEmbroideryUtility.SewSlots)
    {
            var candidates = new List<AwardedTrophy>();
            foreach (var trophy in SewnEmbroideryUtility.CandidatesOnMap(clothing.Map))
            {
                if (this.CanSew(trophy, slot))
                    candidates.Add(trophy);
            }
            if (candidates.Count == 0)
                continue;

            var label = "TribalTrophies_Embroidery_Sewing_Sew_Label".Translate(
                clothing.LabelShort.Named("APPAREL"), SewnEmbroideryUtility.SlotLabel(slot).Named("SLOT")).Resolve().CapitalizeFirst();
            var reason = SewnEmbroideryUtility.PawnReason(pawn, candidates[0].Kind.clothingSewing, clothing, out var bench);
            if (reason != null)
            {
                yield return new FloatMenuOption($"{label}: {reason}", null, clothing.def);
                continue;
            }

            var slotLocal = slot;
            yield return new FloatMenuOption(label + "...", () =>
                Find.WindowStack.Add(new FloatMenu(SewnEmbroideryUtility.SewCandidateOptions(this, pawn, bench, slotLocal, candidates))), clothing.def);
        }

        // unstitch: one option per filled slot
        foreach (var (slot, embroidery) in this.Sewn)
        {
            var label = "TribalTrophies_Embroidery_Sewing_Unstitch_Label".Translate(
                embroidery.LabelShort.Named("EMBROIDERY"), SewnEmbroideryUtility.SlotLabel(slot).Named("SLOT")).Resolve().CapitalizeFirst();
            var sewing = embroidery.Kind?.clothingSewing;
            if (sewing == null)
                continue;

            var reason = SewnEmbroideryUtility.PawnReason(pawn, sewing, clothing, out var bench);
            if (reason != null)
            {
                yield return new FloatMenuOption($"{label}: {reason}", null, embroidery.def);
                continue;
    }

            var slotLocal = slot;
            yield return FloatMenuUtility.DecoratePrioritizedTask(new FloatMenuOption(label, () =>
            {
                this.SetPending(null, slotLocal);
                SewnEmbroideryUtility.OrderJob(pawn, TribalTrophiesDefOf.TribalTrophies_Embroidery_Job_Unstitch, bench, clothing, null);
            }, embroidery.def), pawn, clothing);
        }
    }

    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
        if (!DebugSettings.godMode || !parent.Spawned)
            yield break;

        yield return new Command_Action
        {
            defaultLabel = "DEV: Sew embroidery",
            action = () => Find.WindowStack.Add(new FloatMenu(SewnEmbroideryUtility.InstantSewOptions(this)))
        };

        if (AnySewn)
        {
            yield return new Command_Action
            {
                defaultLabel = "DEV: Unstitch embroidery",
                action = () => Find.WindowStack.Add(new FloatMenu(SewnEmbroideryUtility.InstantUnstitchOptions(this)))
            };
        }
    }

    // dev mode: log the final values after fiddling with rendering as XML
    public override IEnumerable<Gizmo> CompGetWornGizmosExtra()
    {
        if (!Prefs.DevMode || !AnySewn || parent is not Apparel { Wearer: { } wearer })
            yield break;

        yield return new Command_Action
        {
            defaultLabel = "DEV: Log embroidery placement",
            action = () => SewnEmbroideryDebugTools.LogFor(this, wearer)
        };
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Deep.Look(ref innerContainer, "innerContainer", this);
        Scribe_References.Look(ref front, "front");
        Scribe_References.Look(ref back, "back");
        Scribe_Values.Look(ref biocodedBySewing, "biocodedBySewing");
        Scribe_References.Look(ref pendingEmbroidery, "pendingEmbroidery");
        Scribe_Values.Look(ref pendingSlot, "pendingSlot");

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            innerContainer ??= new ThingOwner<Thing>(this);
            // a slot can only hold what is really inside
            if (front != null && !innerContainer.Contains(front))
                front = null;
            if (back != null && !innerContainer.Contains(back))
                back = null;
        }
    }
}

public class CompPawnSewnEmbroideries : ThingComp
{
    public override float GetStatOffset(StatDef stat)
    {
        if (SewnEmbroideryUtility.SewableApparelDefs.Count == 0 || parent is not Pawn pawn)
            return 0f;
        var worn = pawn.apparel?.WornApparel;
        if (worn == null)
            return 0f;

        var offset = 0f;
        for (var i = 0; i < worn.Count; i++)
        {
            if (!SewnEmbroideryUtility.SewableApparelDefs.Contains(worn[i].def))
                continue;
            var comp = worn[i].GetComp<CompSewnEmbroideries>();
            if (comp == null)
                continue;

            var front = comp.EmbroideryIn(EmbroiderySlot.Front);
            if (front != null)
                offset += StatWorker.StatOffsetFromGear(front, stat);
            var back = comp.EmbroideryIn(EmbroiderySlot.Back);
            if (back != null)
                offset += StatWorker.StatOffsetFromGear(back, stat);
        }
        return offset;
    }

    public override void GetStatsExplanation(StatDef stat, StringBuilder sb, string whitespace = "")
    {
        var header = false;
        foreach (var embroidery in SewnEmbroideryUtility.SewnOnWorn(parent as Pawn))
        {
            var offset = StatWorker.StatOffsetFromGear(embroidery, stat);
            if (Mathf.Approximately(offset, 0f))
                continue;

            if (!header)
            {
                sb.AppendLine(whitespace + "TribalTrophies_Embroidery_Sewing_StatsReport_Sewn".Translate());
                header = true;
            }
            var style = stat.finalizeEquippedStatOffset ? stat.toStringStyle : stat.ToStringStyleUnfinalized;
            sb.AppendLine($"{whitespace}    {embroidery.LabelCap}: {offset.ToStringByStyle(style, ToStringNumberSense.Offset)}");
        }
    }
}

[StaticConstructorOnStartup]
public static class SewnEmbroideryInjector
{
    static SewnEmbroideryInjector()
    {
        var tabType = typeof(ITab_TrophyRecord);
        var tab = InspectTabManager.GetSharedInstance(tabType);
        var knownStyles = Prefs.DevMode ? KnownStylesByDef() : null;

        foreach (var def in DefDatabase<ThingDef>.AllDefsListForReading)
        {
            var extension = def.GetModExtension<EmbroiderySewnToClothing>();
            if (extension == null)
                continue;

            if (!def.IsApparel)
            {
                Log.Error($"Config error in {def.defName}: {nameof(EmbroiderySewnToClothing)} on a thing that is not apparel");
                continue;
            }

            def.comps ??= new List<CompProperties>();
            if (!HasComp(def, typeof(CompSewnEmbroideries)))
                def.comps.Add(new CompProperties_SewnEmbroideries());
            // biocoded by sewing, never by wearing
            if (!HasComp(def, typeof(CompBiocodable)))
                def.comps.Add(new CompProperties_Biocodable { biocodeOnEquip = false });

            def.inspectorTabs ??= new List<System.Type>();
            def.inspectorTabsResolved ??= new List<InspectTabBase>();
            if (!def.inspectorTabs.Contains(tabType))
                def.inspectorTabs.Add(tabType);
            if (!def.inspectorTabsResolved.Contains(tab))
                def.inspectorTabsResolved.Add(tab);

            SewnEmbroideryUtility.SewableApparelDefs.Add(def);
            if (Prefs.DevMode)
                LogStyles(def, extension, knownStyles);
        }

        if (SewnEmbroideryUtility.SewableApparelDefs.Count == 0)
            return;

        foreach (var def in DefDatabase<ThingDef>.AllDefsListForReading)
        {
            if (def.race is not { Humanlike: true })
                continue;
            def.comps ??= new List<CompProperties>();
            if (!HasComp(def, typeof(CompPawnSewnEmbroideries)))
                def.comps.Add(new CompProperties { compClass = typeof(CompPawnSewnEmbroideries) });
        }
    }

    private static bool HasComp(ThingDef def, System.Type compClass)
    {
        foreach (var comp in def.comps)
        {
            if (comp.compClass != null && compClass.IsAssignableFrom(comp.compClass))
                return true;
        }
        return false;
    }

    // dev mode: every style the clothing can get must have a styles entry, an empty one counts (= no slots)
    private static void LogStyles(ThingDef def, EmbroiderySewnToClothing extension,
        Dictionary<ThingDef, HashSet<ThingStyleDef>> knownStyles)
    {
        HashSet<ThingStyleDef> styles = null;
        knownStyles?.TryGetValue(def, out styles);
        if (styles == null || styles.Count == 0)
        {
            Log.Message($"[TribalTrophies] {def.defName} accepts sewn embroideries, no styles found.");
            return;
        }

        var names = new List<string>();
        foreach (var style in styles)
            names.Add($"{style.defName} ({(extension.HasEntryFor(style) ? "entry" : "no entry")})");
        Log.Message($"[TribalTrophies] {def.defName} accepts sewn embroideries, styles: {string.Join(", ", names)}.");

        foreach (var style in styles)
        {
            if (extension.HasEntryFor(style))
                continue;
            
            var fallback = style.wornGraphicPath.NullOrEmpty() ? "default slots" : "no slots";
            Log.Warning($"[TribalTrophies] {def.defName}: style {style.defName} has no embroidery configuration, add a styles entry (empty = no slots); until then: {fallback}.");
        }
    }

    private static Dictionary<ThingDef, HashSet<ThingStyleDef>> KnownStylesByDef()
    {
        var result = new Dictionary<ThingDef, HashSet<ThingStyleDef>>();

        void Add(ThingDef def, ThingStyleDef style)
        {
            if (def == null || style == null)
                return;
            
            if (!result.TryGetValue(def, out var set))
                result[def] = set = new HashSet<ThingStyleDef>();
            
            set.Add(style);
        }

        foreach (var category in DefDatabase<StyleCategoryDef>.AllDefsListForReading)
        {
            if (category.thingDefStyles == null)
                continue;
            
            foreach (var thingDefStyle in category.thingDefStyles)
                Add(thingDefStyle.ThingDef, thingDefStyle.StyleDef);
        }

        foreach (var def in DefDatabase<ThingDef>.AllDefsListForReading)
        {
            if (def.randomStyle == null)
                continue;
            
            foreach (var chance in def.randomStyle)
                Add(def, chance.StyleDef);
        }

        foreach (var kind in DefDatabase<PawnKindDef>.AllDefsListForReading)
        {
            if (kind.specificApparelRequirements == null)
                continue;
            
            foreach (var requirement in kind.specificApparelRequirements)
                Add(requirement.ApparelDef, requirement.StyleDef);
        }

        return result;
    }
}
