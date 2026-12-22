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
    internal sealed class DiagnosticEvent
    {
        internal string EventId;
        internal string SessionId;
        internal int Sequence;
        internal int Repeats;
        internal string Level;
        internal string Source;
        internal string Message;
        internal string Utc;
        internal string Role;
        internal string Phase;
        internal string Moon;
        internal int? Seed;
        internal string EventType;
        internal string Stack;
        internal string ObjectKey;
        internal string Detail;
        internal int SchemaVersion;
        internal string Scene;
        internal int Frame;
        internal string ContextStatus;
        internal int Bytes;
    }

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
            return name == "Mimic.VoiceSelected" || name == "Mimic.VoiceSent" || name == "Mimic.VoiceReceived"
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
                || name == "Enemy.SpawnRejected" || name == "Bracken.Binding" || name == "Bracken.DragSample" || name == "Bracken.NetworkWarning";
        }

        static bool AllowedField(string key)
        {
            return MoodField(key) || ClockField(key) || key == "operationId" || key == "stage" || key == "reason" || key == "peers"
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
                || key == "samplingCoverage" || key == "sourceCoverage" || key == "totalCoverage"
                || key == "requestedBoostDb" || key == "appliedBoostDb" || key == "inputPeak" || key == "activeRms" || key == "distance";
        }

        static bool IsBool(string key, string value)
        {
            if (key == "bound" || key == "dead" || key == "stackMatch" || key == "held") return value == "true" || value == "false";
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

        static bool IsWholeNumber(string key, string value)
        {
            if (key != "enemyIndex" && key != "enemyCount" && key != "attempts" && key != "pulses" && key != "chunks" && key != "peers" && key != "price" && key != "pack"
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

    internal sealed class DiagnosticsOutbox
    {
        readonly string directory;
        readonly List<DiagnosticEvent> pending = new List<DiagnosticEvent>();
        readonly Dictionary<string, DiagnosticEvent> byContext = new Dictionary<string, DiagnosticEvent>(StringComparer.Ordinal);
        readonly object gate = new object();
        readonly SessionFilePublisher sessions;
        int sequence;
        int dropped;
        int pendingBytes;
        const int ByteBudget = 8 * 1024 * 1024;
        string lastState;
        internal string SessionId;
        internal string PeerId;
        internal string Role;
        internal string Phase;
        internal string Moon;
        internal int? Seed;
        internal string ProductVersion;
        internal string Folder { get { return directory; } }

        internal DiagnosticsOutbox(string directory, string sessionId, string peerId)
        {
            this.directory = directory;
            SessionId = sessionId;
            PeerId = peerId;
            sessions = new SessionFilePublisher(directory);
            DiagnosticSession.Current = sessionId;
        }

        internal int SessionWrites { get { return sessions.Writes; } }

        internal void WaitForSessionFile(int timeoutMs) { sessions.WaitIdle(timeoutMs); }

        internal void UseRound(int seed)
        {
            string tail = PeerId != null && PeerId.Length >= 12 ? PeerId.Substring(PeerId.Length - 12) : (PeerId ?? "peer");
            string next = seed == 0 ? "menu-" + tail : "round-" + seed.ToString(CultureInfo.InvariantCulture) + "-" + tail;
            if (next.Length > 80) next = next.Substring(0, 80);
            PublishSession(next);
        }

        internal void UseSession(string sessionId)
        {
            if (string.IsNullOrEmpty(sessionId) || sessionId.Length < 8 || sessionId.Length > 80) return;
            for (int i = 0; i < sessionId.Length; i++)
            {
                char c = sessionId[i];
                bool ok = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-';
                if (!ok) return;
            }
            PublishSession(sessionId);
        }

        void PublishSession(string sessionId)
        {
            SessionId = sessionId;
            DiagnosticSession.Current = sessionId;
            sessions.Offer(sessionId);
        }

        internal bool AddState(DiagnosticEvent item)
        {
            if (item == null) return false;
            string key = StateKey(item);
            lock (gate)
            {
                if (key == lastState) return false;
                lastState = key;
            }
            Add(item);
            return true;
        }

        string StateKey(DiagnosticEvent item)
        {
            string session = string.IsNullOrEmpty(item.SessionId) ? SessionId : item.SessionId;
            string role = string.IsNullOrEmpty(item.Role) ? Role : item.Role;
            string phase = string.IsNullOrEmpty(item.Phase) ? Phase : item.Phase;
            string moon = string.IsNullOrEmpty(item.Moon) ? Moon : item.Moon;
            string seed = item.Seed.HasValue ? item.Seed.Value.ToString(CultureInfo.InvariantCulture) : (Seed.HasValue ? Seed.Value.ToString(CultureInfo.InvariantCulture) : "");
            return session + "\n" + role + "\n" + phase + "\n" + moon + "\n" + seed + "\n" + (item.Message ?? "");
        }

        static string ContextKey(DiagnosticEvent item)
        {
            string stack = item.Stack ?? "";
            if (stack.Length > 180) stack = stack.Substring(0, 180);
            return (item.SessionId ?? "") + "\n" + (item.Level ?? "") + "\n" + (item.Source ?? "") + "\n" + (item.Message ?? "") + "\n" + (item.Role ?? "") + "\n" + (item.Phase ?? "") + "\n" + (item.Moon ?? "") + "\n" + (item.Seed.HasValue ? item.Seed.Value.ToString(CultureInfo.InvariantCulture) : "") + "\n" + (item.ObjectKey ?? "") + "\n" + (item.EventType ?? "") + "\n" + stack;
        }

        static bool SameContext(DiagnosticEvent prior, DiagnosticEvent item)
        {
            return ContextKey(prior) == ContextKey(item);
        }

        internal void Add(DiagnosticEvent item)
        {
            item.Message = DiagnosticsText.Clean(item.Message);
            item.Source = DiagnosticsText.Clean(item.Source);
            bool stackCut;
            item.Stack = string.IsNullOrEmpty(item.Stack) ? null : DiagnosticsText.CleanLimited(item.Stack, 12288, out stackCut);
            if (string.IsNullOrEmpty(item.EventType))
            {
                string mesh = LogContract.MeshName(item.Message);
                if (mesh != null)
                {
                    item.EventType = "NavMesh.UnreadableMesh";
                    if (string.IsNullOrEmpty(item.Detail)) item.Detail = LogContract.NavMeshDetail(mesh);
                }
            }
            item.Detail = LogContract.Bound(item.Detail);
            item.Bytes = Encoding.UTF8.GetByteCount(item.Message ?? "") + Encoding.UTF8.GetByteCount(item.Stack ?? "") + Encoding.UTF8.GetByteCount(item.Detail ?? "") + Encoding.UTF8.GetByteCount(item.Source ?? "");
            if (item.Bytes > 24 * 1024)
            {
                item.Detail = "{\"capture\":\"partial\",\"truncatedFields\":[\"event\"]}";
                item.Bytes = Encoding.UTF8.GetByteCount(item.Message ?? "") + Encoding.UTF8.GetByteCount(item.Stack ?? "") + Encoding.UTF8.GetByteCount(item.Detail) + Encoding.UTF8.GetByteCount(item.Source ?? "");
            }
            if (item.SchemaVersion < 1) item.SchemaVersion = string.IsNullOrEmpty(item.EventType) ? 1 : 2;
            lock (gate)
            {
                if (string.IsNullOrEmpty(item.SessionId)) item.SessionId = SessionId;
                if (string.IsNullOrEmpty(item.Role)) item.Role = Role;
                if (string.IsNullOrEmpty(item.Phase)) item.Phase = Phase;
                if (string.IsNullOrEmpty(item.Moon)) item.Moon = Moon;
                if (!item.Seed.HasValue) item.Seed = Seed;
                if (item.Repeats < 1) item.Repeats = 1;
                string key = ContextKey(item);
                DiagnosticEvent prior;
                if (byContext.TryGetValue(key, out prior))
                {
                    prior.Repeats += item.Repeats;
                    return;
                }
                bool overCount = pending.Count >= 2000;
                bool overBytes = pendingBytes + item.Bytes > ByteBudget;
                if (overCount || overBytes)
                {
                    int dropAt = -1;
                    for (int i = 0; i < pending.Count; i++)
                    {
                        if (pending[i].Level == "State" || pending[i].Level == "Info") { dropAt = i; break; }
                    }
                    if (dropAt < 0 || (item.Level != "Error" && item.Level != "Fatal"))
                    {
                        dropped++;
                        return;
                    }
                    pendingBytes -= pending[dropAt].Bytes;
                    byContext.Remove(ContextKey(pending[dropAt]));
                    pending.RemoveAt(dropAt);
                    dropped++;
                    if (pendingBytes + item.Bytes > ByteBudget)
                    {
                        dropped++;
                        return;
                    }
                }
                sequence++;
                item.Sequence = sequence;
                if (string.IsNullOrEmpty(item.EventId)) item.EventId = "event-" + Guid.NewGuid().ToString("N");
                pending.Add(item);
                pendingBytes += item.Bytes;
                byContext[key] = item;
            }
        }

        internal string Flush()
        {
            DiagnosticEvent[] live;
            DiagnosticEvent[] batch;
            int lost;
            lock (gate)
            {
                if (pending.Count == 0) return null;
                string session = pending[0].SessionId;
                int take = 0;
                for (int i = 0; i < pending.Count && take < 150; i++) if (pending[i].SessionId == session) take++;
                live = new DiagnosticEvent[take];
                batch = new DiagnosticEvent[take];
                int filled = 0;
                for (int i = 0; i < pending.Count && filled < take; i++)
                {
                    if (pending[i].SessionId != session) continue;
                    live[filled] = pending[i];
                    batch[filled] = CopyEvent(pending[i]);
                    filled++;
                }
                lost = dropped;
            }
            string batchId = "batch-" + Guid.NewGuid().ToString("N");
            string json = Fit(batchId, ref batch, lost);
            try
            {
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, batchId + ".json");
                string temporary = path + ".tmp";
                File.WriteAllText(temporary, json, new UTF8Encoding(false));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temporary, path);
                lock (gate)
                {
                    for (int i = 0; i < batch.Length; i++)
                    {
                        if (!pending.Contains(live[i])) continue;
                        if (live[i].Repeats <= batch[i].Repeats)
                        {
                            pendingBytes -= live[i].Bytes;
                            byContext.Remove(ContextKey(live[i]));
                            pending.Remove(live[i]);
                        }
                        else KeepRemainder(live[i], batch[i].Repeats);
                    }
                    dropped -= lost;
                    if (dropped < 0) dropped = 0;
                }
                Trim();
                return path;
            }
            catch (Exception)
            {
                return null;
            }
        }

        string Fit(string batchId, ref DiagnosticEvent[] batch, int lost)
        {
            string json = Build(batchId, batch, lost);
            while (batch.Length > 1 && new UTF8Encoding(false).GetByteCount(json) > 200000)
            {
                DiagnosticEvent[] smaller = new DiagnosticEvent[batch.Length / 2];
                Array.Copy(batch, smaller, smaller.Length);
                batch = smaller;
                json = Build(batchId, batch, lost);
            }
            return json;
        }

        internal string[] QueuedFiles()
        {
            return Files("batch-*.json");
        }

        internal string[] ReportFiles()
        {
            return Files("report-*.json");
        }

        string[] Files(string pattern)
        {
            if (!Directory.Exists(directory)) return new string[0];
            string[] files = Directory.GetFiles(directory, pattern);
            Array.Sort(files, delegate(string left, string right) { return File.GetLastWriteTimeUtc(left).CompareTo(File.GetLastWriteTimeUtc(right)); });
            return files;
        }

        internal int Pending
        {
            get { lock (gate) return pending.Count; }
        }

        string Build(string batchId, DiagnosticEvent[] batch, int lost)
        {
            string session = batch.Length > 0 && !string.IsNullOrEmpty(batch[0].SessionId) ? batch[0].SessionId : SessionId;
            StringBuilder json = new StringBuilder();
            json.Append("{\"batchId\":").Append(Quote(batchId))
                .Append(",\"sessionId\":").Append(Quote(session))
                .Append(",\"peerId\":").Append(Quote(PeerId))
                .Append(",\"role\":").Append(Quote(Role ?? ""))
                .Append(",\"productVersion\":").Append(Quote(ProductVersion ?? ""))
                .Append(",\"dropped\":").Append(lost.ToString(CultureInfo.InvariantCulture))
                .Append(",\"events\":[");
            for (int i = 0; i < batch.Length; i++)
            {
                if (i > 0) json.Append(',');
                DiagnosticEvent item = batch[i];
                json.Append("{\"eventId\":").Append(Quote(item.EventId))
                    .Append(",\"sequence\":").Append(item.Sequence.ToString(CultureInfo.InvariantCulture))
                    .Append(",\"repeats\":").Append(item.Repeats.ToString(CultureInfo.InvariantCulture))
                    .Append(",\"level\":").Append(Quote(item.Level ?? ""))
                    .Append(",\"source\":").Append(Quote(item.Source ?? ""))
                    .Append(",\"message\":").Append(Quote(item.Message ?? ""))
                    .Append(",\"utc\":").Append(Quote(item.Utc ?? ""))
                    .Append(",\"role\":").Append(Quote(item.Role ?? Role ?? ""))
                    .Append(",\"phase\":").Append(Quote(item.Phase ?? ""))
                    .Append(",\"moon\":").Append(Quote(item.Moon ?? ""));
                if (item.Seed.HasValue) json.Append(",\"seed\":").Append(item.Seed.Value.ToString(CultureInfo.InvariantCulture));
                if (item.SchemaVersion > 1) json.Append(",\"schemaVersion\":").Append(item.SchemaVersion.ToString(CultureInfo.InvariantCulture));
                if (!string.IsNullOrEmpty(item.EventType)) json.Append(",\"eventType\":").Append(Quote(item.EventType));
                if (!string.IsNullOrEmpty(item.Stack)) json.Append(",\"stack\":").Append(Quote(item.Stack));
                if (!string.IsNullOrEmpty(item.ObjectKey)) json.Append(",\"objectKey\":").Append(Quote(item.ObjectKey));
                if (!string.IsNullOrEmpty(item.Scene)) json.Append(",\"scene\":").Append(Quote(item.Scene));
                if (item.Frame > 0) json.Append(",\"frame\":").Append(item.Frame.ToString(CultureInfo.InvariantCulture));
                if (!string.IsNullOrEmpty(item.ContextStatus)) json.Append(",\"contextStatus\":").Append(Quote(item.ContextStatus));
                if (!string.IsNullOrEmpty(item.Detail)) json.Append(",\"detail\":").Append(item.Detail);
                json.Append('}');
            }
            json.Append("]}");
            return json.ToString();
        }

        internal static void KeepRemainder(DiagnosticEvent live, int delivered)
        {
            if (live == null || live.Repeats <= delivered) return;
            live.Repeats -= delivered;
            live.EventId = "event-" + Guid.NewGuid().ToString("N");
        }

        internal static void TrimStored(string folder)
        {
            DiagnosticsOutbox spare = new DiagnosticsOutbox(folder, "trim", "trim");
            spare.Trim();
        }

        static DiagnosticEvent CopyEvent(DiagnosticEvent item)
        {
            return new DiagnosticEvent
            {
                EventId = item.EventId,
                SessionId = item.SessionId,
                Sequence = item.Sequence,
                Repeats = item.Repeats,
                Level = item.Level,
                Source = item.Source,
                Message = item.Message,
                Utc = item.Utc,
                Role = item.Role,
                Phase = item.Phase,
                Moon = item.Moon,
                Seed = item.Seed,
                EventType = item.EventType,
                Stack = item.Stack,
                ObjectKey = item.ObjectKey,
                Detail = item.Detail,
                SchemaVersion = item.SchemaVersion,
                Scene = item.Scene,
                Frame = item.Frame,
                ContextStatus = item.ContextStatus,
                Bytes = item.Bytes
            };
        }

        void Trim()
        {
            if (!Directory.Exists(directory)) return;
            FileInfo[] all = new DirectoryInfo(directory).GetFiles();
            var kept = new List<FileInfo>();
            for (int i = 0; i < all.Length; i++)
            {
                string name = all[i].Name;
                if (name.StartsWith("batch-", StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith("report-", StringComparison.OrdinalIgnoreCase)
                    || name.EndsWith(".rejected", StringComparison.OrdinalIgnoreCase))
                    kept.Add(all[i]);
            }
            FileInfo[] files = kept.ToArray();
            long total = 0;
            Array.Sort(files, delegate(FileInfo left, FileInfo right) { return right.LastWriteTimeUtc.CompareTo(left.LastWriteTimeUtc); });
            DateTime cutoff = DateTime.UtcNow.AddDays(-3);
            for (int i = 0; i < files.Length; i++)
            {
                total += files[i].Length;
                if (total > 50L * 1024L * 1024L || files[i].LastWriteTimeUtc < cutoff) files[i].Delete();
            }
        }

        internal static int Upload(string endpoint, string token, string pathSuffix, string body, out string responseText)
        {
            responseText = "";
            return UploadRequest(endpoint, token, pathSuffix, body, out responseText);
        }

        static int UploadRequest(string endpoint, string token, string pathSuffix, string body, out string responseText)
        {
            responseText = "";
            if (!DiagnosticsText.CanUpload(endpoint) || string.IsNullOrWhiteSpace(token)) return 0;
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(endpoint.Trim().TrimEnd('/') + pathSuffix);
            request.Method = "POST";
            request.ContentType = "application/json";
            request.Timeout = 10000;
            request.Headers[HttpRequestHeader.Authorization] = "Bearer " + token.Trim();
            byte[] raw = new UTF8Encoding(false).GetBytes(body);
            byte[] bytes = Gzip(raw);
            if (bytes != raw) request.Headers["Content-Encoding"] = "gzip";
            request.ContentLength = bytes.Length;
            try
            {
                using (Stream stream = request.GetRequestStream()) stream.Write(bytes, 0, bytes.Length);
                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                {
                    int status = (int)response.StatusCode;
                    using (StreamReader reader = new StreamReader(response.GetResponseStream())) responseText = reader.ReadToEnd();
                    return status;
                }
            }
            catch (WebException error)
            {
                HttpWebResponse response = error.Response as HttpWebResponse;
                if (response == null) return 0;
                return (int)response.StatusCode;
            }
        }

        static byte[] Gzip(byte[] raw)
        {
            try
            {
                using (MemoryStream memory = new MemoryStream())
                {
                    using (GZipStream gzip = new GZipStream(memory, CompressionMode.Compress, true)) gzip.Write(raw, 0, raw.Length);
                    return memory.ToArray();
                }
            }
            catch (Exception)
            {
                return raw;
            }
        }

        static string Quote(string value)
        {
            StringBuilder builder = new StringBuilder(value.Length + 2);
            builder.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '\\': builder.Append("\\\\"); break;
                    case '"': builder.Append("\\\""); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '\t': builder.Append("\\t"); break;
                    default:
                        if (c < ' ') builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else builder.Append(c);
                        break;
                }
            }
            builder.Append('"');
            return builder.ToString();
        }
    }

    internal sealed class SessionFilePublisher
    {
        readonly string directory;
        readonly object gate = new object();
        Thread worker;
        string pending;
        string inflight;
        int pendingRevision;
        string published;
        int writes;
        int failures;
        bool busy;

        internal static volatile bool BlockWrites;

        internal SessionFilePublisher(string directory)
        {
            this.directory = directory;
        }

        internal int Writes { get { lock (gate) return writes; } }

        internal void Offer(string sessionId)
        {
            if (string.IsNullOrEmpty(sessionId)) return;
            lock (gate)
            {
                if (sessionId == pending || sessionId == inflight || sessionId == published) return;
                pending = sessionId;
                pendingRevision++;
                if (worker == null)
                {
                    worker = new Thread(Loop);
                    worker.IsBackground = true;
                    worker.Name = "CEGA session-id";
                    worker.Start();
                }
                Monitor.PulseAll(gate);
            }
        }

        internal void WaitIdle(int timeoutMs)
        {
            lock (gate)
            {
                int start = Environment.TickCount;
                while ((pending != null || busy) && unchecked(Environment.TickCount - start) < timeoutMs)
                    Monitor.Wait(gate, 50);
            }
        }

        void Loop()
        {
            while (true)
            {
                string sessionId;
                int revision;
                lock (gate)
                {
                    while (pending == null || BlockWrites) Monitor.Wait(gate, 50);
                    if (pending == null) continue;
                    sessionId = pending;
                    revision = pendingRevision;
                    pending = null;
                    inflight = sessionId;
                    busy = true;
                }
                bool ok = false;
                try { ok = Write(sessionId); }
                catch (Exception) { ok = false; }
                lock (gate)
                {
                    writes++;
                    busy = false;
                    inflight = null;
                    if (ok && pendingRevision == revision) published = sessionId;
                    else if (!ok)
                    {
                        failures++;
                        if (pending == null && failures < 5)
                        {
                            pending = sessionId;
                            pendingRevision = revision;
                        }
                    }
                    else failures = 0;
                    Monitor.PulseAll(gate);
                }
                if (!ok) Thread.Sleep(200);
            }
        }

        bool Write(string sessionId)
        {
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "session-id");
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, sessionId, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
            if (File.Exists(temporary)) File.Delete(temporary);
            return true;
        }
    }
}
