using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using SandBox.Missions.MissionLogics;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace PerkFixesAndRebalance
{
    /// <summary>
    /// Tactics XP per kill, shared by role (MCM TacticsXpPerKill).
    /// Vanilla pays a fought battle's Tactics XP on every hit (1 for a troop's hit, 2% of a hero's own hit XP) to
    /// Team.Leader, which is the player character whenever it is alive on the team, so it takes a whole AI-led army's XP.
    /// Vanilla auto-resolve pays 2% of the downed troop's XP reward per kill to the side's leading party, and nothing at sea.
    /// With the option on, both modes pay only for a downed enemy (killed or knocked out), on land and at sea, by the
    /// downed enemy's tier or a hero's level, whoever struck it:
    /// - the striking troop's commander (its army leader; a party outside an army is its own army) gets 60%;
    /// - its party leader gets 50%;
    /// - its formation captain gets 40% as Tactics XP and 40% as Leadership XP (in auto-resolve, RBM's captain).
    /// A hero's shares add up, so a lone party's leader gets 110% of its own party's kills, and a hero's own kills
    /// count. A party with no hero leader pays vanilla's recipient the commander share.
    /// </summary>
    internal static class TacticsXp
    {
        /// <summary>Kill XP for troop tiers 0 to 6.</summary>
        private static readonly int[] KillXpByTier = { 2, 3, 4, 6, 8, 10, 15 };

        private const float CommanderShare = 0.6f;
        private const float PartyLeaderShare = 0.5f;
        private const float CaptainShare = 0.4f;

        [ThreadStatic]
        private static Agent _strikerAgent;

        internal static bool Enabled => Settings.Current.TacticsXpPerKill;

        /// <summary>The striking agent while BattleAgentLogic.EnemyHitReward runs, otherwise null.</summary>
        internal static Agent StrikerAgent
        {
            get => _strikerAgent;
            set => _strikerAgent = value;
        }

        /// <summary>Tactics XP one downed enemy pays: by tier for a troop, half its level (rounded up) for a hero.</summary>
        internal static int KillXp(CharacterObject downed)
        {
            if (downed.IsHero)
            {
                int level = downed.HeroObject?.Level ?? downed.Level;
                return MathF.Ceiling(level / 2f);
            }

            int tier = MathF.Max(0, MathF.Min(downed.Tier, KillXpByTier.Length - 1));
            return KillXpByTier[tier];
        }

        /// <summary>The leader vanilla pays for a party: its LeaderHero, as GetEffectiveRoleHolder(PartyLeader) returns.</summary>
        internal static Hero LeaderOf(PartyBase party)
        {
            return party != null && party.IsMobile ? party.MobileParty.LeaderHero : null;
        }

        /// <summary>
        /// Pays one downed enemy. <paramref name="fallback"/> is the hero vanilla would pay, used as the commander when
        /// the striking party has no hero leader (garrisons, militia, caravans).
        /// </summary>
        internal static void PayKill(CharacterObject downed, PartyBase strikerParty, Hero fallback, Hero captain)
        {
            int killXp = KillXp(downed);
            if (killXp <= 0)
            {
                return;
            }

            MobileParty party = strikerParty?.MobileParty;
            Hero commander = CommanderOf(party) ?? fallback;
            Hero partyLeader = party?.LeaderHero;

            GiveXp(commander, DefaultSkills.Tactics, CommanderShare * killXp);
            GiveXp(partyLeader, DefaultSkills.Tactics, PartyLeaderShare * killXp);

            GiveXp(captain, DefaultSkills.Tactics, CaptainShare * killXp);
            GiveXp(captain, DefaultSkills.Leadership, CaptainShare * killXp);
        }

        /// <summary>The army leader when the army leader's party is in the same battle, otherwise the party's own leader.</summary>
        private static Hero CommanderOf(MobileParty party)
        {
            if (party == null)
            {
                return null;
            }

            MobileParty armyLeaderParty = party.Army?.LeaderParty;
            if (armyLeaderParty != null && armyLeaderParty != party && armyLeaderParty.LeaderHero != null
                && party.MapEvent != null && armyLeaderParty.MapEvent == party.MapEvent)
            {
                return armyLeaderParty.LeaderHero;
            }

            return party.LeaderHero;
        }

        /// <summary>Randomized rounding keeps small shares exact on average; character-level XP rounds each call.</summary>
        private static void GiveXp(Hero hero, SkillObject skill, float xp)
        {
            if (hero == null || !hero.IsAlive || xp <= 0f)
            {
                return;
            }

            int amount = MBRandom.RoundRandomized(xp);
            if (amount > 0)
            {
                hero.AddSkillXp(skill, amount);
            }
        }
    }

    /// <summary>
    /// Remembers which agent struck, for the OnCombatHit patch below. War Sails' NavalBattleAgentLogic inherits this
    /// method, so sea battles pass through here too.
    /// </summary>
    [HarmonyPatch(typeof(BattleAgentLogic), "EnemyHitReward")]
    internal static class TacticsXpStrikerPatch
    {
        private static void Prefix(Agent affectorAgent)
        {
            TacticsXp.StrikerAgent = affectorAgent;
        }

        private static void Finalizer()
        {
            TacticsXp.StrikerAgent = null;
        }
    }

    /// <summary>
    /// Fought battles. Vanilla pays its per-hit Tactics XP only when commander is set, so clearing it stops that payment
    /// and nothing else. The downing hit then pays kill XP by role. Only hits from BattleAgentLogic change, so
    /// tournaments and other callers keep vanilla.
    /// </summary>
    [HarmonyPatch(typeof(DefaultSkillLevelingManager), nameof(DefaultSkillLevelingManager.OnCombatHit))]
    internal static class TacticsXpFoughtBattlePatch
    {
        private static void Prefix(ref Hero commander, out Hero __state)
        {
            __state = commander;
            if (TacticsXp.Enabled && TacticsXp.StrikerAgent != null)
            {
                commander = null;
            }
        }

        private static void Postfix(CharacterObject affectedCharacter, bool isTeamKill, bool isFatal, Hero __state)
        {
            Agent striker = TacticsXp.StrikerAgent;
            if (!TacticsXp.Enabled || striker == null || isTeamKill || !isFatal || affectedCharacter == null)
            {
                return;
            }

            PartyBase strikerParty = striker.Origin?.BattleCombatant as PartyBase;
            Hero captain = (striker.Formation?.Captain?.Character as CharacterObject)?.HeroObject;
            TacticsXp.PayKill(affectedCharacter, strikerParty, __state?.PartyBelongedTo?.LeaderHero, captain);
        }
    }

    /// <summary>
    /// Auto-resolve. Vanilla pays its per-kill Tactics XP only through commanderParty, and skips sea battles. Clearing
    /// it stops that payment but keeps the striking hero's weapon XP. War Sails' Mariner XP reads its own copy and stays.
    /// </summary>
    [HarmonyPatch(typeof(DefaultSkillLevelingManager), nameof(DefaultSkillLevelingManager.OnSimulationCombatKill))]
    internal static class TacticsXpAutoResolvePatch
    {
        private static void Prefix(ref PartyBase commanderParty, out PartyBase __state)
        {
            __state = commanderParty;
            if (TacticsXp.Enabled)
            {
                commanderParty = null;
            }
        }

        private static void Postfix(CharacterObject affectorCharacter, CharacterObject affectedCharacter,
            PartyBase affectorParty, PartyBase __state)
        {
            if (!TacticsXp.Enabled || affectedCharacter == null)
            {
                return;
            }

            TacticsXp.PayKill(affectedCharacter, affectorParty, TacticsXp.LeaderOf(__state),
                RbmAutoResolveCaptains.For(affectorParty, affectorCharacter));
        }
    }

    /// <summary>
    /// Vanilla auto-resolve skips the kill reward when the downed hero died (only a knockout pays). A fought battle pays
    /// the downing hit either way, so this pays a killed hero too.
    /// </summary>
    [HarmonyPatch(typeof(MapEventSide), "ApplySimulatedHitRewardToSelectedTroop")]
    internal static class TacticsXpAutoResolveKilledHeroPatch
    {
        private const string SelectedDescriptorField = "_selectedSimulationTroopDescriptor";

        private static AccessTools.FieldRef<MapEventSide, UniqueTroopDescriptor> _selectedDescriptor;

        private static bool Prepare()
        {
            if (AccessTools.Field(typeof(MapEventSide), SelectedDescriptorField) == null)
            {
                return false;
            }

            _selectedDescriptor = AccessTools.FieldRefAccess<MapEventSide, UniqueTroopDescriptor>(SelectedDescriptorField);
            return true;
        }

        private static void Postfix(MapEventSide __instance, CharacterObject strikerTroop, CharacterObject attackedTroop,
            bool isFinishingStrike)
        {
            if (!TacticsXp.Enabled || !isFinishingStrike || attackedTroop == null || !attackedTroop.IsHero
                || attackedTroop.HeroObject == null || !attackedTroop.HeroObject.IsDead)
            {
                return;
            }

            PartyBase strikerParty = __instance.GetAllocatedTroopParty(_selectedDescriptor(__instance));
            TacticsXp.PayKill(attackedTroop, strikerParty, TacticsXp.LeaderOf(__instance.LeaderParty),
                RbmAutoResolveCaptains.For(strikerParty, strikerTroop));
        }
    }

    /// <summary>
    /// RBM's detailed auto-resolve picks one captain per troop class (infantry, archers, cavalry, horse archers) for each
    /// side, from the player's Order of Battle or by sergeant score, and drops fallen ones each round. Read through
    /// reflection so the mod runs without RBM. Vanilla auto-resolve has no captains, so this returns null there.
    /// </summary>
    internal static class RbmAutoResolveCaptains
    {
        private static bool _resolved;
        private static IDictionary _battles;
        private static FieldInfo _attackerCommand;
        private static FieldInfo _defenderCommand;
        private static FieldInfo _captains;
        private static MethodInfo _bucketOf;

        internal static Hero For(PartyBase strikerParty, CharacterObject striker)
        {
            MapEvent mapEvent = strikerParty?.MapEvent;
            if (striker == null || mapEvent == null || !Resolve() || !_battles.Contains(mapEvent))
            {
                return null;
            }

            FieldInfo commandField = strikerParty.Side == BattleSideEnum.Attacker ? _attackerCommand : _defenderCommand;
            object command = commandField.GetValue(_battles[mapEvent]);
            if (command == null || !(_captains.GetValue(command) is CharacterObject[] captains))
            {
                return null;
            }

            // The captain array, not RBM's CaptainFor, so a captain's own kills count too.
            int bucket = (int)_bucketOf.Invoke(null, new object[] { striker });
            CharacterObject captain = bucket >= 0 && bucket < captains.Length ? captains[bucket] : null;
            return captain != null && captain.IsHero ? captain.HeroObject : null;
        }

        private static bool Resolve()
        {
            if (!_resolved)
            {
                _resolved = true;
                try
                {
                    Type stateType = AccessTools.TypeByName("RBMAutoResolve.SimulationBattleState");
                    Type commandType = AccessTools.TypeByName("RBMAutoResolve.SimulationCommandStructure");
                    Type battleStateType = stateType == null ? null : AccessTools.Inner(stateType, "BattleState");
                    Type sideCommandType = commandType == null ? null : AccessTools.Inner(commandType, "SideCommand");
                    if (battleStateType != null && sideCommandType != null)
                    {
                        _battles = AccessTools.Field(stateType, "_battles")?.GetValue(null) as IDictionary;
                        _attackerCommand = AccessTools.Field(battleStateType, "AttackerCommand");
                        _defenderCommand = AccessTools.Field(battleStateType, "DefenderCommand");
                        _captains = AccessTools.Field(sideCommandType, "Captains");
                        _bucketOf = AccessTools.Method(commandType, "BucketOf", new[] { typeof(CharacterObject) });
                    }
                }
                catch (Exception)
                {
                    _battles = null;
                }
            }

            return _battles != null && _attackerCommand != null && _defenderCommand != null && _captains != null
                && _bucketOf != null;
        }
    }
}
