using System;
using System.Reflection;
using CEGACompany;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace MoreCompany
{
    public enum ParentType { None, Player, Enemy }

    public static class CosmeticPatches
    {
        public static bool Ready;
        public static int Calls, Donor;

        public static bool CloneCosmeticsToNonPlayer(ParentType type, Transform rig, int player, bool detached)
        {
            if (type != ParentType.Enemy || rig == null || detached) throw new Exception("Invalid mimic cosmetic target.");
            Calls++;
            Donor = player;
            return Ready;
        }
    }
}

internal static class CrewAppearanceHarness
{
    private static void Call(string method, MaskedPlayerEnemy mimic)
    {
        typeof(CrewAppearance).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)
            .Invoke(null, new object[] { mimic });
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    internal static void Run()
    {
        CrewAppearance.Install(new Harmony("fixture.crew-appearance"));
        var donor = new PlayerControllerB { playerClientId = 5, actualClientId = 100, currentSuitID = 42 };
        var other = new PlayerControllerB { playerClientId = 6, currentSuitID = 16, isPlayerControlled = false };
        StartOfRound.Instance = new StartOfRound { allPlayerScripts = new[] { donor, other } };
        var mimic = new GameObject("mimic").AddComponent<MaskedPlayerEnemy>();
        var model = new GameObject("ScavengerModel");
        mimic.transform.children.Add("ScavengerModel", model.transform);
        model.transform.children.Add("metarig", new GameObject("metarig").transform);

        Time.unscaledTime = 10f;
        Call("RememberNatural", mimic);
        Call("CopyCrew", mimic);
        Assert(mimic.Suit == 42 && mimic.SuitWrites == 1 && MoreCompany.CosmeticPatches.Calls == 1 &&
            MoreCompany.CosmeticPatches.Donor == 5 && mimic.skinnedMeshRenderers == null,
            "The suit should arrive before the cosmetics.");
        donor.currentSuitID = 43;
        donor.isPlayerControlled = false;
        other.isPlayerControlled = true;
        MoreCompany.CosmeticPatches.Ready = true;
        Time.unscaledTime = 10.1f;
        Call("CopyCrew", mimic);
        Assert(MoreCompany.CosmeticPatches.Calls == 1, "The cosmetic retry should be throttled.");
        Time.unscaledTime = 10.6f;
        Call("CopyCrew", mimic);
        Assert(MoreCompany.CosmeticPatches.Calls == 2 && MoreCompany.CosmeticPatches.Donor == 5 &&
            mimic.Suit == 42 && mimic.SuitWrites == 1 && mimic.skinnedMeshRenderers != null && mimic.meshRenderers != null,
            "Retry should use the first donor and keep the original suit.");
        Time.unscaledTime = 11.6f;
        Call("CopyCrew", mimic);
        Assert(MoreCompany.CosmeticPatches.Calls == 2, "A successful copy must not be repeated.");

        var pending = new GameObject("pending mimic").AddComponent<MaskedPlayerEnemy>();
        pending.transform.children.Add("ScavengerModel", model.transform);
        MoreCompany.CosmeticPatches.Ready = false;
        Call("RememberNatural", pending);
        Call("CopyCrew", pending);
        Assert(pending.Suit == 16 && MoreCompany.CosmeticPatches.Calls == 3, "The second mimic should await cosmetics.");
        other.actualClientId = 123;
        MoreCompany.CosmeticPatches.Ready = true;
        Time.unscaledTime = 12.2f;
        Call("CopyCrew", pending);
        Assert(MoreCompany.CosmeticPatches.Calls == 3, "A replacement connection in the same slot must not be copied.");
        Console.WriteLine("PASS: delayed MoreCompany cosmetics retry without changing the donor or suit.");
    }
}
