using System;
using UnityEngine;

// v185: the Shadow Stab camera. The game's own close-combat camera sometimes framed a wall, with Snikch a sliver at
// the edge and his mark out of view, so the flurry and the tail lunge went unseen. For the length of the stab the
// camera is set side-on to the pair, from whichever side has a clear view, and given back untouched afterwards
// (it is only moved for the render, between Camera.onPreCull and Camera.onPostRender).
public static partial class DramatisPersonae
{
    static UnitController scAtt; static float scT0 = -1f, scTailEnd = -1f; static bool scHooked, scMoved, scamFailed;
    static Vector3 scSavePos, scSideSign; static Quaternion scSaveRot; static Vector3 scPos; static Quaternion scRot; static bool scHave;
    static void StabCamStart(UnitController att)
    {
        if (scamFailed || HasFile(PersonaDir + "disable_stab_camera.txt")) return;
        scAtt = att; scT0 = Time.time; scTailEnd = -1f; scHave = false; scSideSign = Vector3.zero;
        if (!scHooked) { Camera.onPreCull += StabCamPre; Camera.onPostRender += StabCamPost; scHooked = true; }
        Log("stab camera: on");
        // v207: he comes out of the dark: a burst of shadow where he stood unseen
        try { Vector3 p = att.transform.position; Fx("fx_skill_ska_black_hunger_launch_01", p + Vector3.up * 0.9f); Fx("fx_spell_enshrouding_mist_charge_01", p + Vector3.up * 0.5f); } catch { }
    }
    static UnitController StabCamVictim()
    {
        if (stabVictim != null) return stabVictim;
        try { if (scAtt != null && scAtt.defenderCtrlr != null) return scAtt.defenderCtrlr; } catch { }
        try { if (scAtt != null && scAtt.EngagedUnits != null && scAtt.EngagedUnits.Count > 0) return scAtt.EngagedUnits[0]; } catch { }
        return null;
    }
    static bool StabCamActive()
    {
        if (scT0 < 0f || scAtt == null) return false;
        float t = Time.time - scT0;
        if (t > 7f) { scT0 = -1f; return false; }
        if (stabTail == scAtt) scTailEnd = -1f;
        else if (t > 1.0f)
        {   // the tail has gone back (or never came): hold a breath longer, then hand the camera back
            if (scTailEnd < 0f) scTailEnd = Time.time;
            if (Time.time - scTailEnd > 0.5f) { scT0 = -1f; Log("stab camera: off"); return false; }
        }
        return true;
    }
    static void StabCamPre(Camera cam)
    {
        try
        {
            if (cam == null || cam != Camera.main) return;
            bool act = StabCamActive();
            StabShade(act);   // v207
            if (!act) return;
            UnitController v = StabCamVictim(); if (v == null) return;
            Vector3 a = scAtt.transform.position, b = v.transform.position;
            Vector3 mid = (a + b) * 0.5f + Vector3.up * 1.0f, ab = b - a; ab.y = 0f;
            if (ab.sqrMagnitude < 0.01f) ab = scAtt.transform.forward;
            Vector3 side = Vector3.Cross(Vector3.up, ab.normalized);
            float span = Mathf.Max(2.2f, ab.magnitude);
            if (scSideSign == Vector3.zero)
            {   // pick once: the side (and height) with a clear view of both
                Vector3[] tries = { side, -side, side + Vector3.up * 0.8f, -side + Vector3.up * 0.8f, -ab.normalized * 0.6f + side * 0.6f + Vector3.up };
                scSideSign = tries[0];
                foreach (Vector3 d in tries)
                {
                    Vector3 p = mid + d.normalized * (span * 1.35f + 1.2f) + Vector3.up * 0.5f;
                    if (!Physics.Linecast(p, a + Vector3.up * 1.0f, LayerMaskManager.rangeTargetMaskNoChar) && !Physics.Linecast(p, b + Vector3.up * 1.0f, LayerMaskManager.rangeTargetMaskNoChar)) { scSideSign = d; break; }
                }
                Log("stab camera: framing " + scAtt.unit.Name + " and " + v.unit.Name);
            }
            Vector3 want = mid + scSideSign.normalized * (span * 1.35f + 1.2f) + Vector3.up * 0.5f;
            Quaternion look = Quaternion.LookRotation(mid - want);
            if (!scHave) { scPos = want; scRot = look; scHave = true; }
            scPos = Vector3.Lerp(scPos, want, Time.deltaTime * 6f); scRot = Quaternion.Slerp(scRot, look, Time.deltaTime * 6f);
            scSavePos = cam.transform.position; scSaveRot = cam.transform.rotation; scMoved = true;
            cam.transform.position = scPos + ZsShake(); cam.transform.rotation = scRot;   // v276: the jolt of the Scorpion Strike
        }
        catch (Exception e) { scamFailed = true; scT0 = -1f; Debug.LogError("[Personae] stab camera: " + e); }
    }
    static void StabCamPost(Camera cam)
    {
        if (!scMoved || cam == null || cam != Camera.main) return;
        cam.transform.position = scSavePos; cam.transform.rotation = scSaveRot; scMoved = false;
    }
}

// v207: a Shadow Stab must read at a glance as something other than a flurry of blows. For its whole length the world
// closes in: the edges of the screen sink into shadow (under the game's own HUD), and lift again as he melts away.
public static partial class DramatisPersonae
{
    static GameObject shadeGo; static UnityEngine.UI.RawImage shadeImg; static float shadeA; static bool shadeFailed; static Texture2D shadeTex;
    static void StabShade(bool on)
    {
        if (shadeFailed) return;
        try
        {
            if (shadeGo == null)
            {
                if (!on || HasFile(PersonaDir + "disable_stab_shade.txt")) return;
                if (shadeTex == null)
                {
                    const int N = 256; shadeTex = new Texture2D(N, N, TextureFormat.ARGB32, false); shadeTex.wrapMode = TextureWrapMode.Clamp;
                    Color[] px = new Color[N * N];
                    for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                    {
                        float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx * 0.8f + dy * dy * 1.1f);
                        float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.38f, 1.05f, r));
                        px[y * N + x] = new Color(0.02f, 0f, 0.05f, Mathf.Clamp01(0.18f + a * 0.8f));
                    }
                    shadeTex.SetPixels(px); shadeTex.Apply();
                }
                shadeGo = new GameObject("persona_stab_shade");
                Canvas c = shadeGo.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = -100;
                GameObject ig = new GameObject("shade"); ig.transform.SetParent(shadeGo.transform, false);
                shadeImg = ig.AddComponent<UnityEngine.UI.RawImage>(); shadeImg.texture = shadeTex; shadeImg.raycastTarget = false;
                RectTransform rt = shadeImg.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                shadeA = 0f;
                Log("stab shade: ready");
            }
            shadeA = Mathf.MoveTowards(shadeA, on ? 1f : 0f, Time.unscaledDeltaTime * (on ? 3.5f : 1.4f));
            shadeImg.color = new Color(1f, 1f, 1f, shadeA);
            bool show = shadeA > 0.002f;
            if (shadeGo.activeSelf != show) shadeGo.SetActive(show);
        }
        catch (Exception e) { shadeFailed = true; Debug.LogError("[Personae] stab shade: " + e); }
    }
}
