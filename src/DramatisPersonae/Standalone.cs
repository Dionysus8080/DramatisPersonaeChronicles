using System;
using System.Collections.Generic;
using System.IO;
using Mono.Data.Sqlite;
using UnityEngine;

// v209: the mod lives beside MMM, never inside it. Nothing of MMM's (or the base game's) is written to: everything
// we bring sits in StreamingAssets/DramatisPersonae/, and the game is pointed at it from the patched code:
//  - database: our rows (db/personae.sql, pure INSERTs) are laid over a copy of MMM's own database
//    (db/mordheim_DP), rebuilt whenever MMM's database or our script changes; MMM's file is only read;
//  - texts: localization/*.txt are read after MMM's own folder;
//  - asset bundles: a bundle of ours with the same name is loaded instead of the game's (the game's file stays);
//  - skill icons: "name___icon" skills find icon.png in our textures/ folder.
// The patched Assembly-CSharp.dll itself is made at boot from the game's own file (DramatisPersonae/managed/DPBoot)
// and handed to the game by Unity Doorstop; MMM's DLL on disk is never changed.
public static partial class DramatisPersonae
{
    public static string DPRoot { get { return Application.streamingAssetsPath + "/DramatisPersonae/"; } }
    // v235: each volume brings its own characters' files in its own folder, beside the shared engine above
    // (managed, db, localization, textures, asset_bundle, personae), so volumes install and uninstall apart
    public static string SkavenRoot { get { return DPRoot + "Skaven/"; } }

    // ---- hook: DBConnector.Connect(path) start: path = DbRedirect(path)
    public static string DbRedirect(string path)
    {
        try
        {
            if (path == null || path.IndexOf("database_MMM", StringComparison.OrdinalIgnoreCase) < 0) return path;
            string dir = DPRoot + "db/", sql = dir + "personae.sql";
            if (!File.Exists(sql)) { Log("database: no personae.sql, MMM's own database is used"); return path; }
            string src = Application.streamingAssetsPath + path.Replace('\\', '/');
            if (!File.Exists(src)) { Log("database: MMM's database not found at " + src); return path; }
            string dst = dir + "mordheim_DP", stampFile = dir + "built.stamp";
            FileInfo s = new FileInfo(src), q = new FileInfo(sql);
            string stamp = s.Length + "|" + s.LastWriteTimeUtc.Ticks + "|" + q.Length + "|" + q.LastWriteTimeUtc.Ticks;
            if (!File.Exists(dst) || !File.Exists(stampFile) || File.ReadAllText(stampFile).Trim() != stamp)
            {
                float t0 = Time.realtimeSinceStartup;
                string tmp = dst + ".tmp";
                File.Copy(src, tmp, true);
                int n = 0, bad = 0;
                using (SqliteConnection c = new SqliteConnection("URI=file:" + tmp))
                {
                    c.Open();
                    using (SqliteTransaction tr = c.BeginTransaction())
                    {
                        using (SqliteCommand cmd = c.CreateCommand())
                        {
                            cmd.Transaction = tr;
                            foreach (string line in File.ReadAllLines(sql))
                            {
                                if (line.Length == 0 || line.StartsWith("--")) continue;
                                cmd.CommandText = line;
                                try { cmd.ExecuteNonQuery(); n++; }
                                catch (Exception e) { if (bad++ < 5) Log("database: row skipped (" + e.Message + "): " + (line.Length > 120 ? line.Substring(0, 120) : line)); }
                            }
                        }
                        tr.Commit();
                    }
                    c.Close();
                }
                SqliteConnection.ClearAllPools();
                if (File.Exists(dst)) File.Delete(dst);
                File.Move(tmp, dst);
                File.WriteAllText(stampFile, stamp);
                Log("database: built from MMM's own (" + n + " rows of ours laid over it, " + bad + " skipped) in " + (Time.realtimeSinceStartup - t0).ToString("0.0") + " s");
            }
            else Log("database: ours is current");
            return "\\DramatisPersonae\\db\\mordheim_DP";
        }
        catch (Exception e) { Log("database: could not be built (" + e.Message + "); MMM's own database is used"); return path; }
    }

    // ---- hook: end of LocalizationManager.ParseFile: ParseDirectory(LocDir())
    public static string LocDir() { return (DPRoot + "localization").Replace('/', '\\'); }

    // ---- hook: before AssetBundle.LoadFromFile* in AssetBundleLoader: path = BundlePath(path)
    public static string BundlePath(string p)
    {
        try
        {
            if (p == null) return p;
            string own = DPRoot + "asset_bundle/" + Path.GetFileName(p.Replace('\\', '/'));
            if (File.Exists(own)) return own;
        }
        catch { }
        return p;
    }

    // ---- hook: SkillHelper.GetIcon(SkillData) start: a skill named "x___icon" takes textures/icon.png of ours
    static readonly Dictionary<string, Sprite> ownSkillIcons = new Dictionary<string, Sprite>();
    public static Sprite OwnSkillIcon(SkillData sd)
    {
        try
        {
            string n = sd == null ? null : sd.Name;
            if (n == null || !n.Contains("___") || n.Contains("____")) return null;
            string file = n.Substring(n.IndexOf("___") + 3) + ".png";
            Sprite sp;
            if (ownSkillIcons.TryGetValue(file, out sp)) return sp;
            string path = DPRoot + "textures/" + file;
            if (File.Exists(path))
            {
                Texture2D t = new Texture2D(64, 64, TextureFormat.ARGB32, false);
                t.LoadImage(File.ReadAllBytes(path)); t.name = file; t.wrapMode = TextureWrapMode.Clamp;
                sp = Sprite.Create(t, new Rect(0f, 0f, 64f, 64f), Vector2.zero);
            }
            ownSkillIcons[file] = sp;
            return sp;
        }
        catch { return null; }
    }
}
