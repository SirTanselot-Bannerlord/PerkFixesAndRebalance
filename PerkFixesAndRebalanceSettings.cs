using System.Runtime.CompilerServices;
using MCM.Abstractions.Attributes;
using MCM.Abstractions.Attributes.v2;
using MCM.Abstractions.Base;
using MCM.Abstractions.Base.Global;
using TaleWorlds.CampaignSystem;

namespace PerkFixesAndRebalance
{
    /// <summary>
    /// MCM menu: personal fighting and captain effects under Battle, every other role under Campaign, one switch for
    /// all text-only tooltip clarifications under Description fixes, and larger optional experiments under Experimental.
    /// MCM lists groups by GroupOrder ascending, then by name; a top-level group with no options of its own always has
    /// order -1, so Battle comes before Campaign by name. Changes re-apply when you click Done, or when a session starts.
    /// </summary>
    public sealed class PerkFixesAndRebalanceSettings : AttributeGlobalSettings<PerkFixesAndRebalanceSettings>
    {
        private const string Battle = "{=PFx_McmGroup_Battle}Battle";
        private const string ArmorPenetration = Battle + "|{=PFx_McmGroup_ArmorPenetration}Armor penetration";
        private const string Shattering = ArmorPenetration + "|{=PFx_McmGroup_Shattering}Shattering Blow/Volley (Mariner, 150)";
        private const string Vandal = ArmorPenetration + "|{=PFx_McmGroup_Vandal}Vandal (Two-Handed, 225)";
        private const string MovementSpeed = Battle + "|{=PFx_McmGroup_MovementSpeed}Movement speed";
        private const string SkillBonuses = Battle + "|{=PFx_McmGroup_SkillBonuses}Captain skill bonuses for all troops";
        private const string Athletics = Battle + "|{=PFx_McmGroup_Athletics}Athletics";
        private const string WarriorsMight = Battle + "|{=PFx_McmGroup_WarriorsMight}Warrior's Might (Mariner, 250)";
        private const string Campaign = "{=PFx_McmGroup_Campaign}Campaign";
        private const string Crossbow = Campaign + "|{=PFx_McmGroup_Crossbow}Crossbow";
        private const string Steward = Campaign + "|{=PFx_McmGroup_Steward}Steward";
        private const string Trade = Campaign + "|{=PFx_McmGroup_Trade}Trade";
        private const string Medicine = Campaign + "|{=PFx_McmGroup_Medicine}Medicine";
        private const string Engineering = Campaign + "|{=PFx_McmGroup_Engineering}Engineering";
        private const string Tactics = Campaign + "|{=PFx_McmGroup_Tactics}Tactics";
        private const string ArmyCommander = Campaign + "|{=PFx_McmGroup_ArmyCommander}Army commander";
        private const string Boatswain = Campaign + "|{=PFx_McmGroup_Boatswain}Boatswain (War Sails)";
        private const string Shipmaster = Campaign + "|{=PFx_McmGroup_Shipmaster}Shipmaster (War Sails)";
        private const string Descriptions = "{=PFx_McmGroup_Descriptions}Description fixes";
        private const string Experimental = "{=PFx_McmGroup_Experimental}Experimental";

        public override string Id => "PerkFixesAndRebalance";
        // MCM shows DisplayName as-is (unlike setting and group names), so resolve the {=id} here.
        public override string DisplayName =>
            new TaleWorlds.Localization.TextObject("{=PFx_Mcm_ModName}Perk Fixes and Rebalance").ToString();
        public override string FolderName => "PerkFixesAndRebalance";
        public override string FormatType => "json2";
        public override char SubGroupDelimiter => '|';

        public override void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            base.OnPropertyChanged(propertyName);
            // MCM fires this after Done; session-start re-apply covers the case where InitializeAll ran before settings loaded.
            if ((propertyName == SaveTriggered || propertyName == LoadingComplete)
                && TaleWorlds.CampaignSystem.Campaign.Current != null)
            {
                PerkChanges.ReapplyAll();
            }
        }

        [SettingPropertyInteger("{=PFx_Mcm_ShatteringArmorPenetration}Armor penetration %", 0, 100, "0", Order = 0, RequireRestart = false,
            HintText = "{=PFx_Mcm_ShatteringArmorPenetration_Hint}Armor penetration from each perk, personal and captain. Vanilla is 50.")]
        [SettingPropertyGroup(Shattering, GroupOrder = 0)]
        public int ShatteringArmorPenetration { get; set; } = 25;

