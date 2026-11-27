using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace TribalTrophies;

[StaticConstructorOnStartup]
public class Dialog_ChooseEmbroiderySlot : Window
{
    private const float RowHeight = 44f;
    private const float RowGap = 2f;
    private const float IconSize = 36f;
    private const float TitleHeight = 36f;

    private readonly AwardedTrophy trophy;
    private readonly List<SewnEmbroideryUtility.SlotOption> options;
    private readonly SewnEmbroideryUtility.SlotOption presenterChoice;
    private readonly Action<SewnEmbroideryUtility.SlotOption> onChosen;
    private bool chosen;
    private Vector2 scrollPosition;

    public Dialog_ChooseEmbroiderySlot(AwardedTrophy trophy, List<SewnEmbroideryUtility.SlotOption> options,
        SewnEmbroideryUtility.SlotOption presenterChoice, Action<SewnEmbroideryUtility.SlotOption> onChosen)
    {
        this.trophy = trophy;
        this.options = options;
        this.presenterChoice = presenterChoice;
        this.onChosen = onChosen;
        forcePause = true;
        doCloseX = true;
        closeOnCancel = true;
        closeOnClickedOutside = false;
        absorbInputAroundWindow = true;
    }

    // presenter's choice plus every option
    private float ListHeight => (options.Count) * (RowHeight + RowGap);

    public override Vector2 InitialSize => new(480f, Mathf.Min(600f, TitleHeight + ListHeight + Margin * 2f + 10f));

    public override void DoWindowContents(Rect inRect)
    {
        using (new TextBlock(GameFont.Medium))
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, TitleHeight),
                "TribalTrophies_AdorningCeremony_SlotDialog_Title".Translate(trophy.TrophyLabel.Named("TROPHY")));

        var outRect = new Rect(inRect.x, inRect.y + TitleHeight, inRect.width, inRect.height - TitleHeight);
        var viewRect = new Rect(0f, 0f, outRect.width - 16f, ListHeight);
        Widgets.BeginScrollView(outRect, ref scrollPosition, viewRect);

        var curY = 0f;
        foreach (var option in options)
        {
            var isPresentersChoice = presenterChoice == option;
            DrawRow(new Rect(0f, curY, viewRect.width, RowHeight), option, isPresentersChoice);
            curY += RowHeight + RowGap;
        }

        Widgets.EndScrollView();
    }

    private void DrawRow(Rect rect, SewnEmbroideryUtility.SlotOption option, bool isPresenterChoice)
    {
        if (isPresenterChoice)
        {
            Widgets.DrawHighlightSelected(rect);
            TooltipHandler.TipRegion(rect, "TribalTrophies_AdorningCeremony_SlotDialog_PresenterChoiceTip".Translate());
        }
        else if (option.Poor)
        {
            GUI.DrawTexture(rect, SolidColorMaterials.NewSolidColorTexture(TrophyUIStyle.MercilessGizmoTint));
            TooltipHandler.TipRegion(rect, "TribalTrophies_AdorningCeremony_SlotDialog_PoorTip".Translate());
        }
        else
            Widgets.DrawLightHighlight(rect);
        
        Widgets.DrawHighlightIfMouseover(rect);

        var apparel = option.Apparel;
        var iconRect = new Rect(rect.x + 4f, rect.y + (rect.height - IconSize) / 2f, IconSize, IconSize);
        Widgets.ThingIcon(iconRect, apparel);
        
        var textRect = new Rect(iconRect.xMax + 8f, rect.y, rect.width - (iconRect.xMax + 12f), rect.height);
        var apparelLabel = GenLabel.ThingLabel(apparel.def, apparel.Stuff).CapitalizeFirst();
        var slotLabel = SewnEmbroideryUtility.SlotLabel(option.Slot);
        var label = (isPresenterChoice
            ? "TribalTrophies_AdorningCeremony_SlotDialog_PresenterChoice"
            : "TribalTrophies_AdorningCeremony_SlotDialog_Option").Translate(apparelLabel.Named("APPAREL"), slotLabel.Named("SLOT"));

        using (new TextBlock(TextAnchor.UpperLeft))
            Widgets.Label(new Rect(textRect.x, textRect.y + 3f, textRect.width, 22f), label.Resolve().Truncate(textRect.width));
        using (new TextBlock(GameFont.Tiny, TextAnchor.UpperLeft))
        {
            GUI.color = ColoredText.SubtleGrayColor;
            Widgets.Label(new Rect(textRect.x, textRect.y + 24f, textRect.width, 18f), Details(apparel).Truncate(textRect.width));
            GUI.color = Color.white;
        }

        if (Widgets.ButtonInvisible(rect))
            Choose(option);
    }

    // quality, durability, tainted
    private static string Details(Apparel apparel)
    {
        var parts = new List<string>();
        if (apparel.TryGetQuality(out var quality))
            parts.Add(quality.GetLabel());
        if (apparel.def.useHitPoints)
            parts.Add("TribalTrophies_AdorningCeremony_SlotDialog_HitPoints".Translate(
                ((float)apparel.HitPoints / apparel.MaxHitPoints).ToStringPercent().Named("HP")));
        if (apparel.WornByCorpse)
            parts.Add("TribalTrophies_AdorningCeremony_SlotDialog_Tainted".Translate());
        return parts.ToCommaList().CapitalizeFirst();
    }

    private void Choose(SewnEmbroideryUtility.SlotOption option)
    {
        if (chosen)
            return;
        chosen = true;
        Close();
        onChosen(option);
    }

    public override void PostClose()
    {
        base.PostClose();
        if (chosen)
            return;
        chosen = true;
        onChosen(presenterChoice);
    }
}
