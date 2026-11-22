using System;
using System.Reflection;
using HarmonyLib;
using SandBox.GameComponents;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace PerkFixesAndRebalance
{
    /// <summary>
    /// Experimental: mirror party-leader auto-resolve Tactics (and related) damage into commanded battles at the
    /// agreed fractions. With Tactics damage at half strength at sea, a sea battle pays half for the perks that can
    /// occur there. Cavalry, land terrain, and sieges stay off. Tactical Mastery is always half at sea. Captain effects stay vanilla.
    /// </summary>
    internal static class TacticsBattle
    {
        internal const float SituationalScale = 0.5f;
        internal const float CoachingBattle = 0.01f;
        internal const float EliteReservesBattle = -0.04f;
        internal const float TrustedCommanderBattle = 0.04f;
        internal const float OnTheMarchSiegeAttack = 0.02f;
        // Sim is 10% each; half of that (5%) is too strong for field attacker / outnumbered, which are common.
        internal const float CounterOffensiveBattle = 0.02f;
        internal const float SkillPerLevel = 0.0001f;
        internal const float MasteryPerLevel = 0.0005f;
        internal const float PreBattlePerSkillPoint = 0.0001f; // 1% per 100 skill difference (tooltip)

        internal static bool Enabled => PerkChanges.TacticsBattleEffects;

        internal static MobileParty PartyOf(Agent agent) => FirstMate.PartyOf(agent);

        private static readonly Func<MobileParty, PerkObject, bool, Hero> PerkOwner =
            AccessTools.Method(typeof(MobileParty), "GetPerkOwnerHero") is MethodInfo method
                ? (Func<MobileParty, PerkObject, bool, Hero>)method.CreateDelegate(typeof(Func<MobileParty, PerkObject, bool, Hero>))
                : null;

        /// <summary>
        /// HasPerk is false at sea for a land-only effect. With the sea option on, only the perks that can occur in a
        /// sea battle still count, so the fought-battle mirror can pay half. Cavalry, land terrain, and sieges do not.
        /// </summary>
        internal static bool Has(MobileParty party, PerkObject perk, bool secondary = false)
        {
            if (party.HasPerk(perk, secondary))
            {
                return true;
            }

            if (!PerkChanges.TacticsSeaDamageHalf || !IsNavalBattleContext(party) || !SeaHalfPerk(perk, secondary) || PerkOwner == null)
            {
                return false;
            }

            if (PerkOwner(party, perk, secondary) != null)
            {
                return true;
            }

            PartyRole role = secondary ? perk.SecondaryRole : perk.PrimaryRole;
            return PerkChanges.ArmyCommanderPerksWhenAlone
                && role == PartyRole.ArmyCommander
                && party.Army == null
                && (party.LeaderHero?.GetPerkValue(perk) ?? false);
        }

        /// <summary>
        /// Party-leader damage that is not tied to cavalry, a named land terrain, or a siege.
        /// Pre-battle Maneuvers stays untagged and is halved by hand, because the sim pays the full gap once the perk counts.
        /// </summary>
        private static bool SeaHalfPerk(PerkObject perk, bool secondary)
        {
            if (perk == DefaultPerks.Tactics.LooseFormations || perk == DefaultPerks.Tactics.LawKeeper
                || perk == DefaultPerks.Tactics.Coaching || perk == DefaultPerks.Tactics.EliteReserves
                || perk == DefaultPerks.Tactics.Encirclement)
            {
                return !secondary;
            }

            if (perk == DefaultPerks.Tactics.Counteroffensive)
            {
                return true;
            }

            return perk == DefaultPerks.Tactics.PreBattleManeuvers && secondary;
        }

        internal static bool IsLandBattleContext(MobileParty party)
        {
            if (party == null || party.IsCurrentlyAtSea)
            {
                return false;
            }

            Mission mission = Mission.Current;
            if (mission != null && (mission.IsNavalBattle || mission.IsNavalRaidBattle))
            {
                return false;
            }

            MapEvent mapEvent = party.MapEvent;
            return mapEvent == null || !mapEvent.IsNavalMapEvent;
        }

        internal static bool IsNavalBattleContext(MobileParty party)
        {
            if (party == null)
            {
                return false;
            }

            Mission mission = Mission.Current;
            if (mission != null && (mission.IsNavalBattle || mission.IsNavalRaidBattle))
            {
                return true;
            }

            if (party.MapEvent != null && party.MapEvent.IsNavalMapEvent)
            {
                return true;
            }

            return party.IsCurrentlyAtSea;
        }

        /// <summary>
        /// Tactical Mastery battle mirror. Full commanded rate on land; half at sea (same as sim).
        /// Vanilla/army-commander mode: army leader's own party only. Party-leader mode: any party whose leader has it.
        /// </summary>
        internal static float MasteryFactor(MobileParty party, bool reduceIncoming)
        {
            if (party?.LeaderHero == null
                || !party.LeaderHero.GetPerkValue(DefaultPerks.Tactics.TacticalMastery)
                || Campaign.Current?.Models?.CharacterDevelopmentModel == null)
            {
                return 0f;
            }

            if (!PerkChanges.TacticalMasteryPartyLeader
                && (party.Army == null || party.Army.LeaderParty != party))
            {
                return 0f;
            }

            float perLevel = MasteryPerLevel;
            if (IsNavalBattleContext(party))
            {
                perLevel *= 0.5f;
            }
            else if (!IsLandBattleContext(party))
            {
                return 0f;
            }

            int over = party.LeaderHero.GetSkillValue(DefaultSkills.Tactics)
                - Campaign.Current.Models.CharacterDevelopmentModel.MinSkillRequiredForEpicPerkBonus;
            if (over <= 0)
            {
                return 0f;
            }

            float factor = over * perLevel;
            return reduceIncoming ? -factor : factor;
        }

        internal static float Scale(float damage, float factorSum)
        {
            if (factorSum == 0f)
            {
                return damage;
            }

            ExplainedNumber n = new ExplainedNumber(damage, false, null);
            n.AddFactor(factorSum);
            return n.ResultNumber;
        }
    }

    [HarmonyPatch(typeof(SandboxAgentApplyDamageModel), nameof(SandboxAgentApplyDamageModel.ApplyDamageAmplifications))]
    internal static class TacticsBattleDealtPatch
    {
        private static void Postfix(ref AttackInformation attackInformation, ref float __result)
        {
            if (!TacticsBattle.Enabled)
            {
                return;
            }

            Agent attackerAgent = attackInformation.IsAttackerAgentMount
                ? attackInformation.AttackerAgent?.RiderAgent
                : attackInformation.AttackerAgent;
            Agent victimAgent = attackInformation.IsVictimAgentMount
                ? attackInformation.VictimAgent?.RiderAgent
                : attackInformation.VictimAgent;

            CharacterObject attacker = (attackInformation.IsAttackerAgentMount
                ? attackInformation.AttackerRiderAgentCharacter
                : attackInformation.AttackerAgentCharacter) as CharacterObject;
            CharacterObject victim = (attackInformation.IsVictimAgentMount
                ? attackInformation.VictimRiderAgentCharacter
                : attackInformation.VictimAgentCharacter) as CharacterObject;

            if (attacker == null || victim == null)
            {
                return;
            }

            MobileParty striker = TacticsBattle.PartyOf(attackerAgent);
            MobileParty struck = TacticsBattle.PartyOf(victimAgent);
            if (striker == null || struck == null)
            {
                return;
            }

            bool land = TacticsBattle.IsLandBattleContext(striker);
            bool naval = TacticsBattle.IsNavalBattleContext(striker);
            if (!land && !naval)
            {
                return;
            }

            // Without the sea option, a naval fight keeps only Tactical Mastery at half. With it, damage that can
            // happen at sea is paid at half the fought rate. Cavalry, land terrain, and sieges are skipped.
            // MasteryFactor already includes its own sea half.
            bool seaHalf = !land && PerkChanges.TacticsSeaDamageHalf;
            if (!land && !seaHalf)
            {
                float masteryOnly = TacticsBattle.MasteryFactor(striker, reduceIncoming: false);
                if (masteryOnly != 0f)
                {
                    __result = TacticsBattle.Scale(__result, masteryOnly);
                }

                return;
            }

            float seaScale = seaHalf ? 0.5f : 1f;
            float factor = 0f;
            MapEvent battle = striker.MapEvent ?? struck.MapEvent;

            // No cavalry at sea, so this matchup stays land-only even when the other Tactics damage is halved there.
            if (!seaHalf && attacker.IsInfantry && victim.IsMounted && TacticsBattle.Has(striker, DefaultPerks.Tactics.TightFormations))
            {
                factor += DefaultPerks.Tactics.TightFormations.PrimaryBonus * TacticsBattle.SituationalScale;
            }

            TerrainType terrain = Campaign.Current != null
                ? Campaign.Current.MapSceneWrapper.GetFaceTerrainType(striker.CurrentNavigationFace)
                : TerrainType.Plain;
            // Snow, forest, plains, steppe, and desert are land. Sea faces are open sea and coastal sea.
            if (!seaHalf && (terrain == TerrainType.Snow || terrain == TerrainType.Forest)
                && TacticsBattle.Has(striker, DefaultPerks.Tactics.ExtendedSkirmish))
            {
                factor += DefaultPerks.Tactics.ExtendedSkirmish.PrimaryBonus * TacticsBattle.SituationalScale;
            }

            if (!seaHalf && (terrain == TerrainType.Plain || terrain == TerrainType.Steppe || terrain == TerrainType.Desert)
                && TacticsBattle.Has(striker, DefaultPerks.Tactics.DecisiveBattle))
            {
                factor += DefaultPerks.Tactics.DecisiveBattle.PrimaryBonus * TacticsBattle.SituationalScale;
            }

            if (!striker.IsBandit && struck.IsBandit && TacticsBattle.Has(striker, DefaultPerks.Tactics.LawKeeper))
            {
                factor += DefaultPerks.Tactics.LawKeeper.PrimaryBonus * TacticsBattle.SituationalScale;
            }

            if (TacticsBattle.Has(striker, DefaultPerks.Tactics.Coaching))
            {
                factor += TacticsBattle.CoachingBattle;
            }

            int strikerHealthy = striker.MemberRoster.TotalHealthyCount;
            int struckHealthy = struck.MemberRoster.TotalHealthyCount;
            if (strikerHealthy > struckHealthy && TacticsBattle.Has(striker, DefaultPerks.Tactics.Encirclement))
            {
                factor += DefaultPerks.Tactics.Encirclement.PrimaryBonus * TacticsBattle.SituationalScale;
            }

            if (strikerHealthy < struckHealthy && TacticsBattle.Has(striker, DefaultPerks.Tactics.Counteroffensive, secondary: true))
            {
                factor += TacticsBattle.CounterOffensiveBattle;
            }

            bool struckIsDefender = battle != null && IsOnSide(battle, struck, BattleSideEnum.Defender);
            bool strikerIsAttacker = battle != null && !struckIsDefender;

            // Siege assaults are on land. A blockade is a different battle and does not use this perk.
            if (!seaHalf && battle != null && battle.IsSiegeAssault && strikerIsAttacker && TacticsBattle.Has(striker, DefaultPerks.Tactics.Besieged))
            {
                factor += DefaultPerks.Tactics.Besieged.PrimaryBonus * TacticsBattle.SituationalScale;
            }

            if (!seaHalf && struckIsDefender && TacticsBattle.Has(striker, DefaultPerks.Scouting.Vanguard))
            {
                factor += DefaultPerks.Scouting.Vanguard.PrimaryBonus * TacticsBattle.SituationalScale;
            }

            if (!seaHalf && battle != null && (battle.IsSiegeOutside || battle.IsSallyOut) && strikerIsAttacker
                && TacticsBattle.Has(striker, DefaultPerks.Scouting.Rearguard, secondary: true))
            {
                factor += DefaultPerks.Scouting.Rearguard.SecondaryBonus * TacticsBattle.SituationalScale;
            }

            if (!seaHalf && battle != null && battle.IsSallyOut && struckIsDefender
                && TacticsBattle.Has(striker, DefaultPerks.Scouting.Vanguard, secondary: true))
            {
                factor += DefaultPerks.Scouting.Vanguard.SecondaryBonus * TacticsBattle.SituationalScale;
            }

            if (battle != null && battle.IsFieldBattle && strikerIsAttacker
                && TacticsBattle.Has(striker, DefaultPerks.Tactics.Counteroffensive))
            {
                factor += TacticsBattle.CounterOffensiveBattle;
            }

            if (!seaHalf && battle != null && battle.IsSiegeAssault && strikerIsAttacker && TacticsBattle.Has(striker, DefaultPerks.Tactics.OnTheMarch))
            {
                factor += TacticsBattle.OnTheMarchSiegeAttack;
            }

            if (!seaHalf && struck.IsBandit && TacticsBattle.Has(striker, DefaultPerks.Scouting.Patrols, secondary: true))
            {
                factor += DefaultPerks.Scouting.Patrols.SecondaryBonus * TacticsBattle.SituationalScale;
            }

            Hero strikerLeader = striker.LeaderHero;
            if (strikerLeader != null)
            {
                factor += strikerLeader.GetSkillValue(DefaultSkills.Tactics) * TacticsBattle.SkillPerLevel;

                if (struck.LeaderHero != null && TacticsBattle.Has(striker, DefaultPerks.Tactics.PreBattleManeuvers, secondary: true))
                {
                    int diff = strikerLeader.GetSkillValue(DefaultSkills.Tactics)
                        - struck.LeaderHero.GetSkillValue(DefaultSkills.Tactics);
                    if (diff > 0)
                    {
                        factor += diff * TacticsBattle.PreBattlePerSkillPoint;
                    }
                }
            }

            if (seaScale != 1f)
            {
                factor *= seaScale;
            }

            factor += TacticsBattle.MasteryFactor(striker, reduceIncoming: false);

            if (factor != 0f)
            {
                __result = TacticsBattle.Scale(__result, factor);
            }
        }

        private static bool IsOnSide(MapEvent battle, MobileParty party, BattleSideEnum side)
        {
            foreach (MapEventParty item in battle.PartiesOnSide(side))
            {
                if (item.Party == party.Party)
                {
                    return true;
                }
            }

            return false;
        }
    }

    [HarmonyPatch(typeof(SandboxAgentApplyDamageModel), nameof(SandboxAgentApplyDamageModel.ApplyDamageReductions))]
    internal static class TacticsBattleTakenPatch
    {
        private static void Postfix(ref AttackInformation attackInformation, ref float __result)
        {
            if (!TacticsBattle.Enabled)
            {
                return;
            }

            Agent attackerAgent = attackInformation.IsAttackerAgentMount
                ? attackInformation.AttackerAgent?.RiderAgent
                : attackInformation.AttackerAgent;
            Agent victimAgent = attackInformation.IsVictimAgentMount
                ? attackInformation.VictimAgent?.RiderAgent
                : attackInformation.VictimAgent;

            CharacterObject attacker = (attackInformation.IsAttackerAgentMount
                ? attackInformation.AttackerRiderAgentCharacter
                : attackInformation.AttackerAgentCharacter) as CharacterObject;
            CharacterObject victim = (attackInformation.IsVictimAgentMount
                ? attackInformation.VictimRiderAgentCharacter
                : attackInformation.VictimAgentCharacter) as CharacterObject;

            if (attacker == null || victim == null)
            {
                return;
            }

            MobileParty striker = TacticsBattle.PartyOf(attackerAgent);
            MobileParty struck = TacticsBattle.PartyOf(victimAgent);
            if (striker == null || struck == null)
            {
                return;
            }

            bool land = TacticsBattle.IsLandBattleContext(struck);
            bool naval = TacticsBattle.IsNavalBattleContext(struck);
            if (!land && !naval)
            {
                return;
            }

            bool seaHalf = !land && PerkChanges.TacticsSeaDamageHalf;
            if (!land && !seaHalf)
            {
                float masteryOnly = TacticsBattle.MasteryFactor(struck, reduceIncoming: true);
                if (masteryOnly != 0f)
                {
                    __result = TacticsBattle.Scale(__result, masteryOnly);
                }

                return;
            }

            float seaScale = seaHalf ? 0.5f : 1f;
            float factor = 0f;

            // Loose Formations: reduce ranged damage to infantry (sim adds negative factor on the hit).
            if (attacker.IsRanged && victim.IsInfantry && TacticsBattle.Has(struck, DefaultPerks.Tactics.LooseFormations))
            {
                factor += DefaultPerks.Tactics.LooseFormations.PrimaryBonus * TacticsBattle.SituationalScale;
            }

            if (victim.Tier >= 3 && TacticsBattle.Has(struck, DefaultPerks.Tactics.EliteReserves))
            {
                factor += TacticsBattle.EliteReservesBattle;
            }

            Hero struckLeader = struck.LeaderHero;
            if (struckLeader != null)
            {
                factor -= struckLeader.GetSkillValue(DefaultSkills.Tactics) * TacticsBattle.SkillPerLevel;
            }

            if (seaScale != 1f)
            {
                factor *= seaScale;
            }

            factor += TacticsBattle.MasteryFactor(struck, reduceIncoming: true);

            if (factor != 0f)
            {
                __result = TacticsBattle.Scale(__result, factor);
            }
        }
    }

    /// <summary>
    /// Trusted Commander secondary is sim-only in vanilla. Mirror 1/5 (+4%) for player-commanded land battles.
    /// </summary>
    [HarmonyPatch(typeof(DefaultPartyTrainingModel), nameof(DefaultPartyTrainingModel.CalculateXpGainFromBattles))]
    internal static class TrustedCommanderBattleXpPatch
    {
        private static void Postfix(FlattenedTroopRosterElement troopRosterElement, PartyBase party, ref ExplainedNumber __result)
        {
            if (!TacticsBattle.Enabled || party?.MobileParty == null || !party.IsMobile || party.MapEvent == null)
            {
                return;
            }

            // Leadership troop XP, still land-only. The sea option is Tactics damage.
            if (TacticsBattle.IsNavalBattleContext(party.MobileParty))
            {
                return;
            }

            // Vanilla already applies the full bonus for AI / player simulation.
            if (party.MapEvent.IsPlayerSimulation || !party.MapEvent.IsPlayerMapEvent)
            {
                return;
            }

            if (!TacticsBattle.Has(party.MobileParty, DefaultPerks.Leadership.TrustedCommander, secondary: true))
            {
                return;
            }

            __result.AddFactor(TacticsBattle.TrustedCommanderBattle, DefaultPerks.Leadership.TrustedCommander.Name);
        }
    }

    /// <summary>
    /// Pre Battle Maneuvers adds the full Tactics gap once HasPerk passes. NavalReduced would make HasPerk pass and
    /// then pay the full land amount, so the perk stays land-only and this adds half while at sea.
    /// </summary>
    [HarmonyPatch(typeof(DefaultCombatSimulationModel), "GetPartyBattleAdvantage")]
    internal static class TacticsSeaPreBattlePatch
    {
        private static void Postfix(MapEvent mapEvent, PartyBase party, PartyBase opposingParty, ref ExplainedNumber __result)
        {
            if (!PerkChanges.TacticsSeaDamageHalf || mapEvent == null || !mapEvent.IsNavalMapEvent
                || party == null || !party.IsMobile || opposingParty == null || !opposingParty.IsMobile)
            {
                return;
            }

            Hero leader = party.LeaderHero;
            Hero other = opposingParty.LeaderHero;
            if (leader == null || other == null || !leader.GetPerkValue(DefaultPerks.Tactics.PreBattleManeuvers))
            {
                return;
            }

            int diff = leader.GetSkillValue(DefaultSkills.Tactics) - other.GetSkillValue(DefaultSkills.Tactics);
            if (diff > 0)
            {
                __result.Add(diff * DefaultPerks.Tactics.PreBattleManeuvers.SecondaryBonus * 0.5f);
            }
        }
    }
}
