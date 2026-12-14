DRAMATIS PERSONAE CHRONICLES - VOL. 1: THE SKAVEN
=================================================
Five legends of the Under-Empire come to Mordheim: City of the Damned.

  Deathmaster Snikch      the Nightlord's assassin, who kills from shadows no one else can see into
  Grey Seer Thanquol      favoured of the Horned Rat (in his own opinion), master of warp lightning
  Boneripper              his rat ogre bodyguard, rebuilt by Clans Moulder and Skryre
  Lord Skrolk             Plague Lord of Clan Pestilens, bearer of the Liber Bubonicus
  Kratch Gloomsight       a Warlock Engineer's finest jezzail marksman, and his pavise slave

Each has his own class, skills, spells, gold items, look and legend. A Skaven warband of rank 5 or more
can hire them. They grow in power at levels 4, 7 and 10, and they keep a chronicle of their scars and
their deeds (the Injuries and History tabs).

REQUIREMENTS
  Mordheim: City of the Damned (Steam) with MMM (Mordheim Monster Magic) 1.0.5 or 1.0.7 already installed.

INSTALL
  1. Close the game. Unpack the whole download anywhere.
  2. Run "Install Dramatis Personae - Vol. 1 The Skaven.exe". It finds the game in your Steam libraries (or use Browse).
  3. Pick the modes and click Install.
  The main menu then shows what is installed, just above the version number.
  Run the installer again at any time to change the modes, or to uninstall.

  BUILT AROUND MMM, NEVER INTO IT
  No file of MMM's or of the game is changed, replaced or deleted. Everything of the mod lives in one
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
  Windows may warn that the installer is from an unknown publisher (it is not signed): choose
  "More info" and "Run anyway". If your game is under Program Files, it offers to restart as administrator.

MODES (separately for your Personae and for the AI's)
  Power Fantasy   the legends as the legends are: full power, raised limits, they never die.
  Lite            half power (second tier at level 7, no further), common hero limits, mortal.
  Off             yours: no Personae on your hire list. AI: enemy warbands never field them.
  AI Personae are rare: about 1 in 7 Skaven warbands of rank 5 and up brings one. Where one comes,
  each of the others may follow (60% each, one after another), so about 1 warband in 35 brings the
  whole terrible gang. Old allies keep together: where Thanquol goes, Boneripper follows 3 times in 4
  (and the other way round). They never take a place from the warband's own warriors: they come on
  top, at the rank of its best hero. Never one you already own.

OPPOSITION (installer option, off by default)
  Matched   when your warband outgrows what the City can send against it, your foes hire more blades,
            mostly henchmen, up to 16 in all. The combat log tells you at the first turn.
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

TROUBLESHOOTING
  Every mechanic writes a line starting with [Personae] to mordheim_Data\output_log.txt.
  The start-up step writes StreamingAssets\DramatisPersonae\boot_log.txt.
  Single features can be switched off with empty files in StreamingAssets\DramatisPersonae\personae\
  (disable_*.txt), for example disable_menu_badge.txt or disable_chronicle.txt. disable_mod.txt there
  starts the game without the mod at all, without uninstalling it.
