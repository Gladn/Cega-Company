using System;
using System.Collections;
using BepInEx;
using TMPro;
using UnityEngine;

namespace CEGACompany
{
    [BepInPlugin("cega.company.russianfont", "CEGA Russian Font", "1.0.0")]
    [BepInDependency("gravydevsupreme.xunity.autotranslator", BepInDependency.DependencyFlags.HardDependency)]
    public sealed class RussianFont : BaseUnityPlugin
    {
        private Font systemFont;
        private TMP_FontAsset fallback;
        private IEnumerator Start()
        {
            yield return null;
            try
            {
                systemFont = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Segoe UI" }, 64);
                if (systemFont == null) throw new InvalidOperationException("No system font available.");
                fallback = TMP_FontAsset.CreateFontAsset(systemFont);
                if (fallback == null) throw new InvalidOperationException("TMP font creation failed.");
                fallback.name = "CEGA Cyrillic Fallback";
                fallback.hideFlags = HideFlags.DontUnloadUnusedAsset;
                systemFont.hideFlags = HideFlags.DontUnloadUnusedAsset;
                bool complete = fallback.TryAddCharacters("АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя«»—", false);
                if (!TMP_Settings.fallbackFontAssets.Contains(fallback)) TMP_Settings.fallbackFontAssets.Add(fallback);
                Logger.LogInfo("Cyrillic fallback registered; preloaded all requested glyphs: " + complete);
            }
            catch (Exception error) { Logger.LogError("Could not install Cyrillic fallback: " + error.Message); }
        }
        private void OnDestroy()
        {
            if (fallback != null) { TMP_Settings.fallbackFontAssets.Remove(fallback); Destroy(fallback); }
            if (systemFont != null) Destroy(systemFont);
        }
    }
}
