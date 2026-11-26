using System.Linq;
using UnityEngine;
using Verse;

namespace TribalTrophies;

// not yet adorned feather trophy,
// possibly with tale,
// with potential effects like trait changes that are yet to be realized
// but no adorning ceremony details (it did not happen yet)
public class AwardedTrophyDetailDrawer : ITrophyRecordRow
{
    private readonly AwardedTrophy _trophy;
    private readonly string _tale;

    public AwardedTrophyDetailDrawer(AwardedTrophy trophy) : this(trophy, trophy.tale)
    {
    }

    // tale being written, shown instead of the saved one
    public AwardedTrophyDetailDrawer(AwardedTrophy trophy, string tale)
    {
        this._trophy = trophy;
        this._tale = tale;
    }

    private string GetAdornableStagesLine()
    {
        if (!ModsConfig.BiotechActive || _trophy.IsAdorned)
            return null;

        var stages = _trophy.def.apparel?.developmentalStageFilter ?? DevelopmentalStage.Adult;
        if (stages == DevelopmentalStage.Adult)
            return null;

        return "TribalTrophies_Trophy_Common_AdornableStages".Translate(
            stages.ToCommaList(true).Colorize(TrophyUIStyle.BiotechColor).Named("STAGES")).Resolve();
    }

    public float Height(float width) => Layout(new Rect(0f, 0f, width, 0f), false);

    public void Draw(Rect rect) => Layout(rect, true);

    private float Layout(Rect rect, bool draw)
    {
        var curY = rect.y;

        // Feather trophy icon, centered
        var iconSize = TrophyUIStyle.DetailIconSize;
        if (draw)
        {
            var iconRect = new Rect(rect.x + (rect.width - iconSize) / 2f, curY, iconSize, iconSize);
            Widgets.ThingIcon(iconRect, _trophy);
        }
        curY += iconSize + TrophyUIStyle.DetailIconGap;

        // Feather trophy name, centered
        var description = _trophy.def.description;
        var hasDescription = !description.NullOrEmpty();
        UIHelper.LayoutLine(_trophy.TrophyLabel, GameFont.Medium, Color.white, TextAnchor.MiddleCenter, rect, ref curY, draw,
            gapAfter: hasDescription ? TrophyUIStyle.DetailLineGap : TrophyUIStyle.DetailSectionGap);

        // Description, muted, centered
        if (hasDescription)
            UIHelper.LayoutLine(description, GameFont.Tiny, TrophyUIStyle.MutedColor, TextAnchor.MiddleCenter, rect, ref curY, draw,
                gapAfter: TrophyUIStyle.DetailSectionGap);

        // tale, gold, centered
        if (!_tale.NullOrEmpty())
        {
            if (draw)
                AwardedTrophyUI.DrawTale(_tale, rect, ref curY);
            else
                curY += AwardedTrophyUI.TaleHeight(_tale, rect.width);
        }
        // Stat bonuses, green, centered
        var statLines = UIHelper.StatOffsetLines(_trophy.def).ToList();
        if (statLines.Count > 0)
        {
            if (draw)
                UIHelper.DrawCompactLines(statLines, TrophyUIStyle.GreenColor, TextAnchor.MiddleCenter, rect, ref curY);
            else
                curY += UIHelper.CompactLinesHeight(statLines, rect.width);
            curY += TrophyUIStyle.BlockGap;
        }
        
        if (!_trophy.IsAdorned)
        {
            var honor = _trophy.GetHonorOnAdorningLabel();
            if (honor != null)
            {
                if (draw)
                    UIHelper.DrawCompactLine(honor, TrophyUIStyle.PaleGoldColor, TextAnchor.MiddleCenter, rect, ref curY);
                else
                    curY += UIHelper.CompactLineHeight(honor, rect.width);
                curY += TrophyUIStyle.BlockGap;
            }
        }
        
        // Trait effects, centered
        if (TribalTrophiesMod.Settings.TrophyDynamicTraits && !_trophy.IsAdorned)
        {
            var traitLines = _trophy.GetTraitChanceLabels().ToList();
            if (traitLines.Count > 0)
            {
                if (draw)
                    UIHelper.DrawCompactLines(traitLines, TrophyUIStyle.MutedColor, TextAnchor.MiddleCenter, rect, ref curY);
                else
                    curY += UIHelper.CompactLinesHeight(traitLines, rect.width);
                curY += TrophyUIStyle.BlockGap;
            }
        }

        var craftsmanship = _trophy.GetCraftsmanshipLabel();
        if (craftsmanship != null)
            UIHelper.LayoutLine(craftsmanship, GameFont.Tiny, TrophyUIStyle.MutedColor, TextAnchor.MiddleCenter, rect, ref curY, draw,
                gapAfter: TrophyUIStyle.DetailLineGap);

        var stagesLine = GetAdornableStagesLine();
        if (stagesLine != null)
            UIHelper.LayoutLine(stagesLine, GameFont.Tiny, TrophyUIStyle.MutedColor, TextAnchor.MiddleCenter, rect, ref curY, draw,
                gapAfter: TrophyUIStyle.DetailLineGap);

        Text.Font = GameFont.Small;
        Text.Anchor = TextAnchor.UpperLeft;
        GUI.color = Color.white;
        return curY - rect.y;
    }
}
