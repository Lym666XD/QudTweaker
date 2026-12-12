# QudTweaker

QudTweaker is a modular collection of opt-in cheats and quality-of-life tweaks for Caves of Qud. Its stable mod ID is `Lym_QudTweaker`; this release is version `0.8.0`.

> [!WARNING]
> Some features have not been comprehensively tested across every item, body plan, quest state, game update, and mod combination. Back up your save before installing, updating, enabling experimental options, or removing QudTweaker. Test red-labelled item modifications, nonstandard cybernetics, body-part removal, Safe Respec, and NPC Rescue on a copy first.

## Game builds

QudTweaker compiles and loads on the Caves of Qud main branch (game build 2.0.211) and on the Diaspora expansion's `diaspora` Steam branch (game build 2.0.213, checked 2026-12-12). Where the two builds differ, the mod looks the game's methods up by name and uses whichever exists. On the `diaspora` branch the mutation-choice reroll and the recoiler-in-combat option stay off (the game's code they guard changed), and the modern character screen already shows each mutation's real maximum rank, so that display fix is not needed there.

## Design and safety model

- Gameplay features are disabled by default and can be enabled independently in **Options > Mod: QudTweaker**.
- QudTweaker adds no custom item, modification, genotype, mutation, skill, or cybernetic blueprint.
- Permanent outcomes use vanilla XP, stats, skill points, items, `Mod*` parts, mutations, cybernetics, journal entries, reputation, and `BodyPart` data.
- Runtime rule changes stop affecting future calculations when their option is disabled or the mod is removed. Results already produced by those rules are not automatically reversed.
- NPC Rescue stores captured vanilla NPC objects in the game's own serialized object cache.
- The source code and accompanying documentation are released under the [MIT License](LICENSE). Caves of Qud, its code, names, and assets remain the property of their respective owners.

## Installation and first use

1. Install through Steam Workshop, or place this folder in Caves of Qud's offline `Mods` directory.
2. Enable `QudTweaker` in the game's Mod Manager and accept the script-mod prompt.
3. Restart the game, open **Options > Mod: QudTweaker**, and enable only the features you want.
4. Fully restart after changing any option explicitly marked **restart required** below. Existing merchant inventory is never rerolled immediately.

The gameplay master switch does not control the optional debug bindings. Values under a disabled parent are retained, but do nothing until their parent is enabled.

## Options in exact in-game menu order

The following list deliberately matches `Options.xml` from top to bottom. Defaults and value ranges are included so the Workshop description and the in-game menu can be compared directly.

1. **Enable QudTweaker gameplay changes** — Default: **No**; restart required. Master gate for all gameplay changes. Character-creation and merchant XML is selected while mods load, so restart after changing it. Debug bindings remain independent.

2. **Starting point budgets and native resources x2** — Default: **No**; restart required; new characters only. Mutated Humans receive 88 attribute points and 24 mutation points. True Kin receive 100 attribute points and 4 cybernetics license points. Existing characters are not altered.

3. **Enable experience tweaks** — Default: **No**. Enables the next two XP settings for eligible player kills.

4. **Experience multiplier** — Default: **2**; values: `0.25, 0.5, 1, 1.5, 2, 3, 5, 10`. Multiplies the XP the player character receives through the normal XP path; `1` preserves the original amount. Other creatures are unaffected, including companions and Esper hunters, whose XP is matched to the player's.

5. **Minimum XP for an otherwise zero-XP kill** — Default: **1**; values: `0, 1`. `1` guarantees at least 1 XP when an otherwise eligible player kill becomes zero only because of the normal level-difference calculation. `0` preserves that original result.

6. **Enable level-up points multiplier** — Default: **No**. Enables the next setting for the player character's future level-ups.

7. **Level-up points multiplier** — Default: **2**; values: `1.5, 2, 3, 5`. Multiplies the hit points, skill points, mutation points and attribute points gained at each level-up, rounded to the nearest whole point. Companions and points already gained are not changed.

8. **Never get lost on the world map** — Default: **No**. The player no longer gets lost while traveling on the world map. Special overland encounters are a separate system and still happen.

9. **Enable carry-capacity multiplier** — Default: **No**. Enables the following player carry-capacity multiplier.

10. **Carry-capacity multiplier** — Default: **5**; values: `1, 2, 3, 5, 10, 100`. Multiplies the original player's calculated maximum carry weight; `1` is vanilla.

11. **Enable expanded item modifications** — Default: **No**. Enables the modification-count, cross-category, unsafe, and relic rules below. Turning it off restores future installation rules but does not remove modifications already installed on items.

12. **Maximum item modifications** — Default: **5**; values: `3, 4, 5, 6, 8, 10, 12, 15, 20`. Raises the number of modifications a normal eligible item may carry. This does not by itself bypass category or modification-specific applicability checks.

13. **Allow cross-category item modifications** — Default: **No**. Adds yellow `[cross-type]` targets when only the tinkering table's item category disagrees and the modification's own applicability check succeeds. These combinations are more plausible than red unsafe targets, but are still outside the vanilla table assignment.

14. **Allow dangerous incompatible item modifications** — Default: **No**. Also shows red `[UNSAFE]` targets whose own applicability check fails. A second confirmation is required. These combinations may throw an exception, consume ingredients or bits without a useful result, do nothing, or leave a partially modified item.

15. **Allow legal base-item modifications on relics** — Default: **Yes**, but inactive until expanded item modifications are enabled. Allows a relic to receive modifications legal for its vanilla base item. Relic capacity is the selected maximum minus 1 at relic tier 4-6 and minus 2 at tier 7+, with a minimum of 1.

16. **Allow nonstandard cybernetic implant locations** — Default: **No**. Becoming Nooks also list intrinsic implant-capable body parts outside an implant's normal `Slots`. Yellow `[nonstandard]` locations are unusual; red `[DANGEROUS nonstandard]` locations can alter anatomy, resist removal, or occupy equipment slots and require confirmation. License cost, one-only rules, occupied non-removable slots, and intrinsic-body-part checks remain enforced.

17. **Enable merchant stock expansion** — Default: **No**; restart required. Adds a vanilla-only high-tier goods and books package to general tier merchants and expands Bookbinder and Legendary Scribe stock. It does not replace the merchant's original inventory.

18. **Merchant expansion stock profile** — Default: **3x**; values: `1x, 2x, 3x, 5x, 10x`; restart required. Selects one XML profile for QudTweaker's added goods and books. It does not multiply original food, ammunition, or low-tier stock.

19. **Merchant rare-pool bonus** — Default: **Off**; values: `Off, 25%, 50%, 1, 2, 3, 5, 10`; restart required. Adds independent draws from each standard `TierNWares` table's matching vanilla rare Junk pool. `25%` and `50%` are one probabilistic draw; numeric values are guaranteed draw counts; `5` and `10` are intentionally extreme. Specialist stock tables are not modified.

20. **Merchant Tier table offset** — Default: **0**; values: `0, +1, +2, +3, +4, +5, +6, +7`. Maps only the next stock or restock call's incoming `Tier1Wares`-`Tier8Wares` argument, capped at tier 8. It never edits the merchant's saved table list and does not reroll existing stock.

21. **Merchant restock speed multiplier** — Default: **1**; slider: `1-10`. Accelerates automatic `GenericInventoryRestocker` cooldown checks. At `10`, a normal five-day interval is checked after half a day. Original saved frequency, same-zone rule, restock chance, and inventory filters remain unchanged.

22. **Enable fixed luxury merchant stock additions** — Default: **No**; restart required. Each standard Dromad trader, named restocking merchant, and procedurally generated legendary restocking merchant receives a curated vanilla Artifact 7/8 and high-end package once per stock cycle. The current package contains 115 distinct item blueprints and 135 total items, including extra data disks, nectar tonics, and faction deeds. Ordinary unnamed specialist merchants do not receive the large package. Every Ichor merchant separately receives five containers each of cloning draught, neutron flux, brain brine, sunslag, and warm static. Stacking this with extreme stock profiles, rare-pool draws, and rapid restocking can make trade screens and restocks slow.

23. **Enable disassembly recovery tweaks** — Default: **No**. Enables the following two disassembly settings for the original player.

24. **Include installed-modification bits** — Default: **Yes**, but inactive until disassembly tweaks are enabled. Makes disassembly include the bit requirements of installed modifications in the recoverable bit calculation.

25. **Ordinary per-bit recovery chance (%)** — Default: **100**; values: `50, 75, 100`. Raises the ordinary per-bit recovery chance while preserving the original tinkering event, bonuses, tool effects, and interruptions.

26. **Disable property-crime consequences** — Default: **No**. Keeps the ownership warning, suppresses player-caused Theft and Trespass help broadcasts, and permanently clears `Physics.Owner` after a successfully acquired item is held. When first enabled it also scans the original player's carried equipment, inventory, cybernetics, and same-owner nested contents. Removed ownership is not restored later.

27. **Keep Argyve and Joppa's Mechanimist convert peaceful** — Default: **Yes**, but inactive until the gameplay master is enabled. Prevents only Argyve and Joppa's watervine farmer/Mechanimist convert from considering each other hostile. It does not change global Joppa, Barathrumite, Mechanimist, or MechaSub faction relationships.

28. **Allow recoilers with hostiles nearby** — Default: **No**. Bypasses only the original player's nearby-hostiles restriction in the standard recoiler teleport path. Charge, cooldown, destination, plane, normality, and all other restrictions still apply.

29. **Prevent permanent Stat Sap attribute loss** — Default: **No**. Protects the original player body's Strength, Toughness, Agility, Intelligence, Ego, and Willpower from the final permanent `SapOnPenetration` base-value loss. The hit, damage, message, sound, interruption, hostility, and popup still occur. Life Sap and Hitpoints are unaffected.

30. **Enable garbage-rifling probability tweaks** — Default: **No**. Enables the three live percentage sliders below, raises QudTweaker-selected Scrap tables by one constrained tier, and uses `PreferUsefulJournals` from the runtime config. If Scrap plus Junk exceeds 100%, both are proportionally normalized and the chance of nothing becomes zero.

31. **Garbage journal discovery chance (%)** — Default: **20**; slider: `0-100`. Sets the independent Trash Divining journal probability for the next garbage-rifling attempt.

32. **Garbage scrap chance (%)** — Default: **40**; slider: `0-100`. Sets the absolute Scavenger scrap probability before Scrap/Junk normalization.

33. **Garbage junk chance (%)** — Default: **10**; slider: `0-100`. Sets the absolute Scavenger junk probability before normalization.

34. **Enable higher mutation levels** — Default: **No**. Enables the absolute and character-level mutation cap controls below for ordinary mutations on the original player body.

35. **Maximum ordinary mutation level** — Default: **20**; values: `10, 15, 20, 30, 50`. Replaces an ordinary mutation's vanilla absolute maximum of 10 with the selected maximum. Special mutations with a different original maximum are left alone.

36. **Character-level mutation cap** — Default: **Relaxed**; values: `Vanilla, Relaxed, Disabled`. `Vanilla` preserves the normal level-based cap. `Relaxed` permits at least character level + 1. `Disabled` removes this secondary cap; the selected absolute maximum still applies.

37. **Esper Hunter encounter chance multiplier (%)** — Default: **100**; slider: `0-100` in steps of 5. Multiplies normal zone-activation Esper Hunter encounter rolls. `0` suppresses future normal rolls; it does not alter Psychic Glimmer, hunter count or strength, existing hunters, wishes, or direct summoning abilities.

38. **Enable mutation choice reroll** — Default: **No**. Adds reroll choices to the vanilla mutation-selection popup. A reroll advances the normal `RandomMutationBuy` seed but grants nothing and spends no mutation points; the final selection uses the original install and payment flow. Irritable Genome remains random.

39. **Enable True Kin mutations and Mutant cybernetics** — Default: **No**; restart required for character-creation XML. New Mutated Humans receive 2 cybernetics license points; new True Kin receive 12 mutation points and access to the normal mutation categories. Runtime support lets Mutants use Becoming Nooks, lets True Kin use the mutation UI, and gives True Kin the normal level-up mutation point. For an existing character, use `qudtweaker:grant-hybrid` once to reach the appropriate starting baseline.

40. **Enable extra monster loot** — Default: **No**. Eligible non-important, non-merchant creatures killed by the player can receive one extra common and one extra rare vanilla Junk-table drop. Chances come from `ExtraCommonChance` and `ExtraRareChance` in the runtime `GlobalConfig.json`; packaged defaults are 10% and 1%.

41. **Extra monster loot Tier offset** — Default: **+1**; values: `0, +1, +2`. Offsets only QudTweaker's extra common and rare population-table draws, constrained to tiers 1-8.

42. **Enable managed body and equipment slot expansions** — Default: **No**. Adds vanilla `BodyPart` instances marked as QudTweaker-managed. While this feature remains enabled, reducing a count removes only surplus managed parts and returns their equipment and cybernetics to inventory. Before disabling or uninstalling, set every count below to `0`, return to play, and verify cleanup; disabling or physically removing the mod alone leaves existing parts in the save.

43. **Complete extra Head + Face groups** — Default: **0**; values: `0, 1`. Adds one biological Head with a child Face, providing two normal equipment and cybernetic locations with vanilla armor, dismemberment, and regeneration behavior.

44. **Complete extra Arm pairs** — Default: **0**; values: `0, 1`. Adds two biological Arms, two child Hands, and one dependent plural Hands slot, providing three cybernetic locations. It does not grant the Multiple Arms mutation's special attack bonuses.

45. **Extra Feet groups** — Default: **0**; values: `0, 1`. Adds one biological plural Feet part, providing one equipment and cybernetic location with the original mobility, armor, dismemberment, and regeneration behavior.

46. **Extra implantable biological Back** — Default: **0**; values: `0, 1`. Adds one normal Animal, non-Extrinsic Back under the root body, providing both a Back equipment slot and a vanilla Back cybernetic location.

47. **Extra implantable biological Face** — Default: **0**; values: `0, 1`. Adds one normal Animal, non-Extrinsic Face under an eligible Head, providing both a Face equipment slot and a vanilla Face cybernetic location. This is not the non-implantable two-faced `Extra Face` variant.

48. **Extra Hand slots** — Default: **0**; values: `0, 1, 2, 3, 4`. Each added Hand is a real limb that can hold a weapon and participate in combat, dismemberment, and regeneration. Vanilla cybernetics do not target the singular Hand slot.

49. **Extra Missile Weapon slots** — Default: **0**; values: `0, 1, 2, 3, 4`. Adds managed Missile Weapon equipment slots. The player must have a Hand-based body structure for these slots to be added.

50. **Extra Floating Nearby slots** — Default: **0**; values: `0, 1, 2`. Adds managed Floating Nearby equipment slots.

51. **Enable NPC Rescue safety net** — Default: **No**. On future deaths, preserves the exact original object for player-led companions, quest givers, named restocking merchants, and selected fixed named conversation NPCs. Death-time corpses and drops remain at the death site. Use `qudtweaker:npc-rescue` to recover preserved NPCs, locate or recall loaded living NPCs, attempt higher-risk corpse/graveyard recovery, or use a red fixed-blueprint fallback. Empty the Rescue Vault before uninstalling. Turning this option off stops new captures but keeps existing Vault entries.

52. **Load QudTweaker built-in debug binds** — Default: **No**; restart required; independent of the gameplay master. Loads bindings for the game's existing Wish, Wish Menu, XP, Explore, noclip, and FPS commands, plus QudTweaker Wish Menu entries. QudTweaker does not replace the original command handlers.

## Wish tools and debug bindings

QudTweaker registers these wishes. The optional Wish Menu entries and key bindings are loaded only by option 52.

| Wish | Function |
|---|---|
| `qudtweaker:safe-respec` | Previews and removes current vanilla skills, then permanently refunds their current catalog costs as SP. Skills currently supplied by recognized skillsofts, cybernetics, equipment, or cooking effects are protected where detectable. It does not track whether a permanent skill originally came from character creation, an NPC, a book, or another free source. |
| `qudtweaker:npc-rescue` | Opens the layered NPC recovery menu and releases preserved original NPC objects from the Rescue Vault. Higher-risk reconstruction paths do not roll back quest steps, achievements, XP, reputation, crimes, or story branches. |
| `qudtweaker:adopt-pet` | Requires the Pets of Harvest Dawn DLC; without it, the wish only reports that there is nothing to adopt. Lets an existing save adopt one of the starting pets offered at character creation, created exactly the way vanilla creates the pet you pick when embarking. The pet is a DLC creature, so the save then needs the DLC to load correctly. |
| `qudtweaker:grant-hybrid` | Gives an existing eligible Mutant or True Kin the one-time Hybrid starting-resource baseline. |
| `qudtweaker:reload` | Reloads JSON-only runtime settings such as extra loot chances and useful-journal preference. |
| `qudtweaker:audit` | Performs a read-only audit of the player, current zone, selected nested inventory, managed body parts, Rescue Vault, and potential custom save data. It is not a whole-world scan. |
| `qudtweaker:uninstall` | Displays an uninstall report. It does not delete or reverse permanent results. |
| `allloved` | Vanilla wish exposed in the QudTweaker Wish Menu; sets all faction reputation to 2000. |

Default debug bindings:

| Keys | Vanilla command |
|---|---|
| `F10` or `Ctrl+W` | Wish |
| `Shift+F10` | Wish Menu |
| `Ctrl+X` | Gain 250,000 XP |
| `F7` | Reveal the whole map |
| `Ctrl+PageUp` / `Ctrl+PageDown` | Noclip up / down |
| `Ctrl+F3` | Show FPS |

XP and revealed map knowledge produced by those vanilla commands are permanent. Key conflicts can be changed in the normal key-mapping screen.

## Runtime configuration

The packaged `Config/GlobalConfig.json` supplies defaults that are copied to the QudTweaker runtime data location. The active file is resolved through `DataManager.LocalPath("QudTweaker/GlobalConfig.json")`.

```json
{
  "SchemaVersion": 1,
  "JournalChance": 0.2,
  "ScrapChance": 0.4,
  "JunkChance": 0.1,
  "ExtraCommonChance": 0.1,
  "ExtraRareChance": 0.01,
  "PreferUsefulJournals": true
}
```

The three garbage chances normally come from live in-game sliders; their JSON values are fallbacks before Options is ready. Extra loot chances and `PreferUsefulJournals` remain JSON-only. All probabilities must be finite values from `0` through `1`. Run `qudtweaker:reload` after editing the runtime copy.

## Persistence and uninstalling

Removing the mod restores vanilla rules for future calculations, but does not undo outcomes already written as vanilla data. Earned XP, stats, SP, mutation points, licenses, reputation, journals, generated goods, loot, item modifications, removed ownership, and Safe Respec results remain. Appearance changes made through older QudTweaker releases also remain as vanilla `Render` data; the appearance-editor entry is no longer exposed by this mod.

For the safest removal:

1. Fully exit the game and copy the target save.
2. Load the copy and run `qudtweaker:audit`.
3. Run `qudtweaker:npc-rescue`, restore every Vault NPC you want to keep, and confirm the Vault is empty.
4. Keep the gameplay master and managed body expansion enabled, set all eight body/equipment counts to `0`, return to play, and verify that equipment and implants reached inventory.
5. Disable gameplay and debug options, fully restart, and verify the copied save.
6. Exit again, remove QudTweaker, and test saving and loading the copy without the mod before touching the original save.

Do not manually edit a save to remove body parts, mutations, cybernetics, item parts, or cached NPC objects.

## License and credits

Copyright (c) 2026 `lym666`. QudTweaker is licensed under the [MIT License](LICENSE).

Development and audit assistance: OpenAI Codex. Steam Workshop publisher: `lym666`.
