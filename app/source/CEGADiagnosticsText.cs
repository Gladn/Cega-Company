using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace CEGACompany
{
    internal static class DiagnosticsText
    {
        static readonly Regex UserPath = new Regex(@"[A-Za-z]:\\Users\\[^\\]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex HomePath = new Regex(@"/home/[^/\s]+", RegexOptions.Compiled);
        static readonly Regex Bearer = new Regex(@"Bearer\s+[A-Za-z0-9._~+/-]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex UrlSecret = new Regex(@"(?i)([?&](?:token|access_token|password|auth)=)[^&\s]+", RegexOptions.Compiled);
        static readonly Regex Email = new Regex(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}", RegexOptions.Compiled);
        static readonly Regex Ipv4 = new Regex(@"\b(?:\d{1,3}\.){3}\d{1,3}\b", RegexOptions.Compiled);
        static readonly Regex Steam = new Regex(@"\b7656\d{13}\b", RegexOptions.Compiled);

        internal static string Clean(string value)
        {
            bool ignored;
            return CleanLimited(value, 2000, out ignored);
        }

        internal static string CleanLimited(string value, int max, out bool truncated)
        {
            truncated = false;
            if (string.IsNullOrEmpty(value)) return "";
            string text = UserPath.Replace(value, @"C:\Users\player");
            text = HomePath.Replace(text, "/home/player");
            text = Bearer.Replace(text, "Bearer [redacted]");
            text = UrlSecret.Replace(text, "$1[redacted]");
            text = Email.Replace(text, "[redacted email]");
            text = Steam.Replace(text, "[redacted id]");
            text = Regex.Replace(text, @"</?(?:script|iframe|object)\b[^>]*>", "[redacted markup]", RegexOptions.IgnoreCase);
            text = Ipv4.Replace(text, delegate(Match match)
            {
                string[] parts = match.Value.Split('.');
                for (int i = 0; i < parts.Length; i++)
                {
                    int octet;
                    if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out octet) || octet > 255) return match.Value;
                }
                return "[redacted ip]";
            });
            if (text.IndexOf("PRIVATE KEY", StringComparison.OrdinalIgnoreCase) >= 0) return "[redacted key]";
            if (max > 0 && text.Length > max)
            {
                truncated = true;
                text = text.Substring(0, max);
            }
            return text;
        }

        internal static bool Keep(string mode, int level)
        {
            if (string.Equals(mode, "Off", StringComparison.OrdinalIgnoreCase)) return false;
            int mask = 1 | 2;
            if (string.Equals(mode, "DiagnosticSession", StringComparison.OrdinalIgnoreCase)) mask |= 4 | 8;
            return (level & mask) != 0;
        }

        internal static bool Want(string mode, int level, string message)
        {
            if (string.Equals(mode, "Off", StringComparison.OrdinalIgnoreCase)) return false;
            if (!string.IsNullOrEmpty(message) &&
                (message.StartsWith("NetworkPrefab map snapshot", StringComparison.Ordinal) ||
                 message.StartsWith("CEGA telemetry: ", StringComparison.Ordinal))) return true;
            if (!string.IsNullOrEmpty(message) && message.StartsWith("CEGA outcome: ", StringComparison.Ordinal))
            {
                string ignoredType;
                string ignoredDetail;
                return Outcome(message, out ignoredType, out ignoredDetail);
            }
            return Keep(mode, level);
        }

        internal static bool CanUpload(string endpoint)
        {
            Uri uri;
            if (string.IsNullOrWhiteSpace(endpoint) || !Uri.TryCreate(endpoint.Trim(), UriKind.Absolute, out uri)) return false;
            if (uri.Scheme == Uri.UriSchemeHttps) return true;
            return uri.Scheme == Uri.UriSchemeHttp && (uri.Host == "127.0.0.1" || uri.IsLoopback);
        }

        internal static bool Outcome(string message, out string eventType, out string detail)
        {
            eventType = null;
            detail = null;
            const string prefix = "CEGA outcome: ";
            if (string.IsNullOrEmpty(message) || !message.StartsWith(prefix, StringComparison.Ordinal)) return false;
            string rest = message.Substring(prefix.Length).Trim();
            if (rest.Length == 0) return false;
            int space = rest.IndexOf(' ');
            string name = space < 0 ? rest : rest.Substring(0, space);
            if (!AllowedEvent(name)) return false;
            eventType = name;
            StringBuilder json = new StringBuilder();
            json.Append('{');
            bool any = false;
            bool wroteOp = false;
            List<string> seen = new List<string>();
            List<string> groupNames = new List<string>();
            List<string> groupBody = new List<string>();
            if (space >= 0)
            {
                string[] parts = rest.Substring(space + 1).Split(' ');
                for (int i = 0; i < parts.Length; i++)
                {
                    int eq = parts[i].IndexOf('=');
                    if (eq <= 0) continue;
                    string key = parts[i].Substring(0, eq);
                    string value = parts[i].Substring(eq + 1);
                    if (string.Equals(key, "op", StringComparison.Ordinal)) key = "operationId";
                    if (string.Equals(key, "act", StringComparison.Ordinal)) key = "action";
                    if ((name.StartsWith("Mimic.Memory", StringComparison.Ordinal) || name == "Mimic.AILeaseResult") && key == "reason") key = "reasonCode";
                    if (seen.Contains(key)) return false;
                    seen.Add(key);
                    int dot = key.IndexOf('.');
                    if (dot > 0)
                    {
                        string group = key.Substring(0, dot);
                        string leaf = key.Substring(dot + 1);
                        if (leaf.IndexOf('.') >= 0 || !AllowedGroup(group) || !AllowedField(leaf) || !SafeToken(value)) continue;
                        int groupIndex = groupNames.IndexOf(group);
                        if (groupIndex < 0)
                        {
                            groupNames.Add(group);
                            groupBody.Add("");
                            groupIndex = groupNames.Count - 1;
                        }
                        if (groupBody[groupIndex].Length > 0) groupBody[groupIndex] += ",";
                        groupBody[groupIndex] += "\"" + leaf + "\":" + JsonValue(leaf, value);
                        continue;
                    }
                    if (!AllowedField(key) || !SafeToken(value)) continue;
                    if (any) json.Append(',');
                    json.Append('"').Append(key).Append("\":").Append(JsonValue(key, value));
                    if (key == "operationId") wroteOp = true;
                    any = true;
                }
            }
            for (int g = 0; g < groupNames.Count; g++)
            {
                if (any) json.Append(',');
                json.Append('"').Append(groupNames[g]).Append("\":{").Append(groupBody[g]).Append('}');
                any = true;
            }
            json.Append('}');
            if (!wroteOp) return false;
            if (name == "Mimic.MemorySelected" || name == "Mimic.AILeaseResult"
                || (name == "Mimic.MemoryProfileStatus") || name == "Mimic.MemoryWindow")
            {
                if (!seen.Contains("stage")) return false;
                if (name != "Mimic.MemoryWindow" && (!seen.Contains("donorRef") || !seen.Contains("profileRevision"))) return false;
                if ((name == "Mimic.MemorySelected" || name == "Mimic.AILeaseResult")
                    && (!seen.Contains("actorRef") || !seen.Contains("action") || !seen.Contains("reasonCode"))) return false;
            }
            detail = json.ToString();
            return true;
        }

        static bool AllowedEvent(string name)
        {
            return name == "SoloAdmin.ModeResult" || name == "SoloAdmin.SpawnResult" || name == "Shlyopok.Result"
                || name == "Mimic.VoiceSelected" || name == "Mimic.VoiceSent" || name == "Mimic.VoiceReceived"
                || name == "Mimic.VoicePlayStarted" || name == "Mimic.VoiceRejected" || name == "Mimic.VoiceQueued"
                || name == "Mimic.VoiceWindow" || name == "CreatureVoice.PlayStarted" || name == "CreatureVoice.Rejected" || name == "CreatureVoice.Window"
                || name == "Carry.DropResult" || name == "Carry.PriceResult" || name == "Carry.VisualRejected"
                || name == "BodyCam.RecoverResult" || name == "BodyCam.ReceiverStatus" || name == "BodyCam.TargetResult"
                || name == "BodyCam.BindingResult" || name == "BodyCam.TextureStatus"
                || name == "Mimic.MemoryReleased" || name == "Mimic.MemoryApplied" || name == "Mimic.MemoryRejected"
                || name == "Mimic.MemorySelected" || name == "Mimic.MemoryProfileStatus" || name == "Mimic.AILeaseResult"
                || name == "Mimic.MemoryWindow"
                || name == "Baboon.MoodChanged" || name == "Baboon.RouteResult" || name == "Baboon.VoiceWindow"
                || name == "Uncanny.BaitPlayStarted" || name == "Uncanny.BaitRejected"
                || name == "Uncanny.BaitSent" || name == "Uncanny.BaitReceived"
                || name == "Uncanny.HallucinationRejected" || name == "Uncanny.HallucinationStarted"
                || name == "Uncanny.AdapterStatus" || name == "Voice.TransferRejected"
                || name == "CreatureVoice.AdapterStatus" || name == "Horror.Rejected" || name == "Horror.Started"
                || name == "Fear.SourceStatus" || name == "Fear.StateChanged" || name == "Insanity.SourceStatus" || name == "Insanity.StageChanged" || name == "Horror.IntensityWindow"
                || name == "Horror.LevelChanged" || name == "Horror.GateWindow" || name == "Horror.RoundSummary" || name == "Horror.SamplingGap"
                || name == "Voice.PlayResult" || name == "BodyCam.CullingStatus" || name == "BodyCam.RenderStatus" || name == "CreatureVoice.Config"
                || name == "AudioPool.Window" || name == "Mimic.PersonalityAssigned" || name == "Mimic.BehaviorChanged"
                || name == "BodyCam.RecoveryExhausted" || name == "BodyCam.RecoveryCancelled" || name == "BodyCam.TargetChanged" || name == "Baboon.MovementResult" || name == "Carry.VisualReady"
                || name == "Voice.ShelfAccepted" || name == "Voice.TransferCompleted" || name == "Voice.TransferFailed" || name == "Voice.TransferExpired" || name == "Voice.TransferCancelled"
                || name == "Horror.Ended" || name == "Baboon.PaceResult" || name == "BodyCam.RecoveryFailed" || name == "BodyCam.RecoveryCompleted"
                || name == "Voice.DuplicateRejected" || name == "Horror.VisibilityStatus" || name == "Horror.Ended"
                || name == "Facility.Branches" || name == "Facility.Layout" || name == "Enemy.OpeningWave" || name == "Enemy.WavePlan" || name == "Stress.Window"
                || name == "Enemy.SpawnRejected" || name == "Bracken.Binding" || name == "Bracken.DragSample" || name == "Bracken.NetworkWarning";
        }

        static bool AllowedField(string key)
        {
            return MoodField(key) || ClockField(key) || key == "operationId" || key == "stage" || key == "reason" || key == "peers"
                || PacingCount(key) || key == "stress" || key == "recoveryHold"
                || key == "reasonCode" || key == "donorRef" || key == "actorRef" || key == "profileRevision"
                || key == "walkCount" || key == "runCount" || key == "crouchCount" || key == "stopCount" || key == "profileCount"
                || key == "pack" || key == "price" || key == "profile" || key == "entity"
                || key == "slot" || key == "texture" || key == "sound" || key == "level"
                || key == "generation"
                || key == "gate" || key == "attempts" || key == "complete" || key == "chunks"
                || key == "action" || key == "enemyType" || key == "version" || key == "pulses" || key == "sourceKind"
                || key == "plannedPulses" || key == "actualPulses" || key == "completed" || key == "cancelled"
                || key == "expired" || key == "poolCapacity" || key == "held" || key == "free"
                || key == "physical" || key == "playing" || key == "missing" || key == "disabled" || key == "poolPending"
                || key == "packetEpoch" || key == "currentEpoch"
                || key == "requestedBoostDb" || key == "appliedBoostDb" || key == "referenceVerified" || key == "headroomLimited"
                || key == "inputPeak" || key == "activeRms" || key == "sourceKind" || key == "readStatus" || key == "scaleVerified"
                || key == "sampleCount" || key == "unavailableCount" || key == "belowCount" || key == "personality"
                || key == "trigger" || key == "revision" || key == "terminal" || key == "effect"
                || key == "previousState" || key == "currentState" || key == "policyVersion"
                || key == "playerRef" || key == "authority" || key == "bound" || key == "dead"
                || key == "exceptionKind" || key == "enemyIndex" || key == "enemyCount" || key == "playerPos" || key == "brackenPos" || key == "distance" || key == "stackMatch" || key == "held";
        }

        static bool MoodField(string key)
        {
            if (key.StartsWith("fear", StringComparison.Ordinal) || key.StartsWith("insanity", StringComparison.Ordinal) || key.StartsWith("intensity", StringComparison.Ordinal)) return true;
            return key == "attribution" || key == "context" || key == "expectedSamples" || key == "from"
                || key == "windowId" || key == "windowStartMs" || key == "windowEndMs" || key == "bothValid" || key == "fearMod"
                || key == "landingGrace" || key == "onShip" || key == "underAttack" || key == "recentDamage"
                || key == "cooldown" || key == "sourceUnavailable" || key == "belowThreshold" || key == "noCandidate"
                || key == "started" || key == "allowed" || key == "nearbyPlayers" || key == "nearbyEnemies"
                || key == "present" || key == "exposed" || key == "eligible" || key == "due" || key == "selected" || key == "submitted" || key == "completed" || key == "denied"
                || key == "denyFairness" || key == "denyRange" || key == "denySample" || key == "denyClip" || key == "denyInactive" || key == "denyAuthority"
                || key == "member" || key == "owner" || key == "patch" || key == "effects" || key == "rangeMin" || key == "rangeMax"
                || key == "captured" || key == "missed" || key == "samplingCoverage" || key == "sourceCoverage" || key == "totalCoverage"
                || key == "windows" || key == "segmentId" || key == "roundGeneration" || key == "allowedMs" || key == "blockedMs"
                || key == "observedUnknownMs" || key == "aloneMs" || key == "threatMs" || key == "chasedMs" || key == "damageMs"
                || key == "gateBaseMs" || key == "cooldownMs" || key == "candidateMs" || key == "executorMs"
                || key == "physicalPresent" || key == "physicalReady" || key == "physicalAvailable"
                || key == "callbacks" || key == "componentReady" || key == "completionUnobserved"
                || key == "package" || key == "memberResolved" || key == "patchInstalled" || key == "patchObserved"
                || key == "effectConfigured" || key == "effectObserved" || key == "attribution" || key == "enemyType";
        }

        static bool AllowedGroup(string name)
        {
            return name == "bundle" || name == "clock";
        }

        static bool ClockField(string key)
        {
            return key == "segmentId" || key == "roundGeneration"
                || key == "level0Ms" || key == "level1Ms" || key == "level2Ms" || key == "level3Ms" || key == "level4Ms"
                || key == "levelUnavailableMs" || key == "unknownMs" || key == "observedUnknownMs"
                || key == "aloneMs" || key == "threatMs" || key == "chasedMs" || key == "damageMs"
                || key == "gateBaseMs" || key == "cooldownMs" || key == "candidateMs" || key == "executorMs"
                || key == "physicalPresent" || key == "physicalReady" || key == "physicalAvailable"
                || key == "callbacks" || key == "componentReady" || key == "completionUnobserved"
                || key == "landedMs" || key == "orbitMs" || key == "deadMs" || key == "insideMs" || key == "shipMs"
                || key == "bothMs" || key == "fearOnlyMs" || key == "insanityOnlyMs" || key == "allowedMs" || key == "blockedMs";
        }

        static string JsonValue(string key, string value)
        {
            if (key == "recoveryHold" && (value == "True" || value == "False")) return value.ToLowerInvariant();
            if (value == "null" && IsMeasureKey(key)) return "null";
            if (IsBool(key, value) || IsDecimal(key, value) || IsWholeNumber(key, value)) return value;
            return "\"" + value + "\"";
        }

        static bool IsMeasureKey(string key)
        {
            return key.EndsWith("Start", StringComparison.Ordinal) || key.EndsWith("End", StringComparison.Ordinal)
                || key.EndsWith("Min", StringComparison.Ordinal) || key.EndsWith("Max", StringComparison.Ordinal)
                || key.EndsWith("Mean", StringComparison.Ordinal) || key.EndsWith("Rise", StringComparison.Ordinal)
                || key.EndsWith("Decay", StringComparison.Ordinal) || key.EndsWith("Coverage", StringComparison.Ordinal)
                || key.EndsWith("Raw", StringComparison.Ordinal) || key.EndsWith("Normalized", StringComparison.Ordinal)
                || key == "samplingCoverage" || key == "sourceCoverage" || key == "totalCoverage" || key == "stress"
                || key == "requestedBoostDb" || key == "appliedBoostDb" || key == "inputPeak" || key == "activeRms" || key == "distance";
        }

        static bool IsBool(string key, string value)
        {
            if (key == "bound" || key == "dead" || key == "stackMatch" || key == "held" || key == "recoveryHold") return value == "true" || value == "false";
            if (key != "referenceVerified" && key != "headroomLimited" && key != "scaleVerified" && key != "terminal") return false;
            return value == "true" || value == "false";
        }

        static bool IsDecimal(string key, string value)
        {
            if (!IsMeasureKey(key)) return false;
            int dot = -1;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == '.')
                {
                    if (dot >= 0 || i == 0 || i + 1 == value.Length) return false;
                    dot = i;
                }
                else if (c < '0' || c > '9') return false;
            }
            return dot > 0;
        }

        static bool PacingCount(string key)
        {
            return key == "tiles" || key == "connectionsBefore" || key == "connectionsAfter" || key == "deadEndsBefore" || key == "deadEndsAfter"
                || key == "branchesBefore" || key == "branchesAfter" || key == "plannedCount" || key == "rolledTime" || key == "spawnTime"
                || key == "threats" || key == "closePairs" || key == "threatGap" || key == "loopsBefore" || key == "loopsAfter"
                || key == "stressStage" || key == "shocks";
        }

        static bool IsWholeNumber(string key, string value)
        {
            if (!PacingCount(key) && key != "enemyIndex" && key != "enemyCount" && key != "attempts" && key != "pulses" && key != "chunks" && key != "peers" && key != "price" && key != "pack"
                && key != "plannedPulses" && key != "actualPulses" && key != "completed" && key != "cancelled"
                && key != "expired" && key != "poolCapacity" && key != "held" && key != "free"
                && key != "packetEpoch" && key != "currentEpoch" && key != "revision" && key != "profileRevision"
                && key != "walkCount" && key != "runCount" && key != "crouchCount" && key != "stopCount" && key != "profileCount"
                && key != "previousState" && key != "currentState"
                && key != "requestedBoostDb" && key != "appliedBoostDb"
                && key != "sampleCount" && key != "unavailableCount" && key != "belowCount"
                && key != "expectedSamples" && key != "fearValid" && key != "insanityValid" && key != "from"
                && key != "landingGrace" && key != "onShip" && key != "underAttack" && key != "recentDamage"
                && key != "cooldown" && key != "sourceUnavailable" && key != "belowThreshold" && key != "noCandidate"
                && key != "started" && key != "allowed" && key != "nearbyPlayers" && key != "nearbyEnemies"
                && key != "captured" && key != "missed"
                && key != "windowId" && key != "windowStartMs" && key != "windowEndMs"
                && key != "intensityValid" && key != "bothValid"
                && key != "windows" && key != "segmentId" && key != "roundGeneration"
                && key != "level0Ms" && key != "level1Ms" && key != "level2Ms" && key != "level3Ms" && key != "level4Ms"
                && key != "levelUnavailableMs" && key != "unknownMs" && key != "observedUnknownMs"
                && key != "aloneMs" && key != "threatMs" && key != "chasedMs" && key != "damageMs"
                && key != "gateBaseMs" && key != "cooldownMs" && key != "candidateMs" && key != "executorMs"
                && key != "physicalPresent" && key != "physicalReady" && key != "physicalAvailable"
                && key != "callbacks" && key != "componentReady" && key != "completionUnobserved"
                && key != "landedMs" && key != "orbitMs" && key != "deadMs" && key != "insideMs" && key != "shipMs"
                && key != "bothMs" && key != "fearOnlyMs" && key != "insanityOnlyMs"
                && key != "allowedMs" && key != "blockedMs"
                && key != "physical" && key != "playing" && key != "missing" && key != "disabled" && key != "poolPending"
                && key != "present" && key != "exposed" && key != "eligible" && key != "due" && key != "selected" && key != "submitted" && key != "completed" && key != "denied"
                && key != "denyFairness" && key != "denyRange" && key != "denySample" && key != "denyClip" && key != "denyInactive" && key != "denyAuthority"
                && key != "rangeMin" && key != "rangeMax") return false;
            if (string.IsNullOrEmpty(value) || (value.Length > 1 && value[0] == '0')) return false;
            for (int i = 0; i < value.Length; i++) if (value[i] < '0' || value[i] > '9') return false;
            return true;
        }

        static bool SafeToken(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 64) return false;
            if (value.Length >= 17 && value.StartsWith("7656", StringComparison.Ordinal)) return false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                bool ok = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '.' || c == '_' || c == ':' || c == '-';
                if (!ok) return false;
            }
            return true;
        }
    }

}
