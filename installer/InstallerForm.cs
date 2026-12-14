// Dramatis Personae Chronicles - the installer window (Windows Forms, .NET Framework 4.8: runs on any Windows 10/11)
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new InstallerForm(args.Length > 0 ? args[0] : null));
    }
}

class InstallerForm : Form
{
    static readonly Color Ink = Color.FromArgb(232, 220, 190), Gold = Color.FromArgb(255, 204, 95), Paper = Color.FromArgb(28, 24, 20),
                          Panel2 = Color.FromArgb(40, 34, 28), Blood = Color.FromArgb(220, 70, 50), Warp = Color.FromArgb(120, 230, 90);
    readonly TextBox gameBox = new TextBox(), logBox = new TextBox();
    readonly Label stateLabel = new Label(), warnLabel = new Label(), aiNote = new Label();
    readonly Label devNoteLabel = new Label();   // v233: the developer-only note, in its own colour
    readonly RadioButton pPower = new RadioButton(), pLite = new RadioButton(), pOff = new RadioButton(), aOff = new RadioButton(), aLite = new RadioButton(), aPower = new RadioButton();
    readonly CheckBox testBox = new CheckBox(), battleBox = new CheckBox(), matchedBox = new CheckBox();
    const int MatchedCap = 16;   // v294: helper Opposition.cs OPP_MAX_UNITS
    readonly Button installBtn = new Button(), uninstallBtn = new Button(), browseBtn = new Button(), closeBtn = new Button();
    readonly ProgressBar bar = new ProgressBar();
    readonly Button saveBtn = new Button();
    // v230: the developer edition (data\dev_edition.txt next to the installer): its own panel, and a public view that
    // shows and installs exactly what the public download does
    readonly bool devEdition;
    bool publicView;
    readonly GroupBox devGroup = new GroupBox();
    readonly CheckedListBox switchList = new CheckedListBox();
    readonly LinkLabel viewLink = new LinkLabel();
    readonly Button snapBtn = new Button(), snapBackBtn = new Button(), logsBtn = new Button(), allOffBtn = new Button();
    int publicHeight, devHeight;
    string Payload { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data"); } }

    public InstallerForm(string gameArg)
    {
        devEdition = InstallerCore.IsDevEdition(Payload);
        Text = InstallerCore.Title + " - " + InstallerCore.Volume + " (v" + InstallerCore.Version + ")";
        ClientSize = new Size(700, 870);
        FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;
        BackColor = Paper; ForeColor = Ink; Font = new Font("Segoe UI", 9.5f);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        int y = 14;
        Add(new Label { Text = InstallerCore.Title, Font = new Font("Georgia", 20f, FontStyle.Bold), ForeColor = Gold, AutoSize = true, Location = new Point(18, y) });
        y += 38;
        Add(new Label { Text = InstallerCore.Volume + "  -  five legends of the Under-Empire for Mordheim: City of the Damned", Font = new Font("Georgia", 10.5f, FontStyle.Italic), AutoSize = true, Location = new Point(20, y) });
        y += 26;
        var who = new Label { Text = "Deathmaster Snikch, Grey Seer Thanquol, Boneripper, Lord Skrolk and Kratch Gloomsight.\r\nBuilt around MMM 1.0.5, never into it: no file of MMM's or of the game is changed.", ForeColor = Color.Silver };
        who.SetBounds(20, y, 660, 40); Add(who);
        y += 48;

        Add(new Label { Text = "Game folder", ForeColor = Gold, AutoSize = true, Location = new Point(18, y) });
        y += 22;
        gameBox.SetBounds(20, y, 560, 26); gameBox.BackColor = Panel2; gameBox.ForeColor = Ink; gameBox.BorderStyle = BorderStyle.FixedSingle;
        gameBox.TextChanged += (s, e) => RefreshState();
        Add(gameBox);
        Btn(browseBtn, "Browse...", 588, y - 1, 92, (s, e) => Browse());
        y += 30;
        stateLabel.SetBounds(20, y, 660, 40); stateLabel.ForeColor = Color.Silver; Add(stateLabel);
        devNoteLabel.SetBounds(20, y + 40, 660, 20); devNoteLabel.ForeColor = Warp; devNoteLabel.Visible = false; Add(devNoteLabel);
        y += 64;

        // your Personae
        var gp = Group("Your Personae (the ones you hire)", 18, y, 664, 136);
        Radio(gp, pPower, "Power Fantasy  -  living legends: full tiers, raised limits, they never die.", 26);
        Radio(gp, pLite, "Lite  -  half power (second tier at level 7, no further), common hero limits, mortal.", 58);
        Radio(gp, pOff, "Off  -  no Personae on your hire list. A plain, honest, vanilla warband.", 90);
        y += 146;
        // AI Personae
        var ga = Group("AI Personae (about 1 in 7 Skaven warbands of rank 5 and up; where one comes, more may follow)", 18, y, 664, 138);
        Radio(ga, aOff, "Off  -  your rivals stay ordinary mortals.", 26);
        Radio(ga, aLite, "Lite  -  enemy Personae at half power, and just as mortal as yours.", 58);
        Radio(ga, aPower, "Power Fantasy  -  enemy Personae at full, terrible strength.", 90);
        y += 148;
        // v294: matched opposition
        var go = Group("Opposition", 18, y, 664, 62);
        matchedBox.Text = "Matched  -  when your warband outgrows what the City can send, your foes hire more blades (up to " + MatchedCap + ").";
        matchedBox.SetBounds(14, 26, 640, 24); matchedBox.ForeColor = Ink; go.Controls.Add(matchedBox);
        y += 72;

        warnLabel.SetBounds(20, y, 660, 216); warnLabel.ForeColor = Blood; warnLabel.Font = new Font("Georgia", 9.5f, FontStyle.Italic);
        Add(warnLabel);
        aiNote.SetBounds(20, y, 660, 40); aiNote.ForeColor = Warp; aiNote.Font = new Font("Georgia", 10f, FontStyle.Italic);
        Add(aiNote);
        y += 220;


        bar.SetBounds(20, y, 660, 14); Add(bar);
        y += 22;
        logBox.SetBounds(20, y, 660, 70); logBox.Multiline = true; logBox.ReadOnly = true; logBox.ScrollBars = ScrollBars.Vertical;
        logBox.BackColor = Panel2; logBox.ForeColor = Ink; logBox.BorderStyle = BorderStyle.FixedSingle; Add(logBox);
        y += 80;
        Btn(installBtn, "Install", 20, y, 200, (s, e) => DoInstall());
        installBtn.BackColor = Color.FromArgb(90, 70, 20); installBtn.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        Btn(uninstallBtn, "Uninstall", 230, y, 140, (s, e) => DoUninstall());
        Btn(closeBtn, "Close", 580, y, 100, (s, e) => Close());
        y += 32 + 16;
        publicHeight = y;
        // v230: the developer panel, below everything the public sees
        if (devEdition)
        {
            devGroup.Text = "Developer edition"; devGroup.ForeColor = Warp; devGroup.SetBounds(18, y, 664, 356); Add(devGroup);
            testBox.Text = "Test: every AI warband is led by enemy Personae (Persona against Persona)";
            testBox.SetBounds(14, 24, 640, 24); testBox.ForeColor = Ink; devGroup.Controls.Add(testBox);
            battleBox.Text = "Test battle: free actions, spells land, durable foes brought to you (F9 test list, F10 bring foes)";
            battleBox.SetBounds(14, 50, 640, 24); battleBox.ForeColor = Ink; devGroup.Controls.Add(battleBox);
            var sl = new Label { Text = "Feature switches (ticked = applied at the next Install / Reinstall):", ForeColor = Gold, AutoSize = true, Location = new Point(14, 80) };
            devGroup.Controls.Add(sl);
            switchList.SetBounds(14, 100, 636, 168); switchList.CheckOnClick = true; switchList.BackColor = Panel2; switchList.ForeColor = Ink; switchList.BorderStyle = BorderStyle.FixedSingle;
            foreach (string[] sw in InstallerCore.Switches) switchList.Items.Add(sw[1] + "   (" + sw[0] + ")");
            devGroup.Controls.Add(switchList);
            int by = 278;
            DevBtn(snapBtn, "Snapshot slot 1", 14, by, 150, (s, e) => DoSnapshot());
            DevBtn(snapBackBtn, "Restore a snapshot...", 170, by, 170, (s, e) => DoRestoreSnapshot());
            DevBtn(logsBtn, "Open logs", 508, by, 142, (s, e) => OpenLogs());
            DevBtn(allOffBtn, "Untick all switches", 14, by + 38, 156, (s, e) => { for (int i = 0; i < switchList.Items.Count; i++) switchList.SetItemChecked(i, false); });
            var pv = new Button(); DevBtn(pv, "Switch to public view", 176, by + 38, 200, (s, e) => SetPublicView(true));
            devHeight = y + 356 + 12;
            viewLink.Text = "developer view"; viewLink.LinkColor = Warp; viewLink.AutoSize = true; viewLink.Location = new Point(590, 18);
            viewLink.LinkClicked += (s, e) => SetPublicView(false); viewLink.Visible = false; Add(viewLink);
        }
        SetPublicView(false);

        foreach (var r in new[] { pPower, pLite, pOff, aOff, aLite, aPower }) r.CheckedChanged += (s, e) => UpdateWarning();
        pPower.Checked = true; aOff.Checked = true;

        string game = gameArg;
        if (!InstallerCore.IsGameDir(game)) game = InstallerCore.FindGame(SteamRoots());
        gameBox.Text = game ?? "";
        if (game == null) Log("Could not find Mordheim in your Steam libraries. Use Browse to pick the game folder (the one with mordheim.exe).");
        if (!Directory.Exists(Path.Combine(Payload, "game_files"))) Log("WARNING: the mod files (data\\game_files) are missing next to the installer. Unpack the whole download first.");
    }

    void Add(Control c) { Controls.Add(c); }
    void DevBtn(Button b, string text, int x, int y, int w, EventHandler click)
    {
        b.Text = text; b.SetBounds(x, y, w, 32); b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderColor = Warp;
        b.BackColor = Panel2; b.ForeColor = Ink; b.Click += click; devGroup.Controls.Add(b);
    }
    bool Dev { get { return devEdition && !publicView; } }
    void SetPublicView(bool on)
    {
        publicView = devEdition && on;
        devGroup.Visible = Dev; viewLink.Visible = devEdition && publicView;
        Text = InstallerCore.Title + " - " + InstallerCore.Volume + " (v" + InstallerCore.Version + (Dev ? " DEV" : "") + ")";
        // v211: the window is as tall as what is in it, and scrolls if the screen is smaller
        int y = Dev ? devHeight : publicHeight;
        int maxH = Screen.FromPoint(Cursor.Position).WorkingArea.Height - 60;
        AutoScroll = y > maxH;
        ClientSize = new Size(700, Math.Min(y, maxH));
        RefreshState();
        if (devEdition) Log(publicView ? "Public view: this window now shows and installs exactly what the public download does. 'developer view' (top right) switches back."
                                       : "Developer view.");
    }
    void Btn(Button b, string text, int x, int y, int w, EventHandler click)
    {
        b.Text = text; b.SetBounds(x, y, w, 32); b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderColor = Gold;
        b.BackColor = Panel2; b.ForeColor = Ink; b.Click += click; Add(b);
    }
    GroupBox Group(string text, int x, int y, int w, int h)
    {
        var g = new GroupBox { Text = text, ForeColor = Gold }; g.SetBounds(x, y, w, h); Add(g); return g;
    }
    void Radio(GroupBox g, RadioButton r, string text, int y)
    {
        r.Text = text; r.ForeColor = Ink; r.SetBounds(14, y, 640, 30); g.Controls.Add(r);
    }
    void Log(string s) { logBox.AppendText(s + "\r\n"); }

    InstallOptions Chosen()
    {
        return new InstallOptions
        {
            Player = pOff.Checked ? PersonaMode.Off : pLite.Checked ? PersonaMode.Lite : PersonaMode.Power,
            AI = aPower.Checked ? PersonaMode.Power : aLite.Checked ? PersonaMode.Lite : PersonaMode.Off,
            Matched = matchedBox.Checked,
            TestEnemies = Dev && testBox.Checked,
            TestBattle = Dev && battleBox.Checked,
            Dev = Dev,
            Switches = Dev ? SwitchesTicked() : new System.Collections.Generic.HashSet<string>()
        };
    }
    System.Collections.Generic.HashSet<string> SwitchesTicked()
    {
        var h = new System.Collections.Generic.HashSet<string>();
        for (int i = 0; i < switchList.Items.Count; i++) if (switchList.GetItemChecked(i)) h.Add(InstallerCore.Switches[i][0]);
        return h;
    }
    bool Masochist() { return aPower.Checked && !pPower.Checked; }
    const string LITE_VS_POWER = "Brave. Stupid, but brave.\r\n" +
        "You are sending Lite Personae against Power Fantasy AI. Somewhere beneath Skavenblight a Grey Seer is already clearing space on his trophy shelf. " +
        "Snikch will collect your leader before your first turn ends, Thanquol will set fire to whatever is left and blame you for the smoke, " +
        "Boneripper will fold your heroes in half for the fun of it, and Skrolk will cough on the survivors. " +
        "The Council of Thirteen thanks you for your generous donation of heroes.";
    const string OFF_VS_POWER = "No. Absolutely not. Put the mouse down and think about what you are doing.\r\n" +
        "You are sending an ordinary warband, mortals with rusty swords and a three-day supply of courage, against Power Fantasy legends of the Under-Empire. " +
        "Let us be clear about the evening ahead. Deathmaster Snikch has already been inside your camp; he left a note on your captain's pillow, and your captain will not be reading it. " +
        "Grey Seer Thanquol will call down warp lightning until the cobblestones glow, then lecture the ashes about their lack of ambition. " +
        "Boneripper will use your champion as a club to beat your second champion. Lord Skrolk will breathe on your warband once, politely, and your hired swords will spend the rest of the campaign coughing up things with legs. " +
        "Kratch Gloomsight will take out your spellcaster from a rooftop two districts away and charge Clan Eshin overtime for it. " +
        "Your Wyrdstone will be confiscated, your heroes will be filed under 'snacks', and your henchmen will be renamed 'practice'. " +
        "Chroniclers will write about this campaign, but only in the chapter titled 'Warnings'. If you still click Yes, the rats will be delighted. They always are.";
    void UpdateWarning()
    {
        warnLabel.Visible = Masochist();
        aiNote.Visible = !Masochist();
        warnLabel.Text = pOff.Checked ? OFF_VS_POWER : LITE_VS_POWER;
        aiNote.Text = aPower.Checked ? "Power against Power: a fair fight between legends. Probably. Keep your Deathmaster close."
                    : aLite.Checked && pPower.Checked ? "Your legends against lesser copies of themselves. Enjoy it while it lasts."
                    : aLite.Checked && pOff.Checked ? "Mortals against modest legends. Winnable, with good dice and a better plan. Pray to whoever listens."
                    : aLite.Checked ? "Lite against Lite: two warbands of modest legends. Honest rat-on-rat violence."
                    : pOff.Checked ? "No Personae anywhere: the City of the Damned as it was before the legends came."
                    : "";
    }

    void RefreshState()
    {
        string g = gameBox.Text.Trim();
        if (!InstallerCore.IsGameDir(g)) { devNoteLabel.Visible = false; stateLabel.Text = "Not a Mordheim game folder."; stateLabel.ForeColor = Blood; uninstallBtn.Enabled = false; return; }
        string mmm = InstallerCore.HasMMM(g) ? "MMM found." : "MMM 1.0.5 NOT found: install MMM first.";
        string st = InstallerCore.InstalledState(g);
        stateLabel.ForeColor = InstallerCore.HasMMM(g) ? Color.Silver : Blood;
        string note = st != null && !Dev ? DevNote(g) : null;
        stateLabel.Text = mmm + "  Installed now: " + (st == null ? "nothing" : Dev ? st : PublicState(st)) + ".";
        devNoteLabel.Text = note ?? ""; devNoteLabel.Visible = note != null;   // v233: green, never part of the public window
        uninstallBtn.Enabled = InstallerCore.IsInstalled(g);
        installBtn.Text = st == null ? "Install" : "Reinstall / apply options";
        if (st != null)
        {
            var o = InstallerCore.CurrentOptions(g);
            pLite.Checked = o.Player == PersonaMode.Lite; pOff.Checked = o.Player == PersonaMode.Off; pPower.Checked = o.Player == PersonaMode.Power;
            aPower.Checked = o.AI == PersonaMode.Power; aLite.Checked = o.AI == PersonaMode.Lite; aOff.Checked = o.AI == PersonaMode.Off; matchedBox.Checked = o.Matched;
            testBox.Checked = o.TestEnemies; battleBox.Checked = o.TestBattle;
            for (int i = 0; i < switchList.Items.Count; i++) switchList.SetItemChecked(i, o.Switches.Contains(InstallerCore.Switches[i][0]));
        }
    }

    // v232: the public view (and the public download) never mentions test mode or developer details
    static string PublicState(string st)
    {
        foreach (string cut in new[] { " (+ test", " [developer" }) { int i = st.IndexOf(cut); if (i >= 0) st = st.Substring(0, i); }
        return st;
    }
    static string DevNote(string g)
    {
        var o = InstallerCore.CurrentOptions(g);
        return o.Dev || o.TestEnemies || o.TestBattle || o.Switches.Count > 0 ? "DEV: this is a developer install (test mode or switches may be on). Reinstall makes it the public one." : null;
    }

    void Browse()
    {
        using (var d = new FolderBrowserDialog { Description = "Pick the Mordheim game folder (the one with mordheim.exe)" })
            if (d.ShowDialog(this) == DialogResult.OK) gameBox.Text = d.SelectedPath;
    }

    void DoInstall()
    {
        string g = gameBox.Text.Trim();
        if (Masochist() && MessageBox.Show(this, pOff.Checked
                ? "A vanilla warband against Power Fantasy AI Personae.\n\nThis is your last chance to turn back. The rats have already set the table.\n\nGo through with it?"
                : "Lite Personae against Power Fantasy AI. Are you sure?\n\n(The rats are.)", "A word from the Council",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        if (Process.GetProcessesByName("mordheim").Length > 0) { MessageBox.Show(this, "Close Mordheim first.", Text); return; }
        var o = Chosen();
        string mmm = null;
        var need = InstallerCore.IsGameDir(g) ? InstallerCore.NeedsRepair(g) : new System.Collections.Generic.List<string>();
        if (need.Count > 0)
        {
            if (MessageBox.Show(this, "An older copy of this mod was copied in by hand before the installer existed, over these files, and their originals were never saved:\n\n  "
                    + string.Join("\n  ", need.ConvertAll(Path.GetFileName).ToArray())
                    + "\n\nPoint the installer at the originals (a restore kit zip, MMM 1.0.5's zip, or a folder holding them) and it puts them back. Nothing else is touched.", Text,
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return;
            using (var d = new OpenFileDialog { Title = "The originals: a restore kit, MMM 1.0.5's zip, or one of the files", Filter = "Zip or file (*.zip;*.dll;*.*)|*.zip;*.dll;*.*" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                mmm = d.FileName;
            }
        }
        Run(() => InstallerCore.Install(g, Payload, o, s => Ui(() => Log(s)), (i, n) => Ui(() => { bar.Maximum = n; bar.Value = i; }), mmm),
            "Done. Start the game: the main menu shows what is installed.");
    }
    void DoUninstall()
    {
        string g = gameBox.Text.Trim();
        if (MessageBox.Show(this, "Remove the mod?\n\nMMM's own files are not touched: this version never changes them.\nSaves with hired Personae will not load properly without the mod.", Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        if (Process.GetProcessesByName("mordheim").Length > 0) { MessageBox.Show(this, "Close Mordheim first.", Text); return; }
        Run(() => InstallerCore.Uninstall(g, s => Ui(() => Log(s))), "Uninstalled.");
    }
    string SaveFolder()
    {
        var folders = InstallerCore.SaveFolders(SteamRoots());
        if (folders.Count > 0) return folders[0];
        using (var d = new FolderBrowserDialog { Description = "Pick Mordheim's save folder: Steam\\userdata\\<number>\\276810\\remote" })
            return d.ShowDialog(this) == DialogResult.OK ? d.SelectedPath : null;
    }
    string SnapDir { get { return Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "extras"), "save_snapshots"); } }
    void DoSnapshot()
    {
        string remote = SaveFolder(); if (remote == null) return;
        Run(() => InstallerCore.SnapshotSave(remote, SnapDir, s => Ui(() => Log(s))), "Done.");
    }
    void DoRestoreSnapshot()
    {
        if (Process.GetProcessesByName("mordheim").Length > 0) { MessageBox.Show(this, "Close Mordheim first.", Text); return; }
        Directory.CreateDirectory(SnapDir);
        string pick;
        using (var d = new OpenFileDialog { Title = "A snapshot to put into save slot 1", InitialDirectory = SnapDir, Filter = "Mordheim save (*.sg)|*.sg" })
        { if (d.ShowDialog(this) != DialogResult.OK) return; pick = d.FileName; }
        string remote = SaveFolder(); if (remote == null) return;
        string bk = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "extras"), "save_backups");
        Run(() => InstallerCore.RestoreSave(remote, pick, bk, s => Ui(() => Log(s))), "Done. Load slot 1 in the game.");
    }
    void OpenLogs()
    {
        string g = gameBox.Text.Trim();
        if (!InstallerCore.IsGameDir(g)) { MessageBox.Show(this, "Pick the game folder first.", Text); return; }
        string data = Path.Combine(g, "mordheim_Data"), log = Path.Combine(data, "output_log.txt");
        try { Process.Start("explorer.exe", File.Exists(log) ? "/select,\"" + log + "\"" : "\"" + data + "\""); } catch (Exception e) { Log("Could not open the folder: " + e.Message); }
        Log("Game log: " + log + "   Start-up log: " + Path.Combine(g, InstallerCore.OurDir.Replace('/', '\\') + "\\boot_log.txt"));
    }
    void Run(Action work, string done)
    {
        installBtn.Enabled = uninstallBtn.Enabled = browseBtn.Enabled = saveBtn.Enabled = snapBtn.Enabled = snapBackBtn.Enabled = false;
        new Thread(() =>
        {
            try { work(); Ui(() => Log(done)); }
            catch (UnauthorizedAccessException) { Ui(() => AskElevate()); }
            catch (Exception e) { Ui(() => { Log("ERROR: " + e.Message); MessageBox.Show(this, e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }); }
            finally { Ui(() => { installBtn.Enabled = browseBtn.Enabled = saveBtn.Enabled = snapBtn.Enabled = snapBackBtn.Enabled = true; RefreshState(); }); }
        }) { IsBackground = true }.Start();
    }
    void AskElevate()
    {
        Log("Windows refused to write to the game folder.");
        if (MessageBox.Show(this, "Windows refused to write to the game folder (it is probably under Program Files).\n\nRestart the installer as administrator?", Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        try { Process.Start(new ProcessStartInfo(Application.ExecutablePath, "\"" + gameBox.Text.Trim() + "\"") { Verb = "runas", UseShellExecute = true }); Close(); }
        catch { }
    }
    void Ui(Action a) { if (IsHandleCreated) BeginInvoke(a); }

    static string[] SteamRoots()
    {
        var l = new System.Collections.Generic.List<string>();
        try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")) if (k != null) l.Add(((string)k.GetValue("SteamPath") ?? "").Replace('/', '\\')); } catch { }
        foreach (string p in new[] { @"SOFTWARE\WOW6432Node\Valve\Steam", @"SOFTWARE\Valve\Steam" })
            try { using (var k = Registry.LocalMachine.OpenSubKey(p)) if (k != null) l.Add((string)k.GetValue("InstallPath") ?? ""); } catch { }
        l.Add(@"C:\Program Files (x86)\Steam"); l.Add(@"C:\Program Files\Steam");
        return l.ToArray();
    }
}
