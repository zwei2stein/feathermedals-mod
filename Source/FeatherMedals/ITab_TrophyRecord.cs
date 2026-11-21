using System.Collections.Generic;
using Verse;

namespace TribalTrophies;

public class ITab_TrophyRecord : ITab_TrophyRows
{
    public ITab_TrophyRecord() : base("TribalTrophies_Trophy_TrophyTab_Label")
    {
    }

    // the selected trophy, or the embroidery a rug is made of
    private AwardedTrophy SelTrophy => SelThing as AwardedTrophy ?? (SelThing as Building_EmbroideryRug)?.Embroidery;
    
    private CompSewnEmbroideries SelSewn => (SelThing as ThingWithComps)?.GetComp<CompSewnEmbroideries>();

    protected override List<ITrophyRecordRow> Rows()
    {
        var rows = new List<ITrophyRecordRow>();

        var sewn = SelSewn;
        if (sewn != null)
        {
            foreach (var (_, embroidery) in sewn.Sewn)
                rows.Add(new FeatherTrophyRecordDrawer(embroidery, verbose: true));
            return rows;
        }

        var featherTrophy = SelTrophy;
        if (featherTrophy == null)
            return rows;

        // adorned: the record of its ceremony; not yet adorned: what it may do
        if (featherTrophy.IsAdorned)
            rows.Add(new FeatherTrophyRecordDrawer(featherTrophy, verbose: true));
        else
            rows.Add(new AwardedTrophyDetailDrawer(featherTrophy));
        return rows;
    }

    protected override string Header(int rowCount)
    {
        var trophy = SelTrophy;
        if (trophy == null && SelSewn != null)
        {
            foreach (var (_, embroidery) in SelSewn.Sewn)
            {
                trophy = embroidery;
                break;
            }
        }
        return trophy?.Kind?.labelShort.CapitalizeFirst();
    }
}