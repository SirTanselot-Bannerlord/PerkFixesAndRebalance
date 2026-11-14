using System.Collections.Generic;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Localization;

namespace PerkFixesAndRebalance
{
    /// <summary>
    /// Adds the troop-mask line under each effect on the character perk tooltip. The effect sentence stays as it is.
    /// Land, sea, and reduced-at-sea stay vanilla's environment line.
    /// </summary>
    [HarmonyPatch(typeof(CampaignUIHelper), nameof(CampaignUIHelper.GetPerkEffectText))]
    internal static class TroopMaskTooltipPatch
    {
        private const TroopUsageFlags Infantry =
            TroopUsageFlags.OnFoot | TroopUsageFlags.Melee | TroopUsageFlags.OneHandedUser
            | TroopUsageFlags.ShieldUser | TroopUsageFlags.TwoHandedUser | TroopUsageFlags.PolearmUser;

        private const TroopUsageFlags RangedFormation =
            TroopUsageFlags.OnFoot | TroopUsageFlags.Ranged | TroopUsageFlags.BowUser
            | TroopUsageFlags.ThrownUser | TroopUsageFlags.CrossbowUser;

        private const TroopUsageFlags Cavalry =
            TroopUsageFlags.Mounted | TroopUsageFlags.Melee | TroopUsageFlags.OneHandedUser
            | TroopUsageFlags.ShieldUser | TroopUsageFlags.TwoHandedUser | TroopUsageFlags.PolearmUser;

        private const TroopUsageFlags HorseArchers =
            TroopUsageFlags.Mounted | TroopUsageFlags.Ranged | TroopUsageFlags.BowUser
            | TroopUsageFlags.ThrownUser | TroopUsageFlags.CrossbowUser;

        private const TroopUsageFlags CavalryWeapons =
            TroopUsageFlags.OneHandedUser | TroopUsageFlags.ShieldUser | TroopUsageFlags.TwoHandedUser | TroopUsageFlags.PolearmUser;

        private const TroopUsageFlags HorseArcherWeapons =
            TroopUsageFlags.BowUser | TroopUsageFlags.ThrownUser | TroopUsageFlags.CrossbowUser;

        private const TroopUsageFlags WeaponBits =
            CavalryWeapons | TroopUsageFlags.BowUser | TroopUsageFlags.ThrownUser | TroopUsageFlags.CrossbowUser;

        private static void Postfix(PerkObject perk, List<TooltipProperty> __result)
        {
            if (perk == null || __result == null)
            {
                return;
            }

            int searchFrom = 0;
            InsertLines(__result, ref searchFrom, perk.PrimaryRole, perk.PrimaryDescription, perk.PrimaryTroopUsageMask);
            InsertLines(__result, ref searchFrom, perk.SecondaryRole, perk.SecondaryDescription, perk.SecondaryTroopUsageMask);
        }

        private static void InsertLines(List<TooltipProperty> rows, ref int searchFrom, PartyRole role, TextObject description, TroopUsageFlags mask)
        {
            if (role == PartyRole.None || description == null)
            {
                return;
            }

            List<string> lines = LinesFor(mask);
            if (lines.Count == 0)
            {
                return;
            }

            string descriptionText = description.ToString();
            for (int i = searchFrom; i < rows.Count; i++)
            {
                if (rows[i].TextHeight != 0 || rows[i].ValueLabel != descriptionText)
                {
                    continue;
                }

                int insertAt = i + 1;
                if (insertAt < rows.Count && rows[insertAt].TextHeight < 0 && !string.IsNullOrEmpty(rows[insertAt].ValueLabel))
                {
                    insertAt++;
                }

                foreach (string line in lines)
                {
                    rows.Insert(insertAt, new TooltipProperty("", line, -1));
                    insertAt++;
                }

                searchFrom = insertAt;
                return;
            }
        }

