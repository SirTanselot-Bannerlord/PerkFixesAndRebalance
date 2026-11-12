using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ComponentInterfaces;

namespace PerkFixesAndRebalance
{
    internal static class RolePerks
    {
        internal static bool IsPartyRole(PartyRole role)
        {
            switch (role)
            {
                case PartyRole.Scout:
                case PartyRole.Engineer:
                case PartyRole.Quartermaster:
                case PartyRole.Surgeon:
                case PartyRole.FirstMate:
                case PartyRole.Navigator:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>The party role the perk has in either slot, or None.</summary>
        internal static PartyRole RoleOf(PerkObject perk)
        {
            if (IsPartyRole(perk.PrimaryRole))
            {
                return perk.PrimaryRole;
            }

            return IsPartyRole(perk.SecondaryRole) ? perk.SecondaryRole : PartyRole.None;
        }

        /// <summary>For code that reads a role hero's perk directly instead of through MobileParty.HasPerk.</summary>
        internal static bool RoleHeroHasPerk(Hero roleHero, PerkObject perk)
        {
            if (roleHero == null)
            {
                return false;
            }

            if (roleHero.GetPerkValue(perk))
            {
                return true;
            }

            Hero leader = roleHero.PartyBelongedTo?.LeaderHero;
            return PerkChanges.LeaderOrRoleHero && leader != null && leader != roleHero
                && RoleOf(perk) != PartyRole.None && leader.GetPerkValue(perk);
        }

        /// <summary>The skill that scales a role perk: the role hero's, or the higher of role hero and leader.</summary>
        internal static int Skill(MobileParty party, PartyRole role, SkillObject skill)
        {
            int value = party.GetEffectiveRoleHolder(role)?.GetSkillValue(skill) ?? 0;
            Hero leader = party.LeaderHero;
            if (PerkChanges.LeaderOrRoleHero && leader != null)
            {
                value = Math.Max(value, leader.GetSkillValue(skill));
            }

            return value;
        }

        internal static IEnumerable<CodeInstruction> ReplaceCalls(IEnumerable<CodeInstruction> instructions, MethodInfo original, MethodInfo replacement)
        {
            foreach (CodeInstruction code in instructions)
            {
                yield return code.Calls(original)
                    ? new CodeInstruction(OpCodes.Call, replacement).WithLabels(code.labels).WithBlocks(code.blocks)
                    : code;
            }
        }
    }

    /// <summary>
    /// Party role effects (scout, quartermaster, surgeon, engineer, first mate, navigator) also count when the party
    /// leader has the perk. Vanilla only falls back to the leader when the role is empty.
    /// </summary>
    [HarmonyPatch(typeof(MobileParty), nameof(MobileParty.HasPerk))]
    internal static class LeaderOrRoleHeroHasPerkPatch
    {
        private static void Postfix(MobileParty __instance, PerkObject perk, bool checkSecondaryRole, ref bool __result)
        {
            if (__result || !PerkChanges.LeaderOrRoleHero || perk == null
                || !RolePerks.IsPartyRole(checkSecondaryRole ? perk.SecondaryRole : perk.PrimaryRole))
            {
                return;
            }

            if (!PerkHelper.TryGetPerkEffectBonus(perk, !checkSecondaryRole, out _, __instance.CurrentBattleEnvironment))
            {
                return;
            }

            __result = __instance.LeaderHero?.GetPerkValue(perk) == true;
        }
    }

    /// <summary>
    /// AddPerkBonusForParty asks GetPerkOwnerHero, not HasPerk. Same leader fallback, so the bonus still applies.
    /// </summary>
    [HarmonyPatch(typeof(MobileParty), "GetPerkOwnerHero")]
    internal static class PerkOwnerHeroFallbackPatch
    {
        private static void Postfix(MobileParty __instance, PerkObject perk, bool checkSecondaryRole, ref Hero __result)
        {
            if (__result != null || perk == null || __instance?.LeaderHero == null || !__instance.LeaderHero.GetPerkValue(perk))
            {
                return;
            }

            PartyRole role = checkSecondaryRole ? perk.SecondaryRole : perk.PrimaryRole;
            if (PerkChanges.ArmyCommanderPerksWhenAlone && role == PartyRole.ArmyCommander && __instance.Army == null)
            {
                __result = __instance.LeaderHero;
                return;
            }

            if (PerkChanges.LeaderOrRoleHero && RolePerks.IsPartyRole(role))
            {
                __result = __instance.LeaderHero;
            }
        }
    }

    /// <summary>
    /// Skill-scaled role capstones (Price of Loyalty, Uncanny Insight) are read from the role hero's character. With the
    /// leader-or-role-hero option, the perk can come from either and the higher of their two skills is used.
    /// Masterwork's Engineering read moved into this method; the siege model no longer calls GetSkillValue.
    /// </summary>
    [HarmonyPatch(typeof(PerkHelper), nameof(PerkHelper.AddEpicPerkBonusForCharacter))]
    internal static class LeaderOrRoleHeroEpicPerkPatch
    {
        private static bool Prefix(PerkObject perk, CharacterObject character, SkillObject skillType, bool isPrimaryBonus,
            ref ExplainedNumber bonuses, int skillRequired, int effectiveSkill, BattleEnvironment battleEnvironment)
        {
            if (perk == null)
            {
                return true;
            }

            bool masterworkSkill = PerkChanges.MasterworkEngineerSkill
                && perk == DefaultPerks.Engineering.Masterwork
                && isPrimaryBonus;
            if (!PerkChanges.LeaderOrRoleHero && !masterworkSkill)
            {
                return true;
            }

            PartyRole role = isPrimaryBonus ? perk.PrimaryRole : perk.SecondaryRole;
            MobileParty party = character?.HeroObject?.PartyBelongedTo;
            if (masterworkSkill && !PerkChanges.LeaderOrRoleHero)
            {
                if (character == null || !character.GetPerkValue(perk) || party == null)
                {
                    return true;
                }

                int engineering = party.GetEffectiveRoleHolder(PartyRole.Engineer)?.GetSkillValue(skillType) ?? 0;
                ApplyScaled(perk, isPrimaryBonus, ref bonuses, skillRequired, engineering, battleEnvironment);
                return false;
            }

            if (!RolePerks.IsPartyRole(role) || party == null || character == null)
            {
                return true;
            }

            if (party.HasPerk(perk, !isPrimaryBonus))
            {
                int fromCharacter = effectiveSkill >= 0 ? effectiveSkill : character.GetSkillValue(skillType);
                int skill = Math.Max(fromCharacter, RolePerks.Skill(party, role, skillType));
                ApplyScaled(perk, isPrimaryBonus, ref bonuses, skillRequired, skill, battleEnvironment);
            }

            return false;
        }

        private static void ApplyScaled(PerkObject perk, bool isPrimaryBonus, ref ExplainedNumber bonuses, int skillRequired, int skill, BattleEnvironment battleEnvironment)
        {
            if (skill <= skillRequired || !PerkHelper.TryGetPerkEffectBonus(perk, isPrimaryBonus, out float perPoint, battleEnvironment))
            {
                return;
            }

            float value = perPoint * (skill - skillRequired);
            EffectIncrementType type = isPrimaryBonus ? perk.PrimaryIncrementType : perk.SecondaryIncrementType;
            if (type == EffectIncrementType.AddFactor)
            {
                bonuses.AddFactor(value, perk.Name);
            }
            else
            {
                bonuses.Add(value, perk.Name);
            }
        }
    }

    /// <summary>Forest Kin is read straight from the effective scout.</summary>
    [HarmonyPatch(typeof(DefaultPartySpeedCalculatingModel), nameof(DefaultPartySpeedCalculatingModel.CalculateFinalSpeed))]
    internal static class ForestKinLeaderOrScoutPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
            RolePerks.ReplaceCalls(instructions,
                AccessTools.Method(typeof(Hero), nameof(Hero.GetPerkValue), new[] { typeof(PerkObject) }),
                AccessTools.Method(typeof(ForestKinLeaderOrScoutPatch), nameof(HasPerk)));

        private static bool HasPerk(Hero hero, PerkObject perk) =>
            perk == DefaultPerks.Scouting.ForestKin ? RolePerks.RoleHeroHasPerk(hero, perk) : hero.GetPerkValue(perk);
    }

