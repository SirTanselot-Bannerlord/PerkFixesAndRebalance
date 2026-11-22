using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Helpers;
using SandBox.GameComponents;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace PerkFixesAndRebalance
{
    /// <summary>
    /// Vandal's armor penetration is two-handed only for heroes. Regular troops keep the vanilla bonus on every
    /// attack, which is what RBM's troop perks need. Both strike models apply it inside CalculateAdjustedArmorForBlow,
    /// and the naval model calls the Sandbox model first, so the flag is saved and restored for nesting.
    /// </summary>
    [HarmonyPatch]
    internal static class ArmorPenetrationScopePatch
    {
        [ThreadStatic] internal static bool SuppressVandal;

        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(SandboxStrikeMagnitudeModel), nameof(SandboxStrikeMagnitudeModel.CalculateAdjustedArmorForBlow));

            Type naval = AccessTools.TypeByName("NavalDLC.GameComponents.NavalStrikeMagnitudeModel");
            MethodInfo navalMethod = naval == null ? null : AccessTools.DeclaredMethod(naval, "CalculateAdjustedArmorForBlow");
            if (navalMethod != null)
            {
                yield return navalMethod;
            }
        }

        private static void Prefix(WeaponComponentData weaponComponent, out bool __state)
        {
            __state = SuppressVandal;
            SuppressVandal = PerkChanges.RestrictedVandal != null && weaponComponent?.RelevantSkill != DefaultSkills.TwoHanded;
        }

        private static void Finalizer(bool __state)
        {
            SuppressVandal = __state;
        }

        internal static bool IsSuppressed(PerkObject perk)
        {
            return SuppressVandal && perk != null && perk == PerkChanges.RestrictedVandal;
        }
    }

    [HarmonyPatch(typeof(PerkHelper), nameof(PerkHelper.AddPerkBonusForCharacter))]
    internal static class ArmorPenetrationCharacterBonusPatch
    {
        private static bool Prefix(PerkObject perk, CharacterObject character, bool isPrimaryBonus)
        {
            return !(isPrimaryBonus && ArmorPenetrationScopePatch.IsSuppressed(perk)
                && (character == null || character.IsHero));
        }
    }

    [HarmonyPatch(typeof(PerkHelper), nameof(PerkHelper.AddPerkBonusFromCaptain))]
    internal static class ArmorPenetrationCaptainBonusPatch
    {
        private static bool Prefix(PerkObject perk)
        {
            return !ArmorPenetrationScopePatch.IsSuppressed(perk);
        }
    }
}
