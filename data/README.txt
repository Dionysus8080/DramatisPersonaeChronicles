DRAMATIS PERSONAE CHRONICLES - VOL. 1: THE SKAVEN
=================================================
Legends of the Under-Empire come to Mordheim: City of the Damned. Who they are, the Skaven only whisper;
you will meet them in the City.

Each has his own class, skills, spells, gold items, look and legend. A Skaven warband of rank 5 or more
can hire them. They grow in power at levels 4, 7 and 10, and they keep a chronicle of their scars and
their deeds (the Injuries and History tabs).

REQUIREMENTS
  Mordheim: City of the Damned (Steam) with MMM (Mordheim Monster Magic) 1.0.5 or 1.0.7.
  No MMM yet? The installer helps: click "Get MMM 1.0.7..." next to the game folder.
    1. "Open MMM's download page" opens MMM's own ModDB page in your browser: download MMM 1.0.7 there.
    2. "Install MMM from the downloaded zip" installs it (no need to unpack). It only accepts MMM 1.0.5
       or 1.0.7 exactly as released, and first saves the game files MMM replaces to the game folder's
       MMM_vanilla_backup. MMM is a separate mod by its own authors: this download does not carry it,
       and the installer never goes online itself.
    Good to know (from MMM's readme): a warband that has advanced a day under MMM cannot go back to the
    unmodded game. To remove MMM later, uninstall this mod, then let Steam verify the game files.

INSTALL
  1. Close the game. Unpack the whole download anywhere.
  2. Run "Install Dramatis Personae - Vol. 1 The Skaven.exe". It finds the game in your Steam libraries (or use Browse).
  3. Pick the modes and click Install.
  The main menu then shows what is installed, just above the version number.
  Run the installer again at any time to change the modes, or to uninstall.

  BUILT AROUND MMM, NEVER INTO IT
  No file of MMM's or of the game is changed, replaced or deleted (installing MMM itself, when you ask
  for it, is the one exception, and it saves the files it replaces first). Everything of the mod lives in one
  folder of its own, mordheim_Data\StreamingAssets\DramatisPersonae, plus two small files of Unity
  Doorstop (a common, open-source mod loader) next to mordheim.exe: winhttp.dll and doorstop_config.ini.
  At start-up the mod reads MMM's own files and builds its copies inside its own folder: the game code
  with the Personae added, and MMM's database with the Personae's rows laid over it. When MMM or the game
  is updated, those copies are rebuilt by themselves at the next start (a few seconds, once).
  This volume's own characters sit in DramatisPersonae\Skaven; later volumes get folders of their own
  beside it and share the rest, so each can be installed and removed without touching the others.
  Uninstall removes that folder and the two files, and the game is exactly as it was. (With another
  volume still installed, only this volume's folder goes.)
  The mod cannot share the game with another Doorstop-based loader (BepInEx); the installer says so.
  Windows may warn that the installer is from an unknown publisher: see IS IT SAFE? below.
  If your game is under Program Files, it offers to restart as administrator.

IS IT SAFE? (WINDOWS WARNINGS)
  Windows SmartScreen or Defender may say "Windows protected your PC" or "unknown publisher" when you
  start the installer. That is a warning, not a virus found. It appears because:
  - The installer is not code-signed. A signing certificate costs a yearly fee few free mods pay, and
    Windows warns about every new unsigned program until enough people have run it.
  - Mod loaders look unusual to antivirus programs. Unity Doorstop works by having the game load a small
    file named winhttp.dll from its own folder. BepInEx and many other Unity mods load the same way.
  To start it anyway: "More info", then "Run anyway".
  Check it for yourself:
  - CHECKSUMS.txt in this download lists the SHA-256 of every program file in it. In PowerShell:
    Get-FileHash "Install Dramatis Personae - Vol. 1 The Skaven.exe"
    The mod page lists the SHA-256 of the download itself.
  - The two winhttp.dll files are Unity Doorstop 4.6.0, unchanged, byte for byte the files of its
    official release (github.com/NeighTools/UnityDoorstop). Their checksums match that release's.
  - Scan the download with VirusTotal (virustotal.com) or the antivirus you trust. The mod page has a link to
    the VirusTotal report of this release.
  - The source code is open (MIT licence): anyone can read it and build the mod themselves.
  - The installer does not go online, does not install anything outside the game folder, and runs no
    services. Its uninstall leaves the game as it was.

MODES (separately for your Personae and for the AI's)
  Power Fantasy   the legends as the legends are: full power, raised limits, they never die.
  Lite            half power (second tier at level 7, no further), common hero limits, mortal.
  Off             yours: no Personae on your hire list. AI: enemy warbands never field them.
  AI Personae are rare, and only seasoned Skaven warbands ever bring one. Where one comes, others
  may follow, and old allies like to keep together. They never take a place from the warband's own
  warriors: they come on top, at the rank of its best hero. Never one you already own.

CHRONICLES CORE (any warband, with or without Personae)
  The Core is the engine under every volume of the Chronicles. It keeps the City's battles running when
  warbands grow past what the game was built for, and its options are written for any warband.
  With Personae in play (yours or the AI's) it is required and always installed. With both set to Off
  it is optional, but recommended: everything below improves the base game too.
  Matched opposition (off by default)   when your warband outgrows what the City can send against it,
            your foes hire more blades, mostly henchmen, up to 16 in all. The combat log tells you at
            the first turn.
  Chronicle of deeds (on by default)   every warrior's History tab remembers what the game's own
            History leaves out: the enemy leader they cut down, the brute or monster they felled, the
            veteran far above them they bested, a red day of three or more foes, the day they were left
            for dead and walked back whole, and the first foe they put down with an old wound still on them.
            Meetings with the Dramatis Personae are told there too.
  Melee variety (on by default)   every warrior swings with the strikes of the weapon styles closest
            to their own, not just the game's two per style.
  Always on with the Core: room for every unit at deployment (no mission stuck while loading), a stalled AI turn is
            freed, and a stuck Overwatch/Ambush mark is cleared.
  The installer has an opinion about some combinations. Listen to it.

UPGRADING FROM AN OLDER VERSION
  Versions up to v208 were written into MMM's own folders. Just run the installer: it puts MMM's files
  back from the old backup and removes every old file of the mod before installing this one.
  If an old version was copied in by hand (no backup exists), the installer says which files still hold
  it and asks you to point it at the originals: MMM 1.0.5's zip (or an unpacked MMM folder) has them.
  It checks they really are MMM's untouched files, puts them back, and carries on. No need to verify the
  game files or reinstall MMM.

SAVES
  Saves with hired Personae need the mod. Uninstalling with such a save is not recommended.

FOUND A BUG?
  Thank you for reporting it. Please send:
    1. What happened, and what you did just before (a screenshot or a short clip helps a lot).
    2. These two files, from the game folder (Steam: right-click Mordheim > Manage > Browse local files):
         mordheim_Data\output_log.txt
         mordheim_Data\StreamingAssets\DramatisPersonae\boot_log.txt
       The game rewrites output_log.txt at every start: copy it before you start the game again.
    3. The mod's line on the main menu (beside the game's own version number): its version, e.g. "v1.0",
       and the modes shown under it.
  Where: the comments or the bug section on the mod's ModDB page, or an issue on GitHub
  (github.com/Dionysus8080/DramatisPersonaeChronicles/issues).
  Privacy: the logs show folder paths, which can include your Windows user name. Open them in Notepad
  and replace it (Find > Replace) before posting them publicly.
  Until it is fixed, the switches below can turn a single feature off.

TROUBLESHOOTING
  Every mechanic writes a line starting with [Personae] to mordheim_Data\output_log.txt.
  The start-up step writes StreamingAssets\DramatisPersonae\boot_log.txt.
  Single features can be switched off with empty files in StreamingAssets\DramatisPersonae\personae\
  (disable_*.txt), for example disable_menu_badge.txt or disable_chronicle.txt. disable_mod.txt there
  starts the game without the mod at all, without uninstalling it.
