using BepInEx.Logging;
using HarmonyLib;
using LethalLevelLoader;
using System;
using System.Reflection;

namespace CEGACompany
{
    internal static class ItemMatchingFix
    {
        private static ManualLogSource log;

        internal static void Install(Harmony harmony, ManualLogSource logger)
        {
            log = logger;
            Type itemConfig = PatchTarget.RequireType("JKConfig.ContentCfg.ItemContentConfig");
            PatchTarget.RequireType("LethalLevelLoader.ExtendedItem");
            PatchTarget.Apply(harmony, typeof(ItemMatchingFix), PatchTarget.RequireMethod(itemConfig, "LoadCfg"), "EnsureMatchingProperties");
        }

        private static void EnsureMatchingProperties(object __instance)
        {
            FieldInfo field = AccessTools.Field(__instance.GetType(), "Content");
            ExtendedItem content = field == null ? null : field.GetValue(__instance) as ExtendedItem;
            if (content == null || content.LevelMatchingProperties != null) return;
            content.LevelMatchingProperties = LevelMatchingProperties.Create(content);
            log.LogInfo("Created missing level matching data for item: " + content.name);
        }
    }
}
