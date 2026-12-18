# Dramatis Personae Chronicles – source

Source code of **Dramatis Personae Chronicles – Vol. 1: The Skaven**, a mod for Mordheim: City of the Damned that
brings named legends of the Warhammer world into the game as characters with their own class, look, skills, spells,
gold items and chronicle.

**Players:** you don't need anything here. Download the mod from its [ModDB page](https://www.moddb.com/mods/dramatis-personae-chronicles).
and run the installer.

## What is here

```
src/DramatisPersonae/   the mod's code (DramatisPersonae.dll): characters, mechanics, looks, texts, AI
src/Boot/               the boot step (DPBoot.dll) and the hooks it places in the game's code
tools/HookCheck/        checks that every hook fits a given Assembly-CSharp.dll
installer/              the Windows installer and its tests
data/db/personae.sql    the mod's database rows, laid over MMM's database at start-up
data/localization/      the mod's texts (numbers are live tokens, see MODDING.md)
third_party/doorstop/   Unity Doorstop 4.6.0 binaries, unmodified (LGPL 2.1, see its LICENSE)
MODDING.md              how the mod is put together
build.sh                the build
```

Models, textures and icons are not in this repository. They ship in the release download, and the build can copy
them from there into the package.

## Building

Needs the .NET SDK (8 or newer), bash, curl, unzip and zip, and the game installed with
MMM (Mordheim Monster Magic) 1.0.5 or 1.0.7. Nothing of the game or of MMM is stored here: the build references
your installed copy.

```bash
MANAGED="/path/to/mordheim/mordheim_Data/Managed" \
ASSETS="/path/to/release/data/game_files/mordheim_Data/StreamingAssets/DramatisPersonae" \
./build.sh 296
```

- `MANAGED`: the game's `mordheim_Data/Managed` folder, with MMM installed.
- `ASSETS` (optional): the `DramatisPersonae` folder from a release download, for its models, textures and icons.

The build compiles both DLLs, checks every hook against your `Assembly-CSharp.dll`, builds the installer and runs
its tests, and writes `out/DramatisPersonaeChronicles_Vol1_Skaven_v<version>.zip`. On Windows, run it from Git Bash
or WSL. Mono.Cecil 0.10.4 is fetched from NuGet on the first build.

## How it works, in short

The mod never changes a file of the game or of MMM. Unity Doorstop runs the boot step before the game loads; the
boot step writes a patched copy of the game's code into the mod's own folder, and Doorstop hands the game that copy.
The database and texts are laid over copies of MMM's in the same way. MODDING.md has the details.

## Licence

The code and texts in this repository are released under the MIT licence (see `LICENSE`). Warhammer, Mordheim and
the names of their characters belong to their owners; the licence covers only this project's own work.

Third-party parts keep their own licences: Unity Doorstop (LGPL 2.1, `third_party/doorstop/LICENSE`) and
Mono.Cecil (MIT, fetched by the build).

Made with help from AI tools: much of the code was written with an AI assistant, to the author's design, and every
feature is tested in the game.

Warhammer, Mordheim and all associated names are trademarks of Games Workshop Ltd. This is a free fan project, not
affiliated with or endorsed by Games Workshop, Rogue Factor or Focus Entertainment.
