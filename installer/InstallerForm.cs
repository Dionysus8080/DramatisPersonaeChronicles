using System.Collections.Generic;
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
    readonly CheckBox testBox = new CheckBox(), battleBox = new CheckBox(), matchedBox = new CheckBox(), deedsBox = new CheckBox(), varietyBox = new CheckBox(), coreBox = new CheckBox();
    readonly Label coreNote = new Label();
    const int MatchedCap = 16;   // v294: helper Opposition.cs OPP_MAX_UNITS
    readonly Button installBtn = new Button(), uninstallBtn = new Button(), browseBtn = new Button(), closeBtn = new Button();
    readonly ProgressBar bar = new ProgressBar();
    readonly Button saveBtn = new Button();
    readonly Button mmmBtn = new Button();   // v350: get and install MMM for players who do not have it
    // v230: the developer edition (data\dev_edition.txt next to the installer): its own panel, and a public view that
    // shows and installs exactly what the public download does
    readonly bool devEdition;
    bool publicView;
    readonly GroupBox devGroup = new GroupBox();
    // v302: the AI odds are a hidden balancing rule: only the developer view states them
    GroupBox aiGroup;
    const string AiTitlePublic = "AI Personae (enemy Skaven warbands)";
    const string AiTitleDev = "AI Personae (DEV odds: 1 in 7 at rank 5+; each other 60%; Thanquol+Boneripper 3 in 4)";
    readonly CheckedListBox switchList = new CheckedListBox();
    readonly LinkLabel viewLink = new LinkLabel();
    readonly Button snapBtn = new Button(), snapBackBtn = new Button(), logsBtn = new Button(), allOffBtn = new Button();
    int publicHeight, devHeight;
    // v309: the message under the options takes only the room its text needs; everything below moves up with it
    const int MsgRoom = 220;
    int msgTop, publicH0, devH0; List<KeyValuePair<Control, int>> below;
    string Payload { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data"); } }

    public InstallerForm(string gameArg)
    {
        devEdition = InstallerCore.IsDevEdition(Payload);
        Text = InstallerCore.Title + " - " + InstallerCore.Volume + " (v" + InstallerCore.Version + ")";
        ClientSize = new Size(700, 1070);
        FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;
        BackColor = Paper; ForeColor = Ink; Font = new Font("Segoe UI", 9.5f);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        int y = 14;
        Add(new Label { Text = InstallerCore.Title, Font = new Font("Georgia", 20f, FontStyle.Bold), ForeColor = Gold, AutoSize = true, Location = new Point(18, y) });
        y += 38;
        Add(new Label { Text = InstallerCore.Volume + "  -  legends of the Under-Empire for Mordheim: City of the Damned", Font = new Font("Georgia", 10.5f, FontStyle.Italic), AutoSize = true, Location = new Point(20, y) });
        y += 26;
        var who = new Label { Text = "Some names are only ever whispered beneath Skavenblight. You will learn them in the City.\r\nBuilt around MMM 1.0.5 or 1.0.7, never into it: no file of MMM's or of the game is changed.", ForeColor = Color.Silver };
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
        Btn(mmmBtn, "Get MMM 1.0.7...", 500, y + 2, 180, (s, e) => MmmMenu()); mmmBtn.Visible = false;
        devNoteLabel.SetBounds(20, y + 40, 660, 20); devNoteLabel.ForeColor = Warp; devNoteLabel.Visible = false; Add(devNoteLabel);
        y += 64;

        // your Personae
        var gp = Group("Your Personae (the ones you hire)", 18, y, 664, 136);
        Radio(gp, pPower, "Power Fantasy  -  living legends: full tiers, raised limits, they never die.", 26);
        Radio(gp, pLite, "Lite  -  half power (second tier at level 7, no further), common hero limits, mortal.", 58);
        Radio(gp, pOff, "Off  -  no Personae on your hire list. A plain, honest, vanilla warband.", 90);
        y += 146;
        // AI Personae
        var ga = aiGroup = Group(AiTitlePublic, 18, y, 664, 138);
        Radio(ga, aOff, "Off  -  your rivals stay ordinary mortals.", 26);
        Radio(ga, aLite, "Lite  -  enemy Personae at half power, and just as mortal as yours.", 58);
        Radio(ga, aPower, "Power Fantasy  -  enemy Personae at full, terrible strength.", 90);
        y += 148;
        // v294: matched opposition; v308: the Core; v309: what the Core is, and when it is required
        var go = Group("Chronicles Core", 18, y, 664, 262);
        var cx = new Label { Text = "The Core is the engine under every volume of the Chronicles. It keeps the City's battles running when warbands grow "
            + "past what the game was built for: every unit finds room at deployment, a stalled enemy turn is freed, a stuck Overwatch or Ambush "
            + "is cleared. Its options below are written for any warband, so it is worth keeping even when you play without Personae.", ForeColor = Color.Silver };
        cx.SetBounds(14, 22, 640, 80); go.Controls.Add(cx);
        coreBox.Text = "Chronicles Core"; coreBox.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        coreBox.SetBounds(14, 106, 150, 24); coreBox.ForeColor = Ink; go.Controls.Add(coreBox);
        coreNote.SetBounds(170, 109, 484, 22); coreNote.ForeColor = Warp; go.Controls.Add(coreNote);
        matchedBox.Text = "Matched opposition  -  a warband too strong? Your foes hire more blades (up to " + MatchedCap + ").";
        matchedBox.SetBounds(34, 134, 620, 24); matchedBox.ForeColor = Ink; go.Controls.Add(matchedBox);
        deedsBox.Text = "Chronicle of deeds  -  every warrior's History keeps the leaders and brutes they fell.";
        deedsBox.SetBounds(34, 160, 620, 24); deedsBox.ForeColor = Ink; go.Controls.Add(deedsBox);
        varietyBox.Text = "Melee variety  -  every warrior swings with the strikes of related weapon styles.";
        varietyBox.SetBounds(34, 186, 620, 24); varietyBox.ForeColor = Ink; go.Controls.Add(varietyBox);
        var fx = new Label { Text = "With the Core: room at deployment, stalled AI turns freed, a stuck Overwatch/Ambush cleared - always.", ForeColor = Color.Silver };
        fx.SetBounds(34, 218, 620, 22); go.Controls.Add(fx);
        coreBox.CheckedChanged += (s2, e2) => UpdateCore();
        y += 272;

        warnLabel.SetBounds(20, y, 660, 216); warnLabel.ForeColor = Blood; warnLabel.Font = new Font("Georgia", 9.5f, FontStyle.Italic);
        Add(warnLabel);
        aiNote.SetBounds(20, y, 660, 40); aiNote.ForeColor = Warp; aiNote.Font = new Font("Georgia", 10f, FontStyle.Italic);
        Add(aiNote);
        y += 220;


        bar.SetBounds(20, y, 660, 14); Add(bar);
        y += 22;
        logBox.Multiline = true; logBox.ReadOnly = true; logBox.ScrollBars = ScrollBars.Vertical;   // v323: before the size (a single-line box ignores its height)
        logBox.SetBounds(20, y, 660, 70); logBox.Height = logBox.Font.Height * 4 + 6;   // v317: whole lines only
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
        msgTop = warnLabel.Top; publicH0 = publicHeight; devH0 = devHeight;
        below = new List<KeyValuePair<Control, int>>();
        foreach (Control c in Controls) if (c.Top >= msgTop + MsgRoom) below.Add(new KeyValuePair<Control, int>(c, c.Top - (msgTop + MsgRoom)));
        SetPublicView(false);

        foreach (var r in new[] { pPower, pLite, pOff, aOff, aLite, aPower }) r.CheckedChanged += (s, e) => UpdateWarning();
        pPower.Checked = true; aOff.Checked = true; deedsBox.Checked = true; varietyBox.Checked = true; coreBox.Checked = true; UpdateCore();   // v308: the Core defaults

        string game = gameArg;
        if (!InstallerCore.IsGameDir(game)) game = InstallerCore.FindGame(SteamRoots());
        gameBox.Text = game ?? "";
        if (game == null) Log("Could not find Mordheim in your Steam libraries. Use Browse to pick the game folder (the one with mordheim.exe).");
        if (!Directory.Exists(Path.Combine(Payload, "game_files"))) Log("WARNING: the mod files (data\\game_files) are missing next to the installer. Unpack the whole download first.");
        // v324: once the window is on screen (sizes now real) lay the lower part out again, keep the log box on top of its
        // neighbours and show its text from the first line; before this the box opened with its top edge and first line hidden
        Shown += (s, e) => { try { Relayout(); logBox.BringToFront(); logBox.SelectionStart = 0; logBox.SelectionLength = 0; logBox.ScrollToCaret(); logBox.Invalidate(); } catch { } };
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
        if (aiGroup != null) aiGroup.Text = Dev ? AiTitleDev : AiTitlePublic;
        devGroup.Visible = Dev; viewLink.Visible = devEdition && publicView;
        Text = InstallerCore.Title + " - " + InstallerCore.Volume + " (v" + InstallerCore.Version + (Dev ? " DEV" : "") + ")";
        SizeWindow();
        RefreshState();
        if (devEdition) Log(publicView ? "Public view: this window now shows and installs exactly what the public download does. 'developer view' (top right) switches back."
                                       : "Developer view.");
    }
    // v211: the window is as tall as what is in it, and scrolls if the screen is smaller
    void SizeWindow()
    {
        int y = Dev ? devHeight : publicHeight;
        int maxH = Screen.FromPoint(Cursor.Position).WorkingArea.Height - 60;
        AutoScroll = y > maxH;
        ClientSize = new Size(700, Math.Min(y, maxH));
    }
    void Relayout()
    {
        if (below == null) return;
        Label shown = Masochist() ? warnLabel : aiNote;   // (Visible reads false until the window is first shown)
        string t = shown.Text;
        int h = string.IsNullOrEmpty(t) ? 0 : TextRenderer.MeasureText(t, shown.Font, new Size(shown.Width, int.MaxValue), TextFormatFlags.WordBreak).Height + 6;
        if (h > 0) shown.Height = h;
        if (h == 0) shown.Visible = false;   // v327: an empty note no longer lies over the progress bar
        bar.BringToFront();
        int room = h > 0 ? h + 12 : 6, sy = AutoScrollPosition.Y;
        SuspendLayout();
        foreach (var kv in below) kv.Key.Top = msgTop + room + kv.Value + sy;
        ResumeLayout();
        publicHeight = publicH0 + room - MsgRoom; devHeight = devH0 + room - MsgRoom;
        SizeWindow();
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
            Core = coreBox.Checked, Matched = matchedBox.Checked, Deeds = deedsBox.Checked, Variety = varietyBox.Checked,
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
        "You are sending Lite Personae against Power Fantasy AI. Somewhere beneath Skavenblight someone is already clearing space on a trophy shelf. " +
        "One of them will collect your leader before your first turn ends, another will set fire to whatever is left and blame you for the smoke, " +
        "a third will fold your heroes in half for the fun of it, and the rest will see to the survivors. " +
        "The Council of Thirteen thanks you for your generous donation of heroes.";
    const string OFF_VS_POWER = "No. Absolutely not. Put the mouse down and think about what you are doing.\r\n" +
        "You are sending an ordinary warband, mortals with rusty swords and a three-day supply of courage, against Power Fantasy legends of the Under-Empire. " +
        "Let us be clear about the evening ahead. Something has already been inside your camp; it left a note on your captain's pillow, and your captain will not be reading it. " +
        "Something else will call down lightning until the cobblestones glow, then lecture the ashes about their lack of ambition. " +
        "Something very large will use your champion as a club to beat your second champion. Something that smells of the grave will breathe on your warband once, politely, and your hired swords will spend the rest of the campaign coughing up things with legs. " +
        "And something you never see will take out your spellcaster from a rooftop two districts away. " +
        "Your Wyrdstone will be confiscated, your heroes will be filed under 'snacks', and your henchmen will be renamed 'practice'. " +
        "Chroniclers will write about this campaign, but only in the chapter titled 'Warnings'. If you still click Yes, the rats will be delighted. They always are.";
    // v309: Personae need the Core; without them it is the player's choice (recommended)
    void UpdateCore()
    {
        bool personae = !pOff.Checked || !aOff.Checked;
        if (personae) coreBox.Checked = true;
        coreBox.Enabled = true; coreBox.AutoCheck = !personae;   // v317: locked on, but its label stays readable (a disabled box greys it out)
        coreNote.Text = personae ? "Required: Personae are in play (yours or the AI's)." : "Optional without Personae - recommended.";
        coreNote.ForeColor = personae ? Warp : Color.Silver;
        foreach (var b in new[] { matchedBox, deedsBox, varietyBox }) b.Enabled = coreBox.Checked;
    }
    void UpdateWarning()
    {
        UpdateCore();
        warnLabel.Visible = Masochist();
        aiNote.Visible = !Masochist();
        warnLabel.Text = pOff.Checked ? OFF_VS_POWER : LITE_VS_POWER;
        aiNote.Text = aPower.Checked ? "Power against Power: a fair fight between legends. Probably. Keep your own legends close."
                    : aLite.Checked && pPower.Checked ? "Your legends against lesser copies of themselves. Enjoy it while it lasts."
                    : aLite.Checked && pOff.Checked ? "Mortals against modest legends. Winnable, with good dice and a better plan. Pray to whoever listens."
                    : aLite.Checked ? "Lite against Lite: two warbands of modest legends. Honest rat-on-rat violence."
                    : pOff.Checked ? "No Personae anywhere: the City of the Damned as it was before the legends came."
                    : "";
        Relayout();
    }

    void RefreshState()
    {
        string g = gameBox.Text.Trim();
        if (!InstallerCore.IsGameDir(g)) { mmmBtn.Visible = false; stateLabel.Width = 660; devNoteLabel.Visible = false; stateLabel.Text = "Not a Mordheim game folder."; stateLabel.ForeColor = Blood; uninstallBtn.Enabled = false; return; }
        string mmm = InstallerCore.HasMMM(g) ? "MMM found." : "MMM 1.0.5 or 1.0.7 NOT found: this volume needs it (the button on the right gets it).";
        string st = InstallerCore.InstalledState(g);
        stateLabel.ForeColor = InstallerCore.HasMMM(g) ? Color.Silver : Blood;
        mmmBtn.Visible = !InstallerCore.HasMMM(g); stateLabel.Width = mmmBtn.Visible ? 470 : 660;
        string note = st != null && !Dev ? DevNote(g) : null;
        stateLabel.Text = mmm + "  Installed now: " + (st == null ? "nothing" : Dev ? st : PublicState(st)) + ".";
        devNoteLabel.Text = note ?? ""; devNoteLabel.Visible = note != null;   // v233: green, never part of the public window
        uninstallBtn.Enabled = InstallerCore.IsInstalled(g);
        installBtn.Text = st == null ? "Install" : "Reinstall / apply options";
        if (st != null)
        {
            var o = InstallerCore.CurrentOptions(g);
            pLite.Checked = o.Player == PersonaMode.Lite; pOff.Checked = o.Player == PersonaMode.Off; pPower.Checked = o.Player == PersonaMode.Power;
            aPower.Checked = o.AI == PersonaMode.Power; aLite.Checked = o.AI == PersonaMode.Lite; aOff.Checked = o.AI == PersonaMode.Off; matchedBox.Checked = o.Matched; deedsBox.Checked = o.Deeds; varietyBox.Checked = o.Variety; coreBox.Checked = o.Core; UpdateCore();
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
        if (InstallerCore.IsGameDir(g) && !InstallerCore.HasMMM(g)) { MmmMenu(); return; }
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
    // v350: MMM for players who do not have it. The installer never goes online: it opens MMM's own page in the browser,
    // then installs the zip the player downloaded (MMM 1.0.5 or 1.0.7 exactly as released; anything else is refused)
    void MmmMenu()
    {
        var m = new ContextMenuStrip();
        m.Items.Add("1. Open MMM's download page (ModDB) in my browser", null, (s, e) =>
        {
            try { Process.Start(new ProcessStartInfo(InstallerCore.MmmPage) { UseShellExecute = true }); }
            catch { Log("Open this page in your browser: " + InstallerCore.MmmPage); }
            Log("Download MMM 1.0.7 from its page (the newest MMM release there), then come back and pick step 2. No need to unpack it.");
        });
        m.Items.Add("2. Install MMM from the downloaded zip...", null, (s, e) => DoInstallMmm(false));
        m.Items.Add("   ...or from an unpacked MMM folder...", null, (s, e) => DoInstallMmm(true));
        m.Show(mmmBtn, new Point(0, mmmBtn.Height));
    }
    void DoInstallMmm(bool folder)
    {
        string g = gameBox.Text.Trim();
        if (!InstallerCore.IsGameDir(g)) { MessageBox.Show(this, "Pick the Mordheim game folder first.", Text); return; }
        if (Process.GetProcessesByName("mordheim").Length > 0) { MessageBox.Show(this, "Close Mordheim first.", Text); return; }
        string src = null;
        if (folder) { using (var d = new FolderBrowserDialog { Description = "The unpacked MMM folder (the one holding mordheim_Data)" }) if (d.ShowDialog(this) == DialogResult.OK) src = d.SelectedPath; }
        else using (var d = new OpenFileDialog { Title = "MMM's zip, as downloaded from its page", Filter = "MMM zip (*.zip)|*.zip|All files (*.*)|*.*" }) if (d.ShowDialog(this) == DialogResult.OK) src = d.FileName;
        if (src == null) return;
        string ver;
        try { ver = InstallerCore.MmmVersionIn(src); } catch (Exception e) { MessageBox.Show(this, e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
        if (ver == null) { MessageBox.Show(this, "That is not MMM 1.0.5 or 1.0.7 as released (this installer only installs those, checked file by file). Download 1.0.7 from MMM's page and pick that zip.", Text, MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
        if (MessageBox.Show(this, "Install MMM " + ver + " (Mordheim Monster Magic) into this game folder?\n\n"
                + "MMM is a separate overhaul mod by its own authors. It replaces some of the game's files; the installer first saves the originals to the folder " + InstallerCore.MmmBackupDir + ".\n\n"
                + "Good to know, from MMM's readme: a warband that has advanced a day under MMM cannot be moved back to the unmodded game. Saves keep working as long as MMM stays installed. "
                + "To remove MMM later: uninstall this mod, then let Steam verify the game files.", Text,
                MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return;
        Run(() => InstallerCore.InstallMmm(g, src, s => Ui(() => Log(s)), (i, n) => Ui(() => { bar.Maximum = n; bar.Value = i; })),
            "MMM is in. Now press Install for the mod itself.");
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
