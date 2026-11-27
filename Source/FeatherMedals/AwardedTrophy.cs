using System.Collections.Generic;
using System.Text;
using RimWorld;
using Verse;
using Verse.AI.Group;

namespace TribalTrophies
{
    public class AwardedTrophy : Apparel
    {
        public RememberedPawn AdornedPawn => adornedPawn;
            
        public string tale;
        public int ceremonyQuality = -1; // -1 = not yet adorned
        public RememberedPawn adornedBy;
        
        public EventTime adorned; // null = not yet adorned

        private RememberedPawn adornedPawn; // null = not yet adorned, see SetAdornedPawn

        public TraitDef addedTrait = null;
        public int addedTraitDegree = 0;
        public TraitDef removedTrait = null;
        public int removedTraitDegree = 0;
        public int decoratedDegree = -1; // Decorated trait degree, -1 = unchanged

        public int honorGranted; // honor gained in the ceremony, 0 = none.
        public Faction honorGrantedFaction; // with this faction

        public TrophyKindDef Kind => field ??= AwardedTrophyUtility.KindOf(def);
            
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref tale, "tale");
            Scribe_Values.Look(ref ceremonyQuality, "ceremonyQuality", -1);
            Scribe_Deep.Look(ref adornedBy, "adornedBy");
            
            Scribe_Deep.Look(ref adorned, "adorned");
            Scribe_Deep.Look(ref adornedPawn, "adornedPawn");

            Scribe_Defs.Look(ref addedTrait, "addedTrait");
            Scribe_Values.Look(ref addedTraitDegree, "addedTraitDegree", 0);
            Scribe_Defs.Look(ref removedTrait, "removedTrait");
            Scribe_Values.Look(ref removedTraitDegree, "removedTraitDegree", 0);
            Scribe_Values.Look(ref decoratedDegree, "decoratedDegree", -1);

