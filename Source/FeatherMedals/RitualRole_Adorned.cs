using RimWorld;
using Verse;

namespace TribalTrophies;

public class RitualRole_Adorned : RitualRoleColonist
{
    public const string ROLE_ID = "adorned";
    
    public override bool AppliesToPawn(Pawn pawn, out string reason, TargetInfo selectedTarget, LordJob_Ritual ritual = null, RitualRoleAssignments assignments = null, Precept_Ritual precept = null, bool skipReason = false)
    {
        if (!base.AppliesToPawn(pawn, out reason, selectedTarget, ritual, assignments, precept, skipReason))
            return false;

        if (HonoringWarriorsUtility.ForbidsCeremony(pawn))
        {
            if (!skipReason) reason = "TribalTrophies_AdorningCeremony_RitualDialog_RoleForbiddenByPrecept".Translate(pawn.Named("PAWN"));
            return false;
        }

        if (selectedTarget.Thing is AwardedTrophy trophy && !CanReceive(pawn, trophy))
        {
            if (!skipReason) reason = CannotReceiveKey.Translate(pawn.Named("PAWN"));
            return false;
        }

        return true;
    }

    protected virtual bool CanReceive(Pawn pawn, AwardedTrophy trophy) => AwardedTrophyUtility.CanWearTrophy(pawn, trophy);

    protected virtual string CannotReceiveKey => "TribalTrophies_AdorningCeremony_RitualDialog_RoleCannotBeAdorned";
}