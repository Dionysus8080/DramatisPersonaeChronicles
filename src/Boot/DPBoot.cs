// v209: the boot step. Unity Doorstop runs Doorstop.Entrypoint.Start() before the game loads any of its own code.
// It makes our patched copy of the game's Assembly-CSharp.dll (MMM's, or the base game's) in this folder, and Doorstop
// (dll_search_path_override = this folder) hands the game that copy instead of the file in Managed\. The original
// is only read; it is never written to. The copy is remade whenever the original or our DramatisPersonae.dll changes
// (an MMM or Steam update is picked up on the next start). If anything fails the copy is removed, so the game simply
// starts without the mod. Log: DramatisPersonae\boot_log.txt.
using System;
using System.IO;
using System.Reflection;

namespace Doorstop
{
    public static class Entrypoint
    {
        static string logPath;
        static void Log(string s) { if (string.IsNullOrEmpty(s) || s.Trim().Length == 0) return; try { if (File.Exists(logPath) && new FileInfo(logPath).Length > 200000) return; File.AppendAllText(logPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + s + Environment.NewLine); } catch { } }

        public static void Start()
        {
            string here = Path.GetDirectoryName(Path.GetFullPath(typeof(Entrypoint).Assembly.Location));   // ...\StreamingAssets\DramatisPersonae\managed
            string root = Path.GetDirectoryName(here);
            logPath = Path.Combine(root, "boot_log.txt");
            try { if (File.Exists(logPath) && new FileInfo(logPath).Length > 200000) File.Delete(logPath); } catch { }
            AppDomain.CurrentDomain.AssemblyResolve += delegate (object s, ResolveEventArgs a)
            {
                string f = Path.Combine(here, new AssemblyName(a.Name).Name + ".dll");
                return File.Exists(f) ? Assembly.LoadFile(f) : null;
            };
            string outDll = Path.Combine(here, "Assembly-CSharp.dll");
            try
            {
                string data = Path.GetDirectoryName(Path.GetDirectoryName(root));            // ...\mordheim_Data
                string managed = Path.Combine(data, "Managed");
                string src = Path.Combine(managed, "Assembly-CSharp.dll"), helper = Path.Combine(here, "DramatisPersonae.dll");
                if (File.Exists(Path.Combine(Path.Combine(root, "personae"), "disable_mod.txt"))) { Remove(outDll); Log("disable_mod.txt: the game starts without the mod"); return; }
                if (!File.Exists(src) || !File.Exists(helper)) { Remove(outDll); Log("missing " + (File.Exists(src) ? helper : src) + "; the game starts without the mod"); return; }
                string stamp = Stamp(src) + "|" + Stamp(helper) + "|" + Stamp(typeof(Entrypoint).Assembly.Location);
                string stampFile = Path.Combine(here, "patched.stamp");
                if (File.Exists(outDll) && File.Exists(stampFile) && File.ReadAllText(stampFile).Trim() == stamp) { Log("patched copy is current"); return; }
                Log("making the patched copy from " + src + (Directory.Exists(Path.Combine(Path.Combine(data, "StreamingAssets"), "database_MMM")) ? " (MMM found)" : " (no MMM)"));
                DateTime t0 = DateTime.Now;
                string tmp = outDll + ".tmp";
                Remove(tmp);
                PersonaePatcher.Out = delegate (string m) { };
                int r = PersonaePatcher.Run(src, helper, tmp, new[] { managed, here });
                if (r != 0)
                {
                    Remove(tmp); Remove(outDll);
                    Log("the game's Assembly-CSharp.dll already carries an older copy of this mod (copied in by hand or by an old installer). Restore MMM's own files (reinstall MMM, or verify the game files and reinstall MMM), then start the game again.");
                    return;
                }
                Remove(outDll); File.Move(tmp, outDll);
                File.WriteAllText(stampFile, stamp);
                Log("patched copy made in " + (DateTime.Now - t0).TotalSeconds.ToString("0.0") + " s");
            }
            catch (Exception e)
            {
                Remove(outDll);
                Log("could not patch, the game starts without the mod: " + e);
            }
        }
        static string Stamp(string f) { FileInfo i = new FileInfo(f); return i.Length + ":" + i.LastWriteTimeUtc.Ticks; }
        static void Remove(string f) { try { if (File.Exists(f)) File.Delete(f); } catch { } }
    }
}
