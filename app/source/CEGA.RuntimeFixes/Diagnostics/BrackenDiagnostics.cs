using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using BepInEx.Logging;
using GameNetcodeStuff;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace CEGACompany
{
    // Observe the optional mod without changing its RPCs or movement.
    internal static class BrackenDiagnostics
    {
        static ManualLogSource log;
        static PropertyInfo sharedInstance, drags, flowermanIds;
        static readonly Dictionary<ulong, float> nextSample = new Dictionary<ulong, float>();
        static string recentOperation;
        static float recentTime = -100;
        static float nextWarning;
        static bool installed;

        internal static void Install(Harmony harmony, ManualLogSource logger)
        {
            log = logger;
            Type rpc = AccessTools.TypeByName("SnatchingBracken.Patches.network.FlowermanBinding");
            Type movement = AccessTools.TypeByName("SnatchinBracken.Patches.EnemyAIPatch");
            Type shared = AccessTools.TypeByName("SnatchinBracken.Patches.data.SharedData");
            if (rpc == null || movement == null || shared == null)
            {
                log.LogInfo("CEGA Bracken diagnostics: SnatchinBracken not loaded.");
                return;
            }
            sharedInstance = AccessTools.Property(shared, "Instance");
            drags = AccessTools.Property(shared, "BindedDrags");
            flowermanIds = AccessTools.Property(shared, "FlowermanIDs");
            if (sharedInstance == null || drags == null || flowermanIds == null)
                throw new MissingMemberException("SnatchinBracken binding state");
            foreach (string name in new[] { "PrepForBindingServerRpc", "BindPlayerServerRpc", "AddBindingsClientRpc", "UnbindPlayerServerRpc", "RemoveBindingsClientRpc" })
            {
                MethodInfo method = AccessTools.Method(rpc, name);
                if (method == null) throw new MissingMethodException(rpc.FullName, name);
                harmony.Patch(method, postfix: new HarmonyMethod(typeof(BrackenDiagnostics), "RpcObserved"),
                    finalizer: new HarmonyMethod(typeof(BrackenDiagnostics), "RpcFailed"));
            }
            MethodInfo update = AccessTools.Method(movement, "UpdatePosition");
            if (update == null) throw new MissingMethodException(movement.FullName, "UpdatePosition");
            harmony.Patch(update, postfix: new HarmonyMethod(typeof(BrackenDiagnostics), "MovementObserved"));
            Application.logMessageReceived += OnUnityLog;
            installed = true;
            log.LogInfo("CEGA Bracken diagnostics: binding and movement observers installed.");
        }

        internal static void Shutdown()
        {
            if (installed) Application.logMessageReceived -= OnUnityLog;
            installed = false;
            nextSample.Clear();
            recentOperation = null;
        }

        static string Operation(ulong enemy, int player)
        {
            return "b-" + enemy.ToString(CultureInfo.InvariantCulture) + "-" + player.ToString(CultureInfo.InvariantCulture);
        }

        static void Remember(string operation)
        {
            recentOperation = operation;
            recentTime = Time.unscaledTime;
        }

        static bool Bound(ulong enemy, int player)
        {
            object shared = sharedInstance.GetValue(null, null);
            IDictionary ids = flowermanIds.GetValue(shared, null) as IDictionary;
            IDictionary bindings = drags.GetValue(shared, null) as IDictionary;
            if (ids == null || bindings == null || !ids.Contains(enemy)) return false;
            object key = ids[enemy];
            var round = StartOfRound.Instance;
            return key != null && bindings.Contains(key) && round != null && round.allPlayerScripts != null
                && player >= 0 && player < round.allPlayerScripts.Length
                && ReferenceEquals(bindings[key], round.allPlayerScripts[player]);
        }

        static void RpcObserved(NetworkBehaviour __instance, MethodBase __originalMethod, int __0, ulong __1)
        {
            try
            {
                string op = Operation(__1, __0);
                bool bound = Bound(__1, __0);
                var round = StartOfRound.Instance;
                PlayerControllerB player = round != null && round.allPlayerScripts != null && __0 >= 0 &&
                    __0 < round.allPlayerScripts.Length ? round.allPlayerScripts[__0] : null;
                Remember(op);
                string stage = __originalMethod.Name;
                log.LogInfo("CEGA outcome: Bracken.Binding op=" + op + " stage=" + stage +
                    " actorRef=bracken-" + __1 + " playerRef=player-" + __0 +
                    " bound=" + (bound ? "true" : "false") + " authority=" + (__instance.IsServer ? "server" : "client") +
                    " held=" + (player == null ? "unknown" : player.currentlyHeldObjectServer != null ? "true" : "false"));
                if (stage == "RemoveBindingsClientRpc" && !bound) nextSample.Remove(__1);
            }
            catch (Exception) { } // Observers must never interrupt gameplay.
        }

        static string Position(Vector3 p)
        {
            return p.x.ToString("0.0", CultureInfo.InvariantCulture) + ":" +
                p.y.ToString("0.0", CultureInfo.InvariantCulture) + ":" +
                p.z.ToString("0.0", CultureInfo.InvariantCulture);
        }

        static Exception RpcFailed(Exception __exception, MethodBase __originalMethod, int __0, ulong __1)
        {
            if (__exception == null) return null;
            try
            {
                string op = Operation(__1, __0);
                Remember(op);
                log.LogWarning("CEGA outcome: Bracken.Binding op=" + op + " stage=rpc_exception action=" +
                    __originalMethod.Name + " reasonCode=" + __exception.GetType().Name);
            }
            catch (Exception) { }
            return __exception;
        }

        static void MovementObserved(FlowermanAI __0, PlayerControllerB __1)
        {
            try
            {
                if (__0 == null || __1 == null) return;
                ulong id = __0.NetworkObjectId;
                float now = Time.unscaledTime, due;
                if (nextSample.TryGetValue(id, out due) && now < due) return;
                nextSample[id] = now + 2f;
                if (nextSample.Count > 128) { nextSample.Clear(); nextSample[id] = now + 2f; }
                var round = StartOfRound.Instance;
                if (round == null || round.allPlayerScripts == null) return;
                int player = Array.IndexOf(round.allPlayerScripts, __1);
                string op = Operation(id, player);
                Remember(op);
                Vector3 enemyPos = __0.transform.position, playerPos = __1.transform.position;
                log.LogInfo("CEGA outcome: Bracken.DragSample op=" + op + " stage=position_observed" +
                    " actorRef=bracken-" + id + " playerRef=player-" + player +
                    " authority=" + (__0.IsServer ? "server" : "client") +
                    " playerPos=" + Position(playerPos) + " brackenPos=" + Position(enemyPos) +
                    " distance=" + Vector3.Distance(playerPos, enemyPos).ToString("0.00", CultureInfo.InvariantCulture) +
                    " dead=" + (__1.isPlayerDead ? "true" : "false"));
            }
            catch (Exception) { }
        }

        static void OnUnityLog(string condition, string stack, LogType type)
        {
            if (condition != "Server authoritative NetworkTransform can only be updated by the server!") return;
            try
            {
                float now = Time.unscaledTime;
                if (now < nextWarning) return;
                bool direct = !string.IsNullOrEmpty(stack) &&
                    (stack.IndexOf("SnatchinBracken", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     stack.IndexOf("SnatchingBracken", StringComparison.OrdinalIgnoreCase) >= 0);
                bool recent = recentOperation != null && now - recentTime < 5f;
                if (!direct && !recent) return;
                nextWarning = now + 10f;
                log.LogWarning("CEGA outcome: Bracken.NetworkWarning op=" + (recent ? recentOperation : "unlinked") +
                    " stage=network_transform reasonCode=" + (direct ? "stack_bracken" : "recent_unattributed") +
                    " stackMatch=" + (direct ? "true" : "false"));
            }
            catch (Exception) { }
        }
    }
}
