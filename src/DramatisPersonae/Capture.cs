// v263: developer edition only (it rides on the test overlay): tools for screenshots and video.
//   F11  hide / show every piece of interface (game menus, combat log, our panels) for clean shots
//   F7   screenshot into Pictures\\Dramatis Personae captures (a reinstall never touches it) (Shift+F7: twice the screen resolution; F12 stays Steam's own)
//   F8   slow motion (35% speed) on / off, for spell effects and the Shadow Stab
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    static bool capHidden, capSlow;
    static readonly List<Canvas> capCanvases = new List<Canvas>();

    static void CaptureKeys()
    {
        if (Input.GetKeyDown(KeyCode.F11)) CaptureHideUI(!capHidden);
        if (Input.GetKeyDown(KeyCode.F7)) CaptureShot(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? 2 : 1);
        if (Input.GetKeyDown(KeyCode.F8))
        {
            capSlow = !capSlow; Time.timeScale = capSlow ? 0.35f : 1f;
            if (!capHidden) { toast = capSlow ? "Slow motion on (F8 again: normal speed)." : "Normal speed."; toastUntil = Time.realtimeSinceStartup + 2.5f; }
            Log("capture: slow motion " + (capSlow ? "on" : "off"));
        }
        // the game builds new menus all the time: keep them hidden while F11 is on
        if (capHidden && Time.frameCount % 15 == 0) CaptureHideUI(true);
    }

    static void CaptureHideUI(bool hide)
    {
        try
        {
            if (hide)
            {
                foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                    if (c != null && c.enabled && c.isRootCanvas) { c.enabled = false; capCanvases.Add(c); }
                if (!capHidden) { testShow = false; Log("capture: interface hidden"); }
            }
            else
            {
                foreach (Canvas c in capCanvases) if (c != null) c.enabled = true;
                capCanvases.Clear(); Log("capture: interface shown");
            }
            capHidden = hide;
        }
        catch (Exception e) { Debug.LogError("[Personae] capture ui: " + e); }
    }

    static void CaptureShot(int super)
    {
        try
        {
            string pics = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            if (string.IsNullOrEmpty(pics)) pics = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
            string dir = System.IO.Path.Combine(pics, "Dramatis Personae captures") + "/";
            System.IO.Directory.CreateDirectory(dir);
            string f = dir + "dp_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss-fff") + (super > 1 ? "_2x" : "") + ".png";
            Application.CaptureScreenshot(f, super);
            Log("capture: " + f);
            if (!capHidden) { toast = "Screenshot saved: Pictures\\Dramatis Personae captures."; toastUntil = Time.realtimeSinceStartup + 2f; }
        }
        catch (Exception e) { Debug.LogError("[Personae] capture shot: " + e); }
    }
}