        [SettingPropertyBool("{=PFx_Mcm_VandalTwoHandedOnly}Two-handed weapons only", Order = 0, RequireRestart = false,
            HintText = "{=PFx_Mcm_VandalTwoHandedOnly_Hint}Heroes get the armor penetration only with two-handed weapons. Troops keep it on every attack, as in vanilla.")]
        [SettingPropertyGroup(Vandal, GroupOrder = 1)]
        public bool VandalTwoHandedOnly { get; set; } = true;

        [SettingPropertyInteger("{=PFx_Mcm_VandalArmorPenetration}Armor penetration %", 0, 100, "0", Order = 1, RequireRestart = false,
            HintText = "{=PFx_Mcm_VandalArmorPenetration_Hint}Armor penetration from Vandal. Vanilla is 25.")]
        [SettingPropertyGroup(Vandal)]
        public int VandalArmorPenetration { get; set; } = 25;

        [SettingPropertyBool("{=PFx_Mcm_WarriorsMightOnLand}Melee damage on land", Order = 0, RequireRestart = false,
            HintText = "{=PFx_Mcm_WarriorsMightOnLand_Hint}The personal melee damage also applies on land. Vanilla applies it only at sea. The captain throwing bonus stays sea-only.")]
        [SettingPropertyGroup(WarriorsMight, GroupOrder = 4)]
        public bool WarriorsMightOnLand { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_ShieldMovementSpeedFix}Movement speed perks work while holding a shield", Order = 0, RequireRestart = false,
            HintText = "{=PFx_Mcm_ShieldMovementSpeedFix_Hint}Footwork, Sprint, Fleet of Foot and the other movement speed perks also apply to troops holding a shield. Vanilla skips them.")]
        [SettingPropertyGroup(MovementSpeed, GroupOrder = 1)]
        public bool ShieldMovementSpeedFix { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_FormFittingArmorOnce}Form Fitting Armor (Athletics, 50): applies once", Order = 1, RequireRestart = false,
            HintText = "{=PFx_Mcm_FormFittingArmorOnce_Hint}Every tier 3+ troop on foot gets +4%, as described. Vanilla gives some +8% and others nothing.")]
        [SettingPropertyGroup(MovementSpeed)]
        public bool FormFittingArmorOnce { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_WrappedHandlesAllTroops}Wrapped Handles (One-Handed, 25)", Order = 0, RequireRestart = false,
            HintText = "{=PFx_Mcm_WrappedHandlesAllTroops_Hint}Every troop in the formation gets the captain's +One Handed skill. Vanilla skips troops that own a horse, even on foot.")]
        [SettingPropertyGroup(SkillBonuses, GroupOrder = 2)]
        public bool WrappedHandlesAllTroops { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_StrongGripAllTroops}Strong Grip (Two-Handed, 25)", Order = 1, RequireRestart = false,
            HintText = "{=PFx_Mcm_StrongGripAllTroops_Hint}Every troop in the formation gets the captain's +Two Handed skill. Vanilla skips troops that own a horse, even on foot.")]
        [SettingPropertyGroup(SkillBonuses)]
        public bool StrongGripAllTroops { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_CleanThrustAllTroops}Clean Thrust (Polearm, 75)", Order = 2, RequireRestart = false,
            HintText = "{=PFx_Mcm_CleanThrustAllTroops_Hint}Every troop in the formation gets the captain's +Polearm skill. Vanilla skips troops that own a horse, even on foot.")]
        [SettingPropertyGroup(SkillBonuses)]
        public bool CleanThrustAllTroops { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_CounterweightAllTroops}Counterweight (Polearm, 250)", Order = 3, RequireRestart = false,
            HintText = "{=PFx_Mcm_CounterweightAllTroops_Hint}Every troop in the formation gets the captain's +Polearm skill. Vanilla skips troops that own a horse, even on foot.")]
        [SettingPropertyGroup(SkillBonuses)]
        public bool CounterweightAllTroops { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_FlexibleFighterScoreHorseArchers}Flexible Fighter (Throwing, 50): also score for horse archers", Order = 4, RequireRestart = false,
            HintText = "{=PFx_Mcm_FlexibleFighterScoreHorseArchers_Hint}Horse archer formations also count this perk when Order of Battle picks a captain. Who gets the bonus is unchanged.")]
        [SettingPropertyGroup(SkillBonuses)]
        public bool FlexibleFighterScoreHorseArchers { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_FlexibleFighterCavalry}Flexible Fighter (Throwing, 50): cavalry get Bow, Crossbow and Throwing", Order = 5, RequireRestart = false,
            HintText = "{=PFx_Mcm_FlexibleFighterCavalry_Hint}Cavalry get Bow, Crossbow and Throwing from the captain, like infantry. Vanilla gives cavalry nothing from this perk.")]
        [SettingPropertyGroup(SkillBonuses)]
        public bool FlexibleFighterCavalry { get; set; } = true;

        [SettingPropertyFloatingInteger("{=PFx_Mcm_MightyBlowHitpointsPerSkillPoint}Mighty Blow (275): HP per Athletics point above 250", 0.05f, 2f, "0.000", Order = 0, RequireRestart = false,
            HintText = "{=PFx_Mcm_MightyBlowHitpointsPerSkillPoint_Hint}Personal HP per Athletics point above 250. Vanilla is 1.")]
        [SettingPropertyGroup(Athletics, GroupOrder = 3)]
        public float MightyBlowHitpointsPerSkillPoint { get; set; } = 1f;

        [SettingPropertyBool("{=PFx_Mcm_PickedShotsCrossbowOnly}Picked Shots (250): crossbow troops only", Order = 0, RequireRestart = false,
            HintText = "{=PFx_Mcm_PickedShotsCrossbowOnly_Hint}The wage cut and the +5 HP only apply to troops that carry a crossbow.")]
        [SettingPropertyGroup(Crossbow, GroupOrder = 0)]
        public bool PickedShotsCrossbowOnly { get; set; } = true;

        [SettingPropertyFloatingInteger("{=PFx_Mcm_PriceOfLoyaltyPercentPerSkillPoint}Price of Loyalty (275): % per Steward point", 0.05f, 1f, "0.000", Order = 0, RequireRestart = false,
            HintText = "{=PFx_Mcm_PriceOfLoyaltyPercentPerSkillPoint_Hint}Percent per Steward point, for both effects. Vanilla is 0.5.")]
        [SettingPropertyGroup(Steward, GroupOrder = 1)]
        public float PriceOfLoyaltyPercentPerSkillPoint { get; set; } = 0.5f;

        [SettingPropertyBool("{=PFx_Mcm_ArtisanCommunityQuartermaster}Artisan Community (125): recruit slot from quartermaster", Order = 0, RequireRestart = false,
            HintText = "{=PFx_Mcm_ArtisanCommunityQuartermaster_Hint}The +1 recruit slot comes from the quartermaster, as described. Vanilla reads the recruiting hero.")]
        [SettingPropertyGroup(Trade, GroupOrder = 2)]
        public bool ArtisanCommunityQuartermaster { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_SledgesSurgeon}Sledges (75): mount HP from surgeon", Order = 0, RequireRestart = false,
            HintText = "{=PFx_Mcm_SledgesSurgeon_Hint}The +15 mount HP comes from the surgeon instead of the party leader.")]
        [SettingPropertyGroup(Medicine, GroupOrder = 3)]
        public bool SledgesSurgeon { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_FortitudeTonicSurgeon}Fortitude Tonic (225): hero HP from surgeon", Order = 1, RequireRestart = false,
            HintText = "{=PFx_Mcm_FortitudeTonicSurgeon_Hint}Every hero except the surgeon gets the HP, instead of every hero except the leader.")]
        [SettingPropertyGroup(Medicine)]
        public bool FortitudeTonicSurgeon { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_MinisterOfHealthSurgeon}Minister of Health (275): troop HP from surgeon", Order = 2, RequireRestart = false,
            HintText = "{=PFx_Mcm_MinisterOfHealthSurgeon_Hint}Troop HP reads the surgeon's perk and Medicine instead of the leader's.")]
        [SettingPropertyGroup(Medicine)]
        public bool MinisterOfHealthSurgeon { get; set; } = true;

        [SettingPropertyFloatingInteger("{=PFx_Mcm_MinisterOfHealthHitpointsPerSkillPoint}Minister of Health (275): HP per Medicine point above 250", 0.05f, 2f, "0.000", Order = 3, RequireRestart = false,
            HintText = "{=PFx_Mcm_MinisterOfHealthHitpointsPerSkillPoint_Hint}Troop HP per Medicine point above 250. Vanilla is 1. 0.675 gives +50 HP at 330.")]
        [SettingPropertyGroup(Medicine)]
        public float MinisterOfHealthHitpointsPerSkillPoint { get; set; } = 0.675f;

        [SettingPropertyBool("{=PFx_Mcm_MasterworkEngineerSkill}Masterwork (275): skill from engineer", Order = 0, RequireRestart = false,
            HintText = "{=PFx_Mcm_MasterworkEngineerSkill_Hint}The engineer needs the perk, and siege engine damage scales with the engineer's Engineering. Vanilla uses the party leader for both.")]
        [SettingPropertyGroup(Engineering, GroupOrder = 4)]
        public bool MasterworkEngineerSkill { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_TacticalMasteryPartyLeader}Tactical Mastery (275): party leader", Order = 0, RequireRestart = false,
            HintText = "{=PFx_Mcm_TacticalMasteryPartyLeader_Hint}Every party gets the bonus from its own leader. Vanilla gives it only to the army leader's own party.")]
        [SettingPropertyGroup(Tactics, GroupOrder = 5)]
        public bool TacticalMasteryPartyLeader { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_TacticsXpPerKill}Tactics XP per kill, shared by role", Order = 1, RequireRestart = false,
            HintText = "{=PFx_Mcm_TacticsXpPerKill_Hint}Tactics XP comes only from downed enemies, on land and at sea. The army leader gets 60%, each party leader 50% of its party's kills, and each captain 40% of its formation's as both Tactics and Leadership XP. A lone party is its own army.")]
        [SettingPropertyGroup(Tactics)]
        public bool TacticsXpPerKill { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_TacticsSeaDamageHalf}Tactics damage at half strength at sea", Order = 2, RequireRestart = false,
            HintText = "{=PFx_Mcm_TacticsSeaDamageHalf_Hint}Land-only Tactics damage bonuses work at half strength at sea. Tight Formations, Extended Skirmish, Decisive Battle, Besieged and captain effects stay land-only.")]
        [SettingPropertyGroup(Tactics)]
        public bool TacticsSeaDamageHalf { get; set; }

        [SettingPropertyBool("{=PFx_Mcm_ArmyCommanderPerksWhenAlone}Army commander perks apply without an army", Order = 0, RequireRestart = false,
            HintText = "{=PFx_Mcm_ArmyCommanderPerksWhenAlone_Hint}On The March, Great Leader, Enemy of the Wood and Commodore also work for a party outside an army, from its own leader.")]
        [SettingPropertyGroup(ArmyCommander, GroupOrder = 6)]
        public bool ArmyCommanderPerksWhenAlone { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_GildedPurseFirstMate}Gilded Purse (100): ship capture from first mate", Order = 0, RequireRestart = false,
            HintText = "{=PFx_Mcm_GildedPurseFirstMate_Hint}The ship capture chance comes from the first mate instead of the party leader.")]
        [SettingPropertyGroup(Boatswain, GroupOrder = 7)]
        public bool GildedPurseFirstMate { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_SpecialArrowsFirstMate}Special Arrows (125): sail damage from first mate", Order = 2, RequireRestart = false,
            HintText = "{=PFx_Mcm_SpecialArrowsFirstMate_Hint}The +40% sail damage from fire arrows comes from the first mate, as described. Vanilla reads the captain and adds +5 instead.")]
        [SettingPropertyGroup(Boatswain)]
        public bool SpecialArrowsFirstMate { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_PopularCaptainFirstMate}Popular Captain (175): deck size from first mate", Order = 3, RequireRestart = false,
            HintText = "{=PFx_Mcm_PopularCaptainFirstMate_Hint}The deck size bonus comes from the first mate instead of the party leader.")]
        [SettingPropertyGroup(Boatswain)]
        public bool PopularCaptainFirstMate { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_PortAuthorityFirstMate}Port Authority (200): ship limit from first mate", Order = 6, RequireRestart = false,
            HintText = "{=PFx_Mcm_PortAuthorityFirstMate_Hint}The +1 ship command limit comes from the first mate instead of the party leader.")]
        [SettingPropertyGroup(Boatswain)]
        public bool PortAuthorityFirstMate { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_BlessingsOfTheSeaFirstMate}Blessings of the Sea (200): ship limit from first mate", Order = 7, RequireRestart = false,
            HintText = "{=PFx_Mcm_BlessingsOfTheSeaFirstMate_Hint}The +1 ship command limit comes from the first mate instead of the party leader.")]
        [SettingPropertyGroup(Boatswain)]
        public bool BlessingsOfTheSeaFirstMate { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_ShipwrightsHandFirstMate}Shipwright's Hand (225): ship repair from first mate", Order = 8, RequireRestart = false,
            HintText = "{=PFx_Mcm_ShipwrightsHandFirstMate_Hint}Ship repair from discarded ships comes from the first mate instead of the party leader.")]
        [SettingPropertyGroup(Boatswain)]
        public bool ShipwrightsHandFirstMate { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_MerchantFleetFirstMate}Merchant Fleet (250): battle ship limit from first mate", Order = 9, RequireRestart = false,
            HintText = "{=PFx_Mcm_MerchantFleetFirstMate_Hint}The +1 ship battle limit comes from the first mate instead of the party leader.")]
        [SettingPropertyGroup(Boatswain)]
        public bool MerchantFleetFirstMate { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_UnflinchingNavigator}Unflinching (175): disembark speed from navigator", Order = 0, RequireRestart = false,
            HintText = "{=PFx_Mcm_UnflinchingNavigator_Hint}The faster disembarking comes from the navigator instead of the party leader.")]
        [SettingPropertyGroup(Shipmaster, GroupOrder = 8)]
        public bool UnflinchingNavigator { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_ShoreMasterNavigator}Shore Master (175): recall time from navigator", Order = 1, RequireRestart = false,
            HintText = "{=PFx_Mcm_ShoreMasterNavigator_Hint}The halved ship recall time comes from the navigator instead of the party leader.")]
        [SettingPropertyGroup(Shipmaster)]
        public bool ShoreMasterNavigator { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_FleetCommanderNavigator}Fleet Commander (200): both effects from navigator", Order = 2, RequireRestart = false,
            HintText = "{=PFx_Mcm_FleetCommanderNavigator_Hint}Both effects come from the navigator instead of the party leader.")]
        [SettingPropertyGroup(Shipmaster)]
        public bool FleetCommanderNavigator { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_StormriderNavigator}Stormrider (225): ship limit from navigator", Order = 3, RequireRestart = false,
            HintText = "{=PFx_Mcm_StormriderNavigator_Hint}The +1 ship limit comes from the navigator instead of the party leader.")]
        [SettingPropertyGroup(Shipmaster)]
        public bool StormriderNavigator { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_MasterAndCommanderNavigator}Master and Commander (225): ship limit from navigator", Order = 4, RequireRestart = false,
            HintText = "{=PFx_Mcm_MasterAndCommanderNavigator_Hint}The +1 ship limit comes from the navigator instead of the party leader.")]
        [SettingPropertyGroup(Shipmaster)]
        public bool MasterAndCommanderNavigator { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_ClarifyPerkDescriptions}Clarify perk descriptions", Order = 0, RequireRestart = false,
            HintText = "{=PFx_Mcm_ClarifyPerkDescriptions_Hint}Clearer perk tooltips, no gameplay change. Turn off if another mod edits them.")]
        [SettingPropertyGroup(Descriptions, GroupOrder = 0)]
        public bool ClarifyPerkDescriptions { get; set; } = true;

        [SettingPropertyBool("{=PFx_Mcm_LeaderOrRoleHero}Role perks from party leader or role hero", Order = 0, RequireRestart = false,
            HintText = "{=PFx_Mcm_LeaderOrRoleHero_Hint}A role perk works if either the role's hero or the party leader has it, using the higher skill. AI parties too.")]
        [SettingPropertyGroup(Experimental, GroupOrder = 0)]
        public bool LeaderOrRoleHero { get; set; }

        [SettingPropertyBool("{=PFx_Mcm_TacticsBattleEffects}Tactics auto-resolve effects in battles", Order = 1, RequireRestart = false,
            HintText = "{=PFx_Mcm_TacticsBattleEffects_Hint}Auto-resolve Tactics bonuses also apply in battles you fight, at about 20-50% strength.")]
        [SettingPropertyGroup(Experimental)]
        public bool TacticsBattleEffects { get; set; }
    }

    /// <summary>MCM's instance is null until MCM has loaded; fall back to defaults until then.</summary>
    internal static class Settings
    {
        private static readonly PerkFixesAndRebalanceSettings Defaults = new PerkFixesAndRebalanceSettings();

        public static PerkFixesAndRebalanceSettings Current => PerkFixesAndRebalanceSettings.Instance ?? Defaults;
    }
}
