using HarmonyLib;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace PerkFixesAndRebalance
{
    /// <summary>
    /// The clan leader's +30% cavalry volunteer rate. Vanilla passes the secondary flag into
    /// AddPerkBonusForTown, and that helper only knows the governor, so a governor who has the perk
    /// applies the -50% garrison wage number to the volunteer chance instead.
    /// </summary>
    [HarmonyPatch(typeof(PerkHelper), nameof(PerkHelper.AddPerkBonusForTown))]
    internal static class CavalryTacticsVolunteerPatch
    {
        private static bool Prefix(PerkObject perk, Town town, ref ExplainedNumber bonuses, ref bool __result)
        {
            if (perk == null || perk != DefaultPerks.Riding.CavalryTactics)
            {
                return true;
            }

            // Garrison wages go through CalculatePartialGarrisonWageReduction, not this helper.
            Hero leader = town?.Owner?.Settlement?.OwnerClan?.Leader;
            if (leader != null && leader.GetPerkValue(perk))
            {
                if (perk.PrimaryIncrementType == EffectIncrementType.AddFactor)
                {
                    bonuses.AddFactor(perk.PrimaryBonus, perk.Name);
                }
                else if (perk.PrimaryIncrementType == EffectIncrementType.Add)
                {
                    bonuses.Add(perk.PrimaryBonus, perk.Name);
                }

                __result = true;
            }
            else
            {
                __result = false;
            }

            return false;
        }
    }
}