    /// <summary>
    /// Recruit slots. Artisan Community's merchant slot is a quartermaster effect, but vanilla reads the recruiting hero.
    /// Engineering Guilds' artisan slot is read straight from the effective engineer.
    /// </summary>
    [HarmonyPatch(typeof(DefaultVolunteerModel), nameof(DefaultVolunteerModel.MaximumIndexHeroCanRecruitFromHero))]
    internal static class RecruitSlotRolePerksPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
            RolePerks.ReplaceCalls(instructions,
                AccessTools.Method(typeof(Hero), nameof(Hero.GetPerkValue), new[] { typeof(PerkObject) }),
                AccessTools.Method(typeof(RecruitSlotRolePerksPatch), nameof(HasPerk)));

        private static bool HasPerk(Hero hero, PerkObject perk)
        {
            if (perk == DefaultPerks.Trade.ArtisanCommunity && PerkChanges.ArtisanCommunityQuartermaster && hero?.PartyBelongedTo != null)
            {
                return hero.PartyBelongedTo.HasPerk(perk, true);
            }

            if (perk == DefaultPerks.Engineering.EngineeringGuilds)
            {
                return RolePerks.RoleHeroHasPerk(hero, perk);
            }

            return hero.GetPerkValue(perk);
        }
    }

    /// <summary>
    /// Rapid Development's buying discount used to check the clan leader before the quartermaster. v1.5.7 applies the
    /// quartermaster side directly. This still forces that side if a HasPerk check comes back.
    /// </summary>
    [HarmonyPatch(typeof(DefaultTradeItemPriceFactorModel), "GetTradePenalty")]
    internal static class RapidDevelopmentQuartermasterPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
            RolePerks.ReplaceCalls(instructions,
                AccessTools.Method(typeof(MobileParty), nameof(MobileParty.HasPerk)),
                AccessTools.Method(typeof(RapidDevelopmentQuartermasterPatch), nameof(HasPerk)));

