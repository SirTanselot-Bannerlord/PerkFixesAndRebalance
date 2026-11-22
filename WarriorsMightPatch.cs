using HarmonyLib;
using SandBox.GameComponents;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace PerkFixesAndRebalance
{
    /// <summary>
    /// Warrior's Might is +20% melee damage, but NavalAgentApplyDamageModel only adds it while
    /// Mission.IsNavalBattle is set. Land battles use the sandbox amplification (the naval model calls it
    /// first, then skips this perk), so the same factor is applied here and not at sea.
    /// </summary>
    [HarmonyPatch(typeof(SandboxAgentApplyDamageModel), nameof(SandboxAgentApplyDamageModel.ApplyDamageAmplifications))]
    internal static class WarriorsMightLandPatch
    {
        private static void Postfix(ref AttackInformation attackInformation, ref float __result)
        {
            if (!PerkChanges.WarriorsMightOnLand)
            {
                return;
            }

            Mission mission = Mission.Current;
            if (mission == null || mission.IsNavalBattle)
            {
                return;
            }

            PerkObject perk = PerkChanges.WarriorsMight;
            WeaponComponentData weapon = attackInformation.AttackerWeapon.CurrentUsageItem;
            if (perk == null || weapon == null || !weapon.IsMeleeWeapon)
            {
                return;
            }

            CharacterObject attacker = (attackInformation.IsAttackerAgentMount
                ? attackInformation.AttackerRiderAgentCharacter
                : attackInformation.AttackerAgentCharacter) as CharacterObject;
            if (attacker != null && attacker.GetPerkValue(perk))
            {
                __result *= 1f + perk.PrimaryBonus;
            }
        }
    }
}
