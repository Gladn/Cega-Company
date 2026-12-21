using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace CEGACompany
{
    [BepInPlugin("cega.company.christmas", "CEGA Christmas", "1.0.2")]
    [BepInDependency("daniel.lethalcompany.snowday", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("butterystancakes.lethalcompany.snowyholidaydropship", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("rkadery.ChristmasTreeDecor", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("mrov.WeatherRegistry", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class ChristmasPlugin : BaseUnityPlugin
    {
        const string MessageName = "CEGA.Christmas.v1";
        const string SnowDayGuid = "daniel.lethalcompany.snowday";
        const string DropshipGuid = "butterystancakes.lethalcompany.snowyholidaydropship";
        const string WeatherGuid = "mrov.WeatherRegistry";

        ConfigEntry<string> mode;
        ConfigEntry<bool> decorations;
        ConfigEntry<bool> decorativeSnow;
        ConfigEntry<bool> weatherBoost;
        ConfigEntry<bool> holidayDropship;
        ConfigEntry<bool> holidayMonsters;
        ConfigEntry<bool> holidaySuits;
        ChristmasLatch latch;
        bool announced;
        bool reported;
        float nextApply;
        float nextShopCheck;
        bool shopReported;
        bool snowRemembered;
        bool blizzardRemembered;
        int snowBaseline;
        int blizzardBaseline;
        CustomMessagingManager handled;
        NetworkManager subscribed;
        readonly List<string> noted = new List<string>();

        void Awake()
        {
            mode = Config.Bind("Christmas", "Mode", "Auto", "Auto uses the host computer date, from 1 December through 6 January. On and Off ignore the date. Clients follow the host.");
            decorations = Config.Bind("Christmas", "Decorations", true, "Entrance lights and extra Snow Day decor while the season is on.");
            decorativeSnow = Config.Bind("Christmas", "DecorativeSnow", true, "Decorative snow while the season is on. It stays off during LethalElements snowfall and blizzard.");
            weatherBoost = Config.Bind("Christmas", "WeatherBoost", true, "While the season is on, snowfall weight is 40 and blizzard weight is 15. The previous weights return when the season is off.");
            holidayDropship = Config.Bind("Christmas", "HolidayDropship", true, "Holiday dropship on snowy moons while the season is on. Normal moons stay on the normal dropship.");
            holidayMonsters = Config.Bind("Christmas", "HolidayMonsters", false, "Unused in this pack. Holiday creatures are not installed.");
            holidaySuits = Config.Bind("Christmas", "HolidaySuits", false, "Unused in this pack. Holiday suits are not installed.");
            if (holidayMonsters.Value || holidaySuits.Value) Logger.LogWarning("Holiday monsters and suits are not in this pack. Those switches do nothing.");
            Logger.LogInfo("The Christmas tree stays in the terminal all year. The crew buys it and places it. This pack has no second floor.");
        }

        void Update()
        {
            try { Tick(); }
            catch (Exception ex) { Note("tick", ex.Message); }
        }

        void Tick()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsListening || manager.CustomMessagingManager == null)
            {
                if (subscribed != null)
                {
                    subscribed.OnClientConnectedCallback -= OnClientConnected;
                    subscribed = null;
                }
                announced = false;
                if (latch.Set) latch.End();
                reported = false;
                nextApply = 0f;
                nextShopCheck = 0f;
                shopReported = false;
                return;
            }
            if (!shopReported && Time.unscaledTime >= nextShopCheck)
            {
                nextShopCheck = Time.unscaledTime + 3f;
                shopReported = ReportShop();
            }
            if (handled != manager.CustomMessagingManager)
            {
                manager.CustomMessagingManager.RegisterNamedMessageHandler(MessageName, OnMessage);
                handled = manager.CustomMessagingManager;
            }
            if (manager.IsServer && StartOfRound.Instance != null && !latch.Set)
            {
                DateTime today = DateTime.Now;
                latch.Begin(mode.Value, decorations.Value, decorativeSnow.Value, weatherBoost.Value, holidayDropship.Value, today.Month, today.Day);
                nextApply = 0f;
                nextShopCheck = 0f;
                shopReported = false;
            }
            if (latch.Set && !latch.Applied && Time.unscaledTime >= nextApply)
            {
                nextApply = Time.unscaledTime + 2f;
                latch.Applied = Apply(latch.Choice);
                if (latch.Applied && !reported)
                {
                    Logger.LogInfo(latch.Choice.Active ? "Christmas season latched on for this lobby." : "Christmas season latched off for this lobby.");
                    reported = true;
                }
            }
            if (!manager.IsServer || StartOfRound.Instance == null || !latch.Applied) return;
            if (announced) return;
            if (subscribed != manager)
            {
                if (subscribed != null) subscribed.OnClientConnectedCallback -= OnClientConnected;
                manager.OnClientConnectedCallback += OnClientConnected;
                subscribed = manager;
            }
            Broadcast(manager);
            announced = true;
        }

        // Inspect the initialized terminal once per lobby. Keyword presence alone
        // does not prove that a purchase succeeds.
        bool ReportShop()
        {
            Terminal terminal = UnityEngine.Object.FindObjectOfType<Terminal>();
            if (terminal == null || terminal.terminalNodes == null ||
                terminal.terminalNodes.allKeywords == null ||
                terminal.terminalNodes.allKeywords.Length == 0) return false;

            TerminalKeyword[] keywords = terminal.terminalNodes.allKeywords;
            string[] words = { "chr", "red", "blue", "yellow", "tall" };
            foreach (string word in words)
            {
                int matches = 0;
                int buyLinks = 0;
                foreach (TerminalKeyword keyword in keywords)
                {
                    if (keyword == null || !string.Equals(keyword.word, word, StringComparison.OrdinalIgnoreCase)) continue;
                    matches++;
                    foreach (TerminalKeyword verb in keywords)
                    {
                        if (verb == null || !verb.isVerb || verb.compatibleNouns == null) continue;
                        foreach (CompatibleNoun link in verb.compatibleNouns)
                            if (link != null && link.noun == keyword && link.result != null)
                            {
                                buyLinks++;
                                if (buyLinks <= 4)
                                    Logger.LogInfo("Christmas shop: keyword=" + word + " verb=" + verb.word +
                                        " cost=" + link.result.itemCost + " unlockable=" + link.result.buyUnlockable);
                            }
                    }
                }
                Logger.LogInfo("Christmas shop: keyword=" + word + " matches=" + matches + " verbLinks=" + buyLinks);
            }
            return true;
        }

        void OnClientConnected(ulong clientId)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (!latch.Set || manager == null || clientId == manager.LocalClientId) return;
            Send(manager, clientId);
        }

        void OnMessage(ulong sender, FastBufferReader reader)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != null && manager.IsServer) return;
            try
            {
                if (reader.Length - reader.Position < 1) return;
                byte packed = 0;
                reader.ReadByteSafe(out packed);
                ChristmasChoice choice = ChristmasCalendar.Unpack(packed);
                latch.Set = true;
                latch.Choice = choice;
                latch.Applied = Apply(choice);
            }
            catch (Exception ex)
            {
                Note("message", ex.Message);
            }
        }

        void Broadcast(NetworkManager manager)
        {
            foreach (ulong clientId in manager.ConnectedClientsIds)
            {
                if (clientId == manager.LocalClientId) continue;
                Send(manager, clientId);
            }
        }

        void Send(NetworkManager manager, ulong clientId)
        {
            FastBufferWriter writer = new FastBufferWriter(8, Allocator.Temp, 8);
            try
            {
                writer.WriteByte(ChristmasCalendar.Pack(latch.Choice));
                manager.CustomMessagingManager.SendNamedMessage(MessageName, clientId, writer, NetworkDelivery.Reliable);
            }
            finally { writer.Dispose(); }
        }

        bool Apply(ChristmasChoice choice)
        {
            bool ok = true;
            if (!Set(SnowDayGuid, "Local", "Show snow", choice.ShowSnow())) ok = false;
            if (!Set(SnowDayGuid, "Local", "Falling snow", choice.FallingSnow())) ok = false;
            if (!Set(SnowDayGuid, "Local", "Entrance lights", choice.EntranceLights())) ok = false;
            if (!Set(SnowDayGuid, "Local", "Extra decor", choice.ExtraDecor())) ok = false;
            string flakes = ReadString(SnowDayGuid, "Local", "Suppress flakes in");
            if (ChristmasCalendar.NeedsFlakeSuppress(flakes) && !Set(SnowDayGuid, "Local", "Suppress flakes in", "Snowfall,Blizzard")) ok = false;
            if (!Set(SnowDayGuid, "Holiday", "Christmas", choice.ChristmasMode())) ok = false;
            if (!Set(DropshipGuid, "Random", "SnowyChance", choice.DropshipSnowyChance())) ok = false;
            if (!ApplyWeather(choice)) ok = false;
            return ok;
        }

        bool ApplyWeather(ChristmasChoice choice)
        {
            try
            {
                object snowEntry;
                ConfigFile snowFile;
                if (TryEntry(WeatherGuid, "Modded Weather: Snowfall", "Default weight", out snowEntry, out snowFile))
                {
                    if (!snowRemembered)
                    {
                        snowBaseline = Convert.ToInt32(ReadEntry(snowEntry));
                        snowRemembered = true;
                    }
                    SetEntry(snowFile, snowEntry, choice.SnowfallWeight(snowBaseline));
                }
                object blizzardEntry;
                ConfigFile blizzardFile;
                if (TryEntry(WeatherGuid, "Modded Weather: Blizzard", "Default weight", out blizzardEntry, out blizzardFile))
                {
                    if (!blizzardRemembered)
                    {
                        blizzardBaseline = Convert.ToInt32(ReadEntry(blizzardEntry));
                        blizzardRemembered = true;
                    }
                    SetEntry(blizzardFile, blizzardEntry, choice.BlizzardWeight(blizzardBaseline));
                }
                return true;
            }
            catch (Exception ex)
            {
                Note("weather", ex.Message);
                return false;
            }
        }

        string ReadString(string guid, string section, string key)
        {
            object entry;
            ConfigFile file;
            if (!TryEntry(guid, section, key, out entry, out file)) return null;
            object value = ReadEntry(entry);
            if (value == null) return null;
            return Convert.ToString(value);
        }

        bool TryEntry(string guid, string section, string key, out object entry, out ConfigFile file)
        {
            entry = null;
            file = null;
            BepInEx.PluginInfo info;
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(guid, out info) || info.Instance == null)
            {
                Note(guid, guid + " is not loaded. Christmas continues without it.");
                return false;
            }
            file = info.Instance.Config;
            try
            {
                entry = file[section, key];
                return entry != null;
            }
            catch (Exception)
            {
                Note(guid + ":" + section + ":" + key, "Missing " + guid + " setting " + section + "/" + key + ".");
                return false;
            }
        }

        bool Set(string guid, string section, string key, object value)
        {
            try
            {
                object entry;
                ConfigFile file;
                if (!TryEntry(guid, section, key, out entry, out file)) return true;
                SetEntry(file, entry, value);
                return true;
            }
            catch (Exception ex)
            {
                Note(guid + ":" + section + ":" + key + ":error", ex.Message);
                return false;
            }
        }

        static void SetEntry(ConfigFile file, object entry, object value)
        {
            bool save = file.SaveOnConfigSet;
            file.SaveOnConfigSet = false;
            try
            {
                PropertyInfo property = entry.GetType().GetProperty("Value");
                Type type = property.PropertyType;
                object converted = value;
                if (type == typeof(bool)) converted = Convert.ToBoolean(value);
                else if (type == typeof(int)) converted = Convert.ToInt32(value);
                else if (type == typeof(float)) converted = Convert.ToSingle(value);
                else if (type == typeof(string)) converted = Convert.ToString(value);
                else if (type.IsEnum) converted = Enum.Parse(type, Convert.ToString(value), true);
                property.SetValue(entry, converted, null);
            }
            finally { file.SaveOnConfigSet = save; }
        }

        static object ReadEntry(object entry)
        {
            return entry.GetType().GetProperty("Value").GetValue(entry, null);
        }

        void Note(string key, string message)
        {
            if (noted.Contains(key)) return;
            noted.Add(key);
            Logger.LogInfo(message);
        }
    }
}
