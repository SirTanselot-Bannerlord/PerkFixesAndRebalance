using System;
using HarmonyLib;
using SandBox.Missions.MissionLogics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace PerkFixesAndRebalance
{
    /// <summary>
    /// Vanilla OnCombatHit leaves explainedNumber at 1 for non-hero hits, so the commander gets Ceiling(0.02) = 1 Tactics
    /// XP per troop strike. Sim kills use 0.02 × GetXpReward on the affector party's leader. Top up fatal troop hits to
    /// that same basis. BattleAgentLogic supplies the affector party when Team.Leader (commander) is missing.
    /// </summary>
    internal static class TacticsXp
    {
        [ThreadStatic]
        private static PartyBase _affectorParty;

        internal static void SetAffectorParty(PartyBase party) => _affectorParty = party;

        internal static void ClearAffectorParty() => _affectorParty = null;

        internal static MobileParty PartyForKill(Hero commander)
        {
            if (_affectorParty != null && _affectorParty.IsMobile)
            {
                return _affectorParty.MobileParty;
            }

            return commander?.PartyBelongedTo;
        }

        internal static bool IsNavalBattle(MobileParty party)
        {
            if (party?.MapEvent != null && party.MapEvent.IsNavalMapEvent)
            {
                return true;
            }

            Mission mission = Mission.Current;
            return mission != null && (mission.IsNavalBattle || mission.IsNavalRaidBattle);
        }

        /// <summary>Same amount as vanilla land auto-resolve: Ceiling(2% of the killed troop's XP reward).</summary>
        internal static int XpForKill(CharacterObject troop)
        {
            int reward = Campaign.Current.Models.PartyTrainingModel.GetXpReward(troop);
            return MathF.Ceiling(0.02f * reward);
        }
    }

    [HarmonyPatch(typeof(BattleAgentLogic), "EnemyHitReward")]
    internal static class TacticsXpAffectorPartyPatch
    {
        private static void Prefix(Agent affectorAgent)
        {
            TacticsXp.SetAffectorParty(affectorAgent?.Origin?.BattleCombatant as PartyBase);
        }

        private static void Postfix()
        {
            TacticsXp.ClearAffectorParty();
        }
    }

    [HarmonyPatch(typeof(DefaultSkillLevelingManager), nameof(DefaultSkillLevelingManager.OnCombatHit))]
    internal static class TacticsXpPatch
    {
        private static void Postfix(
            CharacterObject affectorCharacter,
            CharacterObject affectedCharacter,
            Hero commander,
            bool isTeamKill,
            bool isFatal)
        {
            if (isTeamKill || !isFatal || affectorCharacter == null || affectorCharacter.IsHero
                || affectedCharacter == null)
            {
                return;
            }

            // Same recipient as vanilla OnCombatHit / sim: commander party when present.
            bool vanillaGranted = commander != null && commander.PartyBelongedTo != null;
            MobileParty party = vanillaGranted
                ? commander.PartyBelongedTo
                : TacticsXp.PartyForKill(commander);
            if (party == null)
            {
                return;
            }

            // Vanilla sim grants no Tactics XP from naval map events. The option uses the land amount instead.
            if (TacticsXp.IsNavalBattle(party) && !Settings.Current.TacticsXpFromSeaBattles)
            {
                return;
            }

            int desired = TacticsXp.XpForKill(affectedCharacter);
            // Vanilla already applied Ceiling(0.02 * 1) = 1 when commander had a party.
            int extra = desired - (vanillaGranted ? 1 : 0);
            if (extra > 0)
            {
                SkillLevelingManager.OnTacticsUsed(party, extra);
            }
        }
    }

    /// <summary>
    /// Land auto-resolve grants Tactics XP in OnSimulationCombatKill and skips naval map events. With the option on,
    /// a naval kill pays the party leader the same amount. Mariner XP from NavalSkillLevellingManager is left alone.
    /// </summary>
    [HarmonyPatch(typeof(DefaultSkillLevelingManager), nameof(DefaultSkillLevelingManager.OnSimulationCombatKill))]
    internal static class TacticsXpNavalSimulationPatch
    {
        private static void Postfix(CharacterObject affectedCharacter, PartyBase commanderParty)
        {
            if (!Settings.Current.TacticsXpFromSeaBattles || affectedCharacter == null
                || commanderParty == null || !commanderParty.IsMobile
                || commanderParty.MapEvent == null || !commanderParty.MapEvent.IsNavalMapEvent
                || commanderParty.LeaderHero == null
                || commanderParty.LeaderHero == affectedCharacter.HeroObject)
            {
                return;
            }

            int xp = TacticsXp.XpForKill(affectedCharacter);
            if (xp > 0)
            {
                SkillLevelingManager.OnTacticsUsed(commanderParty.MobileParty, xp);
            }
        }
    }
}
