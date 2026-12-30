using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;

namespace CEGACompany
{
    [BepInPlugin("cega.company.russianfont", "CEGA Russian Font", "1.0.13")]
    [BepInDependency("gravydevsupreme.xunity.autotranslator", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency("com.y4ngz.company", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class RussianFont : BaseUnityPlugin
    {
        private const string Characters = "Cat()АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя«»—…";
        private const int Size = 1024;
        private const int Padding = 6;
        private const GlyphRenderMode RenderMode = GlyphRenderMode.SDFAA;
        private TMP_FontAsset fallback;
        private Texture2D atlas;
        private Material material;
        private List<TMP_FontAsset> registeredFonts;
        private Harmony contracts;
        private Harmony scanGuard;
        private Harmony atlasDiagnostics;
        private Harmony interfaceText;
        private Harmony scanFont;

        private void Awake()
        {
            atlasDiagnostics = new Harmony("cega.company.fontatlasdiagnostics");
            try { FontAtlasDiagnostics.Install(atlasDiagnostics, Logger); }
            catch (Exception error)
            {
                atlasDiagnostics.UnpatchSelf();
                Logger.LogWarning("Could not instrument the TextMeshPro atlas warning: " + error.Message);
            }
            scanGuard = new Harmony("cega.company.scantextguard");
            ScanTextGuard.Install(scanGuard, Logger);
            interfaceText = new Harmony("cega.company.interfacetext");
            InterfaceText.Install(interfaceText, Logger);
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("com.y4ngz.company")) return;
            contracts = new Harmony("cega.company.contracttext");
            ContractText.Install(contracts, Logger);
        }

        private IEnumerator Start()
        {
            yield return null;
            try
            {
                RegisterFallback();
                scanFont = new Harmony("cega.company.scanfont");
                try { ScanFont.Install(scanFont, fallback, Logger); }
                catch (Exception error)
                {
                    scanFont.UnpatchSelf();
                    Logger.LogWarning("Could not install scan label font: " + error.Message);
                }
                Logger.LogInfo("Cyrillic TextMeshPro fallback registered.");
            }
            catch (Exception error)
            {
                DisposeFont();
                Logger.LogError("Could not install Cyrillic fallback: " + error);
            }
        }

        private void RegisterFallback()
        {
            FontEngine.InitializeFontEngine();
            string fonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            if (FontEngine.LoadFontFace(Path.Combine(fonts, "arial.ttf"), 64) != FontEngineError.Success &&
                FontEngine.LoadFontFace(Path.Combine(fonts, "segoeui.ttf"), 64) != FontEngineError.Success)
                throw new InvalidOperationException("Windows Arial and Segoe UI could not be loaded by TextCore.");

            FaceInfo face = FontEngine.GetFaceInfo();
            var indexes = new Dictionary<uint, uint>();
            var uniqueGlyphs = new HashSet<uint>();
            foreach (char character in Characters)
            {
                uint index;
                if (!FontEngine.TryGetGlyphIndex(character, out index))
                    throw new InvalidOperationException("Missing Cyrillic glyph U+" + ((int)character).ToString("X4"));
                indexes.Add(character, index);
                uniqueGlyphs.Add(index);
            }

            atlas = new Texture2D(Size, Size, TextureFormat.Alpha8, false);
            atlas.name = "CEGA Cyrillic Atlas";
            atlas.LoadRawTextureData(new byte[Size * Size]);
            atlas.Apply(false);

            // This TextMeshPro release can populate a dynamic atlas only from a
            // Unity Font object. Build a static atlas from the system font file.
            MethodInfo addGlyphs = typeof(FontEngine).GetMethod("TryAddGlyphsToTexture",
                BindingFlags.Static | BindingFlags.NonPublic, null,
                new[] { typeof(List<uint>), typeof(int), typeof(GlyphPackingMode), typeof(List<GlyphRect>),
                    typeof(List<GlyphRect>), typeof(GlyphRenderMode), typeof(Texture2D), typeof(Glyph[]).MakeByRefType() }, null);
            if (addGlyphs == null) throw new MissingMethodException("TextCore glyph packing API");
            object[] args = { new List<uint>(uniqueGlyphs), Padding, GlyphPackingMode.BestShortSideFit,
                new List<GlyphRect> { new GlyphRect(0, 0, Size - 1, Size - 1) },
                new List<GlyphRect>(), RenderMode, atlas, null };
            if (!(bool)addGlyphs.Invoke(null, args)) throw new InvalidOperationException("Cyrillic atlas packing failed.");
            atlas.Apply(false, true);

            Shader shader = Shader.Find("TextMeshPro/Mobile/Distance Field");
            if (shader == null) shader = Shader.Find("TextMeshPro/Distance Field");
            if (shader == null) throw new InvalidOperationException("TextMeshPro distance-field shader is unavailable.");
            material = new Material(shader);
            material.SetTexture(ShaderUtilities.ID_MainTex, atlas);
            material.SetFloat(ShaderUtilities.ID_TextureWidth, Size);
            material.SetFloat(ShaderUtilities.ID_TextureHeight, Size);
            material.SetFloat(ShaderUtilities.ID_GradientScale, Padding + 1);

            fallback = ScriptableObject.CreateInstance<TMP_FontAsset>();
            fallback.name = "CEGA Cyrillic Fallback";
            fallback.faceInfo = face;
            fallback.atlasPopulationMode = AtlasPopulationMode.Static;
            fallback.atlasTextures = new[] { atlas };
            fallback.material = material;
            SetFontField("m_Version", "1.1.0");
            SetFontField("m_AtlasWidth", Size);
            SetFontField("m_AtlasHeight", Size);
            SetFontField("m_AtlasPadding", Padding);
            SetFontField("m_AtlasRenderMode", RenderMode);

            var glyphs = new Dictionary<uint, Glyph>();
            foreach (Glyph glyph in (Glyph[])args[7])
            {
                if (glyph == null) break;
                fallback.glyphTable.Add(glyph);
                glyphs.Add(glyph.index, glyph);
            }
            foreach (var character in indexes)
                fallback.characterTable.Add(new TMP_Character(character.Key, glyphs[character.Value]));
            fallback.ReadFontAssetDefinition();
            registeredFonts = TMP_Settings.fallbackFontAssets;
            registeredFonts.Add(fallback);
            FontAtlasDiagnostics.SetFallback(fallback);
        }

        private void SetFontField(string name, object value)
        {
            FieldInfo field = typeof(TMP_FontAsset).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null) throw new MissingFieldException(typeof(TMP_FontAsset).FullName, name);
            field.SetValue(fallback, value);
        }

        private void OnDestroy()
        {
            if (atlasDiagnostics != null) atlasDiagnostics.UnpatchSelf();
            if (scanFont != null) scanFont.UnpatchSelf();
            ScanFont.Clear();
            if (scanGuard != null) scanGuard.UnpatchSelf();
            if (contracts != null) contracts.UnpatchSelf();
            DisposeFont();
        }

        private void DisposeFont()
        {
            FontAtlasDiagnostics.SetFallback(null);
            if (registeredFonts != null) registeredFonts.Remove(fallback);
            if (fallback != null) Destroy(fallback);
            if (material != null) Destroy(material);
            if (atlas != null) Destroy(atlas);
            registeredFonts = null;
            fallback = null;
            material = null;
            atlas = null;
        }
    }
}
