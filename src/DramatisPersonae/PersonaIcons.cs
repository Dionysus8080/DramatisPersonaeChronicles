// v102: Personae icons. Classes point their icon at themselves (unit/150..154); those sprites are put straight into
// the AssetBundleLoader cache, which every icon load checks first (hire list, roster, battle map, portraits).
// Gold items keep their vanilla 'asset' (it also names the 3D model), so Item.GetIcon is hooked instead:
// textures/item_<original name>.png. All icons are 64x64 white silhouettes like the game's own.
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class DramatisPersonae
{
    static bool unitIconsCached;
    static readonly Dictionary<int, Sprite> itemIcons = new Dictionary<int, Sprite>();

    static Sprite LoadIcon(string file)
    {
        string path = DPRoot + "textures/" + file;
        if (!System.IO.File.Exists(path)) return null;
        Texture2D t = new Texture2D(64, 64, TextureFormat.ARGB32, false);
        t.LoadImage(System.IO.File.ReadAllBytes(path));
        t.name = file; t.wrapMode = TextureWrapMode.Clamp;
        return Sprite.Create(t, new Rect(0f, 0f, t.width, t.height), new Vector2(0.5f, 0.5f));
    }

    // called from PersonaSyncSave (every unit build), cheap once done
    static void PersonaUnitIcons()
    {
        if (unitIconsCached) return;
        try
        {
            if (!PandoraSingleton<AssetBundleLoader>.Exists()) return;
            AssetBundleLoader abl = PandoraSingleton<AssetBundleLoader>.Instance;
            if (abl == null || abl.cache == null) return;
            foreach (KeyValuePair<int, PersonaDef> kv in PERSONAE)
            {
                Sprite s = LoadIcon("unit_" + kv.Value.key + ".png");
                if (s != null) abl.cache["unit/" + kv.Key] = s;
            }
            unitIconsCached = true;
            Log("persona class icons ready"); TestSeen("ic_class");
        }
        catch (Exception e) { unitIconsCached = true; Debug.LogError("[Personae] persona icons failed: " + e); }
    }

    // Item.GetIcon start: non-null = use it
    public static Sprite PersonaItemIcon(Item it)
    {
        try
        {
            if (it == null) return null;
            int b = B((int)it.Id);
            if (!ItemTiered(b)) return null;
            Sprite s;
            if (itemIcons.TryGetValue(b, out s)) return s;
            ItemData d = PandoraSingleton<DataFactory>.Instance.InitData<ItemData>(b);
            s = d != null ? LoadIcon("item_" + d.Name + ".png") : null;
            itemIcons[b] = s;
            return s;
        }
        catch { return null; }
    }
}
