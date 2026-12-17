// v253: developer edition only.
//  - TEST BATTLE (personae/test_battle.txt, the installer's "Test battle" box): free actions for your warband, spells that
//    land (or slip on demand), durable foes that never fall, foes that hold their turns, and foes brought to you (F10).
//  - THE OPEN TEST LIST (personae/test_list.txt, shipped only with the developer edition): F9 shows it in the hideout and in
//    battle. Tests tick themselves as "fired" when the feature runs (a used skill, a combat-log line, a test toggle); you mark
//    them PASS or FAIL. Results are kept in DramatisPersonae/test_results.txt.
// The public edition has neither file, so none of this does anything there.
using System;
using System.Collections.Generic;
using UnityEngine;

public class DPTestOverlay : MonoBehaviour
{
    void Update() { DramatisPersonae.TestUpdate(); }
    void LateUpdate() { DramatisPersonae.PanelCursor(); }
    void OnApplicationQuit() { DramatisPersonae.WriteSessionReport("game closed"); }
    void OnGUI() { DramatisPersonae.TestGUI(); }
}

public static partial class DramatisPersonae
{
    public const int TEST_DUMMY_ENCHANT = 1790;
    static bool? testBattleFile;
    public static bool TestBattle { get { if (testBattleFile == null) testBattleFile = HasFile(PersonaDir + "test_battle.txt"); return testBattleFile.Value; } }
    static bool tbFree = true, tbSure = true, tbDurable = true, tbHold = false, tbMiscastNext, tbMine = true, tbFoesHit, tbMineHit;
    // v375: a foe's melee strike lands (hit roll at max, no dodge or parry) while "Foes always hit" is ticked
    public static bool TestFoeStrike(Unit atk)
    {
        if ((!tbFoesHit && !tbMineHit) || atk == null || !TestBattle || !InBattle()) return false;
        try
        {
            UnitController cur = PandoraSingleton<MissionManager>.Instance.GetCurrentUnit();
            if (cur != null && cur.unit == atk && tbFoesHit && !cur.IsPlayed()) { TestSeen("foes_always_hit"); return true; }
            if (cur != null && cur.unit == atk && tbMineHit && cur.IsPlayed()) { TestSeen("mine_always_hit"); return true; }   // v376: your side too
        }
        catch { }
        return false;
    }
    // v381: hide/show the vapour puffs on Snikch's blades (screen-facing quads at the hilts / hip): black-rectangle hunt
    static bool tbVapourOff;
    static void TestSnikchVapour(bool off)
    {
        tbVapourOff = off; int n = 0;
        try
        {
            foreach (UnitController u in UnityEngine.Object.FindObjectsOfType<UnitController>())
            {
                if (u == null || u.unit == null || !IsSnikch(u.unit)) continue;
                foreach (ParticleSystemRenderer r in u.GetComponentsInChildren<ParticleSystemRenderer>(true))
                    if (r != null && r.name.StartsWith("sword_glow")) { r.enabled = !off; n++; }
            }
        }
        catch (Exception e) { Log("blade vapour toggle: " + e.Message); }
        Log("test: Snikch's blade vapour " + (off ? "hidden" : "shown") + " on " + n + " emitter(s)");
    }
    // v382: hide Snikch's drawn parts one at a time, naming each, to find which one draws the dark rectangles
    static int tbPartIdx = -1; static string tbPartLabel = ""; static List<Renderer> tbParts;
    static void TestSnikchPartNext()
    {
        try
        {
            if (tbPartIdx < 0 || tbParts == null)
            {
                tbParts = new List<Renderer>();
                foreach (UnitController u in UnityEngine.Object.FindObjectsOfType<UnitController>())
                    if (u != null && u.unit != null && IsSnikch(u.unit) && u.IsPlayed())
                        foreach (Renderer r in u.GetComponentsInChildren<Renderer>(false))
                            if (r != null && r.enabled) tbParts.Add(r);
                tbPartIdx = -1;
            }
            if (tbPartIdx >= 0 && tbPartIdx < tbParts.Count && tbParts[tbPartIdx] != null) tbParts[tbPartIdx].enabled = true;
            tbPartIdx++;
            if (tbPartIdx >= tbParts.Count) { tbPartLabel = "all " + tbParts.Count + " parts tried: if the rectangles never went, they are not on Snikch"; Log("test parts: " + tbPartLabel); tbPartIdx = -1; return; }
            Renderer h = tbParts[tbPartIdx];
            if (h != null) h.enabled = false;
            tbPartLabel = (tbPartIdx + 1) + "/" + tbParts.Count + " hidden: " + (h != null ? h.name + " (" + h.GetType().Name + ")" : "gone");
            Log("test parts: " + tbPartLabel);
        }
        catch (Exception e) { Log("test parts: " + e.Message); }
    }
    static void TestSnikchPartReset()
    {
        if (tbParts != null) foreach (Renderer r in tbParts) if (r != null) r.enabled = true;
        tbPartIdx = -1; tbParts = null; tbPartLabel = "all shown";
    }
    // v387: every Snikch's blades at once: the fixed piece order, the old order (grip drawn last, over the fittings), hidden
    static int tbBladeMode; static Mesh tbOldOrder;
    static readonly string[] TB_BLADE = { "normal", "OLD ORDER", "HIDDEN" };
    static Mesh TbOldOrder()
    {
        if (tbOldOrder != null || bladeMesh == null) return tbOldOrder;
        int[] t = bladeMesh.triangles;
        if (t.Length != 12198 * 3) { Log("test blades: unexpected blade mesh (" + t.Length / 3 + " triangles)"); return null; }
        List<int> o = new List<int>(t.Length);
        int[][] parts = { new[] { 0, 7854 }, new[] { 11478, 11798 }, new[] { 11798, 12198 }, new[] { 10542, 11478 }, new[] { 7854, 10542 } };   // blade, collar, pommel cap, ring, grip
        foreach (int[] p in parts) for (int i = p[0] * 3; i < p[1] * 3; i++) o.Add(t[i]);
        tbOldOrder = UnityEngine.Object.Instantiate(bladeMesh); tbOldOrder.name = "snikch_blade_oldorder"; tbOldOrder.triangles = o.ToArray();
        return tbOldOrder;
    }
    static void TestSnikchBlades(int mode)
    {
        tbBladeMode = mode; int n = 0;
        try
        {
            Mesh want = mode == 1 ? TbOldOrder() : bladeMesh;
            foreach (UnitController u in UnityEngine.Object.FindObjectsOfType<UnitController>())
            {
                if (u == null || u.unit == null || !IsSnikch(u.unit)) continue;
                foreach (MeshFilter mf in u.GetComponentsInChildren<MeshFilter>(true))
                {
                    MeshRenderer r = mf.GetComponent<MeshRenderer>();
                    if (r == null || mf.sharedMesh == null || !mf.sharedMesh.name.StartsWith("snikch_blade")) continue;
                    if (want != null) mf.sharedMesh = want;
                    r.enabled = mode != 2; n++;
                }
            }
        }
        catch (Exception e) { Log("test blades: " + e.Message); }
        Log("test blades: " + TB_BLADE[mode] + " on " + n + " blade(s)");
    }
    public static bool TestFoesSee(UnitController v) { try { return TestBattle && v != null && (v.IsPlayed() ? tbMineHit : tbFoesHit); } catch { return false; } }
    // v375: the mend came only after the blow, so one big blow still took your warrior out: now the killing blow leaves 1
    static void TestStands(UnitController v)
    {
        if (!tbMine || !TestBattle || v.unit.CurrentWound > 0) return;
        try
        {
            if (!v.IsPlayed()) return;
            v.unit.CurrentWound = 1; v.flyingLabel = "STANDS (TEST)";
            Log("TEST BATTLE: " + v.unit.Name + " would have fallen: stands at 1 wound (your side stands)"); TestSeen("own_stands");
        }
        catch { }
    }

