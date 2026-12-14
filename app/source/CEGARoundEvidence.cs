using System;
using System.Reflection;
using BepInEx.Logging;

namespace CEGACompany
{
    internal sealed class RoundEvidence
    {
        private MethodInfo snapshot, inventoryCount;
        private FieldInfo inventoryInstance;
        private bool resolved;
        private string lastMap, lastStorage;

        internal void Record(DiagnosticsOutbox outbox, StartOfRound round, int players, ManualLogSource log)
        {
            if (round == null || players == 0)
            {
                lastMap = lastStorage = null;
                return;
            }
            if (!resolved) Resolve();
            string key = outbox.SessionId + ":" + outbox.Seed + ":" + outbox.Phase;
            if (snapshot != null && lastMap != key)
            {
                string text = snapshot.Invoke(null, new object[] { round, outbox.Phase }) as string;
                if (!string.IsNullOrEmpty(text))
                {
                    lastMap = key;
                    Add(outbox, "NetworkPrefab", text);
                }
            }
            if (inventoryInstance == null || inventoryCount == null) return;
            var inventory = inventoryInstance.GetValue(null) as Unity.Netcode.NetworkBehaviour;
            int count = inventory != null && inventory.IsSpawned ? (int)inventoryCount.Invoke(inventory, null) : -1;
            string state = key + ":" + count + ":" + round.livingPlayers + ":" + players;
            if (lastStorage == state) return;
            lastStorage = state;
            string textState = "storage=" + (count < 0 ? "not-spawned" : count.ToString()) +
                " living=" + round.livingPlayers + " crew=" + players;
            log.LogInfo("CEGA telemetry: " + textState);
            Add(outbox, "ShipInventory", textState);
        }

        private void Resolve()
        {
            const BindingFlags members = BindingFlags.Public | BindingFlags.NonPublic;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type runtime = assembly.GetType("CEGACompany.PrefabRegistrationFix");
                if (runtime != null) snapshot = runtime.GetMethod("CaptureForDiagnostics", members | BindingFlags.Static);
                Type inventory = assembly.GetType("ShipInventoryUpdated.Scripts.Inventory");
                if (inventory == null) continue;
                inventoryInstance = inventory.GetField("_instance", members | BindingFlags.Static);
                PropertyInfo count = inventory.GetProperty("Count", members | BindingFlags.Instance);
                inventoryCount = count == null ? null : count.GetGetMethod(true);
            }
            resolved = true;
        }

        private static void Add(DiagnosticsOutbox outbox, string source, string message)
        {
            outbox.Add(new DiagnosticEvent
            {
                Level = "State",
                Source = source,
                Message = message,
                Utc = DateTime.UtcNow.ToString("o")
            });
        }
    }
}