            Scribe_Values.Look(ref honorGranted, "honorGranted", 0);
            Scribe_References.Look(ref honorGrantedFaction, "honorGrantedFaction");
        }

        private void OpenTaleDialog()
        {
            Find.WindowStack.Add(new Dialog_WriteTale(this));
        }

        public bool HasTale => !tale.NullOrEmpty();

        public bool IsAdorned => adornedPawn != null;

        public bool IsOwnedBy(Pawn pawn) => pawn != null && adornedPawn?.Pawn == pawn;

        // the one place a trophy gets its owner; biocode mirrors it so vanilla Wear keeps everyone else out
        public void SetAdornedPawn(Pawn pawn)
        {
            adornedPawn = new RememberedPawn(pawn);
            GetComp<CompBiocodable>()?.CodeFor(pawn);

            if (Prefs.DevMode)
                Log.Message($"[TribalTrophies] Biocoded {TrophyLabel} to {pawn.LabelShort}");
        }

        public override string LabelNoCount
        {
            get
            {
                if (!IsAdorned) return base.LabelNoCount;

                // vanilla thing label: style, quality, hit points, worn by corpse
                var cleanLabel = GenLabel.ThingLabel(this, 1);
                if (AllComps != null)
                {
                    foreach (var comp in AllComps)
                    {
                        if (comp is CompBiocodable) continue;
                        cleanLabel = comp.TransformLabel(cleanLabel);
                    }
                }
                return "TribalTrophies_Trophy_Misc_AdornedLabel".Translate(
                    adornedPawn.ShortName.Named("PAWN"),
                    cleanLabel.Named("TROPHY")).Resolve();
            }
        }
            
        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (var gizmo in base.GetGizmos())
                yield return gizmo;

            var adornCeremonyGizmo = new Command_Action
            {
                defaultLabel = "TribalTrophies_AdorningCeremony_Common_CeremonyLabel".Translate(),
                defaultDesc = "TribalTrophies_AdorningCeremony_Gizmo_CeremonyDesc".Translate(Kind.HonoreeIndefinite.Named("HONOREE")),
                icon = this.def.uiIcon, 
                action = ChooseAdorningCeremony
            };
            
            // first failing reason wins
            if (IsAdorned)
                adornCeremonyGizmo.Disable("TribalTrophies_AdorningCeremony_Gizmo_DisabledAlreadyAdorned".Translate());
            else if (IsCeremonyInProgress())
                adornCeremonyGizmo.Disable("TribalTrophies_AdorningCeremony_Common_CeremonyInProgress".Translate());
            else if (!Spawned)
                adornCeremonyGizmo.Disable("TribalTrophies_AdorningCeremony_Gizmo_DisabledNotOnGround".Translate());
            else if (!ColonyHasPresenter(out _))
                adornCeremonyGizmo.Disable("TribalTrophies_AdorningCeremony_Gizmo_DisabledRequiresPresenter".Translate(Kind.PresenterRolesLabel.Named("SPEAKERS")));
            
            yield return adornCeremonyGizmo;
                
            var taleGizmo = new Command_Action
            {
                defaultLabel = !HasTale ? "TribalTrophies_AdorningCeremony_Gizmo_WriteTale".Translate() : "TribalTrophies_AdorningCeremony_Gizmo_EditTale".Translate(),
                defaultDesc = "TribalTrophies_AdorningCeremony_Gizmo_TaleDesc".Translate(),
                icon = TrophyTextures.TaleIcon,
                action = OpenTaleDialog
            };

            // the tale is part of the ceremony, it is fixed once the trophy is adorned
            if (IsAdorned)
                taleGizmo.Disable("TribalTrophies_AdorningCeremony_Gizmo_DisabledTaleLocked".Translate());
                
            yield return taleGizmo;
        }

        private bool IsCeremonyInProgress()
        {
            var lords = (Map ?? MapHeld)?.lordManager.lords;
            if (lords == null)
                return false;
            
            for (var i = 0; i < lords.Count; i++)
            {
                if (lords[i].LordJob is LordJob_Ritual ritual && ritual.selectedTarget.Thing == this)
                    return true;
            }
            return false;
        }

        private bool ColonyHasPresenter(out Pawn result) => ColonyHasPresenter(false, out result);

        private bool ColonyHasPresenter(bool tailor, out Pawn result)
        {
            result = null;
            if (this.Map == null) return false;
            foreach (var p in this.Map.mapPawns.FreeColonistsSpawned)
            {
                if (Kind.IsPresenter(p) && !HonoringWarriorsUtility.ForbidsCeremony(p)
                    && (!tailor || !p.WorkTypeIsDisabled(Kind.clothingSewing.workType)))
                {
                    result = p;
                    return true; 
                }
            }
            return false;
        }
            
        public string TrophyLabel
        {
            get
            {
                var cleanLabel = GenLabel.ThingLabel(this.def, this.Stuff, 1);
                return cleanLabel.CapitalizeFirst(this.def);
            }
        }

        private void ChooseAdorningCeremony()
        {
            var sewingPrecept = Kind.clothingSewing?.ceremonyPrecept;
            if (sewingPrecept == null)
            {
                StartTrophyAdorningRitual(Kind.ceremonyPrecept, false);
                return;
            }

            var sewLabel = "TribalTrophies_AdorningCeremony_Gizmo_OptionSew".Translate();
            var sewOption = ColonyHasPresenter(true, out _)
                ? new FloatMenuOption(sewLabel, () => StartTrophyAdorningRitual(sewingPrecept, true))
                : new FloatMenuOption(sewLabel + ": " + "TribalTrophies_AdorningCeremony_Gizmo_DisabledRequiresTailor".Translate(
                    Kind.PresenterRolesLabel.Named("SPEAKERS"), Kind.clothingSewing.workType.gerundLabel.Named("WORK")), null);

            Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>
            {
                new("TribalTrophies_AdorningCeremony_Gizmo_OptionWear".Translate(), () => StartTrophyAdorningRitual(Kind.ceremonyPrecept, false)),
                sewOption
            }));
        }

        private void StartTrophyAdorningRitual(PreceptDef precept, bool sewing)
        {
            if (!ColonyHasPresenter(sewing, out Pawn presenter)) return;
            var pattern = precept.ritualPatternBase;

            var safeMap = this.Map ?? this.MapHeld;
            if (safeMap == null) return;

            var ritualTarget = new TargetInfo(this);

            // A real precept: it lives, and is saved, in the ideo, so the running ritual can find it again after a reload
            var ritual = GetCeremonyPrecept(presenter.Ideo, precept);
            var ceremonyName = sewing
                ? "TribalTrophies_AdorningCeremony_Common_CeremonySewingLabel".Translate()
                : "TribalTrophies_AdorningCeremony_Common_CeremonyLabel".Translate();
            
            Dialog_BeginRitual.PawnFilter filter = (pawn, voluntary, allowOtherIdeos) => pawn.GetLord() == null;
                
            Dialog_BeginRitual.ActionCallback startAction = delegate (RitualRoleAssignments assignments)
            {
                // the dialog can sit open while another one is confirmed
                if (IsCeremonyInProgress())
                {
                    Messages.Message("TribalTrophies_AdorningCeremony_Common_CeremonyInProgress".Translate(), MessageTypeDefOf.RejectInput, false);
                    return false;
                }

                // TryExecuteOn returns silently when blocked, so check first and keep the dialog open
                var blocker = ritual.behavior.CanStartRitualNow(ritualTarget, ritual, forcedForRole: assignments.ForcedRolesForReading);
                if (!blocker.NullOrEmpty())
                {
                    Messages.Message(blocker, ritualTarget, MessageTypeDefOf.RejectInput, false);
                    return false;
                }

                // vanilla start: pulls pawns out of voluntary lords, ends jobs, makes the lord, PreparePawns, ResetCompDatas
                ritual.behavior.TryExecuteOn(ritualTarget, null, ritual, null, assignments, true);

                // still sewn when only poor clothing takes it, but the player should know
                if (sewing && assignments.FirstAssignedPawn(RitualRole_Adorned.ROLE_ID) is { } honoree
                    && SewnEmbroideryUtility.PickSlot(honoree, this, honoree, out var poorOnly) != null && poorOnly)
                {
                    Messages.Message(
                        "TribalTrophies_AdorningCeremony_Message_PoorClothingOnly".Translate(honoree.Named("PAWN"), TrophyLabel.Named("TROPHY")),
                        honoree,
                        MessageTypeDefOf.CautionInput,
                        false);
                }
                return true;
            };

            var outcomeDef = pattern.ritualOutcomeEffect;

            Find.WindowStack.Add(new Dialog_BeginRitual(
                ritualLabel: ceremonyName,
                ritual: ritual,       
                target: ritualTarget,     
                map: safeMap,             
                action: startAction,      
                organizer: null,
                obligation: null,         
                filter: filter,
                okButtonText: "TribalTrophies_AdorningCeremony_RitualDialog_Begin".Translate(),
                requiredPawns: null,
                forcedForRole: null,
                outcomeDef        
            ));
        }
        
        private static Precept_Ritual GetCeremonyPrecept(Ideo ideo, PreceptDef def)
        {
            if (ideo.GetPrecept(def) is Precept_Ritual existing)
                return existing;

            // game not reloaded since the mod was added, do what vanilla does on load
            var created = (Precept_Ritual)PreceptMaker.MakePrecept(def);
            ideo.AddPrecept(created, init: true, fillWith: def.ritualPatternBase);
            return created;
        }

        public string GetAdornedByLabel()
        {
            if (adornedBy == null)
                return null;
            return "TribalTrophies_AdorningCeremony_Common_AdornedBy".Translate(adornedBy.Name.Named("PAWN"));
        }
        
        public string GetCraftsmanshipLabel()
        {
            if (!this.TryGetQuality(out var quality))
                return null;
            return "TribalTrophies_Trophy_Common_Craftsmanship".Translate(
                quality.GetLabel().CapitalizeFirst().Named("QUALITY")).Resolve();
        }

        public string GetAdornedDateLabel()
        {
            return adorned?.DateLabel;
        }

        public string GetAddedTraitLabel(bool terse = false)
        {
            if (addedTrait == null)
                return null;
            return TraitChangeLabel("TribalTrophies_AdorningCeremony_Common_TraitAdded_Short", "TribalTrophies_AdorningCeremony_Common_TraitGained",
                addedTrait.DataAtDegree(addedTraitDegree).label, terse);
        }

        public string GetRemovedTraitLabel(bool terse = false)
        {
            if (removedTrait == null)
                return null;
            return TraitChangeLabel("TribalTrophies_AdorningCeremony_Common_TraitRemoved_Short", "TribalTrophies_AdorningCeremony_Common_TraitShed",
                removedTrait.DataAtDegree(removedTraitDegree).label, terse);
        }
        
        public string GetDecoratedTraitLabel(bool terse = false)
        {
            var trait = Kind.decoratedTrait;
            if (decoratedDegree < 0 || trait == null)
                return null;
            // Decorated degrees are titles, capitalized in full sentences too
            return TraitChangeLabel("TribalTrophies_AdorningCeremony_Common_TraitAdded_Short", "TribalTrophies_AdorningCeremony_Common_DecoratedGained",
                trait.DataAtDegree(decoratedDegree).label.CapitalizeFirst(), terse);
        }

        private string TraitChangeLabel(string shortKey, string fullKey, string traitLabel, bool terse)
        {
            if (terse || !IsAdorned)
                return shortKey.Translate(traitLabel.CapitalizeFirst().Named("TRAIT")).CapitalizeFirst().Resolve();
            return fullKey.Translate(AdornedPawn.ShortName.Named("PAWN"), traitLabel.Named("TRAIT")).Resolve();
        }

        public IEnumerable<string> GetTraitChanceLabels()
        {
            var ext = def.GetModExtension<TrophyExtension>();
            if (ext == null)
                yield break;

            var chanceMultiplier = RitualOutcomeTraitUtility.GetTrophyTraitChanceMultiplier(this);
            foreach (var change in ext.TraitChanges())
            {
                var key = change.Operation == TrophyTraitOperation.Add
                    ? "TribalTrophies_AdorningCeremony_Common_MayGrantTrait"
                    : "TribalTrophies_AdorningCeremony_Common_MayRemoveTrait";
                yield return key.Translate(
                    change.Entry.Label.CapitalizeFirst().Named("TRAIT"),
                    (change.Entry.chance * chanceMultiplier).ToStringPercent().Named("CHANCE")).Resolve();
            }
        }

        public string GetTraitChangeText()
        {
            var lines = new List<string>();
            if (this.decoratedDegree >= 0) lines.Add(GetDecoratedTraitLabel());
            if (this.addedTrait != null) lines.Add(GetAddedTraitLabel());
            if (this.removedTrait != null) lines.Add(GetRemovedTraitLabel());
            return lines.Count == 0 ? null : string.Join("\n", lines);
        }

        public string GetHonorOnAdorningLabel()
        {
            var honor = TrophyHonorUtility.BaseHonor(this);
            
            if (honor <= 0)
                return null;

            // the faction that would give it, a hostile one is shown too
            var toBeGranted = TrophyHonorUtility.FindHonorFaction(TrophyHonorUtility.HonorFactionDef(this), allowHostile: true);

            // vanilla relation colors, hostile is red; no such faction in this world: the def's name
            var factionName = toBeGranted != null
                ? toBeGranted.Name.Colorize(toBeGranted.PlayerRelationKind.GetColor())
                : TrophyHonorUtility.HonorFactionDef(this)?.LabelCap.Resolve();

            return "TribalTrophies_AdorningCeremony_Common_HonorOnAdorning".Translate(
                HonorNumberColored(honor).Named("HONOR"),
                (factionName ?? "").Named("FACTION")).Resolve();
        }

        public string GetHonorGrantedLabel()
        {
            if (honorGranted <= 0)
                return null;

            return "TribalTrophies_AdorningCeremony_Common_HonorGranted".Translate(
                HonorNumberColored(honorGranted).Named("HONOR"),
                (HonorGrantedFactionNameColored() ?? "").Named("FACTION")).Resolve();
        }

        // the rest of an honor line is TrophyUIStyle.PaleGoldColor, set by whoever draws it
        private static string HonorNumberColored(int honor) => honor.ToString().Colorize(TrophyUIStyle.GoldColor);

        // in the faction's own color; faction gone: the def's name
        private string HonorGrantedFactionNameColored()
        {
            return honorGrantedFaction != null
                ? honorGrantedFaction.Name.Colorize(honorGrantedFaction.Color)
                : TrophyHonorUtility.HonorFactionDef(this)?.LabelCap.Resolve();
        }

        public string GetHonorGrantedText()
        {
            if (honorGranted <= 0 || !IsAdorned || honorGrantedFaction == null)
                return null;

            var text = "TribalTrophies_AdorningCeremony_Letter_Honor".Translate(
                AdornedPawn.ShortName.Named("PAWN"),
                HonorNumberColored(honorGranted).Named("HONOR"),
                HonorGrantedFactionNameColored().Named("FACTION")).Resolve();

            var baseHonor = TrophyHonorUtility.BaseHonor(this);
            if (honorGranted != baseHonor)
            {
                var key = honorGranted > baseHonor
                    ? "TribalTrophies_AdorningCeremony_Letter_HonorRaised"
                    : "TribalTrophies_AdorningCeremony_Letter_HonorLowered";
                text += " " + key.Translate(baseHonor.Named("BASE")).Resolve();
            }
            return text;
        }

        public override IEnumerable<StatDrawEntry> SpecialDisplayStats()
        {
            foreach (StatDrawEntry specialDisplayStat in base.SpecialDisplayStats())
                yield return specialDisplayStat;
            
            var ext = def.GetModExtension<TrophyExtension>();

            if (ext != null)
            {
                if (TribalTrophiesMod.Settings.TrophyDynamicTraits)
                {
                    foreach (var change in ext.TraitChanges())
                    {
                        var grants = change.Operation == TrophyTraitOperation.Add;
                        // info card shows higher priority first: grants above removals
                        yield return new StatDrawEntry(
                            StatCategoryDefOf.Apparel,
                            (string)(grants ? "TribalTrophies_Trophy_InfoCard_MayGrant" : "TribalTrophies_Trophy_InfoCard_MayRemove").Translate(),
                            change.Entry.Label.CapitalizeFirst(),
                            (string)(grants ? "TribalTrophies_Trophy_InfoCard_MayGrant_Desc" : "TribalTrophies_Trophy_InfoCard_MayRemove_Desc").Translate(change.Entry.Label.Named("TRAIT")),
                            grants ? 3753 : 3752);
                    }
                }
            }
        }
        
        public override string GetInspectString()
        {
            var sb = new StringBuilder(base.GetInspectString());
            
            if (IsAdorned)
            {
                if (sb.Length > 0) sb.AppendLine();
                sb.Append("TribalTrophies_AdorningCeremony_Common_Honoring".Translate(adornedPawn.Name.Named("PAWN")));
            }

            if (adornedBy != null)
            {
                if (sb.Length > 0) sb.AppendLine();
                sb.Append(GetAdornedByLabel());
            }

            // Date
            var dateLabel = GetAdornedDateLabel();
            if (dateLabel != null)
            {
                if (sb.Length > 0) sb.AppendLine();
                sb.Append("TribalTrophies_AdorningCeremony_Inspect_AdornedOn".Translate(dateLabel.Named("DATE")));
            }

            // Ceremony quality
            if (ceremonyQuality >= 0)
            {
                if (sb.Length > 0) sb.AppendLine();
                sb.Append("TribalTrophies_AdorningCeremony_Inspect_CeremonyQuality".Translate(
                    AdorningQuality.GetQualityLabel(ceremonyQuality).CapitalizeFirst().Named("QUALITY")));
            }

            if (HasTale)
            {
                if (sb.Length > 0)
                    sb.AppendLine();
                sb.Append($"\"{tale}\"");
            }

            return sb.ToString();
        }

    }
}