# Dramatis Personae Chronicles – notes for modders

This file explains how the mod is put together, for anyone who wants to build on it, make it work beside
their own mod, or bring a character of their own. It describes structure, not the characters' rules: play
the game to learn what the Personae do.

## How the mod loads

The mod never changes a file of the game or of MMM. It works in three steps:

1. **Boot.** Unity Doorstop (`winhttp.dll` and `doorstop_config.ini`, next to `mordheim.exe`) runs
   `DramatisPersonae\managed\DPBoot.dll` before the game loads its own code. DPBoot reads the game's
   `Assembly-CSharp.dll` (MMM's, when MMM is installed), adds the mod's hooks with Mono.Cecil, and writes the
   result to `DramatisPersonae\managed\Assembly-CSharp.dll`. Doorstop hands the game that copy instead of the
   original. The copy is rebuilt whenever the original or `DramatisPersonae.dll` changes, so a Steam or MMM
   update is picked up at the next start. If anything fails, the copy is removed and the game starts without
   the mod. Log: `DramatisPersonae\boot_log.txt`.
2. **Hooks.** Each hook is a short call at the start or end of one of the game's methods into
   `DramatisPersonae.dll`, which holds all of the mod's own code. A hook only runs mod code; the game's own
   instructions are left as they are.
3. **Data.** At start-up the mod copies MMM's database to `DramatisPersonae\db\mordheim_DP` and applies
   `db\personae.sql` to the copy. Text, icons and the one asset bundle the mod replaces are read from the
   mod's folder by redirects, so MMM's folders stay untouched.

Because the mod uses Doorstop, it cannot share the game with another Doorstop-based loader such as BepInEx.

## Folder layout

```
mordheim_Data\StreamingAssets\DramatisPersonae\
  managed\        DPBoot.dll, DramatisPersonae.dll, Mono.Cecil(.Rocks).dll, and the generated Assembly-CSharp.dll
  db\             personae.sql (the mod's rows) and the generated mordheim_DP database
  localization\   <name>_en.txt text files, merged over the game's texts
  textures\       icons (64x64 PNG, white on transparent)
  asset_bundle\   asset bundles the mod replaces
  personae\       switches (disable_*.txt) and runtime notes
  Skaven\         Vol. 1's characters: one folder per character (meshes, textures, looks)
  THIRD_PARTY.txt licences of Unity Doorstop and Mono.Cecil
```

Everything above `Skaven\` is the shared engine. Each volume brings its own characters in a folder of its own
beside `Skaven\`, so volumes install and uninstall independently.

## Database

- `personae.sql` contains only `INSERT OR REPLACE` rows, applied over a copy of MMM's database. MMM's own rows
  are never deleted or edited in place.
- The mod's rows use **unit ids 150–154** and **skill, item and enchantment ids 1700–4799**. Please keep clear
  of those ranges. Later volumes continue above them.
- To see exactly what the mod adds, compare `db\mordheim_DP` with MMM's `database_MMM\mordheim_MMM` in any
  SQLite browser.

## Texts

Texts live in `localization\*_en.txt` and use the game's own keys. Numbers in them are written as tokens and
filled in from the database while the game runs, so a text never shows a number the rules don't use:

| Token | Becomes |
|---|---|
| `[[a:NAME]]`, `[[u:NAME]]` | an attribute of the key's own skill, item or enchantment (signed / unsigned) |
| `[[ea:ID:NAME]]`, `[[eu:ID:NAME]]` | an attribute of enchantment ID |
| `[[ed:ID]]`, `[[edur:ID]]` | an enchantment's damage per turn / duration |
| `[[w]]`, `[[wc]]` | the skill's damage / wound cost |
| `[[rng]]`, `[[rad]]`, `[[op]]`, `[[sp]]`, `[[zdur]]` | range, radius, Offense and Strategy Point cost, zone duration |
| `[[c:NAME]]` | a number that lives in the mod's code |

If you change a value in the database, the texts follow by themselves.

## Shared mechanic registries

Mechanics the base game doesn't have (a bodyguard skill, regeneration from an item, an aura that hurts nearby
foes, ammunition paid from the stash, and so on) are not tied to a character. They are registries keyed on
**the skill or item**: whoever learns the skill or carries the item gets the rule, with its visuals and its
combat-log line. A character of a later volume, or of your own mod, can use any of them simply by registering
its own skill or item, or by carrying an existing one. The registries are in `Mechanics.cs` in the source.

## Looks

- Character meshes are extended with **mesh augments**: `.aug` text files beside the character's textures,
  named after the game mesh they extend (`<mesh>_LOD0.aug` and so on).
- Format: a header line `vertices triangles`, then `v x y z nx ny nz u v b0 b1 b2 b3 w0 w1 w2 w3` lines
  (position, normal, UV, four bone indices and weights on the original skeleton), `t a b c` triangle lines,
  an optional `c N` line (the vertex count of the original mesh this file expects), and optional
  `p index x y z nx ny nz` lines that move one of the original vertices, for example to fold a part away.
- Every modded character has a colour preset in the hideout. Where a character has a new look, a
  `disable_look.txt` file in its folder puts back the stock look.

## Switches

An empty file in `DramatisPersonae\personae\` (or in a character's folder, for that character's look)
switches one feature off without uninstalling:

- `disable_mod.txt`: start the game without the mod at all.
- `disable_menu_badge.txt`, `disable_chronicle.txt`, `disable_combat_log.txt`, `disable_cast_pose.txt`,
  `disable_spell_voices.txt`, `disable_stealth_aura.txt` and more (the README lists the common ones).

## Logs

- `mordheim_Data\output_log.txt`: every mechanic writes a line starting with `[Personae]`.
- `DramatisPersonae\boot_log.txt`: the boot step.

## Working beside this mod

- **Other mods that edit MMM's database or texts** keep working: the mod reads MMM's files at start-up and
  lays its rows over them, so your changes are included. Avoid the id ranges above.
- **Other code mods** that patch `Assembly-CSharp.dll` on disk usually keep working: the mod patches whatever
  file is there when the game starts. If one of them changes a method the mod hooks so that a hook no longer
  fits, the boot step stops and the game starts without this mod; `boot_log.txt` says what did not fit.
- **Doorstop-based loaders** (BepInEx) cannot run at the same time.

## Building from source

[Add the repository link here when the source is published.]

The source builds with the .NET SDK (the C# compiler, targeting the game's Mono runtime) against the game's
own managed DLLs and MMM's `Assembly-CSharp.dll` as references. It produces `DramatisPersonae.dll`, the boot
DLL, the database script and the installer. A build checks that every text number can be filled and that the
hooks fit both MMM 1.0.5 and 1.0.7.

## Licences and permissions

Unity Doorstop (LGPL 2.1) and Mono.Cecil (MIT) are shipped unmodified; see `THIRD_PARTY.txt`.
For anything else, see the permissions on the mod's Nexus page, or ask.

Warhammer, Mordheim and all associated names are trademarks of Games Workshop Ltd. This is a free fan project,
not affiliated with or endorsed by Games Workshop, Rogue Factor or Focus Entertainment.