        private static bool HasPerk(MobileParty party, PerkObject perk, bool checkSecondaryRole)
        {
            if (PerkChanges.RapidDevelopmentQuartermaster && perk == DefaultPerks.Trade.RapidDevelopment)
            {
                checkSecondaryRole = true;
            }

            return party.HasPerk(perk, checkSecondaryRole);
        }
    }

    /// <summary>
    /// GetSiegeEngineDamage no longer reads Hero.GetSkillValue. Masterwork's engineer skill is applied in
    /// <see cref="LeaderOrRoleHeroEpicPerkPatch"/>. This stays in case that skill read comes back.
    /// </summary>
    [HarmonyPatch(typeof(DefaultSiegeEventModel), nameof(DefaultSiegeEventModel.GetSiegeEngineDamage))]
    internal static class MasterworkEngineerSkillPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
            RolePerks.ReplaceCalls(instructions,
                AccessTools.Method(typeof(Hero), nameof(Hero.GetSkillValue), new[] { typeof(SkillObject) }),
                AccessTools.Method(typeof(MasterworkEngineerSkillPatch), nameof(GetSkillValue)));

        private static int GetSkillValue(Hero leader, SkillObject skill)
        {
            MobileParty party = leader?.PartyBelongedTo;
            if ((PerkChanges.MasterworkEngineerSkill || PerkChanges.LeaderOrRoleHero) && skill == DefaultSkills.Engineering
                && party != null && party.LeaderHero == leader)
            {
                return RolePerks.Skill(party, PartyRole.Engineer, skill);
            }

            return leader.GetSkillValue(skill);
        }
    }

    /// <summary>
    /// Port Authority / Blessings of the Sea and Stormrider / Master and Commander are perk pairs with the same +1 ship
    /// limit. When two heroes can supply a role (leader and role hero, or a role moved for only one of the pair), each
    /// pair still gives +1.
    /// </summary>
    [HarmonyPatch]
    internal static class ShipLimitPairPatch
    {
        private static MethodBase Target => FirstMate.NavalMethod("NavalDLC.GameComponents.NavalDLCShipDeploymentModel", "GetShipDeploymentLimit");

        private static bool Prepare() => Target != null;

        private static MethodBase TargetMethod() => Target;

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
            RolePerks.ReplaceCalls(instructions,
                AccessTools.Method(typeof(PerkHelper), nameof(PerkHelper.AddPerkBonusForParty)),
                AccessTools.Method(typeof(ShipLimitPairPatch), nameof(AddPerkBonusForParty)));

        private static void AddPerkBonusForParty(PerkObject perk, MobileParty party, bool isPrimaryBonus, ref ExplainedNumber stat, BattleEnvironment battleEnvironment)
        {
            if (Paired(perk, PerkChanges.PortAuthority, PerkChanges.BlessingsOfTheSea, party, isPrimaryBonus)
                || Paired(perk, PerkChanges.Stormrider, PerkChanges.MasterAndCommander, party, isPrimaryBonus))
            {
                return;
            }

            PerkHelper.AddPerkBonusForParty(perk, party, isPrimaryBonus, ref stat, battleEnvironment);
        }

        private static bool Paired(PerkObject perk, PerkObject first, PerkObject second, MobileParty party, bool isPrimaryBonus) =>
            perk != null && perk == second && first != null && party != null && party.HasPerk(first, !isPrimaryBonus);
    }

    /// <summary>
    /// Special Arrows' sail damage is still the first-mate half, while the sail-fire call applies the captain half.
    /// Streamlined Operations, Smooth Operator and Accuracy Training are captain effects now, and the game applies them.
    /// These postfixes still require a first-mate role, so they do not add that captain bonus a second time.
    /// </summary>
    internal static class FirstMate
    {
        internal static MobileParty PartyOf(Agent agent)
        {
            return (agent?.Origin?.BattleCombatant as PartyBase)?.MobileParty;
        }

        /// <summary>The first-mate half of the perk, if the party's first mate (or, with that option, leader) has it.</summary>
        internal static bool TryGetBonus(MobileParty party, PerkObject perk, out float bonus, out EffectIncrementType type)
        {
            bonus = 0f;
            type = EffectIncrementType.Invalid;
            if (party == null || perk == null)
            {
                return false;
            }

            bool primary = perk.PrimaryRole == PartyRole.FirstMate;
            if (!primary && perk.SecondaryRole != PartyRole.FirstMate)
            {
                return false;
            }

            if (!party.HasPerk(perk, !primary))
            {
                return false;
            }

            bonus = primary ? perk.PrimaryBonus : perk.SecondaryBonus;
            type = primary ? perk.PrimaryIncrementType : perk.SecondaryIncrementType;
            return true;
        }

        /// <summary>Adds the bonus to a model result whose own ExplainedNumber started from <paramref name="baseValue"/>.</summary>
        internal static float Apply(float result, float baseValue, float bonus, EffectIncrementType type)
        {
            switch (type)
            {
                case EffectIncrementType.AddFactor:
                    return result + baseValue * bonus;
                case EffectIncrementType.Add:
                    return result + bonus;
                default:
                    return result;
            }
        }

        internal static MethodBase NavalMethod(string typeName, string method)
        {
            Type type = AccessTools.TypeByName(typeName);
            return type == null ? null : AccessTools.DeclaredMethod(type, method);
        }
    }

    internal static class BaseModelOf<T> where T : GameModel
    {
        private static readonly Func<MBGameModel<T>, T> Getter =
            AccessTools.MethodDelegate<Func<MBGameModel<T>, T>>(AccessTools.PropertyGetter(typeof(MBGameModel<T>), "BaseModel"));

        internal static T Get(object model) => model is MBGameModel<T> m ? Getter(m) : null;
    }

    [HarmonyPatch]
    internal static class StreamlinedOperationsFirstMatePatch
    {
        private static MethodBase Target => FirstMate.NavalMethod("NavalDLC.GameComponents.NavalMissionSiegeEngineCalculationModel", "CalculateReloadSpeed");

        private static bool Prepare() => Target != null;

        private static MethodBase TargetMethod() => Target;

        private static void Postfix(object __instance, Agent userAgent, float baseSpeed, ref float __result)
        {
            if (Mission.Current?.IsNavalBattle != true
                || !FirstMate.TryGetBonus(FirstMate.PartyOf(userAgent), PerkChanges.FirstMateStreamlinedOperations, out float bonus, out EffectIncrementType type))
            {
                return;
            }

            MissionSiegeEngineCalculationModel baseModel = BaseModelOf<MissionSiegeEngineCalculationModel>.Get(__instance);
            if (baseModel != null)
            {
                __result = FirstMate.Apply(__result, baseModel.CalculateReloadSpeed(userAgent, baseSpeed), bonus, type);
            }
        }
    }

    [HarmonyPatch]
    internal static class SmoothOperatorFirstMatePatch
    {
        private static MethodBase Target => FirstMate.NavalMethod("NavalDLC.GameComponents.NavalMissionSiegeEngineCalculationModel", "CalculateShipSiegeWeaponAmmoCount");

        private static bool Prepare() => Target != null;

        private static MethodBase TargetMethod() => Target;

        private static void Postfix(object shipOrigin, Agent captain, RangedSiegeWeapon weapon, ref int __result)
        {
            if (!(weapon is Ballista))
            {
                return;
            }

            MobileParty party = FirstMate.PartyOf(captain)
                ?? (Traverse.Create(shipOrigin).Property("Owner").GetValue() as PartyBase)?.MobileParty;
            if (FirstMate.TryGetBonus(party, PerkChanges.FirstMateSmoothOperator, out float bonus, out EffectIncrementType type))
            {
                __result = MathF.Ceiling(FirstMate.Apply(__result, weapon.AmmoCount, bonus, type));
            }
        }
    }

    [HarmonyPatch]
    internal static class AccuracyTrainingFirstMatePatch
    {
        private static MethodBase Target => FirstMate.NavalMethod("NavalDLC.GameComponents.NavalAgentApplyDamageModel", "ApplyDamageAmplifications");

        private static bool Prepare() => Target != null;

        private static MethodBase TargetMethod() => Target;

        private static void Postfix(object __instance, ref AttackInformation attackInformation, ref AttackCollisionData collisionData, float baseDamage, ref float __result)
        {
            PerkObject perk = PerkChanges.FirstMateAccuracyTraining;
            if (perk == null || Mission.Current?.IsNavalBattle != true
                || !(collisionData.AttackBlockedWithShield || collisionData.CollidedWithShieldOnBack))
            {
                return;
            }

            WeaponComponentData weapon = attackInformation.AttackerWeapon.CurrentUsageItem;
            SkillObject skill = weapon?.RelevantSkill;
            if (weapon == null || !weapon.IsConsumable
                || (skill != DefaultSkills.Bow && skill != DefaultSkills.Crossbow && skill != DefaultSkills.Throwing))
            {
                return;
            }

            Agent attacker = attackInformation.IsAttackerAgentMount ? attackInformation.AttackerAgent?.RiderAgent : attackInformation.AttackerAgent;
            if (!(attacker?.Character is CharacterObject)
                || !FirstMate.TryGetBonus(FirstMate.PartyOf(attacker), perk, out float bonus, out EffectIncrementType type))
            {
                return;
            }

            AgentApplyDamageModel baseModel = BaseModelOf<AgentApplyDamageModel>.Get(__instance);
            if (baseModel != null)
            {
                __result = FirstMate.Apply(__result, baseModel.ApplyDamageAmplifications(in attackInformation, in collisionData, baseDamage), bonus, type);
            }
        }
    }

    [HarmonyPatch]
    internal static class SpecialArrowsFirstMatePatch
    {
        // IShipOrigin isn't in a referenced assembly, so the base call goes through the abstract declaration by reflection.
        private static readonly MethodInfo SailFireDamage = AccessTools.Method(typeof(AgentApplyDamageModel), "CalculateSailFireDamage");

        private static MethodBase Target => FirstMate.NavalMethod("NavalDLC.GameComponents.NavalAgentApplyDamageModel", "CalculateSailFireDamage");

        private static bool Prepare() => Target != null;

        private static MethodBase TargetMethod() => Target;

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo fromCaptain = AccessTools.Method(typeof(PerkHelper), nameof(PerkHelper.AddPerkBonusFromCaptain));
            MethodInfo replacement = AccessTools.Method(typeof(SpecialArrowsFirstMatePatch), nameof(AddPerkBonusFromCaptain));
            foreach (CodeInstruction code in instructions)
            {
                yield return code.Calls(fromCaptain)
                    ? new CodeInstruction(OpCodes.Call, replacement).WithLabels(code.labels).WithBlocks(code.blocks)
                    : code;
            }
        }

        private static void AddPerkBonusFromCaptain(PerkObject perk, CharacterObject captainCharacter, ref ExplainedNumber bonuses, BattleEnvironment battleEnvironment)
        {
            if (perk != null && perk == PerkChanges.FirstMateSpecialArrows)
            {
                return;
            }

            PerkHelper.AddPerkBonusFromCaptain(perk, captainCharacter, ref bonuses, battleEnvironment);
        }

        private static void Postfix(object __instance, Agent agent, object shipOrigin, float baseDamage, bool damageFromShipMachine, ref float __result)
        {
            if (damageFromShipMachine
                || !FirstMate.TryGetBonus(FirstMate.PartyOf(agent), PerkChanges.FirstMateSpecialArrows, out float bonus, out EffectIncrementType type))
            {
                return;
            }

            AgentApplyDamageModel baseModel = BaseModelOf<AgentApplyDamageModel>.Get(__instance);
            if (baseModel != null)
            {
                float baseValue = (float)SailFireDamage.Invoke(baseModel, new[] { agent, shipOrigin, baseDamage, (object)damageFromShipMachine });
                __result = FirstMate.Apply(__result, baseValue, bonus, type);
            }
        }
    }
}