    class TestItem { public string id, group, text; public string[] triggers; public int status, seen; }
    static List<TestItem> tests; static bool testsRead; static GameObject testGo;
    static string testUndoId; static bool testChecked, testShow, testHidePassed = true; static Vector2 testScroll;
    static string toast; static float toastUntil;

    // ---- the overlay object, made once (main menu, hideout or battle, whichever comes first) ----
    public static void TestEnsure()
    {
        if (testGo != null || testChecked) return;
        testChecked = true;
        if (!TestBattle && !HasFile(PersonaDir + "test_list.txt")) return;
        try { testGo = new GameObject("DramatisPersonaeTests"); UnityEngine.Object.DontDestroyOnLoad(testGo); testGo.AddComponent<DPTestOverlay>(); TestRead(); PersonaAISim(); Log("test overlay ready (F9 test list" + (TestBattle ? ", test battle on" : "") + ")"); }
        catch (Exception e) { Debug.LogError("[Personae] test overlay: " + e); }
    }

    // ---- the list ----
    static void TestRead()
    {
        if (testsRead) return; testsRead = true;
        try
        {
            string f = PersonaDir + "test_list.txt";
            if (!System.IO.File.Exists(f)) return;
            tests = new List<TestItem>();
            foreach (string raw in System.IO.File.ReadAllLines(f))
            {
                string l = raw.Trim(); if (l.Length == 0 || l.StartsWith("#")) continue;
                string[] p = l.Split('|'); if (p.Length < 3) continue;
                var t = new TestItem { id = p[0].Trim(), group = p[1].Trim(), text = p[2].Trim() };
                var tr = new List<string>();
                if (p.Length > 3) foreach (string x in p[3].Split(',')) if (x.Trim().Length > 0) tr.Add(x.Trim());
                t.triggers = tr.ToArray(); tests.Add(t);
            }
            string r = DPRoot + "test_results.txt";
            if (System.IO.File.Exists(r))
                foreach (string raw in System.IO.File.ReadAllLines(r))
                {
                    string[] p = raw.Split('|'); if (p.Length < 3) continue;
                    TestItem t = tests.Find(x => x.id == p[0].Trim()); if (t == null) continue;
                    string st = p[1].Trim(); t.status = st == "PASS" ? 1 : st == "FAIL" ? 2 : st == "AUTO" ? 3 : 0;
                    int n; if (int.TryParse(p[2].Trim().Split(' ')[0], out n)) t.seen = n;
                    if (t.status == 0 && t.seen > 0) t.status = 3;   // v326: an older FIRED counts as passed by itself
                }
            Log("test list: " + tests.Count + " tests");
        }
        catch (Exception e) { Debug.LogError("[Personae] test list: " + e); tests = null; }
    }
    static void TestSave()
    {
        if (tests == null) return;
        try
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("# id | result | times fired | test   (written by the game; send this file back after testing)");
            foreach (TestItem t in tests) sb.AppendLine(t.id + " | " + (t.status == 1 ? "PASS" : t.status == 2 ? "FAIL" : t.status == 3 ? "AUTO" : "OPEN") + " | " + t.seen + " | " + t.group + ": " + t.text);
            System.IO.File.WriteAllText(DPRoot + "test_results.txt", sb.ToString());
        }
        catch (Exception e) { Log("test results not written: " + e.Message); }
    }
    static void TestHit(TestItem t)
    {
        t.seen++;
        // v326: a test whose check fires passes by itself and leaves the open list (F9: click it to mark FAIL if it looked wrong)
        if (t.status == 0) { t.status = 3; testRecent.Insert(0, t); if (testRecent.Count > 4) testRecent.RemoveAt(4); toast = "Passed by itself: " + t.group + ": " + Short(t.text) + "   (F9 to undo)"; toastUntil = Time.realtimeSinceStartup + 4f; }
        TestSave();
    }
    static string Short(string s) { int i = s.IndexOf(':'); string h = i > 0 && i < 40 ? s.Substring(0, i) : s; return h.Length > 70 ? h.Substring(0, 70) + "..." : h; }
    public static void TestSeen(string key)
    {
        if (!testsRead) TestRead();
        if (tests == null) return;
        string k = key.StartsWith("key:") ? key.Substring(4) : key;   // v374: "key:x" and "x" are one trigger (the list and the code had drifted)
        foreach (TestItem t in tests) foreach (string tr in t.triggers) if ((tr.StartsWith("key:") ? tr.Substring(4) : tr) == k) { TestHit(t); break; }
    }
    public static void TestLogLine(string text)
    {
        if (tests == null || string.IsNullOrEmpty(text)) return;
        foreach (TestItem t in tests) foreach (string tr in t.triggers) if (tr.StartsWith("log:") && text.Contains(tr.Substring(4))) { TestHit(t); break; }
    }

    // ---- the test battle ----
    static MissionManager tbMission; static UnitController tbTurnUnit; static float tbTurnSince; static bool tbHeld, tbGathered;
    static bool InBattle() { try { return PandoraSingleton<MissionManager>.Exists() && PandoraSingleton<MissionManager>.Instance != null; } catch { return false; } }

    public static void TestUpdate()
    {
        CaptureKeys();   // v263
        MapSurveyTick();   // v409: DEV map survey (read-only), once per battle
        PanelBlocksClicks();   // v264
        if (Input.GetKeyDown(KeyCode.F9)) { TestRead(); testShow = !testShow; if (testShow && capHidden) CaptureHideUI(false); }
        if (!TestBattle || !InBattle()) return;
        MissionManager mm = PandoraSingleton<MissionManager>.Instance;
        if (mm != null && mm.isDeploying) return;   // v378: not while you place your warriors (it gathered every foe into your deployment zone)
        if (mm != tbMission) { tbMission = mm; tbGathered = false; tbTurnUnit = null; tbMiscastNext = false; Log("TEST BATTLE: new battle"); }
        if (Input.GetKeyDown(KeyCode.F10)) TestGather(mm);
        UnitController cur = null; try { cur = mm.GetCurrentUnit(); } catch { }
        if (cur == null || cur.unit == null) return;
        if (cur != tbTurnUnit) { tbTurnUnit = cur; tbTurnSince = Time.realtimeSinceStartup; tbHeld = false; TestFoesFresh(mm); }
        // the first time it is your turn: foes are made durable and brought over
        if (!tbGathered && cur.IsPlayed()) { tbGathered = true; TestFoesFresh(mm); if (!FoesAlreadyNear(mm, cur)) TestGather(mm); }
        if (tbFree) TestRefill(mm);
        if (tbMine) TestMend(mm);
        // v272: a played unit standing in a gathered foe's melee circle is engaged
        if (cur.IsPlayed() && !tbEngagedSeen) { try { if (cur.Engaged) { tbEngagedSeen = true; Log("TEST BATTLE: " + cur.unit.Name + " is engaged in melee"); TestSeen("key:engaged"); } } catch { tbEngagedSeen = true; } }
        if (tbHold && !tbHeld && !cur.IsPlayed() && cur.AICtrlr != null && Time.realtimeSinceStartup - tbTurnSince > 0.4f)
        {
            try { if (cur.StateMachine.GetActiveStateId() == 42) { tbHeld = true; cur.SendSkill(SkillId.BASE_END_TURN); Log("TEST BATTLE: " + cur.unit.Name + " holds"); TestSeen("key:foe_held"); } } catch (Exception e) { tbHeld = true; Log("test hold: " + e.Message); }
        }
    }
    // v267: your side stands: durable foes (an enemy Persona among them) cannot wear your warband down; every wound is
    // mended the moment it is taken. Off: your side can fall as in a real fight.
    static bool tbEngagedSeen;
    static float tbMendLog;
    static void TestMend(MissionManager mm)
    {
        foreach (UnitController u in mm.GetMyAliveUnits())
        {
            if (u == null || u.unit == null) continue;
            Unit x = u.unit;
            if (x.CurrentWound > 0 && x.CurrentWound < x.Wound)
            {
                x.CurrentWound = x.Wound;
                if (Time.realtimeSinceStartup > tbMendLog) { tbMendLog = Time.realtimeSinceStartup + 10f; Log("TEST BATTLE: " + x.Name + " mended (your side stands)"); TestSeen("key:own_mended"); }
            }
        }
    }
    static float tbRefillLog;
    static void TestRefill(MissionManager mm)
    {
        foreach (UnitController u in mm.GetMyAliveUnits())
        {
            if (u == null || u.unit == null) continue;
            Unit x = u.unit;
            if (x.CurrentOffensePoints < x.OffensePoints || x.CurrentStrategyPoints < x.StrategyPoints)
            {
                x.ResetPoints();
                if (Time.realtimeSinceStartup > tbRefillLog) { tbRefillLog = Time.realtimeSinceStartup + 10f; TestSeen("key:points_refilled"); }
            }
        }
    }
    public static bool IsTestDummy(Unit u)
    {
        try { if (u != null && u.Enchantments != null) foreach (Enchantment e in u.Enchantments) if (e != null && (int)e.Id == TEST_DUMMY_ENCHANT) return true; } catch { }
        return false;
    }
    // durable foes carry the Test Dummy state and stand at full wounds at every change of turn
    static void TestFoesFresh(MissionManager mm)
    {
        bool any = false;
        foreach (UnitController f in mm.GetAllAliveUnits())
        {
            if (f == null || f.unit == null || f.IsPlayed() || f.unit.Status == UnitStateId.OUT_OF_ACTION) continue;
            bool has = false;
            if (f.unit.Enchantments != null) foreach (Enchantment e in f.unit.Enchantments) if (e != null && (int)e.Id == TEST_DUMMY_ENCHANT) has = true;
            if (tbDurable)
            {
                if (!has) { f.unit.AddEnchantment((EnchantmentId)TEST_DUMMY_ENCHANT, f.unit, false); any = true; }
                if (f.unit.CurrentWound < f.unit.GetAttribute(AttributeId.WOUND)) f.unit.CurrentWound = f.unit.GetAttribute(AttributeId.WOUND);
            }
            else if (has)
            {
                f.unit.RemoveEnchantments((EnchantmentId)TEST_DUMMY_ENCHANT);
                if (f.unit.CurrentWound > f.unit.GetAttribute(AttributeId.WOUND)) f.unit.CurrentWound = f.unit.GetAttribute(AttributeId.WOUND);
            }
        }
        if (any) { Log("TEST BATTLE: foes made durable"); TestSeen("key:dummy_applied"); }
    }
    // v374: for the felling tests (chronicle lines, deeds): durable off and every foe down to 1 wound, so any blow fells
    static void TestFoesFrail(MissionManager mm)
    {
        try
        {
            tbDurable = false; TestFoesFresh(mm); int n = 0;
            foreach (UnitController f in mm.GetAllAliveUnits())
            {
                if (f == null || f.unit == null || f.IsPlayed() || f.unit.Status == UnitStateId.OUT_OF_ACTION) continue;
                f.unit.CurrentWound = 1; n++;
            }
            Log("TEST BATTLE: " + n + " foes down to 1 wound (durable off)"); TestSeen("foes_frail");
        }
        catch (Exception e) { Log("test frail: " + e.Message); }
    }
    // every foe set down in a ring 4-9 m from the unit being played (or your first unit), facing it
    static void TestGather(MissionManager mm)
    {
        try
        {
            UnitController a = mm.GetCurrentUnit();
            if (a == null || !a.IsPlayed()) { List<UnitController> mine = mm.GetMyAliveUnits(); a = mine != null && mine.Count > 0 ? mine[0] : null; }
            if (a == null) return;
            Vector3 c = a.transform.position; int placed = 0, i = 0;
            // v329: only a half-ring in front of him (it was a full ring: with a dozen foes their melee circles walled him in)
            Vector3 fw = a.transform.forward; fw.y = 0f; float baseAng = fw.sqrMagnitude > 0.01f ? Mathf.Atan2(fw.z, fw.x) : 0f;
            int roamers = 0;
            foreach (UnitController f in mm.GetAllAliveUnits())
            {
                if (f == null || f.unit == null || f.IsPlayed() || f.unit.Status == UnitStateId.OUT_OF_ACTION) continue;
                // v405: the wandering monster stays where the game set it down (it was brought into the foes' half-ring)
                try { WarbandController wc = f.GetWarband(); if (wc != null && wc.deploymentId == DeploymentId.ROAMING) { roamers++; continue; } } catch { }
                bool ok = false;
                for (int tries = 0; tries < 24 && !ok; tries++, i++)
                {
                    float ang = baseAng + ((i % 9) - 4) * 0.38f, r = 4f + ((i / 9) % 4) * 1.8f;
                    Vector3 p = c + new Vector3(Mathf.Cos(ang) * r, 1.5f, Mathf.Sin(ang) * r);
                    if (!SnapGround(ref p) || Mathf.Abs(p.y - c.y) > 2.5f || !mm.IsOnNavmesh(p) || Occupied(mm, f, p)) continue;
                    Vector3 d = c - p; d.y = 0f;
                    Leap(mm, f, p, d.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d) : f.transform.rotation);
                    ok = true; placed++;
                }
            }
            Log("TEST BATTLE: " + placed + " foes brought to " + a.unit.Name + (roamers > 0 ? "; the wandering monster left where it was set down" : ""));
            if (roamers > 0) TestSeen("key:roamer_left");
            toast = placed + " foes brought to " + a.unit.Name + "."; toastUntil = Time.realtimeSinceStartup + 3f;
            if (placed > 0)
            {
                TestSeen("key:foes_gathered");
                // v272: every melee circle redrawn where the foes now stand, so the unit in play can engage them
                try { UnitController cur = mm.GetCurrentUnit(); mm.SetCombatCircles(cur, null); if (cur != null) cur.CheckEngaged(true); } catch (Exception e) { Log("gather circles: " + e.Message); }
                Log("TEST BATTLE: melee circles redrawn around the gathered foes");
            }
        }
        catch (Exception e) { Debug.LogError("[Personae] test gather: " + e); }
    }
    // v329: a test battle loaded from a save already has its foes gathered: then they are not brought in a second time
    static bool FoesAlreadyNear(MissionManager mm, UnitController a)
    {
        try
        {
            int near = 0;
            foreach (UnitController f in mm.GetAllAliveUnits())
                if (f != null && f.unit != null && !f.IsPlayed() && f.unit.Status != UnitStateId.OUT_OF_ACTION && (f.transform.position - a.transform.position).sqrMagnitude < 14f * 14f) near++;
            if (near >= 3) { Log("TEST BATTLE: " + near + " foes already near " + a.unit.Name + " (a loaded battle?), not brought again (F10 still does)"); TestSeen("key:gather_skipped"); return true; }
        }
        catch (Exception e) { Log("foes near: " + e.Message); }
        return false;
    }
    // SpellCasting.Enter (hook 71): your spells land; on request the next one slips
    public static bool TestSpellRoll(bool roll, UnitController caster)
    {
        try
        {
            if (!TestBattle || caster == null || !caster.IsPlayed()) return roll;
            if (tbMiscastNext) { tbMiscastNext = false; Log("TEST BATTLE: spell made to slip"); TestSeen("key:forced_miscast"); return false; }
            return tbSure ? true : roll;
        }
        catch { return roll; }
    }

    // ---- drawing ----
    static GUIStyle tsBox, tsItem, tsHead, tsToast; static Texture2D tsBack;
    public static void TestGUI()
    {
        try
        {
            if (tsBox == null)
            {
                tsBox = new GUIStyle(GUI.skin.box); tsBox.normal.textColor = Color.white;
                tsItem = new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 13, richText = true };
                tsHead = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, richText = true };
                tsToast = new GUIStyle(GUI.skin.box) { fontSize = 15, wordWrap = true, richText = true }; tsToast.normal.textColor = new Color(1f, 0.85f, 0.35f);
            }
            // v258: the whole panel scales with the screen (it was drawn at fixed pixel sizes, tiny on big screens)
            float sc = Mathf.Max(1f, Screen.height / 800f), SW = Screen.width / sc, SH = Screen.height / sc;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(sc, sc, 1f));
            if (capHidden) return;   // v263: clean frame for screenshots
            if (toast != null && Time.realtimeSinceStartup < toastUntil) GUI.Box(new Rect(SW / 2 - 330, 8, 660, 34), toast, tsToast);
            if (!testShow) return;
            PanelCursor();
            float w = Mathf.Min(560f, SW * 0.45f), h = SH - 90;
            panelScreen = new Rect(10 * sc, 60 * sc, w * sc, h * sc);   // v264: where the panel sits, in screen pixels
            // v260: a solid backing (the see-through box let the sheet underneath bleed into the list)
            if (tsBack == null) { tsBack = new Texture2D(1, 1); tsBack.SetPixel(0, 0, new Color(0.05f, 0.05f, 0.06f, 1f)); tsBack.Apply(); }
            GUI.DrawTexture(new Rect(10, 60, w, h), tsBack);
            GUILayout.BeginArea(new Rect(20, 66, w - 20, h - 12));
            if (tests == null) { GUILayout.Label("No test list (developer edition only). F9 closes.", tsHead); GUILayout.EndArea(); return; }
            int open = 0, fired = 0, pass = 0, fail = 0;
            foreach (TestItem t in tests) { if (t.status == 1) pass++; else if (t.status == 2) fail++; else if (t.status == 3) fired++; else open++; }
            GUILayout.Label("Open tests   " + open + " open · <color=#7fdc6a>" + (pass + fired) + " passed</color> (" + fired + " by themselves) · <color=#ff6a5a>" + fail + " failed</color>   (F9 closes)", tsHead);
            if (TestBattle && InBattle())
            {
                GUILayout.BeginHorizontal();
                tbFree = GUILayout.Toggle(tbFree, " Free actions"); tbSure = GUILayout.Toggle(tbSure, " Spells land");
                bool d = GUILayout.Toggle(tbDurable, " Durable foes"); if (d != tbDurable) { tbDurable = d; TestFoesFresh(PandoraSingleton<MissionManager>.Instance); }
                tbHold = GUILayout.Toggle(tbHold, " Foes hold");
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();   // v389: second row, the first ran off the panel
                tbMine = GUILayout.Toggle(tbMine, " Your side stands");
                tbFoesHit = GUILayout.Toggle(tbFoesHit, " Foes always hit");
                tbMineHit = GUILayout.Toggle(tbMineHit, " Your side always hits");
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Bring foes here (F10)")) TestGather(PandoraSingleton<MissionManager>.Instance);
                if (GUILayout.Button(tbMiscastNext ? "Next spell slips: armed" : "Next spell miscasts")) tbMiscastNext = !tbMiscastNext;
                if (GUILayout.Button("Foes at 1 wound")) TestFoesFrail(PandoraSingleton<MissionManager>.Instance);
                GUILayout.EndHorizontal();
                // v389: the Snikch part / blade diagnostics (hilt black blocks, fixed in v388) are off the panel
            }
            else if (TestBattle)
            {
                GUILayout.Label("Test battle is on: its controls show here in battle.", tsItem);
                // v254: every one of your Personae at one tier, in either mode (the test save's warband, or any)
                string cur = TestTier ?? "auto";
                GUILayout.Label("Your Personae's tier: <b>" + TierLabel(cur) + "</b>", tsItem);
                GUILayout.BeginHorizontal();
                foreach (string t in new[] { "auto", "pf1", "pf2", "pf3", "pf4", "lite1", "lite2" })
                    if (GUILayout.Button(t == cur ? "[" + TierLabel(t) + "]" : TierLabel(t))) TestPickTier(t);
                GUILayout.EndHorizontal();
            }
            // v255: revitalize the warband you have open in the hideout (your own playthrough or any): every lasting injury
            // healed, nobody recovering, the save written by the game itself. Chronicle scars (history) stay.
            if (!InBattle() && PandoraSingleton<HideoutManager>.Exists())
            {
                bool armed = Time.realtimeSinceStartup < reviveArmedUntil;
                if (GUILayout.Button(armed ? "Click again: revitalize this warband now" : "Revitalize warband (heal every injury, nobody recovering)")) { if (armed) { reviveArmedUntil = 0f; TestRevitalize(); } else reviveArmedUntil = Time.realtimeSinceStartup + 4f; }
            }
            // v257: main menu: a fresh Test Warband into the game's last save slot, written by the game itself through Steam
            if (TestBattle && !InBattle() && !PandoraSingleton<HideoutManager>.Exists())
            {
                bool armed = Time.realtimeSinceStartup < freshArmedUntil;
                if (GUILayout.Button(armed ? "Click again: overwrite the last slot with a fresh Test Warband" : "Fresh Test Warband into the last save slot")) { if (armed) { freshArmedUntil = 0f; TestWriteSave(true); } else freshArmedUntil = Time.realtimeSinceStartup + 4f; }
            }
            // v265: everything about this session in one file, to send in one go
            if (GUILayout.Button("Write session report now (also written when the game closes)")) { WriteSessionReport("from the F9 panel"); toast = "Session report saved: StreamingAssets\\DramatisPersonae\\session_report.txt"; toastUntil = Time.realtimeSinceStartup + 4f; }
            testHidePassed = GUILayout.Toggle(testHidePassed, " Hide passed");
            // v326: one short line per test; click it to read the whole check and mark it. Tests whose check fires pass by
            // themselves and leave the list (the latest few stay named here, click one to undo).
            if (testHidePassed && testRecent.Count > 0)
            {
                // v377: these are already passed, nothing to do; clicking one only asks whether to undo it
                GUILayout.Label("<color=#7fdc6a>Passed by themselves just now</color> (already counted as passed, nothing to do):", tsItem);
                foreach (TestItem t in testRecent.ToArray())
                {
                    if (GUILayout.Button("<color=#7fdc6a>AUTO</color>   " + t.group + ": " + Head(t.text), tsItem)) testUndoId = testUndoId == t.id ? null : t.id;
                    if (testUndoId == t.id)
                    {
                        GUILayout.BeginHorizontal();
                        if (GUILayout.Button("<color=#7fdc6a>Keep as passed</color>")) { testRecent.Remove(t); testUndoId = null; TestSave(); }
                        if (GUILayout.Button("<color=#ff6a5a>It looked wrong: reopen</color>")) { testRecent.Remove(t); t.status = 0; testOpenId = t.id; testUndoId = null; TestSave(); }
                        GUILayout.EndHorizontal();
                    }
                }
            }
            GUILayout.Label("Click a test to read it and mark PASS or FAIL.", tsItem);
            testScroll = GUILayout.BeginScrollView(testScroll);
            string grp = null;
            for (int pass2 = 0; pass2 < 2; pass2++)   // failed ones first, then the rest in list order
            foreach (TestItem t in tests)
            {
                if ((pass2 == 0) != (t.status == 2)) continue;
                if (testHidePassed && (t.status == 1 || t.status == 3)) continue;
                if (t.group != grp) { grp = t.group; GUILayout.Label(grp, tsHead); }
                string tag = t.status == 1 ? "<color=#7fdc6a>PASS</color>" : t.status == 2 ? "<color=#ff6a5a>FAIL</color>" : t.status == 3 ? "<color=#7fdc6a>AUTO</color>" : "<color=#aaaaaa>open</color>";
                bool isOpen = testOpenId == t.id;
                if (GUILayout.Button((isOpen ? "v " : "> ") + tag + "   " + (isOpen ? t.text : Head(t.text)), tsItem)) testOpenId = isOpen ? null : t.id;
                if (isOpen)
                {
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("<color=#7fdc6a>PASS</color>")) { t.status = 1; testOpenId = null; testRecent.Remove(t); TestSave(); }
                    if (GUILayout.Button("<color=#ff6a5a>FAIL</color>")) { t.status = 2; testOpenId = null; testRecent.Remove(t); TestSave(); }
                    if (GUILayout.Button("Open")) { t.status = 0; testRecent.Remove(t); TestSave(); }
                    GUILayout.EndHorizontal();
                }
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
        catch (Exception e) { if (!tsFailed) Debug.LogError("[Personae] test overlay: " + e); tsFailed = true; }
        finally { GUI.matrix = Matrix4x4.identity; }
    }
    static bool tsFailed; static float reviveArmedUntil, freshArmedUntil;
    static string testOpenId; static List<TestItem> testRecent = new List<TestItem>();
    // v330: the opening words of the check, cut at a word (the part before the first colon alone was often just "Same" or "Sheet")
    static string Head(string s) { if (s.Length <= 95) return s; int cut = s.LastIndexOf(' ', 95); if (cut < 50) cut = 95; return s.Substring(0, cut).TrimEnd(',', ';', ':', ' ') + "..."; }

    // v264: the panel is drawn with Unity's immediate GUI, which does not stop the game's own buttons (or its camera and
    // battle input) from taking the same click. While the mouse is over the open panel, and only then, the game's button
    // handling and its input are paused; they come back the moment the mouse leaves or the panel closes.
    static Rect panelScreen; static bool panelBlocking, inputWasActive;
    // v265: the EventSystem itself is never switched off (that left EventSystem.current empty and the game's sheet
    // scrolling threw every frame); only its input modules pause, so nothing reaches the game's buttons.
    static List<UnityEngine.EventSystems.BaseInputModule> blockedMods = new List<UnityEngine.EventSystems.BaseInputModule>();
    static void PanelBlocksClicks()
    {
        bool over = false;
        try
        {
            Vector3 mp = Input.mousePosition;
            // v265: in battle the open panel holds the mouse the whole time (the battle camera otherwise takes it)
            over = testShow && !capHidden && panelScreen.width > 0 && (InBattle() || panelScreen.Contains(new Vector2(mp.x, Screen.height - mp.y)));
        }
        catch { }
        if (over == panelBlocking) return;
        panelBlocking = over;
        try
        {
            if (over)
            {
                blockedMods.Clear();
                UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
                if (es != null)
                    foreach (UnityEngine.EventSystems.BaseInputModule m in es.GetComponents<UnityEngine.EventSystems.BaseInputModule>())
                        if (m != null && m.enabled) { m.enabled = false; blockedMods.Add(m); }
                if (PandoraSingleton<PandoraInput>.Exists()) { inputWasActive = PandoraSingleton<PandoraInput>.Instance.IsActive; if (inputWasActive) PandoraSingleton<PandoraInput>.Instance.SetActive(false); }
            }
            else
            {
                foreach (UnityEngine.EventSystems.BaseInputModule m in blockedMods) if (m != null) m.enabled = true;
                blockedMods.Clear();
                if (inputWasActive && PandoraSingleton<PandoraInput>.Exists()) PandoraSingleton<PandoraInput>.Instance.SetActive(true);
                inputWasActive = false;
                CursorBack();
            }
        }
        catch (Exception e) { Debug.LogError("[Personae] panel click guard: " + e); }
    }

    // v265: in battle the game locks and hides the mouse for its camera, so the panel could be seen but never reached.
    // While the panel is open in battle the mouse is freed (every frame, as the game keeps taking it back); F9 closes the
    // panel and hands the mouse and the camera back to the game.
    static bool cursorFreed;
    public static void PanelCursor()
    {
        try
        {
            if (panelBlocking && InBattle())
            {
                if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
                if (!Cursor.visible) Cursor.visible = true;
                if (!cursorFreed) { cursorFreed = true; TestSeen("key:panel_cursor"); }
            }
        }
        catch { }
    }
    static void CursorBack()
    {
        if (!cursorFreed) return;
        cursorFreed = false;
        try
        {
            bool show = true;
            if (PandoraSingleton<PandoraInput>.Exists())
            {
                var f = typeof(PandoraInput).GetField("showCursor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                if (f != null) show = (bool)f.GetValue(PandoraSingleton<PandoraInput>.Instance);
            }
            Cursor.lockState = show ? CursorLockMode.None : CursorLockMode.Locked; Cursor.visible = show;
        }
        catch { }
    }

    // v257: the game sees saves only through Steam's cloud storage, which knows only files written through it, so a save
    // copied into the folder by hand never shows. The test warband ships in the mod folder and is written here by the game
    // itself: once on its own at the main menu if the last slot is empty, and again on demand (F9 at the main menu).
    static bool testSaveTried;
    public static void TestSaveAtMenu()
    {
        if (testSaveTried || !TestBattle) return; testSaveTried = true;
        TestWriteSave(false);
    }
    static void TestWriteSave(bool force)
    {
        try
        {
            string src = PersonaDir + "test_warband.sg";
            if (!System.IO.File.Exists(src)) { Log("test warband: no test_warband.sg in the mod folder"); return; }
            SaveManager sm = PandoraSingleton<GameManager>.Instance.Save;
            int slot = sm.MaxSaveGames - 1;
            string name = string.Format("savegame{0}.sg", slot);
            Hephaestus h = PandoraSingleton<Hephaestus>.Instance;
            if (!force && h.FileExists(name)) { Log("test warband: slot " + slot + " already holds a save, left as it is"); return; }
            byte[] data = System.IO.File.ReadAllBytes(src);
            h.FileWrite(name, data, ok =>
            {
                try { typeof(SaveManager).GetField("dataLoaded", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(sm, false); } catch { }
                toast = ok ? "Test Warband is in the last save slot (" + (slot + 1) + " of " + sm.MaxSaveGames + "): Load Campaign." : "Could not write the Test Warband save.";
                toastUntil = Time.realtimeSinceStartup + 6f;
                Log("test warband: written to " + name + (ok ? "" : " FAILED"));
                if (ok) TestSeen("key:testsave_written");
            });
        }
        catch (Exception e) { Debug.LogError("[Personae] test warband save: " + e); }
    }
    static void TestRevitalize()
    {
        int healed = 0; var names = new List<string>();
        try
        {
            HideoutManager hm = PandoraSingleton<HideoutManager>.Instance;
            if (hm == null || hm.WarbandCtrlr == null) return;
            foreach (Unit u in hm.WarbandCtrlr.Units)
            {
                if (u == null || u.UnitSave == null) continue;
                UnitSave us = u.UnitSave;
                // v275: the game's ClearInjuries leaves the untreated-wound death roll it had booked in the unit's history,
                // and with the injury date reset that roll is certain death when its day comes. Those booked rolls (and
                // the recovery dates) go too; a unit that carries only such a roll, from an older revitalize, counts as hurt.
                int today = hm.Date != null ? hm.Date.CurrentDate : 0;
                var booked = new List<Tuple<int, EventLogger.LogEvent, int>>();
                if (u.Logger != null && u.Logger.history != null)
                    foreach (var h in u.Logger.history)
                        if (h.Item1 >= today && (h.Item2 == EventLogger.LogEvent.NO_TREATMENT || h.Item2 == EventLogger.LogEvent.RECOVERY)) booked.Add(h);
                bool hurt = (u.Injuries != null && u.Injuries.Count > 0) || (us.injuries != null && us.injuries.Count > 0) || us.injuredTime != 0 || us.lastInjuryDate != 0
                    || booked.Exists(h => h.Item2 == EventLogger.LogEvent.NO_TREATMENT);
                if (!hurt) continue;
                u.ClearInjuries();
                us.injuryPaid = true;   // v390: the game's ClearInjuries leaves him owing treatment with no injury: paying then crashes
                foreach (var h in booked) u.Logger.RemoveHistory(h);
                if (booked.Count > 0) Log("REVITALIZE: " + u.Name + ": " + booked.Count + " booked untreated-wound/recovery event(s) removed");
                try { u.UpdateAttributes(); } catch { }
                healed++; names.Add(u.Name);
            }
            hm.SaveChanges();
            Log("REVITALIZE: " + healed + " healed (" + string.Join(", ", names.ToArray()) + "), warband saved");
            toast = healed > 0 ? "Revitalized: " + healed + " healed (" + string.Join(", ", names.ToArray()) + "). Saved. Reopen the warband screen to see it." : "Nobody in this warband is injured or recovering. Saved.";
            toastUntil = Time.realtimeSinceStartup + 6f;
            TestSeen("key:revitalized");
        }
        catch (Exception e) { Debug.LogError("[Personae] revitalize: " + e); toast = "Revitalize failed: see output_log.txt"; toastUntil = Time.realtimeSinceStartup + 5f; }
    }
    static string TierLabel(string t) { return t == "auto" ? "Auto (by level)" : t.StartsWith("pf") ? "PF " + t.Substring(2) : "Lite " + t.Substring(4); }
    static void TestPickTier(string t)
    {
        SetTestTier(t);
        int n = 0;
        try
        {
            if (PandoraSingleton<HideoutManager>.Exists() && PandoraSingleton<HideoutManager>.Instance.WarbandCtrlr != null)
                foreach (Unit u in PandoraSingleton<HideoutManager>.Instance.WarbandCtrlr.Units) if (u != null && IsPersona(u)) { PersonaSyncLive(u); n++; }
        }
        catch (Exception e) { Log("test tier resync: " + e.Message); }
        toast = n > 0 ? n + " Personae now at " + TierLabel(t) + " (pick another warrior and back to refresh the sheet)." : "Tier set to " + TierLabel(t) + ": it applies when the warband is next loaded.";
        toastUntil = Time.realtimeSinceStartup + 4f;
        TestSeen("key:tier_" + t);
    }
}