        private static List<string> LinesFor(TroopUsageFlags mask)
        {
            var lines = new List<string>();
            if (mask == TroopUsageFlags.Undefined || mask == TroopUsageFlags.Any)
            {
                return lines;
            }

            if (mask == Infantry)
            {
                lines.Add(new TextObject("{=PFx_Tag_Infantry}Infantry only").ToString());
                return lines;
            }

            if (mask == RangedFormation)
            {
                lines.Add(new TextObject("{=PFx_Tag_Ranged}Ranged only").ToString());
                return lines;
            }

            if (mask == Cavalry)
            {
                lines.Add(new TextObject("{=PFx_Tag_Cavalry}Cavalry only").ToString());
                return lines;
            }

            if (mask == HorseArchers)
            {
                lines.Add(new TextObject("{=PFx_Tag_HorseArchers}Horse archers only").ToString());
                return lines;
            }

            bool onFoot = Has(mask, TroopUsageFlags.OnFoot);
            bool mounted = Has(mask, TroopUsageFlags.Mounted);
            bool melee = Has(mask, TroopUsageFlags.Melee);
            bool ranged = Has(mask, TroopUsageFlags.Ranged);
            bool stance = false;
            TroopUsageFlags impliedWeapons = 0;

            if (mounted && !onFoot && melee && !ranged)
            {
                lines.Add(new TextObject("{=PFx_Tag_Cavalry}Cavalry only").ToString());
                impliedWeapons = CavalryWeapons;
                stance = true;
            }
            else if (mounted && !onFoot && ranged && !melee)
            {
                lines.Add(new TextObject("{=PFx_Tag_HorseArchers}Horse archers only").ToString());
                impliedWeapons = HorseArcherWeapons;
                stance = true;
            }
            else if (mounted && !onFoot)
            {
                lines.Add(new TextObject("{=PFx_Tag_Mounted}Mounted only").ToString());
                stance = true;
            }
            else if (onFoot && !mounted)
            {
                lines.Add(new TextObject("{=PFx_Tag_OnFoot}On foot only").ToString());
                stance = true;
            }

            if (!stance && melee && !ranged)
            {
                lines.Add(new TextObject("{=PFx_Tag_Melee}Melee only").ToString());
            }
            else if (!stance && ranged && !melee)
            {
                lines.Add(new TextObject("{=PFx_Tag_Ranged}Ranged only").ToString());
            }

            TroopUsageFlags weapons = mask & WeaponBits;
            if (weapons == 0 || (impliedWeapons != 0 && weapons == impliedWeapons))
            {
                return lines;
            }

            AddWeapon(lines, weapons, TroopUsageFlags.OneHandedUser, "{=PFx_Tag_OneHanded}1-Handed only");
            AddWeapon(lines, weapons, TroopUsageFlags.TwoHandedUser, "{=PFx_Tag_TwoHanded}2-Handed only");
            AddWeapon(lines, weapons, TroopUsageFlags.PolearmUser, "{=PFx_Tag_Polearm}Polearm only");
            AddWeapon(lines, weapons, TroopUsageFlags.BowUser, "{=PFx_Tag_Bow}Bow only");
            AddWeapon(lines, weapons, TroopUsageFlags.ThrownUser, "{=PFx_Tag_Thrown}Thrown only");
            AddWeapon(lines, weapons, TroopUsageFlags.CrossbowUser, "{=PFx_Tag_Crossbow}Crossbow only");
            AddWeapon(lines, weapons, TroopUsageFlags.ShieldUser, "{=PFx_Tag_Shield}Shield only");
            return lines;
        }

        private static void AddWeapon(List<string> lines, TroopUsageFlags weapons, TroopUsageFlags bit, string text)
        {
            if (Has(weapons, bit))
            {
                lines.Add(new TextObject(text).ToString());
            }
        }

        private static bool Has(TroopUsageFlags mask, TroopUsageFlags bit) => (mask & bit) == bit;
    }
}
