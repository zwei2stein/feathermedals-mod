using Verse;

namespace TribalTrophies;

public class SpecialThingFilterWorker_UnadornedTrophy : SpecialThingFilterWorker
{
    public override bool Matches(Thing t) => t is AwardedTrophy { IsAdorned: false };

    public override bool CanEverMatch(ThingDef def) => def.thingClass != null && typeof(AwardedTrophy).IsAssignableFrom(def.thingClass);
}
