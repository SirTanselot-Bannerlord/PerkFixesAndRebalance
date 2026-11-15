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
            InsertLines(__result, ref searchFrom, perk.PrimaryRole, perk.PrimaryTroopUsageMask);
            InsertLines(__result, ref searchFrom, perk.SecondaryRole, perk.SecondaryTroopUsageMask);
        }

        /// <summary>
        /// Walks the vanilla layout (role → description → optional environment) instead of matching
        /// description.ToString(), which can miss after other patches or VALUE formatting drift.
        /// </summary>
        private static void InsertLines(List<TooltipProperty> rows, ref int searchFrom, PartyRole role, TroopUsageFlags mask)
        {
            if (role == PartyRole.None)
            {
                return;
            }

            string phrase = PhraseFor(mask);
            if (phrase == null)
            {
                return;
            }

            for (int i = searchFrom; i < rows.Count; i++)
            {
                if (!IsEffectBodyLine(rows[i]))
                {
                    continue;
                }

                int next = i + 1;
                // Role line is followed by the description body. Prefer that pair when present.
                int descriptionIndex = i;
                if (next < rows.Count && IsEffectBodyLine(rows[next]))
                {
                    descriptionIndex = next;
                    next = descriptionIndex + 1;
                }

                if (next < rows.Count && rows[next].TextHeight < 0 && !string.IsNullOrEmpty(rows[next].ValueLabel))
                {
                    TextObject joined = new TextObject("{=PFx_Tag_WithEnvironment}{ENVIRONMENT}. {RESTRICTION}");
                    joined.SetTextVariable("ENVIRONMENT", rows[next].ValueLabel);
                    joined.SetTextVariable("RESTRICTION", phrase);
                    rows[next].ValueLabel = joined.ToString();
                    searchFrom = next + 1;
                    return;
                }

                rows.Insert(descriptionIndex + 1, new TooltipProperty("", phrase, -1));
                searchFrom = descriptionIndex + 2;
                return;
            }
        }

        private static bool IsEffectBodyLine(TooltipProperty row)
        {
            if (row == null || row.TextHeight != 0 || string.IsNullOrEmpty(row.ValueLabel))
            {
                return false;
            }

            if (!string.IsNullOrEmpty(row.DefinitionLabel))
            {
                return false;
            }

            return (row.PropertyModifier & (int)TooltipProperty.TooltipPropertyFlags.Title) == 0;
        }

        private static string PhraseFor(TroopUsageFlags mask)
        {
            List<string> words = WordsFor(mask);
            if (words.Count == 0)
            {
                return null;
            }

            var parts = new List<string>(words.Count);
            foreach (string word in words)
            {
                TextObject part = new TextObject("{=PFx_Tag_Only}{ITEMS} only");
                part.SetTextVariable("ITEMS", word);
                parts.Add(part.ToString());
            }

            TextObject line = new TextObject("{=PFx_Tag_Line}{RESTRICTION}.");
            line.SetTextVariable("RESTRICTION", string.Join(". ", parts));
            return line.ToString();
        }

        private static List<string> WordsFor(TroopUsageFlags mask)
        {
            var words = new List<string>();
            if (mask == TroopUsageFlags.Undefined || mask == TroopUsageFlags.Any)
            {
                return words;
            }

            if (mask == Infantry)
            {
                words.Add(new TextObject("{=PFx_Word_Infantry}Infantry").ToString());
                return words;
            }

            if (mask == RangedFormation)
            {
                words.Add(new TextObject("{=PFx_Word_Ranged}Ranged").ToString());
                return words;
            }

            if (mask == Cavalry)
            {
                words.Add(new TextObject("{=PFx_Word_Cavalry}Cavalry").ToString());
                return words;
            }

            if (mask == HorseArchers)
            {
                words.Add(new TextObject("{=PFx_Word_HorseArchers}Horse archers").ToString());
                return words;
            }

            bool onFoot = Has(mask, TroopUsageFlags.OnFoot);
            bool mounted = Has(mask, TroopUsageFlags.Mounted);
            bool melee = Has(mask, TroopUsageFlags.Melee);
            bool ranged = Has(mask, TroopUsageFlags.Ranged);
            bool stance = false;
            TroopUsageFlags impliedWeapons = 0;

            if (mounted && !onFoot && melee && !ranged)
            {
                words.Add(new TextObject("{=PFx_Word_Cavalry}Cavalry").ToString());
                impliedWeapons = CavalryWeapons;
                stance = true;
            }
            else if (mounted && !onFoot && ranged && !melee)
            {
                words.Add(new TextObject("{=PFx_Word_HorseArchers}Horse archers").ToString());
                impliedWeapons = HorseArcherWeapons;
                stance = true;
            }
            else if (mounted && !onFoot)
            {
                words.Add(new TextObject("{=PFx_Word_Mounted}Mounted").ToString());
                stance = true;
            }
            else if (onFoot && !mounted)
            {
                words.Add(new TextObject("{=PFx_Word_OnFoot}On foot").ToString());
                stance = true;
            }

            if (!stance && melee && !ranged)
            {
                words.Add(new TextObject("{=PFx_Word_Melee}Melee").ToString());
            }
            else if (!stance && ranged && !melee)
            {
                words.Add(new TextObject("{=PFx_Word_Ranged}Ranged").ToString());
            }

            TroopUsageFlags weapons = mask & WeaponBits;
            if (weapons == 0 || (impliedWeapons != 0 && weapons == impliedWeapons))
            {
                return words;
            }

            AddWord(words, weapons, TroopUsageFlags.OneHandedUser, "{=PFx_Word_OneHanded}1-Handed");
            AddWord(words, weapons, TroopUsageFlags.TwoHandedUser, "{=PFx_Word_TwoHanded}2-Handed");
            AddWord(words, weapons, TroopUsageFlags.PolearmUser, "{=PFx_Word_Polearm}Polearm");
            AddWord(words, weapons, TroopUsageFlags.BowUser, "{=PFx_Word_Bow}Bow");
            AddWord(words, weapons, TroopUsageFlags.ThrownUser, "{=PFx_Word_Thrown}Thrown");
            AddWord(words, weapons, TroopUsageFlags.CrossbowUser, "{=PFx_Word_Crossbow}Crossbow");
            AddWord(words, weapons, TroopUsageFlags.ShieldUser, "{=PFx_Word_Shield}Shield");
            return words;
        }

        private static void AddWord(List<string> words, TroopUsageFlags weapons, TroopUsageFlags bit, string text)
        {
            if (Has(weapons, bit))
            {
                words.Add(new TextObject(text).ToString());
            }
        }

        private static bool Has(TroopUsageFlags mask, TroopUsageFlags bit) => (mask & bit) == bit;
    }
}
