using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Helpers;
using SandBox.GameComponents;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace PerkFixesAndRebalance
{
    /// <summary>
    /// When a party has no army, treat its leader as the army commander for selected perks.
    /// Does not invent a commander for multi-party MapEvents that are not an army.
    /// </summary>
    internal static class ArmyCommander
    {
        internal static CharacterObject LeaderCharacter(MobileParty party)
        {
            if (party == null)
            {
                return null;
            }

            if (party.Army != null)
            {
                return party.Army.LeaderParty?.LeaderHero?.CharacterObject;
            }

            return PerkChanges.ArmyCommanderPerksWhenAlone
                ? party.LeaderHero?.CharacterObject
                : null;
        }

        // AccessTools.TypeByName scans every loaded type (tens of ms), and the reflection lookups below are per-agent
        // hot paths during spawn, so resolve each thing once.
        private static readonly Dictionary<string, MethodInfo> MissionBehaviorGetters = new Dictionary<string, MethodInfo>();
        private static readonly Dictionary<Type, PropertyInfo> PropertyCache = new Dictionary<Type, PropertyInfo>();
        private static readonly Dictionary<Type, PropertyInfo> ShipOriginCache = new Dictionary<Type, PropertyInfo>();
        private static readonly Dictionary<Type, MethodInfo> IsAgentOnShipCache = new Dictionary<Type, MethodInfo>();
        private static MethodInfo _openGetMissionBehavior;

        internal static object MissionBehavior(string typeName)
        {
            if (Mission.Current == null)
            {
                return null;
            }

            if (!MissionBehaviorGetters.TryGetValue(typeName, out MethodInfo getter))
            {
                Type type = AccessTools.TypeByName(typeName);
                _openGetMissionBehavior ??= AccessTools.Method(typeof(Mission), "GetMissionBehavior", Type.EmptyTypes);
                getter = type == null ? null : _openGetMissionBehavior?.MakeGenericMethod(type);
                MissionBehaviorGetters[typeName] = getter;
            }

            return getter?.Invoke(Mission.Current, null);
        }

        /// <summary>
        /// PartyBase.FlagShip is Ships.MaxBy and throws when the party has no ships (every land-only party).
        /// </summary>
        internal static Ship FlagShipOrNull(PartyBase party)
        {
            return party?.Ships != null && party.Ships.Count > 0 ? party.FlagShip : null;
        }

        internal static bool AgentOnShip(Agent agent, Ship ship, bool bypassSteppedShipCheck)
        {
            object logic = MissionBehavior("NavalDLC.Missions.MissionLogics.NavalShipsLogic");
            if (logic == null || ship == null)
            {
                return false;
            }

            Type logicType = logic.GetType();
            if (!PropertyCache.TryGetValue(logicType, out PropertyInfo allShipsProperty))
            {
                allShipsProperty = AccessTools.Property(logicType, "AllShips");
                PropertyCache[logicType] = allShipsProperty;
            }

            if (!(allShipsProperty?.GetValue(logic, null) is System.Collections.IEnumerable ships))
            {
                return false;
            }

            foreach (object missionShip in ships)
            {
                Type shipType = missionShip.GetType();
                if (!ShipOriginCache.TryGetValue(shipType, out PropertyInfo originProperty))
                {
                    originProperty = AccessTools.Property(shipType, "ShipOrigin");
                    ShipOriginCache[shipType] = originProperty;
                }

                if (!ReferenceEquals(originProperty?.GetValue(missionShip, null), ship))
                {
                    continue;
                }

                if (!IsAgentOnShipCache.TryGetValue(shipType, out MethodInfo onShip))
                {
                    onShip = AccessTools.Method(shipType, "GetIsAgentOnShip");
                    IsAgentOnShipCache[shipType] = onShip;
                }

                return onShip != null && (bool)onShip.Invoke(missionShip, new object[] { agent, bypassSteppedShipCheck });
            }

            return false;
        }
    }

    /// <summary>
    /// Vanilla ArmyCommander HasPerk is Army?.LeaderParty?.LeaderHero. When alone, use the party leader.
    /// </summary>
    [HarmonyPatch(typeof(MobileParty), nameof(MobileParty.HasPerk))]
    internal static class MobilePartyHasPerkArmyAlonePatch
    {
        private static bool Prefix(MobileParty __instance, PerkObject perk, bool checkSecondaryRole, ref bool __result)
        {
            if (!PerkChanges.ArmyCommanderPerksWhenAlone || perk == null || __instance.Army != null)
            {
                return true;
            }

            PartyRole role = checkSecondaryRole ? perk.SecondaryRole : perk.PrimaryRole;
            if (role != PartyRole.ArmyCommander)
            {
                return true;
            }

            // HasPerk now rejects a perk the current battle cannot use, before it looks up the owner.
            if (!PerkHelper.TryGetPerkEffectBonus(perk, !checkSecondaryRole, out _, __instance.CurrentBattleEnvironment))
            {
                return true;
            }

            __result = __instance.LeaderHero?.GetPerkValue(perk) ?? false;
            return false;
        }
    }

    /// <summary>
    /// Vanilla Mastery only runs for the army leader party. Party-leader mode also applies for lone / non-leader parties.
    /// </summary>
    [HarmonyPatch(typeof(DefaultCombatSimulationModel), "CalculateSimulationDamagePerkEffects")]
    internal static class TacticalMasteryPartyLeaderSimPatch
    {
        private static void Postfix(MobileParty strikerParty, BattleEnvironment battleEnvironment, ref ExplainedNumber effectiveDamage)
        {
            if (!PerkChanges.TacticalMasteryPartyLeader || strikerParty?.LeaderHero == null)
            {
                return;
            }

            // Army leader already got it from vanilla's army gate.
            if (strikerParty.Army != null && strikerParty.Army.LeaderParty == strikerParty)
            {
                return;
            }

            PerkHelper.AddEpicPerkBonusForCharacter(
                DefaultPerks.Tactics.TacticalMastery,
                strikerParty.LeaderHero.CharacterObject,
                DefaultSkills.Tactics,
                isPrimaryBonus: true,
                ref effectiveDamage,
                Campaign.Current.Models.CharacterDevelopmentModel.MinSkillRequiredForEpicPerkBonus,
                battleEnvironment: battleEnvironment);
        }
    }

    /// <summary>
    /// Great Leader's troop morale now arrives through GetPerkOwnerHero, including a party with no army. The commander
    /// themselves is still left out.
    /// </summary>
    [HarmonyPatch(typeof(SandboxBattleMoraleModel), nameof(SandboxBattleMoraleModel.GetEffectiveInitialMorale))]
    internal static class GreatLeaderAloneMoralePatch
    {
        private static void Postfix(Agent agent, ref float __result)
        {
            if (!PerkChanges.ArmyCommanderPerksWhenAlone || agent?.Origin?.BattleCombatant is not PartyBase party
                || !party.IsMobile)
            {
                return;
            }

            MobileParty mobile = party.MobileParty;
            if (mobile?.Army != null || mobile.LeaderHero == null
                || !mobile.LeaderHero.GetPerkValue(DefaultPerks.Leadership.GreatLeader))
            {
                return;
            }

            // Troops already received it: HasPerk / GetPerkOwnerHero treats the lone leader as the army commander.
            // The commander themselves stays excluded, as before.
            if (agent.Character != mobile.LeaderHero.CharacterObject)
            {
                return;
            }

            if (PerkHelper.TryGetPerkEffectBonus(DefaultPerks.Leadership.GreatLeader, true, out float bonus, agent.CurrentBattleEnvironment))
            {
                __result -= bonus;
            }
        }
    }

    /// <summary>
    /// Commodore flagship figurehead for all crews: when alone, apply the flagship figurehead if the agent is not already
    /// on that ship (vanilla already applied the ship-they're-on bonus).
    /// </summary>
    [HarmonyPatch]
    internal static class CommodoreAloneFigureheadPatch
    {
        private static MethodBase Target =>
            AccessTools.TypeByName("NavalDLC.GameComponents.NavalAgentStatCalculateModel") is Type t
                ? AccessTools.Method(t, "InitializeAgentStatsAfterDeploymentFinished", new[] { typeof(Agent) })
                : null;

        // Resolved once. The Postfix runs for every agent that spawns.
        private static MethodInfo _applyFigureheadBonuses;

        private static MethodInfo ApplyFigureheadBonusesMethod =>
            _applyFigureheadBonuses ??=
                AccessTools.TypeByName("NavalDLC.GameComponents.NavalAgentStatCalculateModel") is Type t
                    ? AccessTools.Method(t, "ApplyFigureheadBonuses")
                    : null;

        private static bool Prepare() => Target != null && ApplyFigureheadBonusesMethod != null;

        private static MethodBase TargetMethod() => Target;

        private static void Postfix(object __instance, Agent agent)
        {
            if (!PerkChanges.ArmyCommanderPerksWhenAlone || PerkChanges.Commodore == null || agent == null
                || !(agent.Origin?.BattleCombatant is PartyBase party) || !party.IsMobile)
            {
                return;
            }

            MobileParty mobile = party.MobileParty;
            if (mobile?.Army != null || mobile.LeaderHero == null
                || !mobile.LeaderHero.GetPerkValue(PerkChanges.Commodore))
            {
                return;
            }

            // Vanilla returns before figureheads when there is no NavalShipsLogic (land battles).
            if (ArmyCommander.MissionBehavior("NavalDLC.Missions.MissionLogics.NavalShipsLogic") == null)
            {
                return;
            }

            Ship flagShip = ArmyCommander.FlagShipOrNull(party);
            Figurehead figurehead = flagShip?.Figurehead;
            if (figurehead == null || ArmyCommander.AgentOnShip(agent, flagShip, bypassSteppedShipCheck: true))
            {
                return;
            }

            ApplyFigureheadBonusesMethod.Invoke(__instance, new object[] { agent, agent.AgentDrivenProperties, figurehead });
        }
    }

    /// <summary>
    /// Commodore Lion figurehead morale when alone (Naval GetEffectiveInitialMorale only checks army leader).
    /// Vanilla's per-ship loop already gave the Lion to agents standing on the flagship, so skip them.
    /// </summary>
    [HarmonyPatch]
    internal static class CommodoreAloneLionMoralePatch
    {
        private static MethodBase Target =>
            AccessTools.TypeByName("NavalDLC.GameComponents.NavalBattleMoraleModel") is Type t
                ? AccessTools.Method(t, "GetEffectiveInitialMorale", new[] { typeof(Agent), typeof(float) })
                : null;

        private static bool Prepare() => Target != null;

        private static MethodBase TargetMethod() => Target;

        private static void Postfix(Agent agent, ref float __result)
        {
            if (!PerkChanges.ArmyCommanderPerksWhenAlone || PerkChanges.Commodore == null || agent == null
                || !(agent.Origin?.BattleCombatant is PartyBase party) || !party.IsMobile)
            {
                return;
            }

            MobileParty mobile = party.MobileParty;
            if (mobile?.Army != null || mobile.LeaderHero == null
                || !mobile.LeaderHero.GetPerkValue(PerkChanges.Commodore))
            {
                return;
            }

            Ship flagShip = ArmyCommander.FlagShipOrNull(party);
            Figurehead figurehead = flagShip?.Figurehead;
            if (figurehead == null || figurehead != DefaultFigureheads.Lion
                || ArmyCommander.AgentOnShip(agent, flagShip, bypassSteppedShipCheck: false))
            {
                return;
            }

            __result += figurehead.EffectAmount;
        }
    }
}
