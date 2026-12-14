using HarmonyLib;
using System;
using System.Diagnostics;
using System.Reflection;
using UnityEngine;

namespace CEGACompany
{
    internal static class OwnershipDiagnostics
    {
        internal static void Shutdown()
        {
            Application.logMessageReceived -= OnUnityLog;
        }

        internal static void Install(Harmony harmony)
        {
            Application.logMessageReceived += OnUnityLog;
        }

        private static void OnUnityLog(string condition, string stack, LogType kind)
        {
            if (condition != "Only the owner can invoke a ServerRpc that requires ownership!") return;
            var frames = new StackTrace(2, false).GetFrames();
            if (frames == null) return;
            foreach (var frame in frames)
            {
                MethodBase m = frame.GetMethod();
                if (m != null && (m.Name.IndexOf("ServerRpc", StringComparison.Ordinal) >= 0 || m.Name.StartsWith("__rpc_handler_", StringComparison.Ordinal)))
                { FixLog.Warn("owner:" + m.DeclaringType.FullName + m.Name, "Ownership check retained. Rejected caller: " + m.DeclaringType.FullName + "." + m.Name); break; }
            }
        }
    }
}
