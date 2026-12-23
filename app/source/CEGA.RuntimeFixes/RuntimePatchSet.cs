using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace CEGACompany
{
    internal sealed class RuntimePatchSet : IDisposable
    {
        private readonly ConfigFile config;
        private readonly ManualLogSource log;
        private readonly Stack<Action> cleanup = new Stack<Action>();

        internal RuntimePatchSet(ConfigFile config, ManualLogSource log)
        {
            this.config = config;
            this.log = log;
        }

        internal void Register(string section, string key, string description, Action<Harmony> install, Action shutdown = null, bool configurable = true)
        {
            string name = section + "." + key;
            if (configurable && !config.Bind(section, key, true, description + " Restart the game after changing this setting.").Value)
            {
                log.LogInfo(name + " disabled by configuration.");
                return;
            }

            // An incompatible target must roll back only the patches for this option.
            var harmony = new Harmony(RuntimeFixes.PluginId + "." + name);
            try
            {
                install(harmony);
                cleanup.Push(() => Remove(name, harmony, shutdown));
                log.LogDebug(name + " enabled.");
            }
            catch (Exception error)
            {
                Remove(name, harmony, shutdown);
                log.LogWarning(name + " could not be installed: " + error);
            }
        }

        private void Remove(string name, Harmony harmony, Action shutdown)
        {
            try { harmony.UnpatchSelf(); }
            catch (Exception error) { log.LogError(name + " could not remove patches: " + error); }
            try { if (shutdown != null) shutdown(); }
            catch (Exception error) { log.LogError(name + " could not clean up: " + error); }
        }

        public void Dispose()
        {
            while (cleanup.Count > 0) cleanup.Pop()();
        }
    }
}
