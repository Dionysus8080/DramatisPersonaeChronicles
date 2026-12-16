using System; using System.IO; using System.Linq; using System.Collections.Generic; using System.Security.Cryptography; using System.IO.Compression;
// v209 installer tests: the mod must never create, change or delete a file of MMM's or of the base game.
static class T {
  const string DS = "/tmp/claude-0/s/946484113578/scratchpad/doorstop_bin";
  static void W(string p, string s) { Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllText(p, s); }
  static string R(string p) => File.Exists(p) ? File.ReadAllText(p) : "<missing>";
  static int fails;
  static void Check(bool ok, string what) { Console.WriteLine((ok ? "ok   " : "FAIL ") + what); if (!ok) fails++; }
  static bool Ours(string rel) => rel.StartsWith(InstallerCore.OurDir + "/") || rel == "doorstop_config.ini" || rel == "winhttp.dll" || rel == "version.dll";
  // every file in the game folder that is not ours, with its content hash
  static Dictionary<string, string> Snap(string game) {
    var d = new Dictionary<string, string>();
    using (var md5 = MD5.Create())
      foreach (var f in Directory.GetFiles(game, "*", SearchOption.AllDirectories)) {
        string rel = InstallerCore.Rel(game, f); if (Ours(rel)) continue;
        d[rel] = Convert.ToBase64String(md5.ComputeHash(File.ReadAllBytes(f))); }
    return d;
  }
  static bool Same(Dictionary<string, string> a, Dictionary<string, string> b, string what) {
    var diff = a.Keys.Union(b.Keys).Where(k => !a.ContainsKey(k) || !b.ContainsKey(k) || a[k] != b[k]).ToList();
    foreach (var k in diff.Take(5)) Console.WriteLine("      changed: " + k);
    Check(diff.Count == 0, what); return diff.Count == 0;
  }
  static void MmmGame(string game, bool x64) {
    W(Path.Combine(game, "mordheim_Data/Managed/Assembly-CSharp.dll"), "MMM DLL database_MMM");
    W(Path.Combine(game, "mordheim_Data/Managed/GFXhelper___.dll"), "MMM GFX");
    W(Path.Combine(game, "mordheim_Data/StreamingAssets/database_MMM/mordheim_MMM"), "MMM DB");
    W(Path.Combine(game, "mordheim_Data/StreamingAssets/localization_MMM/mmm_en.txt"), "MMM text");
    W(Path.Combine(game, "mordheim_Data/StreamingAssets/textures/martial.png"), "MMM png");
    W(Path.Combine(game, "mordheim_Data/StreamingAssets/asset_bundle/ska_sorcerer.assetbundle"), "GAME BUNDLE");
    File.Copy(Path.Combine(DS, x64 ? "x64" : "x86", "winhttp.dll"), Path.Combine(game, "mordheim.exe"), true);   // a PE of the right bitness
  }
  static int Main() {
    string root = Path.Combine(Path.GetTempPath(), "dpi_test"); if (Directory.Exists(root)) Directory.Delete(root, true);
    string lib2 = Path.Combine(root, "lib2"), data = Path.Combine(root, "data"), pay = Path.Combine(data, "game_files");
    string game = Path.Combine(lib2, "steamapps/common/mordheim");
    MmmGame(game, true);
    using (var m = MD5.Create()) InstallerCore.VanillaBundleMd5 = BitConverter.ToString(m.ComputeHash(System.Text.Encoding.UTF8.GetBytes("GAME BUNDLE"))).Replace("-", "").ToLowerInvariant();
    W(Path.Combine(root, "steam/steamapps/libraryfolders.vdf"), "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"" + root.Replace("\\","\\\\") + "/steam\"\n\t}\n\t\"1\"\n\t{\n\t\t\"path\"\t\t\"" + lib2 + "\"\n\t}\n}\n");
    string od = Path.Combine(pay, InstallerCore.OurDir);
    W(Path.Combine(od, "managed/DPBoot.dll"), "boot"); W(Path.Combine(od, "managed/DramatisPersonae.dll"), "helper");
    W(Path.Combine(od, "db/personae.sql"), "-- rows"); W(Path.Combine(od, "localization/chronicle_en.txt"), "{}");
    W(Path.Combine(od, "textures/snikch_shadow_veil.png"), "png"); W(Path.Combine(od, "asset_bundle/ska_sorcerer.assetbundle"), "OUR BUNDLE");
    W(Path.Combine(od, "Skaven/snikch/a.png"), "png");
    foreach (var a in new[] { "x86", "x64" }) { Directory.CreateDirectory(Path.Combine(data, "doorstop", a)); File.Copy(Path.Combine(DS, a, "winhttp.dll"), Path.Combine(data, "doorstop", a, "winhttp.dll")); }

    Check(InstallerCore.FindGame(new[] { Path.Combine(root, "steam") }) == game, "finds the game through libraryfolders.vdf");
    Check(InstallerCore.InstalledState(game) == null, "clean game: nothing installed");
    Check(InstallerCore.Is64(Path.Combine(game, "mordheim.exe")), "reads a 64-bit exe");
    var before = Snap(game);
    var o = new InstallOptions { Player = PersonaMode.Lite, AI = PersonaMode.Power, Matched = true };
    InstallerCore.Install(game, data, o, Console.WriteLine, (i, n) => { });
    Same(before, Snap(game), "install: no file of MMM's or the game's created, changed or deleted");
    string pd = Path.Combine(game, InstallerCore.OurDir, "personae");
    Check(R(Path.Combine(game, InstallerCore.OurDir, "managed/DPBoot.dll")) == "boot", "our files in our own folder");
    Check(File.ReadAllBytes(Path.Combine(game, "winhttp.dll")).SequenceEqual(File.ReadAllBytes(Path.Combine(DS, "x64/winhttp.dll"))), "64-bit Doorstop proxy for a 64-bit game");
    string cfg = R(Path.Combine(game, "doorstop_config.ini"));
    Check(cfg.Contains("target_assembly=mordheim_Data\\StreamingAssets\\DramatisPersonae\\managed\\DPBoot.dll") && cfg.Contains("dll_search_path_override=mordheim_Data\\StreamingAssets\\DramatisPersonae\\managed"), "doorstop config points at our boot and our managed folder");
    string vmd = InstallerCore.VolumeModeDir(game);
    Check(File.Exists(Path.Combine(vmd, "lite.txt")) && File.Exists(Path.Combine(vmd, "ai_full.txt")) && !File.Exists(Path.Combine(pd, "lite.txt")), "mode files lite + ai_full, in the volume's own folder");
    Check(InstallerCore.CurrentOptions(game).Player == PersonaMode.Lite && InstallerCore.CurrentOptions(game).AI == PersonaMode.Power, "options read back");
    string cmd = InstallerCore.CoreModeDir(game);   // v308: the Core's options in DramatisPersonae/Core/
    Check(File.Exists(Path.Combine(cmd, "opposition_matched.txt")) && InstallerCore.CurrentOptions(game).Matched, "v294: matched opposition written and read back");
    Check(File.Exists(Path.Combine(cmd, "chronicle_deeds.txt")) && File.Exists(Path.Combine(cmd, "melee_variety_all.txt")) && InstallerCore.CurrentOptions(game).Deeds && InstallerCore.CurrentOptions(game).Variety, "v308: Core defaults (deeds, melee variety) written and read back");
    Console.WriteLine("state: " + InstallerCore.InstalledState(game));
    // the game made its patched copy and database in our folder: a reinstall clears them so they are remade
    W(Path.Combine(game, InstallerCore.OurDir, "managed/Assembly-CSharp.dll"), "stale copy"); W(Path.Combine(game, InstallerCore.OurDir, "db/mordheim_DP"), "stale db");
    InstallerCore.Install(game, data, new InstallOptions { Player = PersonaMode.Power, AI = PersonaMode.Lite }, Console.WriteLine, (i, n) => { });
    Check(!File.Exists(Path.Combine(vmd, "lite.txt")) && !File.Exists(Path.Combine(vmd, "ai_full.txt")) && File.Exists(Path.Combine(vmd, "ai_lite.txt")), "options changed");
    Check(!File.Exists(Path.Combine(cmd, "opposition_matched.txt")) && !InstallerCore.CurrentOptions(game).Matched, "v294: matched opposition off again");
    InstallerCore.Install(game, data, new InstallOptions { Player = PersonaMode.Power, AI = PersonaMode.Lite, Deeds = false, Variety = false }, Console.WriteLine, (i, n) => { });
    Check(!File.Exists(Path.Combine(cmd, "chronicle_deeds.txt")) && !File.Exists(Path.Combine(cmd, "melee_variety_all.txt")) && !InstallerCore.CurrentOptions(game).Deeds && !InstallerCore.CurrentOptions(game).Variety, "v308: Core options off again");
    InstallerCore.Install(game, data, new InstallOptions { Player = PersonaMode.Lite, AI = PersonaMode.Off, Core = false }, Console.WriteLine, (i, n) => { });
    Check(!File.Exists(Path.Combine(cmd, "core_off.txt")) && InstallerCore.CurrentOptions(game).Core && File.Exists(Path.Combine(cmd, "chronicle_deeds.txt")), "v309: Personae in play keep the Core on");
    InstallerCore.Install(game, data, new InstallOptions { Player = PersonaMode.Off, AI = PersonaMode.Off, Core = false, Matched = true }, Console.WriteLine, (i, n) => { });
    Check(File.Exists(Path.Combine(cmd, "core_off.txt")) && !File.Exists(Path.Combine(cmd, "chronicle_deeds.txt")) && !File.Exists(Path.Combine(cmd, "opposition_matched.txt")) && !InstallerCore.CurrentOptions(game).Core, "v309: no Personae: the Core can be turned off");
    InstallerCore.Install(game, data, new InstallOptions { Player = PersonaMode.Power, AI = PersonaMode.Lite }, Console.WriteLine, (i, n) => { });
    Check(!File.Exists(Path.Combine(game, InstallerCore.OurDir, "managed/Assembly-CSharp.dll")) && !File.Exists(Path.Combine(game, InstallerCore.OurDir, "db/mordheim_DP")), "reinstall clears the made copy and database");
    Same(before, Snap(game), "reinstall: MMM and game files still untouched");
    // v218: a reinstall is a clean one: stray files and switches in our folder go, every file is copied afresh
    W(Path.Combine(game, InstallerCore.OurDir, "personae/disable_attack_variety.txt"), "x"); W(Path.Combine(game, InstallerCore.OurDir, "Skaven/snikch/a.png"), "edited");
    InstallerCore.Install(game, data, new InstallOptions { Player = PersonaMode.Power, AI = PersonaMode.Lite }, Console.WriteLine, (i, n) => { });
    Check(!File.Exists(Path.Combine(game, InstallerCore.OurDir, "personae/disable_attack_variety.txt")) && R(Path.Combine(game, InstallerCore.OurDir, "Skaven/snikch/a.png")) == "png", "reinstall: our folder wiped and copied afresh");
    Same(before, Snap(game), "clean reinstall: MMM and game files still untouched");
    // v218: the clean save into Steam's save folder, the old one copied aside
    string remote = Path.Combine(root, "steam/userdata/123/276810/remote"), clean = Path.Combine(root, "clean.sg"), bkd = Path.Combine(root, "bk");
    W(Path.Combine(remote, "savegame1.sg"), "injured"); W(clean, "clean");
    Check(InstallerCore.SaveFolders(new[] { Path.Combine(root, "steam") }).Count == 1, "finds the save folder");
    string kept = InstallerCore.RestoreSave(InstallerCore.SaveFolders(new[] { Path.Combine(root, "steam") })[0], clean, bkd, Console.WriteLine);
    Check(R(Path.Combine(remote, "savegame1.sg")) == "clean" && R(kept) == "injured", "uninjured warband save in slot 1, old save kept");
    try { InstallerCore.RestoreSave(root, clean, bkd, s => { }); Check(false, "refuses a non-save folder"); } catch (Exception e) { Check(e.Message.Contains("refusing"), "refuses a non-save folder"); }
    InstallerCore.Uninstall(game, Console.WriteLine);
    Same(before, Snap(game), "uninstall: MMM and game files exactly as before");
    Check(!Directory.Exists(Path.Combine(game, InstallerCore.OurDir)) && !File.Exists(Path.Combine(game, "winhttp.dll")) && !File.Exists(Path.Combine(game, "doorstop_config.ini")), "uninstall leaves nothing of ours");
    Check(Directory.GetFileSystemEntries(game, "*", SearchOption.AllDirectories).Length == Directory.GetFileSystemEntries(game, "*", SearchOption.AllDirectories).Length && Snap(game).Count == Directory.GetFiles(game, "*", SearchOption.AllDirectories).Length, "no stray files");

    // an older (<= v208) install inside MMM's folders, with its backup of MMM's originals
    string bk = Path.Combine(game, "DramatisPersonae_Backup");
    foreach (var f in new[] { "mordheim_Data/Managed/Assembly-CSharp.dll", "mordheim_Data/StreamingAssets/database_MMM/mordheim_MMM", "mordheim_Data/StreamingAssets/asset_bundle/ska_sorcerer.assetbundle" })
    { W(Path.Combine(bk, "originals", f), R(Path.Combine(game, f))); W(Path.Combine(game, f), "OURS PersonaePatched"); }
    W(Path.Combine(game, "mordheim_Data/Managed/DramatisPersonae.dll"), "old helper");
    W(Path.Combine(game, "mordheim_Data/StreamingAssets/localization_MMM/chronicle_en.txt"), "{}");
    W(Path.Combine(game, "mordheim_Data/StreamingAssets/textures/snikch_shadow_veil.png"), "png");
    W(Path.Combine(game, "mordheim_Data/StreamingAssets/snikch/a.png"), "png");
    W(Path.Combine(game, "mordheim_Data/StreamingAssets/personae/lite.txt"), "x");
    W(Path.Combine(bk, "installed_files.txt"), string.Join("\n", new[] { "mordheim_Data/Managed/Assembly-CSharp.dll", "mordheim_Data/Managed/DramatisPersonae.dll", "mordheim_Data/StreamingAssets/database_MMM/mordheim_MMM", "mordheim_Data/StreamingAssets/asset_bundle/ska_sorcerer.assetbundle", "mordheim_Data/StreamingAssets/localization_MMM/chronicle_en.txt", "mordheim_Data/StreamingAssets/snikch/a.png" }));
    W(Path.Combine(bk, "state.txt"), "Dramatis Personae Chronicles v208");
    Check(InstallerCore.InstalledState(game).Contains("old layout"), "detects the old layout");
    Check(InstallerCore.CurrentOptions(game).Player == PersonaMode.Lite, "old options read for the form");
    InstallerCore.Install(game, data, new InstallOptions(), Console.WriteLine, (i, n) => { });
    Same(before, Snap(game), "upgrade from v208: MMM's originals back, every old file of ours gone");
    Check(!Directory.Exists(bk), "old backup folder gone");
    InstallerCore.Uninstall(game, Console.WriteLine);
    Same(before, Snap(game), "uninstall after upgrade: as before");

    // a hand-copied old version with no saved originals: refused until the originals are pointed at, then repaired
    W(Path.Combine(game, "mordheim_Data/Managed/Assembly-CSharp.dll"), "OLD SnikchPatched");
    W(Path.Combine(game, "mordheim_Data/StreamingAssets/database_MMM/mordheim_MMM"), "MMM DB + snikch_shadow_veil rows");
    W(Path.Combine(game, "mordheim_Data/StreamingAssets/asset_bundle/ska_sorcerer.assetbundle"), "OUR OLD BUNDLE");
    W(Path.Combine(game, "mordheim_Data/Managed/DramatisPersonae.dll"), "old helper");
    W(Path.Combine(game, "mordheim_Data/StreamingAssets/snikch/a.png"), "png");
    Check(InstallerCore.NeedsRepair(game).Count == 2, "sees MMM's DLL and database need their originals");
    var handState = Snap(game);
    try { InstallerCore.Install(game, data, new InstallOptions(), s => { }, (i, n) => { }); Check(false, "refuses without the originals"); }
    catch (Exception e) { Check(e.Message.Contains("point it at the originals"), "refuses without the originals, and says what to do"); }
    Same(handState, Snap(game), "refused: nothing changed");
    Check(!Directory.Exists(Path.Combine(game, InstallerCore.OurDir)), "refused: nothing installed");
    string wrong = Path.Combine(root, "wrong.zip");
    using (var z = ZipFile.Open(wrong, ZipArchiveMode.Create)) using (var w = new StreamWriter(z.CreateEntry("mordheim_Data/Managed/Assembly-CSharp.dll").Open())) w.Write("vanilla game dll");
    try { InstallerCore.Install(game, data, new InstallOptions(), s => { }, (i, n) => { }, wrong); Check(false, "refuses a zip without MMM's untouched files"); }
    catch (Exception e) { Check(e.Message.Contains("does not hold an untouched"), "refuses a zip without MMM's untouched files"); }
    Same(handState, Snap(game), "wrong zip: nothing changed");
    string kit = Path.Combine(root, "restore_kit.zip");
    using (var z = ZipFile.Open(kit, ZipArchiveMode.Create))
      foreach (var kv in new[] { new[] { "mordheim_Data/Managed/Assembly-CSharp.dll", "MMM DLL database_MMM" }, new[] { "mordheim_Data/StreamingAssets/database_MMM/mordheim_MMM", "MMM DB" }, new[] { "mordheim_Data/StreamingAssets/asset_bundle/ska_sorcerer.assetbundle", "GAME BUNDLE" } })
        using (var w = new StreamWriter(z.CreateEntry(kv[0]).Open())) w.Write(kv[1]);
    InstallerCore.Install(game, data, new InstallOptions(), Console.WriteLine, (i, n) => { }, kit);
    Same(before, Snap(game), "repaired from the kit: MMM's and the game's files exactly as a clean MMM game");
    Check(InstallerCore.NeedsRepair(game).Count == 0, "nothing left to repair");
    InstallerCore.Uninstall(game, s => { });
    Same(before, Snap(game), "uninstall after repair: a clean MMM game");

    // the real restore kit (MMM's and the game's untouched files) is recognised as such
    string realKit = "/home/user/DP_restore_kit_for_your_install.zip";
    if (File.Exists(realKit)) {
      string keep = InstallerCore.VanillaBundleMd5; InstallerCore.VanillaBundleMd5 = "23f2993d8c11565d15bde0ae89691fa9";
      var rk = InstallerCore.LoadRepairs(realKit);
      Check(rk.Count == 3, "real restore kit: MMM's DLL, MMM's database and the game's bundle all recognised as untouched (" + rk.Count + ")");
      InstallerCore.VanillaBundleMd5 = keep; }

    // another mod loader
    W(Path.Combine(game, "doorstop_config.ini"), "[General]\nenabled=true\ntarget_assembly=BepInEx\\core\\BepInEx.Preloader.dll");
    try { InstallerCore.Install(game, data, new InstallOptions(), s => { }, (i, n) => { }); Check(false, "refuses beside BepInEx"); }
    catch (Exception e) { Check(e.Message.Contains("Another mod loader"), "refuses beside BepInEx/Doorstop"); }
    Check(R(Path.Combine(game, "doorstop_config.ini")).Contains("BepInEx"), "their doorstop config untouched");
    File.Delete(Path.Combine(game, "doorstop_config.ini"));
    W(Path.Combine(game, "winhttp.dll"), "someone else's proxy");
    try { InstallerCore.Install(game, data, new InstallOptions(), s => { }, (i, n) => { }); Check(false, "refuses a foreign winhttp.dll"); }
    catch (Exception e) { Check(e.Message.Contains("not ours"), "refuses a foreign winhttp.dll"); }
    Check(R(Path.Combine(game, "winhttp.dll")) == "someone else's proxy", "their winhttp.dll untouched");
    File.Delete(Path.Combine(game, "winhttp.dll"));

    // a 32-bit game gets the 32-bit proxy
    MmmGame(game, false);
    InstallerCore.Install(game, data, new InstallOptions(), s => { }, (i, n) => { });
    Check(File.ReadAllBytes(Path.Combine(game, "winhttp.dll")).SequenceEqual(File.ReadAllBytes(Path.Combine(DS, "x86/winhttp.dll"))), "32-bit Doorstop proxy for a 32-bit game");
    InstallerCore.Uninstall(game, s => { });

    // v230: developer edition installs: dev marker, test mode and feature switches; a public install leaves none behind
    {
      var dv = new InstallOptions { Dev = true, TestEnemies = true, TestBattle = true };
      W(Path.Combine(data, "test_list.txt"), "t.one | Test | a test | act:1\n");
      W(Path.Combine(data, "test_warband.sg"), "TEST WARBAND");   // v257   // v253: the developer download's test list
      dv.Switches.Add("Skaven/kratch/disable_slave.txt"); dv.Switches.Add("personae/disable_veil_sight.txt");
      var snapDev = Snap(game);
      InstallerCore.Install(game, data, dv, s => { }, (i, n) => { });
      string od2 = Path.Combine(game, InstallerCore.OurDir);
      Check(File.Exists(Path.Combine(od2, "personae/dev.txt")) && File.Exists(Path.Combine(od2, "Skaven/kratch/disable_slave.txt")) && File.Exists(Path.Combine(od2, "personae/disable_veil_sight.txt")), "dev install writes its marker and switches");
      var back = InstallerCore.CurrentOptions(game);
      Check(back.TestBattle && File.Exists(Path.Combine(od2, "personae/test_battle.txt")) && File.ReadAllText(Path.Combine(od2, "personae/test_list.txt")).Contains("t.one") && File.Exists(Path.Combine(od2, "personae/test_warband.sg")), "v253: test battle and the test list installed for a developer");
      Check(back.Dev && back.TestEnemies && back.Switches.Count == 2 && back.Switches.Contains("Skaven/kratch/disable_slave.txt"), "dev options read back");
      InstallerCore.Install(game, data, new InstallOptions(), s => { }, (i, n) => { });
      Check(!File.Exists(Path.Combine(od2, "personae/dev.txt")) && !File.Exists(Path.Combine(od2, "Skaven/kratch/disable_slave.txt")) && !File.Exists(Path.Combine(od2, "personae/test_enemy_personae.txt"))
            && !File.Exists(Path.Combine(od2, "personae/test_battle.txt")) && !File.Exists(Path.Combine(od2, "personae/test_list.txt")) && !File.Exists(Path.Combine(od2, "personae/test_warband.sg")), "a public reinstall leaves no dev file behind");
      File.Delete(Path.Combine(data, "test_list.txt")); File.Delete(Path.Combine(data, "test_warband.sg"));
      Same(snapDev, Snap(game), "dev installs touch nothing outside our files");
      InstallerCore.Uninstall(game, s => { });
      Check(!Directory.Exists(od2) || Directory.GetFiles(od2, "*", SearchOption.AllDirectories).Length == 0, "uninstall removes the dev files too");
      string snaps = Path.Combine(root, "snaps"), rem = Path.Combine(root, "steam/userdata/1/276810/remote");
      W(Path.Combine(rem, InstallerCore.SaveName), "MY SAVE");
      string sp = InstallerCore.SnapshotSave(rem, snaps, s => { });
      Check(R(sp) == "MY SAVE" && R(Path.Combine(rem, InstallerCore.SaveName)) == "MY SAVE", "snapshot copies slot 1 and leaves it");
      // v254: the test warband goes into the last slot only, and what was there is kept
    }

    // v235: volumes. Vol. 1 lives in DramatisPersonae/Skaven; another volume's folder and a newer shared engine are left alone
    {
      var snapV = Snap(game);
      string odg = Path.Combine(game, InstallerCore.OurDir);
      InstallerCore.Install(game, data, new InstallOptions(), s => { }, (i, n) => { });
      Check(R(Path.Combine(odg, "Skaven/snikch/a.png")) == "png" && File.Exists(Path.Combine(odg, "Skaven/volume.txt")) && R(Path.Combine(odg, "install/engine_version.txt")) == InstallerCore.Version, "volume folder, its marker and the engine version written");
      W(Path.Combine(odg, "snikch/a.png"), "old layout");   // v209-v234 put the characters at the top of our folder
      InstallerCore.Install(game, data, new InstallOptions(), s => { }, (i, n) => { });
      Check(!Directory.Exists(Path.Combine(odg, "snikch")), "a reinstall clears the old top-level character folders");
      W(Path.Combine(odg, "Dwarfs/volume.txt"), "Vol. 2"); W(Path.Combine(odg, "Dwarfs/gotrek.png"), "dwarf");
      InstallerCore.Install(game, data, new InstallOptions(), s => { }, (i, n) => { });
      Check(R(Path.Combine(odg, "Dwarfs/gotrek.png")) == "dwarf", "a reinstall leaves another volume's folder alone");
      Check(InstallerCore.OtherVolumes(game).SequenceEqual(new[] { "Dwarfs" }), "sees the other volume");
      W(Path.Combine(odg, "install/engine_version.txt"), "99999"); W(Path.Combine(odg, "managed/DramatisPersonae.dll"), "newer helper");
      W(Path.Combine(odg, "Skaven/snikch/a.png"), "edited");
      InstallerCore.Install(game, data, new InstallOptions { Player = PersonaMode.Lite }, s => { }, (i, n) => { });
      Check(R(Path.Combine(odg, "managed/DramatisPersonae.dll")) == "newer helper" && R(Path.Combine(odg, "install/engine_version.txt")) == "99999", "a newer shared engine is never replaced by an older one");
      Check(R(Path.Combine(odg, "Skaven/snikch/a.png")) == "png" && InstallerCore.CurrentOptions(game).Player == PersonaMode.Lite, "...while this volume and the options are still installed afresh");
      InstallerCore.Uninstall(game, s => { });
      Check(!Directory.Exists(Path.Combine(odg, "Skaven")) && R(Path.Combine(odg, "Dwarfs/gotrek.png")) == "dwarf" && File.Exists(Path.Combine(odg, "managed/DramatisPersonae.dll"))
            && File.Exists(Path.Combine(game, "winhttp.dll")) && File.Exists(Path.Combine(game, "doorstop_config.ini")), "uninstall with another volume: only this volume's folder goes, engine and loader stay");
      Same(snapV, Snap(game), "volumes: nothing outside our files touched");
      Directory.Delete(Path.Combine(odg, "Dwarfs"), true);
      InstallerCore.Install(game, data, new InstallOptions(), s => { }, (i, n) => { });
      InstallerCore.Uninstall(game, s => { });
      Check(!Directory.Exists(odg) && !File.Exists(Path.Combine(game, "winhttp.dll")) && !File.Exists(Path.Combine(game, "doorstop_config.ini")), "last volume out: nothing of ours left");
      Same(snapV, Snap(game), "last volume out: as before");
    }

    // errors
    try { InstallerCore.Install(Path.Combine(root, "nope"), data, o, s => { }, (i, n) => { }); Check(false, "rejects a non-game folder"); } catch { Check(true, "rejects a non-game folder"); }
    File.Delete(Path.Combine(game, "mordheim_Data/StreamingAssets/database_MMM/mordheim_MMM"));
    try { InstallerCore.Install(game, data, o, s => { }, (i, n) => { }); Check(false, "rejects a game without MMM"); } catch (Exception e) { Check(e.Message.Contains("MMM"), "rejects a game without MMM"); }
    // v350: installing MMM from its released zip (the real MMM 1.0.7 files, wrapped in a top folder as a download may be)
    string mmmSrc = "/tmp/claude-0/s/946484113578/scratchpad/mmm107";
    if (Directory.Exists(mmmSrc))
    {
        string zp = Path.Combine(root, "mmm107.zip"), wrap = Path.Combine(root, "wrap"); Directory.CreateDirectory(wrap);
        using (var z = System.IO.Compression.ZipFile.Open(zp, System.IO.Compression.ZipArchiveMode.Create))
            foreach (string f in Directory.GetFiles(mmmSrc, "*", SearchOption.AllDirectories))
                System.IO.Compression.ZipFileExtensions.CreateEntryFromFile(z, f, "MMM_1.0.7/" + f.Substring(mmmSrc.Length + 1).Replace('\\', '/'));
        Check(InstallerCore.MmmVersionIn(zp) == "1.0.7", "v350: recognises MMM 1.0.7 in its zip (wrapped in a top folder)");
        string bad = Path.Combine(root, "bad.zip");
        using (var z = System.IO.Compression.ZipFile.Open(bad, System.IO.Compression.ZipArchiveMode.Create)) { var e = z.CreateEntry("x/mordheim_Data/Managed/Assembly-CSharp.dll"); using (var w = new StreamWriter(e.Open())) w.Write("not MMM database_MMM"); z.CreateEntry("x/mordheim_Data/StreamingAssets/database_MMM/mordheim_MMM"); }
        Check(InstallerCore.MmmVersionIn(bad) == null, "v350: refuses a zip that is not MMM as released");
        try { InstallerCore.InstallMmm(game, bad, s => { }, (i, n) => { }); Check(false, "v350: install refuses an unknown MMM"); } catch (Exception e) { Check(e.Message.Contains("does not know"), "v350: install refuses an unknown MMM"); }
        string vanillaDll = R(Path.Combine(game, "mordheim_Data/Managed/Assembly-CSharp.dll"));
        InstallerCore.InstallMmm(game, zp, s => { }, (i, n) => { });
        Check(InstallerCore.HasMMM(game), "v350: MMM installed from the zip");
        Check(File.ReadAllBytes(Path.Combine(game, "mordheim_Data/Managed/Assembly-CSharp.dll")).SequenceEqual(File.ReadAllBytes(Path.Combine(mmmSrc, "mordheim_Data/Managed/Assembly-CSharp.dll"))), "v350: MMM's DLL in place, byte for byte");
        Check(R(Path.Combine(game, InstallerCore.MmmBackupDir, "mordheim_Data/Managed/Assembly-CSharp.dll")) == vanillaDll, "v350: the replaced game DLL saved to the backup folder");
        try { InstallerCore.InstallMmm(game, zp, s => { }, (i, n) => { }); Check(false, "v350: refuses when MMM is already there"); } catch (Exception e) { Check(e.Message.Contains("already"), "v350: refuses when MMM is already there"); }
        InstallerCore.Install(game, data, o, s => { }, (i, n) => { }); InstallerCore.Uninstall(game, s => { });
        Check(Directory.Exists(Path.Combine(game, InstallerCore.MmmBackupDir)) && InstallerCore.HasMMM(game), "v350: our uninstall leaves MMM and its backup alone");
        Check(InstallerCore.MmmVersionIn(mmmSrc) == "1.0.7", "v350: recognises an unpacked MMM folder");
    }
    Console.WriteLine(fails == 0 ? "ALL PASSED" : fails + " FAILED"); return fails;
  }
}
