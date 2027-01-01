# Changelog

## 1.0.0

Initial Nexus release. See `NEXUS.md`.

## 1.0.1

- Clarify more Personal / Party Leader role labels (label-only, under **Clarify perk descriptions**): Warlord (battle influence), Famous Commander (battle renown + recruitment XP), Besieged (siege influence), Granary Accountant / Tradeyard Foreman (party trade sell penalties). See `docs/RoleLabelAudit-1.0.1.md`.
- Clarify Roguery 125 governor text (same option): White Lies is +1 relation with a random notable; Scarface is +1 relation with a random gang leader. Same daily roll, 2% vs 5%.
- Fix a crash when a battle loads for a party not in an army whose leader has Commodore, with **Army commander perks when alone** on. The perk read the flagship of parties with no ships (`PartyBase.FlagShip` throws). Also stop a lone party's flagship crew from getting the Lion figurehead morale twice.
- Fix a daily-tick crash when a ship is bought in a port whose Merchant Prince governor is not inside a town. The sale still happens; only that perk's gold is skipped.
- Fix Doctor's Oath surgery Medicine XP under RBM. RBM's `GetSurvivalChance` prefix drops vanilla's `OnSurgeryApplied`, and the fight hooks after that never saw the killer (siege removal has no affector; `OnCombatHit` checks health before the blow lands). Award 5 × troop tier from `GetAgentStateProbability`, the downed-troop roll RBM still calls, including mounted killers.
- Flexible Fighter also gives cavalry its +15 Bow, Crossbow and Throwing skill (same as infantry). Archers and horse archers are unchanged. Off in MCM restores vanilla, where cavalry get nothing. RBM auto-resolve uses the same split.

## 1.0.2

- Fix stutter in fought battles (1.0.1 regression). Without RBM, every downed troop re-ran a slow search of all loaded types. It now resolves once at game start. Commodore and Flexible Fighter lookups are cached and cheaper too.

## 1.0.3

- Localization support: every player-facing string (perk tooltips and MCM) has a translation key; English template ships under `ModuleData/Languages/`. Untranslated languages still show English. Thanks to [Cartoonist57](https://forums.nexusmods.com/profile/3230702-cartoonist57/) (OhMyMike57 on GitHub).

## 1.0.4

- MCM sliders for **Price of Loyalty** (Steward 275: % per Steward point, vanilla 0.5, range 0.05–1) and **Mighty Blow** (Athletics 275: personal HP per Athletics above 250, vanilla 1, range 0.05–2). Same style as Minister of Health.

## 1.0.5

- Built for Bannerlord v1.5.7 (War Sails). Fixes the game now applies itself are no longer overridden: Arr, Streamlined Operations, Smooth Operator, Accuracy Training, Rapid Development, and Shattering Blow already being naval-only.
- Cavalry Tactics: the clan leader's +30% cavalry volunteer rate now applies. A governor who has the perk no longer applies the −50% garrison-wage number to that chance.
- Besieged: the party leader's +50% influence from winning sieges applies again.
- Warlord: the party leader's +30% influence from battles applies again.
- Famous Commander: the party leader's +50% renown from battles applies again.
- Deep Pockets: the party leader's −20% bandit troop wages applies again.
- Perk tooltips add on foot, mounted, infantry, ranged, or weapon on the land/sea line. Captain suggestions follow those tags. Repeated troop and land/sea words were removed from the sentences.
- Strong Legs: −50% fall damage and +100% kick damage are marked on foot.

## 1.0.6

- Tactics XP per kill, shared by role (MCM, on by default). Tactics XP comes only from downed enemies, killed or knocked out, in battles the player fights and in auto-resolve, on land and at sea. A downed troop pays 2, 3, 4, 6, 8, 10 or 15 XP for tiers 0 to 6, and a downed lord or companion pays half its level. The army leader gets 60%, the striking troop's party leader 50%, and its formation captain 40% as Tactics XP and 40% as Leadership XP. Shares add up, and a party outside an army is its own army, so its leader gets 110%. In auto-resolve, captains earn only with RBM's auto-resolve. War Sails' Mariner XP is unchanged. Off restores vanilla.
- Tactics damage at half strength at sea (MCM, off by default). Land-only Tactics damage bonuses apply at half strength at sea, in auto-resolve and, with Tactics auto-resolve effects in battles on, in battles the player fights. Tight Formations, Extended Skirmish, Decisive Battle, Besieged and captain effects stay land-only.
- Warrior's Might: the personal melee damage also applies on land (MCM, on by default). The captain throwing bonus stays at sea.
- Vandal: regular troops, including troops RBM gives the perk, keep vanilla's armor penetration on every attack. The two-handed-only rule applies to heroes.
- Running Throw and Knock Off tooltips show the real 25% effect.
- Sagittarius, Horse Archer and Annoying Buzz are tagged "Mounted only." instead of "Horse archers only.", since mounted javelin throwers get them too.
- Tags that say "On foot only." also say "Melee only." when the effect is melee only: Surging Blow, Deadly Purpose, On the Edge, Swift Swing, Sharpen the Tip, Fury, Blade Master, Brute Force and Phalanx.
- Shorter MCM hints.
