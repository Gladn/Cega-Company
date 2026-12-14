using System;
using System.Collections.Generic;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace CEGACompany
{
    internal static class ScanColliderFix
    {
        private static readonly HashSet<string> reported = new HashSet<string>();
        private static ManualLogSource log;

        internal static void Install(Harmony harmony, ManualLogSource logger)
        {
            log = logger;
            Type validator = PatchTarget.RequireType("GoodItemScan.ScanValidator");
            PatchTarget.Apply(harmony, typeof(ScanColliderFix),
                PatchTarget.RequireMethod(validator, "TryGetOrAddBoxCollider"), "PrepareCartNode", "ReportScanCollider");
        }

        private static void PrepareCartNode(ScanNodeProperties __0)
        {
            if (__0 == null || !IsPayloadCart(__0) || __0.GetComponent<BoxCollider>() != null) return;
            // GoodItemScan expects a box on the scan-node object itself. Keep it
            // a trigger so the cart's physical collision remains unchanged.
            BoxCollider scanBox = __0.gameObject.AddComponent<BoxCollider>();
            scanBox.isTrigger = true;
            if (reported.Add("added:payload-cart")) log.LogInfo("CEGA telemetry: scan kind=payload-cart collider=added-trigger");
        }

        private static void ReportScanCollider(ScanNodeProperties __0, bool __result)
        {
            if (__0 == null) return;
            string kind = ProbeKind(__0.headerText);
            if (kind == null) return;
            string status = __result ? "ready" : "missing";
            if (reported.Add(kind + ":" + status))
                log.LogInfo("CEGA telemetry: scan kind=" + kind + " collider=" + status);
        }

        private static string ProbeKind(string header)
        {
            if (header == null) return null;
            string name = header.Trim();
            if (string.Equals(name, "PAYLOAD CART", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "ГРУЗОВАЯ ТЕЛЕЖКА", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "PayloadCart", StringComparison.OrdinalIgnoreCase)) return "payload-cart";
            if (string.Equals(name, "BEER", StringComparison.OrdinalIgnoreCase) || name == "Пиво") return "beer";
            if (string.Equals(name, "SHOVEL", StringComparison.OrdinalIgnoreCase) || name == "Лопата") return "shovel";
            return null;
        }

        private static bool IsPayloadCart(ScanNodeProperties node)
        {
            if (ProbeKind(node.headerText) == "payload-cart") return true;
            return node.gameObject != null && ProbeKind(node.gameObject.name) == "payload-cart";
        }
    }
}
