// v265: developer edition only. One file with everything needed to read a play session: version and modes, the test
// list results, the boot log, and the game log boiled down (every [Personae] line, every error once with how often it
// happened, and the last lines before the game closed). Written when the game closes, and on demand from the F9 panel.
// The game overwrites its own log at each start, so the report keeps the session that just ended.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

public static partial class DramatisPersonae
{
    static string ReadShared(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (StreamReader r = new StreamReader(fs)) return r.ReadToEnd();
        }
        catch (Exception e) { return "(could not read: " + e.Message + ")"; }
    }

    public static void WriteSessionReport(string why)
    {
        try
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== DRAMATIS PERSONAE SESSION REPORT ===");
            sb.AppendLine("written: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " (" + why + ")");
            sb.AppendLine("version: v" + MOD_LABEL + " (build " + MOD_VERSION + ")" + (HasFile(PersonaDir + "dev.txt") ? " DEV" : "") + "   modes: " + ModeLine());
            sb.AppendLine("screen: " + Screen.width + "x" + Screen.height + "   played for: " + (int)(Time.realtimeSinceStartup / 60f) + " min");
            sb.AppendLine("test battle: " + (TestBattle ? "on" : "off") + "   test tier: " + (TestTier ?? "auto"));
            string[] own = { "test_results.txt", "boot_log.txt" };
            foreach (string f in own)
            {
                sb.AppendLine(); sb.AppendLine("=== " + f + " ===");
                string txt = ReadShared(DPRoot + f);
                if (txt != null && f == "boot_log.txt")
                {   // v329: only its real lines, the last 60
                    var keep = new List<string>();
                    foreach (string l in txt.Replace("\r", "").Split('\n')) { string t = l.Length > 21 ? l.Substring(21) : ""; if (t.Trim().Length > 0) keep.Add(l); }
                    int blank = txt.Split('\n').Length - 1 - keep.Count;
                    if (keep.Count > 60) keep.RemoveRange(0, keep.Count - 60);
                    txt = string.Join("\r\n", keep.ToArray()) + (blank > 0 ? "\r\n(" + blank + " empty line(s) left out)" : "");
                }
                sb.AppendLine(txt ?? "(none)");
            }

            string log = ReadShared(Application.dataPath + "/output_log.txt");
            sb.AppendLine(); sb.AppendLine("=== game log, boiled down ===");
            if (log == null) sb.AppendLine("(no output_log.txt found)");
            else
            {
                string[] lines = log.Replace("\r", "").Split('\n');
                // errors: each distinct one once, with a count and the line where it first showed
                Dictionary<string, int> errCount = new Dictionary<string, int>(); Dictionary<string, string> errText = new Dictionary<string, string>();
                List<string> errOrder = new List<string>();
                StringBuilder ours = new StringBuilder(); string last = null; int rep = 0, oursLines = 0;
                for (int i = 0; i < lines.Length; i++)
                {
                    string l = lines[i];
                    if (l.StartsWith("[Personae]"))
                    {
                        if (l == last) { rep++; continue; }
                        if (rep > 0) ours.AppendLine("      (the line above x" + (rep + 1) + ")");
                        rep = 0; last = l;
                        if (oursLines++ < 6000) ours.AppendLine(l.Length > 400 ? l.Substring(0, 400) + " ..." : l);
                    }
                    else if (!l.StartsWith(" ") && (l.Contains("Exception") || l.Contains("Error") || l.Contains("error:") || l.Contains("corrupted") || l.Contains("is missing") || l.Contains("Failed") || l.Contains("failed")))
                    {
                        StringBuilder st = new StringBuilder(l);
                        for (int k = 1; k <= 6 && i + k < lines.Length && (lines[i + k].StartsWith("  at") || lines[i + k].StartsWith("[")) && !lines[i + k].StartsWith("[Personae]"); k++) st.Append("\n" + lines[i + k]);
                        string key = st.ToString();
                        if (!errCount.ContainsKey(key)) { errCount[key] = 0; errText[key] = "first at log line " + (i + 1); errOrder.Add(key); }
                        errCount[key]++;
                    }
                }
                if (rep > 0) ours.AppendLine("      (the line above x" + (rep + 1) + ")");
                sb.AppendLine("--- errors (" + errOrder.Count + " different) ---");
                foreach (string k in errOrder) { sb.AppendLine("x" + errCount[k] + "  (" + errText[k] + ")"); sb.AppendLine(k); sb.AppendLine(); }
                sb.AppendLine("--- [Personae] lines (repeats folded) ---");
                sb.Append(ours.ToString());
                sb.AppendLine(); sb.AppendLine("--- the log's last lines ---");
                // the game's own noise (file/line markers, blanks) left out; repeats folded
                List<string> tail = new List<string>();
                for (int i = lines.Length - 1; i >= 0 && tail.Count < 60; i--)
                {
                    string l = lines[i].TrimEnd();
                    if (l.Trim().Length == 0 || l.StartsWith("(Filename:")) continue;
                    tail.Insert(0, l);
                }
                string prev = null; int same = 0;
                foreach (string l in tail)
                {
                    if (l == prev) { same++; continue; }
                    if (same > 0) sb.AppendLine("      (x" + (same + 1) + ")");
                    same = 0; prev = l; sb.AppendLine(l);
                }
                if (same > 0) sb.AppendLine("      (x" + (same + 1) + ")");
            }
            string outp = DPRoot + "session_report.txt";
            // the previous report is kept once, in case the game is started again before it was sent
            try { if (File.Exists(outp)) File.Copy(outp, DPRoot + "session_report_previous.txt", true); } catch { }
            File.WriteAllText(outp, sb.ToString());
            Log("session report written (" + why + "): " + sb.Length / 1024 + " KB");
            TestSeen("key:session_report");
        }
        catch (Exception e) { Debug.LogError("[Personae] session report: " + e); }
    }
}
