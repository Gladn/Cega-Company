using System;
using System.Reflection;
using BepInEx.Configuration;
using GameNetcodeStuff;
using UnityEngine;

namespace CEGACompany
{
    public sealed partial class UncannyPlugin
    {
        ConfigEntry<bool> crewSequenceEnabled;
        readonly CrewSequencePlan crewPlan = new CrewSequencePlan();
        PlayerControllerB crewSpeaker;
        AudioSource crewSource;
        AudioClip crewClip;
        Func<ulong, bool> hasCrewEcho;
        Func<ulong, AudioClip> createCrewEcho;
        float nextCrewSequenceAt, nextCrewBridgeCheck;

        bool CrewBridge()
        {
            if (hasCrewEcho != null && createCrewEcho != null) return true;
            if (Time.time < nextCrewBridgeCheck) return false;
            nextCrewBridgeCheck = Time.time + 30f;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType("CEGACompany.MimicBalance");
                if (type == null) continue;
                MethodInfo has = type.GetMethod("HasCrewEcho", BindingFlags.Public | BindingFlags.Static);
                MethodInfo create = type.GetMethod("CreateCrewEcho", BindingFlags.Public | BindingFlags.Static);
                if (has == null || create == null) return false;
                hasCrewEcho = (Func<ulong, bool>)Delegate.CreateDelegate(typeof(Func<ulong, bool>), has);
                createCrewEcho = (Func<ulong, AudioClip>)Delegate.CreateDelegate(typeof(Func<ulong, AudioClip>), create);
                return true;
            }
            return false;
        }

        PlayerControllerB FindCrewSpeaker(StartOfRound round, PlayerControllerB local)
        {
            if (round == null || round.allPlayerScripts == null || !CrewBridge()) return null;
            var players = round.allPlayerScripts;
            int start = NextRoll();
            for (int n = 0; n < players.Length; ++n)
            {
                var player = players[(start % players.Length + n) % players.Length];
                if (!CrewAvailable(player, local) || Vector3.Distance(player.transform.position, local.transform.position) < 6f) continue;
                if (hasCrewEcho(player.actualClientId)) return player;
            }
            return null;
        }

        static bool CrewAvailable(PlayerControllerB player, PlayerControllerB local)
        {
            return player != null && player != local && player.isPlayerControlled && !player.isPlayerDead &&
                player.thisPlayerModel != null;
        }

        void AdvanceCrewSequence(float now, StartOfRound round, PlayerControllerB local)
        {
            if (!crewPlan.Active) return;
            if (!crewSequenceEnabled.Value || !horrorAudio.Value || !horrorVisual.Value ||
                local.isInHangarShipRoom || !CrewAvailable(crewSpeaker, local) || !CrewBridge() ||
                HorrorGates.Evaluate(BuildMoment(now, round, local)) != HorrorGateReason.Allowed ||
                !mood.InsanityReading.Valid || mood.InsanityReading.Normalized < 0.40f)
            { CancelCrewSequence("interrupted"); return; }
            if (crewPlan.Expired(now)) { CancelCrewSequence("expired"); return; }
            if (!crewPlan.Ready(now)) return;
            if (crewPlan.Phase == 1)
            {
                if (series.Open) return;
                if (series.Outcome != "sequence_submitted") { CancelCrewSequence("steps_failed"); return; }
                crewClip = createCrewEcho(crewSpeaker.actualClientId);
                if (crewClip == null || rig == null) { CancelCrewSequence("voice_unavailable"); return; }
                if (crewSource == null)
                {
                    var child = new GameObject("CEGA Crew Echo");
                    child.transform.SetParent(rig.transform, false);
                    crewSource = child.AddComponent<AudioSource>();
                    crewSource.playOnAwake = false;
                    crewSource.rolloffMode = AudioRolloffMode.Linear;
                    crewSource.minDistance = 2f;
                    crewSource.maxDistance = 18f;
                    crewSource.dopplerLevel = 0f;
                }
                Vector3 side = Vector3.Cross(Vector3.up, local.transform.forward);
                crewSource.transform.position = local.transform.position - local.transform.forward * 5f + side * 2f + Vector3.up;
                Play(crewSource, crewClip, 0.55f, false);
                crewPlan.VoicePlayed(now, crewClip.length);
                Logger.LogInfo("CEGA outcome: Horror.Started op=crew-sequence stage=voice reason=recording");
                return;
            }
            var view = local.gameplayCamera;
            Vector3 spot;
            Vector3 forward = view == null ? Vector3.zero : Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
            Renderer[] meshes = PhantomVisual.FindMeshes(crewSpeaker.thisPlayerModel.gameObject);
            if (view == null || !view.isActiveAndEnabled || meshes == null ||
                !(TryPhantomSpot(view, forward, 1f, HorrorEvents.Silhouette, out spot) ||
                  TryPhantomSpot(view, forward, -1f, HorrorEvents.Silhouette, out spot)) ||
                !ShowCopy(HorrorEvents.Silhouette, view, spot, 1.5f, meshes))
            { CancelCrewSequence("placement"); return; }
            Logger.LogInfo("CEGA outcome: Horror.Ended op=crew-sequence stage=silhouette reason=sequence_submitted");
            crewPlan.Clear();
            crewSpeaker = null;
            ReleaseCrewClip();
        }

        void ReleaseCrewClip()
        {
            if (crewSource != null) crewSource.Stop();
            if (crewClip != null) Destroy(crewClip);
            crewClip = null;
        }

        void CancelCrewSequence(string reason)
        {
            if (crewPlan.Active)
            {
                if (crewPlan.Phase == 1 && series.Open && series.Effect == HorrorEvents.Footsteps)
                {
                    if (pulseSource != null) pulseSource.Stop();
                    ReleasePulses();
                }
                Logger.LogInfo("CEGA outcome: Horror.Rejected op=crew-sequence stage=failed reason=" + reason);
            }
            crewPlan.Clear();
            crewSpeaker = null;
            ReleaseCrewClip();
        }
    }
}
