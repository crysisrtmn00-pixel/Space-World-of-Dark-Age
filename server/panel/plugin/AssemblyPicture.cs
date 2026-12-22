// The Assembly window's big picture (user screenshots 2026-12-21: 10x ELS-B03 showed a golden crate, 100x GSP-75 a rocket). It is not a
// picture but a video: AssemblyViewSystem.UpdateInfo (1.1.121 disassembly) splits the first result's lootId at '_' and plays
// ResourcesComponentSystem.LoadVideoClip("Webm/<last part>.webm") on View.VideoPlayerVideoPlayer, setting the clip even when there is none
// (null). The client has videos for its own Assembly results only; the ammunition of our recipes (ELS / GSP / THS / AUS / COS ... see
// data/recipes_added.json) has none, so the player kept the last frame of the item looked at before. A postfix on UpdateInfo: when the
// current result has no video, its own 100x100 picture (IconHelper "Items", through MissingIcons) is drawn into the video's render target
// (or, when the player draws elsewhere, shown in the view's DetailsIconImage, which is hidden again for a result with a video).
using System;
using DarkOrbit;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Video;

namespace OpenOrbit;

static class AssemblyPicture
{
    internal static BepInEx.Logging.ManualLogSource Log;
    static bool iconShownByUs;
    static int said;

    internal static void Apply(Harmony h)
    {
        var m = AccessTools.Method(typeof(AssemblyViewSystem), nameof(AssemblyViewSystem.UpdateInfo), new[] { typeof(AssemblyView) });
        if (m == null)
            throw new MissingMethodException("AssemblyViewSystem.UpdateInfo");
        h.Patch(m, postfix: new HarmonyMethod(typeof(AssemblyPicture), nameof(After)));
    }

    // The title and the description (user screenshots 2026-12-21: "250000x Инфекционные лазерные боеприпасы (x8)" ran past the frame; the
    // recipe of 1000x LCB-10 said "Дает 10 плазмидов."). UpdateInfo writes "<amount>x <result's full name>" and, when the RECIPE has a text
    // of its own (GetTextById(GetItemTextKey(recipe, 4), 2) != ""), GetTranslationByType(recipe, 4), else the result's: our recipes on spare
    // client slots (and world recipes with another result) still had the slot's own text. Those get the result's text; the title shrinks
    // to fit its line (TMP auto size down to 55 % of its size).
    static bool titleFitted;
    static System.Reflection.MethodInfo translate;

    static void Texts(UIAssemblyViewComponent view, AssemblyRecipeModel rec)
    {
        try
        {
            var title = view.AssemblyNameTextMeshProUGUI;
            if (title != null && !titleFitted)
            {
                float size = title.fontSize;
                title.enableWordWrapping = false;
                title.fontSizeMax = size;
                title.fontSizeMin = Mathf.Max(8f, size * 0.55f);
                title.enableAutoSizing = true;
                titleFitted = true;
            }
            string key = rec.LootId;
            if (key == null || !AssemblyRecipes.OtherResult.Contains(key))
                return;
            string loot = rec.FirstOutPutItem()?.LootID;
            var desc = view.AssemblyDescTextMeshProUGUI;
            if (string.IsNullOrEmpty(loot) || desc == null)
                return;
            // GetTranslationByType(string, ReplacementType 4 = the description): the enum lives in darkorbit-protocol.dll, called by reflection
            translate ??= typeof(TextHelper).GetMethod(nameof(TextHelper.GetTranslationByType));
            if (translate == null)
                return;
            var kind = Enum.ToObject(translate.GetParameters()[1].ParameterType, 4);
            string t = translate.Invoke(null, new object[] { loot, kind }) as string;
            if (t == null)
                return;
            desc.text = t.Replace("<br />", "<br>");
            if (said++ < 5)
                Log?.LogInfo($"assembly picture: {key} shows {loot}'s description");
        }
        catch (Exception e)
        {
            if (said++ < 5)
                Log?.LogWarning("assembly texts: " + e.Message);
        }
    }

    static void After(AssemblyView __0)
    {
        try
        {
            var view = __0?.View;
            var rec = __0?._currentRecipe;
            if (view == null || rec == null)
                return;
            Texts(view, rec);
            var vp = view.VideoPlayerVideoPlayer;
            var icon = view.DetailsIconImage;
            if (vp != null && vp.clip != null)
            {
                if (iconShownByUs && icon != null)
                {
                    icon.gameObject.SetActive(false);
                    iconShownByUs = false;
                }
                return;
            }
            string loot = rec.FirstOutPutItem()?.LootID;
            if (string.IsNullOrEmpty(loot))
                return;
            string name = loot.Substring(loot.LastIndexOf('_') + 1) + "_100x100";
            Sprite s = null;
            try { s = IconHelper.LoadIconSprite("Items", name); } catch (Exception) { }
            if (s == null)
                try { s = IconHelper.LoadIconSprite("Items", loot.Substring(loot.LastIndexOf('_') + 1) + "_30x30"); } catch (Exception) { }
            var rt = vp != null && vp.renderMode == VideoRenderMode.RenderTexture ? vp.targetTexture : null;
            if (rt != null)
            {
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                GL.Clear(true, true, Color.clear);
                RenderTexture.active = prev;
                if (s != null && s.texture != null)
                {
                    // the sprite's square (its rect plus the trimmed margins) centred in the target, as the item's video frames show it
                    var tex = s.texture;
                    var r = s.textureRect;
                    float side = Mathf.Max(s.rect.width, s.rect.height);
                    float k = Mathf.Min(rt.width, rt.height) * 0.8f / Mathf.Max(1f, side);
                    float w = r.width * k, hgt = r.height * k;
                    float x = (rt.width - w) / 2f, y = (rt.height - hgt) / 2f;
                    RenderTexture.active = rt;
                    GL.PushMatrix();
                    GL.LoadPixelMatrix(0, rt.width, rt.height, 0);
                    Graphics.DrawTexture(new Rect(x, y, w, hgt), tex,
                        new Rect(r.x / tex.width, r.y / tex.height, r.width / tex.width, r.height / tex.height), 0, 0, 0, 0);
                    GL.PopMatrix();
                    RenderTexture.active = prev;
                }
                if (said++ < 5)
                    Log?.LogInfo($"assembly picture: {loot} has no video, {(s != null ? name : "no picture")} drawn into the video ({rt.width}x{rt.height})");
            }
            else if (icon != null && s != null)
            {
                icon.sprite = s;
                icon.preserveAspect = true;
                icon.gameObject.SetActive(true);
                iconShownByUs = true;
                if (said++ < 5)
                    Log?.LogInfo($"assembly picture: {loot} has no video, {name} shown in DetailsIconImage");
            }
        }
        catch (Exception e)
        {
            if (said++ < 5)
                Log?.LogWarning("assembly picture: " + e.Message);
        }
    }
}
