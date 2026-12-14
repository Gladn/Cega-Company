using HarmonyLib;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using Unity.Netcode;
using UnityEngine;

namespace CEGACompany
{
    internal static class FuelCylinderFix
    {
        private static FieldInfo fuelTime, fuelCurrentEffect, fuelStartingEffect, fuelDefusal, fuelSound, fuelFire, fuelWild, fuelActive;

        internal static void Install(Harmony harmony)
        {
            RpcExecution.Validate();
            Type fuel = PatchTarget.RequireType("UsualScrap.Behaviors.FuelCylinderScript");
            fuelTime = PatchTarget.RequireField(fuel, "currentTime"); fuelCurrentEffect = PatchTarget.RequireField(fuel, "currentEffectTime");
            fuelStartingEffect = PatchTarget.RequireField(fuel, "startingEffectTime"); fuelDefusal = PatchTarget.RequireField(fuel, "defusalActive");
            fuelSound = PatchTarget.RequireField(fuel, "FireSound"); fuelFire = PatchTarget.RequireField(fuel, "FireEffect");
            fuelWild = PatchTarget.RequireField(fuel, "WildFireEffect"); fuelActive = PatchTarget.RequireField(fuel, "activated");
            PatchTarget.Apply(harmony, typeof(FuelCylinderFix), PatchTarget.RequireMethod(fuel, "Pitch"), "LocalFuelPitch");
            PatchTarget.Apply(harmony, typeof(FuelCylinderFix), PatchTarget.RequireMethod(fuel, "DropAndShipUpdate"), null, null, "GuardDefusalWrite");
            PatchTarget.Apply(harmony, typeof(FuelCylinderFix), PatchTarget.RequireMethod(fuel, "ToggleStateServerRpc"), "BeforeFuelState", "AfterFuelState");
        }

        private static bool LocalFuelPitch(NetworkBehaviour __instance, ref IEnumerator __result)
        { __result = FuelPitch(__instance); return false; }

        private static IEnumerator FuelPitch(NetworkBehaviour owner)
        {
            yield return null;
            if (owner == null) yield break;
            var timer = (NetworkVariable<float>)fuelTime.GetValue(owner);
            var current = (NetworkVariable<float>)fuelCurrentEffect.GetValue(owner);
            var start = (NetworkVariable<float>)fuelStartingEffect.GetValue(owner);
            var active = (NetworkVariable<bool>)fuelActive.GetValue(owner);
            AudioSource sound = fuelSound.GetValue(owner) as AudioSource;
            ParticleSystem fire = fuelFire.GetValue(owner) as ParticleSystem;
            ParticleSystem wild = fuelWild.GetValue(owner) as ParticleSystem;
            float deadline = Time.realtimeSinceStartup + 2f;
            while (owner != null && owner.IsSpawned && (!active.Value || timer.Value <= 0f) && Time.realtimeSinceStartup < deadline) yield return null;
            while (owner != null && owner.IsSpawned && active.Value && timer.Value > 0f)
            {
                float remaining = timer.Value;
                // These NetworkVariables remain server-authoritative. Clients
                // derive only local sound/particle parameters from the synced timer.
                if (owner.IsServer && current.Value != remaining) current.Value = remaining;
                float progress = 1f - remaining / (start.Value > 0f ? start.Value : 140f);
                bool final = remaining <= 3f;
                if (sound != null)
                {
                    sound.pitch = final ? Mathf.Lerp(1.3f, 1.6f, progress) + UnityEngine.Random.Range(-0.05f, 0.05f) : Mathf.Lerp(1f, 1.3f, progress);
                    sound.volume = final ? Mathf.Lerp(0.4f, 0.8f, progress) : Mathf.Lerp(0.2f, 0.4f, progress);
                }
                if (fire != null) { if (final) fire.Stop(); else { var main = fire.main; main.simulationSpeed = Mathf.Lerp(2f, 4f, progress); } }
                if (final && wild != null && !wild.isPlaying) wild.Play();
                yield return null;
            }
        }

        private static IEnumerable<CodeInstruction> GuardDefusalWrite(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo setter = AccessTools.PropertySetter(typeof(NetworkVariable<bool>), "Value");
            MethodInfo safe = AccessTools.Method(typeof(FuelCylinderFix), "WriteServerDefusal");
            int count = 0;
            foreach (CodeInstruction i in instructions) { if (i.Calls(setter)) { i.opcode = OpCodes.Call; i.operand = safe; count++; } yield return i; }
            if (count != 1) throw new InvalidProgramException("Unexpected FuelCylinder defusal writes.");
        }
        private static void WriteServerDefusal(NetworkVariable<bool> variable, bool value)
        { if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer) variable.Value = value; }
        private static void BeforeFuelState(NetworkBehaviour __instance, ref bool __state) { __state = __instance.IsServer && RpcExecution.Receiving(__instance); }
        private static void AfterFuelState(NetworkBehaviour __instance, bool __0, bool __state)
        { if (__state && __0) ((NetworkVariable<bool>)fuelDefusal.GetValue(__instance)).Value = false; }
    }
}
