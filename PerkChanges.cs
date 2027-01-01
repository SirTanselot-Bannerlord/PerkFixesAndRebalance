using System;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace PerkFixesAndRebalance
{
    /// <summary>
    /// Perk data edits. Perks are re-initialized right after their owner's InitializeAll, which runs on every new or loaded
    /// campaign, so the edited bonuses, roles, descriptions and captain troop-usage masks are what the game and the perk UI
    /// both see.
    /// </summary>
    internal static class PerkChanges
    {
        private const int VanillaVandalPercent = 25;
        private const int VanillaShatteringPercent = 50;

        private static DefaultPerks _vanillaPerks;
        private static object _navalPerks;
        private static DefaultSkillEffects _skillEffects;

        // Set at load (null when the change is off) so combat and wage code match the descriptions if MCM is toggled mid-game.
        public static PerkObject RestrictedVandal { get; private set; }
        public static PerkObject WarriorsMight { get; private set; }
        public static bool WarriorsMightOnLand { get; private set; }
        public static PerkObject RestrictedPickedShots { get; private set; }
        public static bool ShieldMovementSpeedFix { get; private set; }
        public static bool FormFittingArmorOnce { get; private set; }
        public static bool WrappedHandlesAllTroops { get; private set; }
        public static bool StrongGripAllTroops { get; private set; }
        public static bool CleanThrustAllTroops { get; private set; }
        public static bool CounterweightAllTroops { get; private set; }
        public static bool FlexibleFighterCavalry { get; private set; }
        public static bool LeaderOrRoleHero { get; private set; }
        public static bool TacticsBattleEffects { get; private set; }
        public static bool TacticalMasteryPartyLeader { get; private set; }
        public static bool TacticsSeaDamageHalf { get; private set; }
        public static bool ArmyCommanderPerksWhenAlone { get; private set; }
        public static bool ArtisanCommunityQuartermaster { get; private set; }
        public static bool MasterworkEngineerSkill { get; private set; }
        public static PerkObject Commodore { get; private set; }
        public static PerkObject EnemyOfTheWood { get; private set; }
        public static PerkObject PortAuthority { get; private set; }
        public static PerkObject BlessingsOfTheSea { get; private set; }
        public static PerkObject Stormrider { get; private set; }
        public static PerkObject MasterAndCommander { get; private set; }
        public static PerkObject FirstMateSpecialArrows { get; private set; }

        public static void ApplyVanilla(DefaultPerks perks)
        {
            _vanillaPerks = perks;
            PerkFixesAndRebalanceSettings s = Settings.Current;
            CrossbowTroops.Clear();

            RestrictedVandal = null;
            if (s.VandalTwoHandedOnly || s.VandalArmorPenetration != VanillaVandalPercent)
            {
                PerkObject vandal = Edit(perks, "_twoHandedVandal",
                    primaryDescription: s.VandalTwoHandedOnly
                        ? "{=PFx_VandalSplit}{VALUE}% armor penetration with two-handed weapons for heroes, and with every attack for troops."
                        : "{=u57OuUZR}{VALUE}% armor penetration with your attacks.",
                    primaryBonus: s.VandalArmorPenetration / 100f,
                    primaryTroopUsageMask: s.VandalTwoHandedOnly ? TroopUsageFlags.TwoHandedUser : TroopUsageFlags.Any);
                RestrictedVandal = s.VandalTwoHandedOnly ? vandal : null;
            }
            else
            {
                Edit(perks, "_twoHandedVandal",
                    primaryDescription: "{=u57OuUZR}{VALUE}% armor penetration with your attacks.",
                    primaryTroopUsageMask: TroopUsageFlags.Any);
            }

            bool clarify = s.ClarifyPerkDescriptions;

            if (clarify)
            {
                Edit(perks, "_oneHandedChinkInTheArmor",
                    primaryDescription: "{=PFx_Chink}{VALUE}% armor penetration.");
                Edit(perks, "_bowHorseMaster",
                    secondaryDescription: "{=PFx_HorseMaster}{VALUE} Bow skill to cavalry and horse archers in your formation, mounted or on foot.");
                Edit(perks, "_crossbowFletcher",
                    primaryDescription: "{=PFx_FletcherA}{VALUE} bolts per crossbow quiver.",
                    secondaryDescription: "{=PFx_FletcherB}{VALUE} bolts per crossbow quiver to troops in your party.");
                Edit(perks, "_bowDeepQuivers",
                    primaryDescription: "{=PFx_DeepQuiversA}{VALUE} extra arrows per bow quiver.",
                    secondaryDescription: "{=PFx_DeepQuiversB}{VALUE} extra arrow per bow quiver to troops in your party.");
                // Add 0.25 prints as "+0.3" and the vanilla sentence adds "%". State the 25 directly.
                Edit(perks, "_throwingRunningThrow",
                    primaryDescription: "{=PFx_RunningThrow}Heroes add 25% of speed gained from moving to the throw.");
                Edit(perks, "_throwingKnockOff",
                    primaryDescription: "{=PFx_KnockOffDismount}Thrown weapons can dismount, ignoring 25% of maximum hit points as dismount resistance.");
                foreach ((string field, string text) in CaptainTexts)
                {
                    EditCaptain(perks, field, text);
                }
            }

            WrappedHandlesAllTroops = s.WrappedHandlesAllTroops;
            StrongGripAllTroops = s.StrongGripAllTroops;
            CleanThrustAllTroops = s.CleanThrustAllTroops;
            CounterweightAllTroops = s.CounterweightAllTroops;
            FlexibleFighterCavalry = s.FlexibleFighterCavalry;
            if (FlexibleFighterCavalry)
            {
                EditCaptain(perks, "_throwingFlexibleFighter", "{=PFx_FlexibleFighterCav}{VALUE} Bow, Crossbow and Throwing skill to infantry and cavalry, and {VALUE} One Handed, Two Handed and Polearm skill to archers and horse archers in your formation.");
            }
            else if (clarify)
            {
                EditCaptain(perks, "_throwingFlexibleFighter", "{=PFx_FlexibleFighter}{VALUE} Bow, Crossbow and Throwing skill to infantry, and {VALUE} One Handed, Two Handed and Polearm skill to archers and horse archers in your formation.");
            }
            // On foot is the tag when the all-troops option is off. The sentence stays the same either way.
            if (WrappedHandlesAllTroops || clarify)
                EditCaptain(perks, "_oneHandedWrappedHandles", "{=PFx_WrappedHandlesAll}{VALUE} One Handed skill to troops in your formation.");
            if (StrongGripAllTroops || clarify)
                EditCaptain(perks, "_twoHandedStrongGrip", "{=PFx_StrongGripAll}{VALUE} Two Handed skill to troops in your formation.");
            if (CleanThrustAllTroops || clarify)
                EditCaptain(perks, "_polearmCleanThrust", "{=PFx_CleanThrustAll}{VALUE} Polearm skill to troops in your formation.");

            ApplyCaptainTroopUsageMasks(perks, s);
            ApplyEffectTroopUsageMasks(perks);

            ShieldMovementSpeedFix = s.ShieldMovementSpeedFix;
            FormFittingArmorOnce = s.FormFittingArmorOnce;
            if (clarify)
            {
                ApplyMovementSpeedDescriptions(perks, ShieldMovementSpeedFix, FormFittingArmorOnce);
            }

            LeaderOrRoleHero = s.LeaderOrRoleHero;
            TacticsBattleEffects = s.TacticsBattleEffects;
            TacticalMasteryPartyLeader = s.TacticalMasteryPartyLeader;
            TacticsSeaDamageHalf = s.TacticsSeaDamageHalf;
            ArmyCommanderPerksWhenAlone = s.ArmyCommanderPerksWhenAlone;
            // Vanilla-accurate autoresolve wording under Clarify; experimental battle-mirror notes override when that option is on
            // (even if Clarify is off, so the MCM change is visible in tooltips).
            if (clarify)
            {
                ApplyTacticsAutoresolveDescriptions(perks);
            }
            if (TacticsBattleEffects)
            {
                ApplyTacticsBattleDescriptions(perks);
            }

            if (TacticalMasteryPartyLeader)
            {
                string masterySim = "{=PFx4_MasteryPL}{VALUE}% damage for every Tactics point above 200 when auto-resolving.";
                string masteryBat = "{=PFx4_MasteryPLBat}{VALUE}% damage for every Tactics point above 200 when auto-resolving.\n+0.05% more damage dealt and less damage taken per point above 200 in battles you fight.";
                Edit(perks, "_tacticsTacticalMastery",
                    primaryRole: PartyRole.PartyLeader,
                    primaryDescription: TacticsBattleEffects ? masteryBat : (clarify ? masterySim : null));
            }

            ArtisanCommunityQuartermaster = s.ArtisanCommunityQuartermaster;
            MasterworkEngineerSkill = s.MasterworkEngineerSkill;

            if (s.FortitudeTonicSurgeon)
            {
                Edit(perks, "_medicineFortitudeTonic", primaryRole: PartyRole.Surgeon);
            }

            float perPoint = s.MinisterOfHealthHitpointsPerSkillPoint;
            if (s.MinisterOfHealthSurgeon || Math.Abs(perPoint - 1f) > 0.001f)
            {
                // Own variable: the {VALUE} formatter rounds to one decimal, which would show 0.675 as 0.7.
                SetMinisterHitpoints(Edit(perks, "_medicineMinisterOfHealth",
                    primaryRole: s.MinisterOfHealthSurgeon ? PartyRole.Surgeon : (PartyRole?)null, primaryBonus: perPoint,
                    primaryDescription: "{=PFx_Minister}+{HP_PER_POINT} hit points to troops for every point of Medicine above 250."), perPoint);
            }
            else if (clarify)
            {
                // Vanilla reads the party leader, but labels Personal.
                // A re-apply keeps the text set above, so its variable needs a value again.
                SetMinisterHitpoints(Edit(perks, "_medicineMinisterOfHealth", primaryRole: PartyRole.PartyLeader), perPoint);
            }

            if (s.SledgesSurgeon)
            {
                Edit(perks, "_medicineSledges", secondaryRole: PartyRole.Surgeon);
            }

            // Slider is percentage points (vanilla 0.5 → AddFactor ±0.005). Always set so MCM Done can restore vanilla.
            float priceOfLoyalty = s.PriceOfLoyaltyPercentPerSkillPoint * 0.01f;
            Edit(perks, "_stewardPriceOfLoyalty", primaryBonus: -priceOfLoyalty, secondaryBonus: priceOfLoyalty);

            // Secondary only: personal HP per Athletics above 250. Primary stun-on-block stays vanilla.
            Edit(perks, "_athleticsMightyBlow", secondaryBonus: s.MightyBlowHitpointsPerSkillPoint);

            if (clarify)
            {
                ApplyVanillaRoleLabelFixes(perks);
                Edit(perks, "_rogueryScarface",
                    secondaryDescription: "{=PFx_ScarfaceGov}{VALUE}% chance per day for +1 relation with a random gang leader in the governed settlement.");
                Edit(perks, "_tradeRapidDevelopment",
                    secondaryDescription: "{=PFx_RapidDevelopment}{VALUE}% price penalty while buying clay, iron, silver and cotton.");
                Edit(perks, "_tradeTradeyardForeman",
                    primaryDescription: "{=PFx_TradeyardForeman}{VALUE}% price penalty while selling pottery, tools, jewelry and cotton.");
            }

            if (s.PickedShotsCrossbowOnly)
            {
                RestrictedPickedShots = Edit(perks, "_crossbowPickedShots",
                    primaryDescription: "{=PFx_PickedShotsA}{VALUE}% wages of tier 4+ troops.",
                    secondaryDescription: "{=PFx_PickedShotsB}{VALUE} hit points to troops in your party.",
                    primaryTroopUsageMask: TroopUsageFlags.CrossbowUser,
                    secondaryTroopUsageMask: TroopUsageFlags.CrossbowUser);
            }
            else
            {
                RestrictedPickedShots = null;
                // Vanilla leaves the wage side empty while the sentence says ranged troops. Hit points are already Ranged.
                Edit(perks, "_crossbowPickedShots", primaryTroopUsageMask: TroopUsageFlags.Ranged);
            }

            ApplyTacticsSeaDamageEnvironments(perks, TacticsSeaDamageHalf);
        }

        /// <summary>
        /// These primaries are auto-resolve damage that can occur in a sea battle. NavalReduced is a flat half at sea.
        /// Counter Offensive's secondary is the same kind of damage. Field battles exist at sea, so that primary stays in.
        /// Cavalry, named land terrain, and sieges stay land-only, including after an earlier build tagged them.
        /// Captain secondaries stay land-only. Pre-battle Maneuvers is not flagged: sim adds the full skill gap once the perk counts as present.
        /// </summary>
        private static void ApplyTacticsSeaDamageEnvironments(DefaultPerks perks, bool halfAtSea)
        {
            PerkObject.EffectEnvironment environment = halfAtSea
                ? PerkObject.EffectEnvironment.NavalReduced
                : PerkObject.EffectEnvironment.LandOnly;
            foreach (string field in TacticsSeaDamagePrimary)
            {
                Edit(perks, field, primaryEffectEnvironment: environment);
            }

            Edit(perks, "_tacticsCounteroffensive",
                primaryEffectEnvironment: environment,
                secondaryEffectEnvironment: environment);

            // Put back a tag from an earlier build. These conditions do not happen at sea.
            foreach (string field in TacticsSeaDamageStaysLand)
            {
                Edit(perks, field, primaryEffectEnvironment: PerkObject.EffectEnvironment.LandOnly);
            }
        }

        private static readonly string[] TacticsSeaDamagePrimary =
        {
            "_tacticsLooseFormations",
            "_tacticsLawKeeper",
            "_tacticsCoaching",
            "_tacticsEliteReserves",
            "_tacticsEncirclement",
        };

        private static readonly string[] TacticsSeaDamageStaysLand =
        {
            "_tacticsTightFormations",
            "_tacticsExtendedSkirmish",
            "_tacticsDecisiveBattle",
            "_tacticsBesieged",
        };

        /// <summary>
        /// Role headers that do not match how the game reads the perk. Sites that call GetPerkValue on the leader
        /// ignore the role. Besieged, Warlord, Famous Commander and Deep Pockets are paid by AddPerkBonusForCharacter,
        /// which only runs while the role is Personal. <see cref="RelabeledLeaderBonusPatch"/> keeps those payouts.
        /// </summary>
        private static void ApplyVanillaRoleLabelFixes(DefaultPerks perks)
        {
            Edit(perks, "_rogueryRogueExtraordinaire", primaryRole: PartyRole.PartyLeader);
            Edit(perks, "_charmImmortalCharm", primaryRole: PartyRole.ClanLeader);
            Edit(perks, "_rogueryDeepPockets", secondaryRole: PartyRole.PartyLeader);
            Edit(perks, "_leadershipWePledgeOurSwords", primaryRole: PartyRole.ClanLeader);
            // Disorganized-morale check uses LeaderHero, not any party member.
            Edit(perks, "_tacticsImproviser", primaryRole: PartyRole.PartyLeader);

            // Battle and siege rewards: Personal label, but the caller already passes the party leader.
            Edit(perks, "_charmWarlord", primaryRole: PartyRole.PartyLeader);
            // Renown uses the winning party's leader. Recruitment XP checks the hero who recruits, so that side stays Personal.
            Edit(perks, "_leadershipFamousCommander", primaryRole: PartyRole.PartyLeader);
            Edit(perks, "_tacticsBesieged", secondaryRole: PartyRole.PartyLeader);
        }

        public static void ApplyNaval(object perks)
        {
            _navalPerks = perks;
            PerkFixesAndRebalanceSettings s = Settings.Current;
            WarriorsMight = Get(perks, "_warriorsMight");
            WarriorsMightOnLand = s.WarriorsMightOnLand && WarriorsMight != null;

            // Vanilla is already naval-only. The slider only changes the percent and leaves that flag alone.
            if (s.ShatteringArmorPenetration != VanillaShatteringPercent)
            {
                float shatterBonus = s.ShatteringArmorPenetration / 100f;
                Edit(perks, "_shatteringBlow", primaryBonus: shatterBonus, secondaryBonus: shatterBonus);
                Edit(perks, "_shatteringVolley", primaryBonus: shatterBonus, secondaryBonus: shatterBonus);
            }

            ArmyCommanderPerksWhenAlone = s.ArmyCommanderPerksWhenAlone;
            Commodore = Get(perks, "_commodore");
            EnemyOfTheWood = Get(perks, "_enemyOfTheWood");

            bool clarify = s.ClarifyPerkDescriptions;
            if (clarify)
            {
                Edit(perks, "_streamlinedOperations",
                    primaryDescription: "{=PFx_StreamlinedOps}{VALUE}% ballista reload speed.");
                Edit(perks, "_navalBombardment",
                    primaryDescription: "{=PFx_NavalBombardment}Shipboard ballistas fire during sieges. Not implemented in War Sails: has no effect.");
                Edit(perks, "_commodore",
                    primaryDescription: ArmyCommanderPerksWhenAlone
                        ? "{=PFx_CommodoreAlone}Your flagship figurehead bonus applies to all of your ships' crews. In an army you lead, each party gets the same from its own flagship."
                        : "{=PFx_Commodore}In an army you lead, each party's flagship figurehead bonus applies to that party's troops on all of its ships.");
            }

            FirstMateSpecialArrows = s.SpecialArrowsFirstMate ? Get(perks, "_specialArrows") : null;

            PortAuthority = Get(perks, "_portAuthority");
            BlessingsOfTheSea = Get(perks, "_blessingsOfTheSea");
            Stormrider = Get(perks, "_stormrider");
            MasterAndCommander = Get(perks, "_masterAndCommander");

            if (clarify)
            {
                foreach ((string field, string text) in NavalCaptainTexts)
                {
                    EditCaptain(perks, field, text);
                }

                ApplyNavalRoleLabelFixes(perks);
            }

            ApplyNavalCaptainTroopUsageMasks(perks);
            // Wage cut scales with mounted troops' wages, horse archers included. Cargo weight stays untagged.
            Edit(perks, "_navalHorde", primaryTroopUsageMask: TroopUsageFlags.Mounted);
            // Kick, shield bash, and weapon bash are on-foot actions. Same mask as Dirty Fighting.
            Edit(perks, "_bruteForce", primaryTroopUsageMask: TroopUsageFlags.OnFoot | TroopUsageFlags.Melee);
            // Enemy morale, ship capacity, and prisoner capture. No troop class receives them.
            Edit(perks, "_enemyOfTheWood", primaryTroopUsageMask: TroopUsageFlags.Undefined);
            Edit(perks, "_popularCaptain", secondaryTroopUsageMask: TroopUsageFlags.Undefined);
            Edit(perks, "_riverRaider", secondaryTroopUsageMask: TroopUsageFlags.Undefined);
            // Deck speed is bipedal. Naval crew spawn on foot, and a rider moves at the horse's speed.
            Edit(perks, "_windRider",
                primaryTroopUsageMask: TroopUsageFlags.OnFoot,
                secondaryTroopUsageMask: TroopUsageFlags.OnFoot);
            // The helm is a standing point, and naval agents spawn without horses.
            Edit(perks, "_theHelmsmansShield", primaryTroopUsageMask: TroopUsageFlags.OnFoot);

            if (s.PortAuthorityFirstMate) Edit(perks, "_portAuthority", primaryRole: PartyRole.FirstMate);
            if (s.BlessingsOfTheSeaFirstMate) Edit(perks, "_blessingsOfTheSea", primaryRole: PartyRole.FirstMate);
            if (s.MerchantFleetFirstMate) Edit(perks, "_merchantFleet", primaryRole: PartyRole.FirstMate);
            if (s.GildedPurseFirstMate) Edit(perks, "_gildedPurse", primaryRole: PartyRole.FirstMate);
            if (s.PopularCaptainFirstMate) Edit(perks, "_popularCaptain", secondaryRole: PartyRole.FirstMate);
            if (s.ShipwrightsHandFirstMate) Edit(perks, "_shipwrightsHand", primaryRole: PartyRole.FirstMate);

            if (s.UnflinchingNavigator) Edit(perks, "_unflinching", primaryRole: PartyRole.Navigator);
            if (s.ShoreMasterNavigator) Edit(perks, "_shoreMaster", primaryRole: PartyRole.Navigator);

            if (s.StormriderNavigator) Edit(perks, "_stormrider", secondaryRole: PartyRole.Navigator);
            if (s.MasterAndCommanderNavigator) Edit(perks, "_masterAndCommander", secondaryRole: PartyRole.Navigator);
            if (s.FleetCommanderNavigator)
            {
                Edit(perks, "_fleetCommander", primaryRole: PartyRole.Navigator, secondaryRole: PartyRole.Navigator);
            }
        }

        /// <summary>
        /// Clarify-only auto-resolve texts. These party-leader sim effects are land-only outliers vs most combat perks;
        /// Tactical Mastery is the further exception that also runs at sea at half strength.
        /// </summary>
        private static void ApplyTacticsAutoresolveDescriptions(DefaultPerks perks)
        {
            Edit(perks, "_tacticsTightFormations",
                primaryDescription: "{=PFx4_TightSim}{VALUE}% damage by your infantry against cavalry when auto-resolving.");
            Edit(perks, "_tacticsLooseFormations",
                primaryDescription: "{=PFx4_LooseSim}{VALUE}% damage taken by your infantry from ranged troops when auto-resolving.");
            Edit(perks, "_tacticsExtendedSkirmish",
                primaryDescription: "{=PFx4_ExtSkirmSim}{VALUE}% damage in snowy and forest terrain when auto-resolving.");
            Edit(perks, "_tacticsDecisiveBattle",
                primaryDescription: "{=PFx4_DecBattleSim}{VALUE}% damage in plains, steppes and deserts when auto-resolving.");
            Edit(perks, "_tacticsLawKeeper",
                primaryDescription: "{=PFx4_LawKeeperSim}{VALUE}% damage against bandits when auto-resolving.");
            Edit(perks, "_tacticsCoaching",
                primaryDescription: "{=PFx4_CoachingSim}{VALUE}% damage when auto-resolving.");
            Edit(perks, "_tacticsEliteReserves",
                primaryDescription: "{=PFx4_EliteSim}{VALUE}% damage taken by tier 3+ troops when auto-resolving.");
            Edit(perks, "_tacticsEncirclement",
                primaryDescription: "{=PFx4_EncircleSim}{VALUE}% damage when auto-resolving while you outnumber the enemy.");
            Edit(perks, "_tacticsCounteroffensive",
                primaryDescription: "{=PFx4_CounterOffASim}{VALUE}% damage when auto-resolving as the attacker in a field battle.",
                secondaryDescription: "{=PFx4_CounterOffBSim}{VALUE}% damage when auto-resolving while outnumbered.");
            Edit(perks, "_scoutingVanguard",
                primaryDescription: "{=PFx4_VanguardASim}{VALUE}% damage when auto-resolving as the attacker.",
                secondaryDescription: "{=PFx4_VanguardBSim}{VALUE}% damage when auto-resolving a sally out.");
            Edit(perks, "_scoutingRearguard",
                secondaryDescription: "{=PFx4_RearguardSim}{VALUE}% damage when auto-resolving while defending your siege camp.");
            Edit(perks, "_leadershipTrustedCommander",
                secondaryDescription: "{=PFx4_TrustedSim}{VALUE}% experience for troops when auto-resolving.");

            Edit(perks, "_tacticsPreBattleManeuvers",
                secondaryDescription: "{=PFx4_PreBattleSim}{VALUE}% battle advantage for every 100 Tactics your side's commander has over the enemy commander when auto-resolving.");
            Edit(perks, "_scoutingPatrols",
                secondaryDescription: "{=PFx4_PatrolsSim}{VALUE}% battle advantage against bandits when auto-resolving. Uses your side's commander.");

            Edit(perks, "_tacticsBesieged",
                primaryDescription: "{=PFx4_BesiegedSim}{VALUE}% damage when auto-resolving as the attacker in a siege. Needs the perk on any hero in this party.");
            Edit(perks, "_tacticsOnTheMarch",
                primaryDescription: "{=PFx4_OnTheMarchSim}{VALUE}% fortification bonus to the enemy when auto-resolving a siege.");
            if (!TacticalMasteryPartyLeader)
            {
                Edit(perks, "_tacticsTacticalMastery",
                    primaryDescription: "{=PFx4_MasterySim}{VALUE}% damage for every Tactics point above 200 when auto-resolving. Only the army leader's own party.");
            }
        }

        /// <summary>
        /// Experimental: auto-resolve line, then a second line that mirrors the same effect for battles you fight.
        /// </summary>
        private static void ApplyTacticsBattleDescriptions(DefaultPerks perks)
        {
            // Battle mirror checks IsInfantry. Tight: your infantry hit mounted enemies. Loose: your infantry take the ranged hits.
            TroopUsageFlags infantry =
                TroopUsageFlags.OnFoot | TroopUsageFlags.Melee | TroopUsageFlags.OneHandedUser
                | TroopUsageFlags.ShieldUser | TroopUsageFlags.TwoHandedUser | TroopUsageFlags.PolearmUser;

            Edit(perks, "_tacticsTightFormations",
                primaryDescription: "{=PFx4_TightBat}{VALUE}% damage against cavalry when auto-resolving.\n+5% damage against cavalry in battles you fight.",
                primaryTroopUsageMask: infantry);
            Edit(perks, "_tacticsLooseFormations",
                primaryDescription: "{=PFx4_LooseBat}{VALUE}% damage taken from ranged troops when auto-resolving.\n-5% damage taken from ranged troops in battles you fight.",
                primaryTroopUsageMask: infantry);
            Edit(perks, "_tacticsExtendedSkirmish",
                primaryDescription: "{=PFx4_ExtSkirmBat}{VALUE}% damage in snowy and forest terrain when auto-resolving.\n+5% damage in snowy and forest terrain in battles you fight.");
            Edit(perks, "_tacticsDecisiveBattle",
                primaryDescription: "{=PFx4_DecBattleBat}{VALUE}% damage in plains, steppes and deserts when auto-resolving.\n+2.5% damage in plains, steppes and deserts in battles you fight.");
            Edit(perks, "_tacticsLawKeeper",
                primaryDescription: "{=PFx4_LawKeeperBat}{VALUE}% damage against bandits when auto-resolving.\n+5% damage against bandits in battles you fight.");
            Edit(perks, "_tacticsCoaching",
                primaryDescription: "{=PFx4_CoachingBat}{VALUE}% damage when auto-resolving.\n+1% damage in battles you fight.");
            Edit(perks, "_tacticsEliteReserves",
                primaryDescription: "{=PFx4_EliteBat}{VALUE}% damage taken by tier 3+ troops when auto-resolving.\n-4% damage taken by tier 3+ troops in battles you fight.");
            Edit(perks, "_tacticsEncirclement",
                primaryDescription: "{=PFx4_EncircleBat}{VALUE}% damage when auto-resolving while you outnumber the enemy.\n+2.5% damage while you outnumber the enemy in battles you fight.");
            Edit(perks, "_tacticsCounteroffensive",
                primaryDescription: "{=PFx4_CounterOffABat}{VALUE}% damage when auto-resolving as the attacker in a field battle.\n+2% damage as the attacker in field battles you fight.",
                secondaryDescription: "{=PFx4_CounterOffBBat}{VALUE}% damage when auto-resolving while outnumbered.\n+2% damage while outnumbered in battles you fight.");
            Edit(perks, "_scoutingVanguard",
                primaryDescription: "{=PFx4_VanguardABat}{VALUE}% damage when auto-resolving as the attacker.\n+2.5% damage as the attacker in battles you fight.",
                secondaryDescription: "{=PFx4_VanguardBBat}{VALUE}% damage when auto-resolving a sally out.\n+5% damage in sally outs you fight.");
            Edit(perks, "_scoutingRearguard",
                secondaryDescription: "{=PFx4_RearguardBat}{VALUE}% damage when auto-resolving while defending your siege camp.\n+5% damage while defending your siege camp in battles you fight.");
            Edit(perks, "_leadershipTrustedCommander",
                secondaryDescription: "{=PFx4_TrustedBat}{VALUE}% experience for troops when auto-resolving.\n+4% experience for troops in battles you fight.");

            Edit(perks, "_tacticsPreBattleManeuvers",
                secondaryDescription: "{=PFx4_PreBattleBat}{VALUE}% damage for every 100 Tactics your side's commander has over the enemy commander when auto-resolving.\nSame damage bonus in battles you fight.");
            Edit(perks, "_scoutingPatrols",
                secondaryDescription: "{=PFx4_PatrolsBat}{VALUE}% battle advantage against bandits when auto-resolving.\n+5% damage against bandits in battles you fight. Uses your side's commander.");

            Edit(perks, "_tacticsBesieged",
                primaryDescription: "{=PFx4_BesiegedBat}{VALUE}% damage when auto-resolving as the attacker in a siege.\n+5% damage as the attacker in sieges you fight. Needs the perk on any hero in this party.");
            Edit(perks, "_tacticsOnTheMarch",
                primaryDescription: "{=PFx4_OnTheMarchBat}{VALUE}% fortification bonus to the enemy when auto-resolving a siege.\n+2% damage when attacking in sieges you fight.");
            if (!TacticalMasteryPartyLeader)
            {
                Edit(perks, "_tacticsTacticalMastery",
                    primaryDescription: "{=PFx4_MasteryBat}{VALUE}% damage for every Tactics point above 200 when auto-resolving. Only the army leader's own party.\n+0.05% more damage dealt and less damage taken per point above 200 in battles you fight.");
            }
        }

        public static void ApplySkillEffects(DefaultSkillEffects effects)
        {
            _skillEffects = effects;
            PerkFixesAndRebalanceSettings s = Settings.Current;
            if (!s.ClarifyPerkDescriptions && !s.TacticsBattleEffects)
            {
                return;
            }

            SkillEffect advantage = Traverse.Create(effects).Field("_effectTacticsAdvantage").GetValue<SkillEffect>();
            SkillEffect sacrifice = Traverse.Create(effects).Field("_effectTacticsTroopSacrificeReduction").GetValue<SkillEffect>();
            SkillEffect morale = Traverse.Create(effects).Field("_effectLeadershipMoraleBonus").GetValue<SkillEffect>();
            SkillEffect garrison = Traverse.Create(effects).Field("_effectLeadershipGarrisonSizeBonus").GetValue<SkillEffect>();

            if (sacrifice != null && s.ClarifyPerkDescriptions)
            {
                // Still Personal: fleeing uses the player character, not party leader role lookup.
                EditSkillEffect(sacrifice, "{=PFx5_TacticsFlee}Fewer troops lost when fleeing: +{a0}%");
            }

            // Fight damage line is a separate bullet in TacticsSkillTooltipPatch (also Party Leader).
            if (advantage != null && (s.ClarifyPerkDescriptions || s.TacticsBattleEffects))
            {
                EditSkillEffect(advantage, "{=PFx5_TacticsAdv}Battle advantage when auto-resolving land battles: +{a0}%",
                    PartyRole.PartyLeader);
            }

            if (s.ClarifyPerkDescriptions)
            {
                if (morale != null)
                {
                    EditSkillEffect(morale, "{=PFx5_LeadMorale}Party morale: +{a0}", PartyRole.PartyLeader);
                }

                // Code reads the clan leader's Leadership, not the party leader.
                if (garrison != null)
                {
                    EditSkillEffect(garrison, "{=PFx5_LeadGarrison}Garrison size: +{a0}", PartyRole.ClanLeader);
                }
            }
        }

        private static void EditSkillEffect(SkillEffect effect, string description, PartyRole? role = null)
        {
            effect.Initialize(
                new TextObject(description),
                effect.EffectedSkill,
                role ?? effect.Role,
                effect.Bonus,
                effect.IncrementType,
                effect.BaseValue,
                effect.LimitMin,
                effect.LimitMax);
        }

        /// <summary>
        /// Fills {HP_PER_POINT} in the Minister of Health text. Set on both objects: with no secondary line,
        /// PerkObject.Initialize gives Description a copy of PrimaryDescription.
        /// </summary>
        private static void SetMinisterHitpoints(PerkObject perk, float perPoint)
        {
            if (perk == null)
            {
                return;
            }

            string value = perPoint.ToString("0.###");
            perk.PrimaryDescription?.SetTextVariable("HP_PER_POINT", value);
            perk.Description?.SetTextVariable("HP_PER_POINT", value);
        }

        /// <summary>Re-apply after MCM is ready; InitializeAll can run before settings load.</summary>
        internal static void ReapplyAll()
        {
            if (_vanillaPerks != null)
            {
                ApplyVanilla(_vanillaPerks);
            }

            if (_navalPerks != null)
            {
                ApplyNaval(_navalPerks);
            }

            if (_skillEffects != null)
            {
                ApplySkillEffects(_skillEffects);
            }
        }

        /// <summary>
        /// Captain movement speed raises the troop's own speed multiplier, which a mounted troop doesn't use. Without the
        /// shield fix, the first seven are only read while the troop has no shield in its off hand; without the Form Fitting
        /// fix, Form Fitting Armor is read a second time for tier 3+ infantry. Sprint checks the infantry troop class.
        /// </summary>
        private static void ApplyMovementSpeedDescriptions(DefaultPerks perks, bool shieldFix, bool formFittingOnce)
        {
            if (!shieldFix)
            {
                Edit(perks, "_athleticsMorningExercise", secondaryDescription: "{=PFx_MorningExerciseNoShield}{VALUE}% combat movement speed to troops in your formation not holding a shield.");
                Edit(perks, "_athleticsSprint", secondaryDescription: "{=PFx_Sprint}{VALUE}% combat movement speed to troops in your formation not holding a shield.");
            }

            Edit(perks, "_oneHandedShieldBearer", secondaryDescription: shieldFix
                ? "{=PFx_ShieldBearer}{VALUE}% movement speed to troops in your formation."
                : "{=PFx_ShieldBearerNoShield}{VALUE}% movement speed to troops in your formation not holding a shield.");
            Edit(perks, "_oneHandedFleetOfFoot", secondaryDescription: shieldFix
                ? "{=PFx_FleetOfFoot}{VALUE}% movement speed to troops in your formation."
                : "{=PFx_FleetOfFootNoShield}{VALUE}% movement speed to troops in your formation not holding a shield.");
            Edit(perks, "_polearmFootwork", secondaryDescription: shieldFix
                ? "{=PFx_Footwork}{VALUE}% movement speed to troops in your formation."
                : "{=PFx_FootworkNoShield}{VALUE}% movement speed to troops in your formation not holding a shield.");
            Edit(perks, "_twoHandedRecklessCharge", secondaryDescription: shieldFix
                ? "{=PFx_RecklessCharge}{VALUE}% damage with any attack and movement speed to troops in your formation."
                : "{=PFx_RecklessChargeShield}{VALUE}% damage with any attack and movement speed to troops in your formation. No movement speed while holding a shield.");

            Edit(perks, "_athleticsFormFittingArmor", secondaryDescription: formFittingOnce
                ? "{=PFx_FormFittingOnce}{VALUE}% combat movement speed to tier 3+ troops in your formation."
                : shieldFix
                    ? "{=PFx_FormFittingShield}{VALUE}% combat movement speed to tier 3+ troops in your formation, doubled for infantry."
                    : "{=PFx_FormFitting}{VALUE}% combat movement speed to tier 3+ infantry in your formation, and again to tier 3+ troops not holding a shield.");

            Edit(perks, "_bowNockingPoint", secondaryDescription: "{=PFx_NockingPoint}{VALUE}% movement speed to troops in your formation.");
            Edit(perks, "_crossbowLooseAndMove", secondaryDescription: "{=PFx_LooseAndMove}{VALUE}% movement speed to troops in your formation.");
            Edit(perks, "_tacticsSmallUnitTactics", secondaryDescription: "{=PFx_SmallUnitTactics}{VALUE}% movement speed to troops in your formation when it has 15 or fewer soldiers.");
        }

        // Captain texts that still say something the troop tag does not: damage type, target, shield, tier, horse charges.
        private static readonly (string Field, string Text)[] CaptainTexts =
        {
            ("_oneHandedBasher", "{=PFx_Basher}{VALUE}% melee damage taken by troops in your formation while it is in shield wall."),
            ("_oneHandedCavalry", "{=PFx_Cavalry1H}{VALUE}% melee damage by troops in your formation."),
            ("_oneHandedSteelCoreShields", "{=PFx_SteelCore}{VALUE}% damage to shields of troops in your formation."),
            ("_oneHandedDeadlyPurpose", "{=PFx_DeadlyPurpose}{VALUE}% melee damage by troops in your formation."),
            ("_twoHandedHeadBasher", "{=PFx_HeadBasher}{VALUE}% damage with any attack by troops in your formation."),
            ("_twoHandedOnTheEdge", "{=PFx_OnTheEdge}{VALUE}% swing speed to troops in your formation."),
            ("_twoHandedBladeMaster", "{=PFx_BladeMaster}{VALUE}% attack speed to troops in your formation."),
            ("_polearmCavalry", "{=PFx_CavalryPolearm}{VALUE}% damage with any attack, including horse charges, by troops in your formation."),
            ("_polearmPikeman", "{=PFx_Pikeman}{VALUE}% damage with any attack by troops in your formation."),
            ("_polearmBraced", "{=PFx_BracedPolearm}{VALUE}% damage with any attack against mounted troops and their mounts by troops in your formation."),
            ("_polearmSwiftSwing", "{=PFx_SwiftSwing}{VALUE}% swing speed to troops in your formation."),
            ("_polearmSteedKiller", "{=PFx_SteedKiller}{VALUE}% damage to mounts by troops in your formation."),
            ("_polearmUnstoppableForce", "{=PFx_UnstoppableForce}{VALUE}% damage bonus from speed to troops in your formation."),
            ("_polearmSharpenTheTip", "{=PFx_SharpenTheTip}{VALUE}% thrust damage by troops in your formation."),
            ("_bowBowControl", "{=PFx_BowControl}{VALUE}% damage by troops in your formation. Doesn't apply to shields."),
            ("_bowQuickAdjustments", "{=PFx_QuickAdjustments}{VALUE}% accuracy penalty to troops in your formation."),
            ("_bowStrongBows", "{=PFx_StrongBows}{VALUE}% damage by tier 3+ troops in your formation. Doesn't apply to shields."),
            ("_bowSkirmishPhaseMaster", "{=PFx_SkirmishPhaseMaster}{VALUE}% damage taken from projectiles by troops in your formation."),
            ("_crossbowUnhorser", "{=PFx_Unhorser}{VALUE}% damage against mounts by troops in your formation."),
            ("_crossbowSheriff", "{=PFx_Sheriff}{VALUE}% damage against troops on foot by troops in your formation."),
            ("_crossbowHammerBolts", "{=PFx_HammerBolts}{VALUE}% damage by troops in your formation. Doesn't apply to shields."),
            ("_throwingKnockOff", "{=PFx_KnockOff}{VALUE}% damage against mounted troops and their mounts by troops in your formation."),
            ("_ridingHorseArcher", "{=PFx_HorseArcher}{VALUE}% ranged damage by troops in your formation."),
            ("_ridingThunderousCharge", "{=PFx_ThunderousCharge}{VALUE}% battle morale penalty to enemies from weapon kills by troops in your formation. Horse charge kills don't count."),
            ("_athleticsFury", "{=PFx_Fury}{VALUE}% weapon handling to troops in your formation."),
            ("_athleticsIgnorePain", "{=PFx_IgnorePain}{VALUE} armor to all equipped armor pieces of troops in your formation."),
            ("_tacticsGensdarmes", "{=PFx_Gensdarmes}{VALUE}% damage with any attack, including horse charges, against troops on foot by troops in your formation."),
            ("_rogueryCarver", "{=PFx_Carver}{VALUE}% damage by troops in your formation."),
            ("_engineeringDreadfulSieger", "{=PFx_DreadfulBesieger}{VALUE}% damage by troops in your formation. Doesn't apply to shields."),
        };

        private static readonly (string Field, string Text)[] NavalCaptainTexts =
        {
            ("_theSkysFury", "{=PFx_SkysFury}{VALUE}% to bow and crossbow damage dealt by crew. Doesn't apply to shields."),
            ("_specialArrows", "{=PFx_SpecialArrows}{VALUE} armor to tier 1-3 troops in your formation."),
        };

        /// <summary>
        /// Captain masks label who the bonus pays. Order-of-battle scoring uses the same mask.
        /// Each mask follows the apply-site gate (and MCM options that change that gate).
        /// Land versus sea stays vanilla's effect environment.
        /// </summary>
        private static void ApplyCaptainTroopUsageMasks(DefaultPerks perks, PerkFixesAndRebalanceSettings s)
        {
            SetCaptainMask(perks, "_crossbowCounterFire", TroopUsageFlags.CrossbowUser);
            // Crossbow attackers. OnFoot in vanilla described the target, not who deals the damage.
            SetCaptainMask(perks, "_crossbowSheriff", TroopUsageFlags.CrossbowUser);
            SetCaptainMask(perks, "_twoHandedWoodChopper", TroopUsageFlags.TwoHandedUser);
            SetCaptainMask(perks, "_twoHandedShieldBreaker", TroopUsageFlags.TwoHandedUser);
            SetCaptainMask(perks, "_twoHandedVandal", TroopUsageFlags.Any);
            SetCaptainMask(perks, "_oneHandedBasher", TroopUsageFlags.Any);
            // Bipedal MaxSpeedMultiplier. Riding uses the horse's speed, so only foot troops benefit.
            SetCaptainMask(perks, "_tacticsSmallUnitTactics", TroopUsageFlags.OnFoot);
            SetCaptainMask(perks, "_tacticsDecisiveBattle", TroopUsageFlags.OnFoot);
            SetCaptainMask(perks, "_tacticsExtendedSkirmish", TroopUsageFlags.OnFoot);
            SetCaptainMask(perks, "_bowNockingPoint", TroopUsageFlags.OnFoot | TroopUsageFlags.BowUser);
            SetCaptainMask(perks, "_crossbowLooseAndMove", TroopUsageFlags.Ranged);
            // Shield damage taken while the victim is currently dismounted.
            SetCaptainMask(perks, "_oneHandedSteelCoreShields", TroopUsageFlags.OnFoot | TroopUsageFlags.ShieldUser);
            SetCaptainMask(perks, "_bowRapidFire", TroopUsageFlags.BowUser);
            SetCaptainMask(perks, "_ridingHorseArcher", TroopUsageFlags.Mounted | TroopUsageFlags.Ranged);
            // Sprint is character.IsInfantry.
            SetCaptainMask(perks, "_athleticsSprint",
                TroopUsageFlags.OnFoot | TroopUsageFlags.Melee | TroopUsageFlags.OneHandedUser
                | TroopUsageFlags.ShieldUser | TroopUsageFlags.TwoHandedUser | TroopUsageFlags.PolearmUser);
            // Same bipedal MaxSpeedMultiplier. No HasMount if in the call site; horse speed still ignores it.
            SetCaptainMask(perks, "_athleticsMorningExercise", TroopUsageFlags.OnFoot);
            SetCaptainMask(perks, "_oneHandedShieldBearer", TroopUsageFlags.OnFoot);
            SetCaptainMask(perks, "_oneHandedFleetOfFoot", TroopUsageFlags.OnFoot);
            SetCaptainMask(perks, "_polearmFootwork", TroopUsageFlags.OnFoot);
            SetCaptainMask(perks, "_twoHandedRecklessCharge", TroopUsageFlags.OnFoot);
            SetCaptainMask(perks, "_athleticsFormFittingArmor", TroopUsageFlags.OnFoot);
            // Horse charge only hits troops on foot. Horses stop before trees and other horses.
            SetCaptainMask(perks, "_polearmSureFooted", TroopUsageFlags.OnFoot);
            SetCaptainMask(perks, "_athleticsBraced", TroopUsageFlags.OnFoot);
            // Currently dismounted attacker.
            SetCaptainMask(perks, "_twoHandedHeadBasher", TroopUsageFlags.OnFoot);
            SetCaptainMask(perks, "_polearmPikeman", TroopUsageFlags.OnFoot);
            SetCaptainMask(perks, "_polearmBraced", TroopUsageFlags.OnFoot);
            SetCaptainMask(perks, "_oneHandedDeadlyPurpose", TroopUsageFlags.OnFoot | TroopUsageFlags.Melee);
            SetCaptainMask(perks, "_twoHandedOnTheEdge", TroopUsageFlags.OnFoot | TroopUsageFlags.Melee);
            SetCaptainMask(perks, "_polearmSwiftSwing", TroopUsageFlags.OnFoot | TroopUsageFlags.Melee);
            SetCaptainMask(perks, "_polearmSteedKiller", TroopUsageFlags.OnFoot | TroopUsageFlags.PolearmUser);
            // Every dismounted melee thrust. A polearm mask would leave out one-handed and two-handed thrusts.
            SetCaptainMask(perks, "_polearmSharpenTheTip", TroopUsageFlags.OnFoot | TroopUsageFlags.Melee);
            // Speed damage in the melee swing, thrust and passive-use formulas only. Missiles never read it.
            SetCaptainMask(perks, "_athleticsSurgingBlow", TroopUsageFlags.OnFoot | TroopUsageFlags.Melee);
            SetCaptainMask(perks, "_athleticsIgnorePain", TroopUsageFlags.OnFoot);
            // Flexible Fighter: infantry, and cavalry when that option is on, get control skills. Ranged (incl. HA)
            // get vigor skills. Foot = Inf+Archer. Any also scores HA. Cavalry formations are added in
            // FlexibleFighterCavalryScorePatch when the skill option is on and this mask is still Foot.
            SetCaptainMask(perks, "_throwingFlexibleFighter",
                s.FlexibleFighterScoreHorseArchers ? TroopUsageFlags.Any : TroopUsageFlags.OnFoot);

            // Skill bonuses: OnFoot when vanilla horse-in-equipment skip is on; weapon-user only when all-troops is on.
            SetCaptainMask(perks, "_oneHandedWrappedHandles",
                s.WrappedHandlesAllTroops ? TroopUsageFlags.OneHandedUser : TroopUsageFlags.OnFoot | TroopUsageFlags.OneHandedUser);
            SetCaptainMask(perks, "_twoHandedStrongGrip",
                s.StrongGripAllTroops ? TroopUsageFlags.TwoHandedUser : TroopUsageFlags.OnFoot | TroopUsageFlags.TwoHandedUser);
            SetCaptainMask(perks, "_polearmCleanThrust",
                s.CleanThrustAllTroops ? TroopUsageFlags.PolearmUser : TroopUsageFlags.OnFoot | TroopUsageFlags.PolearmUser);
            SetCaptainMask(perks, "_polearmCounterweight",
                s.CounterweightAllTroops ? TroopUsageFlags.PolearmUser : TroopUsageFlags.OnFoot | TroopUsageFlags.PolearmUser);

            SetCaptainMask(perks, "_twoHandedBeastSlayer", TroopUsageFlags.TwoHandedUser);
            SetCaptainMask(perks, "_throwingKnockOff", TroopUsageFlags.ThrownUser);
        }

        /// <summary>
        /// Masks label who each effect pays. Tooltip and PerkQOL read every role; captain scoring uses the captain side.
        /// </summary>
        private static void ApplyEffectTroopUsageMasks(DefaultPerks perks)
        {
            // Personal speed damage needs a two-handed weapon and no mount. Captain movement has no stance gate.
            Edit(perks, "_twoHandedRecklessCharge",
                primaryTroopUsageMask: TroopUsageFlags.OnFoot | TroopUsageFlags.TwoHandedUser);
            // Melee skills, and only for a troop with no mount in equipment. Shield wall has no flag.
            Edit(perks, "_polearmPhalanx", primaryTroopUsageMask: TroopUsageFlags.OnFoot | TroopUsageFlags.Melee);
            // The block only happens when a projectile hits the shield on the back. Governor ballistas stay untagged.
            Edit(perks, "_crossbowPavise", primaryTroopUsageMask: TroopUsageFlags.ShieldUser);
            // Accuracy loss while moving is applied only when the equipped weapon is a crossbow.
            Edit(perks, "_crossbowDonkeysSwiftness", primaryTroopUsageMask: TroopUsageFlags.CrossbowUser);
            // Crafted swing and thrust damage. The bonus does not check a troop class, including thrown crafted weapons.
            Edit(perks, "_craftingSharpenedEdge", primaryTroopUsageMask: TroopUsageFlags.Undefined);
            Edit(perks, "_craftingSharpenedTip", primaryTroopUsageMask: TroopUsageFlags.Undefined);

            // Bipedal speed / combat speed. Riding ignores these multipliers.
            Edit(perks, "_athleticsMorningExercise", primaryTroopUsageMask: TroopUsageFlags.OnFoot);
            Edit(perks, "_athleticsSprint", primaryTroopUsageMask: TroopUsageFlags.OnFoot);
            // Kick damage and reduced fall damage. The governor's siege food cut stays untagged.
            Edit(perks, "_athleticsStrongLegs", primaryTroopUsageMask: TroopUsageFlags.OnFoot);
            Edit(perks, "_oneHandedFleetOfFoot", primaryTroopUsageMask: TroopUsageFlags.OnFoot);
            Edit(perks, "_oneHandedShieldBearer", primaryTroopUsageMask: TroopUsageFlags.OnFoot | TroopUsageFlags.ShieldUser);
            Edit(perks, "_rogueryFleetFooted", primaryTroopUsageMask: TroopUsageFlags.OnFoot);
            Edit(perks, "_medicineSelfMedication", secondaryTroopUsageMask: TroopUsageFlags.OnFoot);
            // Horse charge only hits troops on foot. Vanilla OnFoot on both sides; keep it.
            Edit(perks, "_polearmSureFooted",
                primaryTroopUsageMask: TroopUsageFlags.OnFoot,
                secondaryTroopUsageMask: TroopUsageFlags.OnFoot);
            Edit(perks, "_athleticsBraced",
                primaryTroopUsageMask: TroopUsageFlags.OnFoot,
                secondaryTroopUsageMask: TroopUsageFlags.OnFoot);
            // Speed damage while on foot, in the melee formulas only (vanilla and RBM). Missiles never read it.
            Edit(perks, "_athleticsSurgingBlow", primaryTroopUsageMask: TroopUsageFlags.OnFoot | TroopUsageFlags.Melee);

            // Troop effects whose code checks a class. IsInfantry is the infantry set. IsRanged is the Ranged bit,
            // so horse archers are included. !IsRanged is Melee. !IsMounted / !HasMount is On foot.
            TroopUsageFlags infantry =
                TroopUsageFlags.OnFoot | TroopUsageFlags.Melee | TroopUsageFlags.OneHandedUser
                | TroopUsageFlags.ShieldUser | TroopUsageFlags.TwoHandedUser | TroopUsageFlags.PolearmUser;

            Edit(perks, "_oneHandedMilitaryTradition", primaryTroopUsageMask: infantry, secondaryTroopUsageMask: TroopUsageFlags.Any);
            // Currently dismounted, and the troop must be infantry.
            Edit(perks, "_oneHandedUnwaveringDefense", secondaryTroopUsageMask: infantry);
            Edit(perks, "_oneHandedCorpsACorps", primaryTroopUsageMask: infantry);
            // Armor penetration is inside the one-handed branch. The old mask was Melee.
            Edit(perks, "_oneHandedChinkInTheArmor", primaryTroopUsageMask: TroopUsageFlags.OneHandedUser, secondaryTroopUsageMask: infantry);
            Edit(perks, "_oneHandedWayOfTheSword",
                primaryTroopUsageMask: TroopUsageFlags.OneHandedUser,
                secondaryTroopUsageMask: TroopUsageFlags.OneHandedUser);
            Edit(perks, "_twoHandedShowOfStrength", secondaryTroopUsageMask: infantry);
            Edit(perks, "_polearmHardyFrontline", secondaryTroopUsageMask: infantry);
            Edit(perks, "_polearmStandardBearer", secondaryTroopUsageMask: infantry);
            Edit(perks, "_throwingSaddlebags", secondaryTroopUsageMask: infantry);

            Edit(perks, "_oneHandedTrainer", secondaryTroopUsageMask: TroopUsageFlags.Melee);
            // The two-handed kill is the trigger. The experience is paid to infantry in the party.
            Edit(perks, "_twoHandedBaptisedInBlood",
                primaryTroopUsageMask: infantry,
                secondaryTroopUsageMask: TroopUsageFlags.Melee);

            // Accuracy while moving, accuracy while turning, and aim time run only for bows.
            Edit(perks, "_bowBowControl", primaryTroopUsageMask: TroopUsageFlags.BowUser);
            Edit(perks, "_bowQuickAdjustments", primaryTroopUsageMask: TroopUsageFlags.BowUser);
            Edit(perks, "_bowDiscipline", primaryTroopUsageMask: TroopUsageFlags.BowUser);
            Edit(perks, "_bowTrainer", secondaryTroopUsageMask: TroopUsageFlags.Ranged);
            Edit(perks, "_bowBullsEye", primaryTroopUsageMask: TroopUsageFlags.Ranged, secondaryTroopUsageMask: TroopUsageFlags.Any);
            Edit(perks, "_bowRenownedArcher", primaryTroopUsageMask: TroopUsageFlags.Ranged, secondaryTroopUsageMask: TroopUsageFlags.Ranged);
            Edit(perks, "_crossbowPiercer", secondaryTroopUsageMask: TroopUsageFlags.Ranged);
            Edit(perks, "_crossbowMarksmen", secondaryTroopUsageMask: TroopUsageFlags.Ranged);
            Edit(perks, "_crossbowPeasantLeader", primaryTroopUsageMask: TroopUsageFlags.Any, secondaryTroopUsageMask: TroopUsageFlags.Ranged);
            Edit(perks, "_crossbowRenownMarksmen",
                primaryTroopUsageMask: TroopUsageFlags.Ranged,
                secondaryTroopUsageMask: TroopUsageFlags.Ranged);
            // Garrison security scales with the ranged share of the garrison.
            Edit(perks, "_bowMountedArchery", secondaryTroopUsageMask: TroopUsageFlags.Ranged);
            Edit(perks, "_bowRangersSwiftness", secondaryTroopUsageMask: TroopUsageFlags.Ranged);
            Edit(perks, "_crossbowMountedCrossbowman", secondaryTroopUsageMask: TroopUsageFlags.Ranged);
            Edit(perks, "_leadershipMakeADifference", secondaryTroopUsageMask: TroopUsageFlags.Ranged);

            // Handling is currently dismounted, and only while a melee weapon is in hand.
            Edit(perks, "_athleticsFury",
                primaryTroopUsageMask: TroopUsageFlags.OnFoot | TroopUsageFlags.Melee,
                secondaryTroopUsageMask: TroopUsageFlags.OnFoot | TroopUsageFlags.Melee);
            // Attack speed uses that same currently-dismounted melee block. Personal damage stays two-handed.
            Edit(perks, "_twoHandedBladeMaster", secondaryTroopUsageMask: TroopUsageFlags.OnFoot | TroopUsageFlags.Melee);
            // Writes CombatMaxSpeedMultiplier (bipedal). Mounted polearms do not move faster from it.
            Edit(perks, "_polearmFootwork", primaryTroopUsageMask: TroopUsageFlags.OnFoot | TroopUsageFlags.PolearmUser);
            // Secondary XP goes to troops with no horse in equipment. Primary healing rate is party-wide.
            Edit(perks, "_athleticsWalkItOff", secondaryTroopUsageMask: TroopUsageFlags.OnFoot);
            Edit(perks, "_athleticsAGoodDaysRest", secondaryTroopUsageMask: TroopUsageFlags.OnFoot);
            // Party speed scales with men who have no horse. Personal vigor stays untagged.
            Edit(perks, "_athleticsStrong", secondaryTroopUsageMask: TroopUsageFlags.OnFoot);
            // Extra speed from spare horses given to men who have none. Captain side stays mounted melee.
            Edit(perks, "_ridingNomadicTraditions", primaryTroopUsageMask: TroopUsageFlags.OnFoot);
            // Dead troops' horses are recovered only when that troop is mounted. Lame-horse recovery stays untagged.
            Edit(perks, "_medicineVeterinarian", secondaryTroopUsageMask: TroopUsageFlags.Mounted);
            // Forest penalty drops when 75% of the party has no horse. The sentence says infantry. Archers count.
            Edit(perks, "_scoutingForestKin", primaryTroopUsageMask: TroopUsageFlags.OnFoot);
            // Sight when half the party is the cavalry formation. Horse archers are not counted. Party size stays untagged.
            Edit(perks, "_scoutingMountedScouts",
                primaryTroopUsageMask: TroopUsageFlags.Mounted | TroopUsageFlags.Melee | TroopUsageFlags.OneHandedUser
                    | TroopUsageFlags.ShieldUser | TroopUsageFlags.TwoHandedUser | TroopUsageFlags.PolearmUser);
            // Hit points for agents currently without a mount. Sentence says infantry.
            Edit(perks, "_polearmHardKnock", secondaryTroopUsageMask: TroopUsageFlags.OnFoot);
            // Same currently-dismounted hit-point gate. Vanilla already OnFoot.

            Edit(perks, "_polearmGuards", secondaryTroopUsageMask: TroopUsageFlags.Mounted);
            // The game's field is spelled WellStraped. This applies when the hero's own mount dies or goes lame.
            Edit(perks, "_ridingWellStraped", primaryTroopUsageMask: TroopUsageFlags.Mounted);
            // Garrison security scales with the mounted share of the garrison.
            Edit(perks, "_ridingReliefForce", secondaryTroopUsageMask: TroopUsageFlags.Mounted);
            Edit(perks, "_ridingCavalryTactics", primaryTroopUsageMask: TroopUsageFlags.Mounted, secondaryTroopUsageMask: TroopUsageFlags.Mounted);
            // Mounted ranged damage, bows and crossbows and thrown. Captain side is already Mounted+Ranged.
            Edit(perks, "_ridingHorseArcher", primaryTroopUsageMask: TroopUsageFlags.Mounted | TroopUsageFlags.Ranged);
            // Speed damage while currently dismounted. Captain side stays two-handed.
            Edit(perks, "_rogueryDashAndSlash", primaryTroopUsageMask: TroopUsageFlags.OnFoot);
            Edit(perks, "_leadershipLeadByExample", primaryTroopUsageMask: infantry, secondaryTroopUsageMask: TroopUsageFlags.Mounted);
            // Ranged prisoners. The "troops are sent" side stays untagged.
            Edit(perks, "_leadershipTrustedCommander", primaryTroopUsageMask: TroopUsageFlags.Ranged);

            // Bonus damage under half health is inside the throwing branch. Party morale stays Any.
            Edit(perks, "_throwingLastHit", primaryTroopUsageMask: TroopUsageFlags.ThrownUser, secondaryTroopUsageMask: TroopUsageFlags.Any);
            // The longer pickup range applies only while the hero is mounted.
            Edit(perks, "_throwingLongReach", primaryTroopUsageMask: TroopUsageFlags.Mounted);
            // Vanilla limits this to javelins. RBM grants the same shield penetration to every missile.
            Edit(perks, "_throwingImpale", primaryTroopUsageMask: TroopUsageFlags.Ranged);
            Edit(perks, "_throwingResourceful", secondaryTroopUsageMask: TroopUsageFlags.ThrownUser);

            Edit(perks, "_oneHandedLeadByExample", primaryTroopUsageMask: TroopUsageFlags.Any, secondaryTroopUsageMask: TroopUsageFlags.Any);
            Edit(perks, "_oneHandedStandUnited", primaryTroopUsageMask: TroopUsageFlags.Any);
            Edit(perks, "_twoHandedBerserker", secondaryTroopUsageMask: TroopUsageFlags.Any);
            Edit(perks, "_twoHandedProjectileDeflection", secondaryTroopUsageMask: TroopUsageFlags.Any);
            Edit(perks, "_polearmDrills", secondaryTroopUsageMask: TroopUsageFlags.Any);
            Edit(perks, "_throwingHeadHunter", secondaryTroopUsageMask: TroopUsageFlags.Any);
            Edit(perks, "_leadershipCombatTips", primaryTroopUsageMask: TroopUsageFlags.Any);
            Edit(perks, "_leadershipRaiseTheMeek", primaryTroopUsageMask: TroopUsageFlags.Any);
            Edit(perks, "_leadershipGreatLeader", primaryTroopUsageMask: TroopUsageFlags.Any, secondaryTroopUsageMask: TroopUsageFlags.Any);
            Edit(perks, "_stewardSevenVeterans", primaryTroopUsageMask: TroopUsageFlags.Any);
            Edit(perks, "_stewardDrillSergant", primaryTroopUsageMask: TroopUsageFlags.Any, secondaryTroopUsageMask: TroopUsageFlags.Any);
            Edit(perks, "_stewardStiffUpperLip", secondaryTroopUsageMask: TroopUsageFlags.Any);
            Edit(perks, "_bowHunterClan", secondaryTroopUsageMask: TroopUsageFlags.Any);
            Edit(perks, "_scoutingForcedMarch", secondaryTroopUsageMask: TroopUsageFlags.Any);
            Edit(perks, "_scoutingUnburdened", secondaryTroopUsageMask: TroopUsageFlags.Any);
            // Siege ammo for bows, crossbows, and thrown weapons. Castle project speed stays untagged.
            Edit(perks, "_engineeringMilitaryPlanner", primaryTroopUsageMask: TroopUsageFlags.Any);
        }

        /// <summary>
        /// Role headers that still do not match the hero the naval combat code actually reads.
        /// Shipwright's Insight primary is Personal again (the ballista user). Terror of the Seas primary is the party leader.
        /// </summary>
        private static void ApplyNavalRoleLabelFixes(object perks)
        {
            // Ammo is still captain.GetPerkValue, while both sides are labeled First Mate.
            Edit(perks, "_wellStocked", primaryRole: PartyRole.Captain, secondaryRole: PartyRole.Captain);
        }

        /// <summary>
        /// Formation match for naval captain perks whose vanilla mask is broader than the troops who get the bonus.
        /// Naval-only is already the effect environment, so this does not add a sea bit.
        /// </summary>
        private static void ApplyNavalCaptainTroopUsageMasks(object perks)
        {
            // Both sides are captain when descriptions are clarified. Bows, crossbows, and thrown weapons, including infantry javelins.
            SetCaptainMask(perks, "_wellStocked", TroopUsageFlags.Any);
            // Ballista ammunition, sail force, and oar force belong to the ship.
            SetCaptainMask(perks, "_smoothOperator", TroopUsageFlags.Undefined);
            SetCaptainMask(perks, "_windborne", TroopUsageFlags.Undefined);
            SetCaptainMask(perks, "_chainToOars", TroopUsageFlags.Undefined);
            // Breath hold for human swimmers. Naval crew spawn dismounted.
            SetCaptainMask(perks, "_oldSaltsTouch", TroopUsageFlags.OnFoot);
        }

        private static void SetCaptainMask(object owner, string field, TroopUsageFlags mask)
        {
            PerkObject perk = Get(owner, field);
            if (perk == null)
            {
                return;
            }

            // Captain scoring skips Undefined and treats Any as every formation. Only the Captain side is scored.
            TroopUsageFlags? primary = null;
            TroopUsageFlags? secondary = null;
            if (perk.PrimaryRole == PartyRole.Captain)
            {
                primary = mask;
            }

            if (perk.SecondaryRole == PartyRole.Captain)
            {
                secondary = mask;
            }

            if (primary != null || secondary != null)
            {
                Edit(owner, field, primaryTroopUsageMask: primary, secondaryTroopUsageMask: secondary);
            }
        }

        private static void EditCaptain(object owner, string field, string text, TroopUsageFlags? captainTroopUsageMask = null)
        {
            PerkObject perk = Get(owner, field);
            if (perk?.PrimaryRole == PartyRole.Captain)
            {
                Edit(owner, field, primaryDescription: text, primaryTroopUsageMask: captainTroopUsageMask);
            }
            else if (perk?.SecondaryRole == PartyRole.Captain)
            {
                Edit(owner, field, secondaryDescription: text, secondaryTroopUsageMask: captainTroopUsageMask);
            }
        }

        private static PerkObject Get(object owner, string field)
        {
            PerkObject perk = Traverse.Create(owner).Field(field).GetValue<PerkObject>();
            if (perk == null)
            {
                Debug.Print($"[PerkFixesAndRebalance] {owner.GetType().Name}.{field} not found");
            }

            return perk;
        }

        private static PerkObject Edit(
            object owner,
            string field,
            string primaryDescription = null,
            PartyRole? primaryRole = null,
            float? primaryBonus = null,
            string secondaryDescription = null,
            PartyRole? secondaryRole = null,
            float? secondaryBonus = null,
            TroopUsageFlags? primaryTroopUsageMask = null,
            TroopUsageFlags? secondaryTroopUsageMask = null,
            PerkObject.EffectEnvironment? primaryEffectEnvironment = null,
            PerkObject.EffectEnvironment? secondaryEffectEnvironment = null)
        {
            try
            {
                PerkObject perk = Traverse.Create(owner).Field(field).GetValue<PerkObject>();
                if (perk == null)
                {
                    Debug.Print($"[PerkFixesAndRebalance] {owner.GetType().Name}.{field} not found");
                    return null;
                }

                string secondary = perk.SecondaryDescription?.Value ?? "";
                perk.Initialize(
                    perk.Name.Value,
                    perk.Skill,
                    (int)perk.RequiredSkillValue,
                    perk.AlternativePerk,
                    primaryDescription ?? perk.PrimaryDescription.Value,
                    primaryRole ?? perk.PrimaryRole,
                    primaryBonus ?? perk.PrimaryBonus,
                    perk.PrimaryIncrementType,
                    secondary.Length == 0 ? "" : secondaryDescription ?? secondary,
                    secondaryRole ?? perk.SecondaryRole,
                    secondaryBonus ?? perk.SecondaryBonus,
                    perk.SecondaryIncrementType,
                    primaryTroopUsageMask ?? perk.PrimaryTroopUsageMask,
                    secondaryTroopUsageMask ?? perk.SecondaryTroopUsageMask,
                    primaryEffectEnvironment ?? perk.PrimaryEffectEnvironment,
                    secondaryEffectEnvironment ?? perk.SecondaryEffectEnvironment);
                return perk;
            }
            catch (Exception e)
            {
                Debug.Print($"[PerkFixesAndRebalance] Failed to edit {field}: {e}");
                return null;
            }
        }
    }

    [HarmonyPatch(typeof(DefaultPerks), "InitializeAll")]
    internal static class DefaultPerksInitializePatch
    {
        // DefaultPerks.Instance is not assigned yet during a new campaign's InitializeAll, so read fields off __instance.
        private static void Postfix(DefaultPerks __instance) => PerkChanges.ApplyVanilla(__instance);
    }

    [HarmonyPatch(typeof(DefaultSkillEffects), "InitializeAll")]
    internal static class DefaultSkillEffectsInitializePatch
    {
        private static void Postfix(DefaultSkillEffects __instance) => PerkChanges.ApplySkillEffects(__instance);
    }

    [HarmonyPatch]
    internal static class NavalPerksInitializePatch
    {
        private static MethodBase Target
        {
            get
            {
                Type type = AccessTools.TypeByName("NavalDLC.CharacterDevelopment.NavalPerks");
                return type == null ? null : AccessTools.Method(type, "InitializeAll");
            }
        }

        private static bool Prepare() => Target != null;

        private static MethodBase TargetMethod() => Target;

        private static void Postfix(object __instance) => PerkChanges.ApplyNaval(__instance);
    }
}
