using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using UnityEngine;

namespace CEGACompany
{
    internal static partial class VoiceLibrary
    {
        internal const int Capacity = 60;
        internal const int PerSpeaker = 24;
        private const float MinSeconds = 1.5f;
        private const float MaxSeconds = 6f;
        private const int MaxCaptureSeconds = 60;
        private const int WireRate = 16000;
        private const int WireChunkSamples = 1500;

        internal sealed class Phrase
        {
            public string Id;
            public string PeerId;
            public string Fingerprint;
            public long CreatedUtc;
            public long LastPlayedUtc;
            public int PlayCount;
            public int Frequency;
            public float[] Pcm;
        }

        private static readonly List<Phrase> phrases = new List<Phrase>();
        private static readonly System.Random rng = new System.Random();
        private static string folder;
        private static string clipsFolder;
        private static string localPeer = "";
        private static string activePeer;
        private static string lastCrewPeer;
        private static string lastPlayedId;
        private static bool enabled;
        private static bool sessionOnly;
        private static bool localOnly;
        private static bool recoveredIndex;
        private static AudioClip playing;
        private static int maxAge = 30;
        private static long sessionStart;
        private static DateTime nextPrune;
        private static readonly Dictionary<ulong, string> clients = new Dictionary<ulong, string>();
        private static readonly Dictionary<ulong, int> protocols = new Dictionary<ulong, int>();
        internal static Action<Phrase> PhraseStored;
        internal static Action<byte[][]> BroadcastReady;
        private static readonly Dictionary<int, AudioClip> liveClips = new Dictionary<int, AudioClip>();
        private static readonly List<AudioClip> retired = new List<AudioClip>();
        private static readonly Dictionary<int, bool> mimicLocal = new Dictionary<int, bool>();
        private static readonly Queue<DiskJob> diskJobs = new Queue<DiskJob>();
        private static readonly object diskGate = new object();
        private static readonly Dictionary<string, ulong> peerOwners = new Dictionary<string, ulong>();
        private static Thread diskThread;
        private static int diskFailures;
        private static int queuedBytes;
        private static bool diskBusy;
        private static string pendingIndexBody;
        private static bool pendingIndexBackup;
        internal const int MaxDiskJobs = 8;
        internal const int MaxDiskBytes = 4 * 1024 * 1024;
        // Off by default so the harness still sees index.tsv before Capture returns.
        // The game turns this on from Update; PCM and the shelf stay on the caller.
        internal static bool DeferDisk;
        internal static Func<double> Unit = null;
        internal static Action<string> Notice;
        internal static string LastStatus = "";
        internal static bool Enabled { get { return enabled; } }

        // Playback packets can carry the current lobby's speaker slot. The slot
        // never identifies a recording on disk and is discarded on disconnect.
        private static readonly Dictionary<ulong, WireClip> crewEchoes = new Dictionary<ulong, WireClip>();
        private static readonly Queue<ulong> echoOrder = new Queue<ulong>();

        internal static Phrase ForPlayback(Phrase phrase, ulong localClient)
        {
            if (phrase == null) return null;
            ulong slot;
            if (phrase.PeerId == localPeer) slot = localClient;
            else if (!peerOwners.TryGetValue(phrase.PeerId, out slot)) return phrase;
            return new Phrase { Id = phrase.Id, PeerId = "peer-slot-" + slot.ToString(System.Globalization.CultureInfo.InvariantCulture),
                CreatedUtc = phrase.CreatedUtc, Frequency = phrase.Frequency, Pcm = phrase.Pcm };
        }

        internal static void RememberCrewEcho(WireClip clip, ulong localClient)
        {
            const string prefix = "peer-slot-";
            ulong slot;
            if (!enabled || clip == null || clip.Kind != 3 || clip.PeerId == null ||
                !clip.PeerId.StartsWith(prefix, StringComparison.Ordinal) ||
                !ulong.TryParse(clip.PeerId.Substring(prefix.Length), System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out slot) || slot == localClient ||
                clip.Pcm == null || clip.Frequency < 8000 || clip.Frequency > WireRate ||
                clip.Pcm.Length < clip.Frequency || clip.Pcm.Length > clip.Frequency * 6) return;
            if (!crewEchoes.ContainsKey(slot))
            {
                if (echoOrder.Count >= 8) crewEchoes.Remove(echoOrder.Dequeue());
                echoOrder.Enqueue(slot);
            }
            crewEchoes[slot] = clip;
        }

        internal static bool CrewEcho(ulong slot, bool host, out float[] pcm, out int frequency)
        {
            pcm = null; frequency = 0;
            if (!enabled) return false;
            if (host)
            {
                string peer = PeerForClient(slot);
                if (peer == null || peer == localPeer) return false;
                for (int i = phrases.Count - 1; i >= 0; --i)
                {
                    Phrase p = phrases[i];
                    if (p.PeerId != peer || p.Pcm == null || p.Frequency < 8000) continue;
                    pcm = p.Pcm; frequency = p.Frequency; return true;
                }
                return false;
            }
            WireClip echo;
            if (!crewEchoes.TryGetValue(slot, out echo)) return false;
            pcm = echo.Pcm; frequency = echo.Frequency; return true;
        }

        internal static int Count { get { return phrases.Count; } }
        internal static string ActivePeer { get { return activePeer; } }
        internal static string LocalPeer { get { return localPeer; } }
        internal static IList<Phrase> Phrases { get { return phrases; } }

        internal static double Weight(int playCount)
        {
            if (playCount <= 0) return 4d;
            return 1d / (1d + playCount);
        }

        internal static string DefaultDirectory()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CEGA Company", "Voices");
        }

        internal static string ReadLocalPeerFile()
        {
            string directory = DefaultDirectory();
            string peerPath = Path.Combine(directory, "peer-id");
            string saved = ReadPeer(peerPath);
            if (saved.Length > 0) return saved;
            if (File.Exists(Path.Combine(directory, "index.tsv")) ||
                File.Exists(Path.Combine(directory, "index.tsv.bak"))) return "";
            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string diagnostics = ReadPeer(Path.Combine(root, "CEGA Company", "Diagnostics", "peer-id"));
            string chosen = diagnostics.Length > 0 ? diagnostics : ("peer-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(directory);
                using (var stream = new FileStream(peerPath, FileMode.CreateNew, FileAccess.Write))
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false))) writer.Write(chosen);
                return chosen;
            }
            catch (Exception) { return ReadPeer(peerPath); }
        }

        internal static void Open(bool allow, bool persist, bool deleteOnDisable, int maxAgeDays, string directory, string peer)
        {
            FlushDisk();
            ReleaseClip();
            enabled = allow;
            sessionOnly = allow && !persist;
            localOnly = false;
            localPeer = peer == null ? "" : peer;
            phrases.Clear();
            activePeer = null;
            lastPlayedId = null;
            clients.Clear();
            folder = null;
            clipsFolder = null;
            if (!allow)
            {
                if (deleteOnDisable) DeleteStore(directory);
                return;
            }
            BeginSession();
            if (!persist) return;
            if (!ValidPeer(peer))
            {
                if (Notice != null) Notice("Voice library was kept on disk because its local owner ID is unavailable.");
                return;
            }
            UseFolder(directory, peer);
            localOnly = false;
            maxAge = maxAgeDays;
            PruneAge(maxAgeDays);
        }

        internal static void BeginSession() { sessionStart = DateTime.UtcNow.Ticks; }

        internal static int LobbyGeneration { get; private set; }

        internal static int SharedEpoch { get; private set; }

        internal static void NoteEpoch(int epoch)
        {
            if (epoch > 0) SharedEpoch = epoch;
        }

        // A new NetworkManager starts a freshness boundary. The phrase archive stays.
        internal static void BeginLobby()
        {
            LobbyGeneration++;
            lastCrewPeer = null;
            sessionStart = DateTime.UtcNow.Ticks;
            ReleaseClip();
        }

        internal static void EndConnection()
        {
            crewEchoes.Clear();
            echoOrder.Clear();
            clients.Clear();
            peerOwners.Clear();
            protocols.Clear();
        }

        internal static void ForgetClient(ulong clientId)
        {
            crewEchoes.Remove(clientId);
            if (echoOrder.Contains(clientId))
            {
                int count = echoOrder.Count;
                while (count-- > 0) { ulong id = echoOrder.Dequeue(); if (id != clientId) echoOrder.Enqueue(id); }
            }
            string peer;
            if (clients.TryGetValue(clientId, out peer)) peerOwners.Remove(peer);
            clients.Remove(clientId);
            protocols.Remove(clientId);
        }

        internal static void NoteProtocol(ulong clientId, int version)
        {
            if (version < 1) return;
            protocols[clientId] = version;
        }

        internal static int ProtocolOf(ulong clientId)
        {
            int version;
            if (protocols.TryGetValue(clientId, out version)) return version;
            return 0;
        }

        internal static bool RegisterClient(ulong clientId, string peer)
        {
            if (!ValidPeer(peer)) return false;
            string existing;
            if (clients.TryGetValue(clientId, out existing)) return existing == peer;
            ulong owner;
            if (peerOwners.TryGetValue(peer, out owner) && owner != clientId) return false;
            clients[clientId] = peer;
            peerOwners[peer] = clientId;
            return true;
        }

        internal static string PeerForClient(ulong clientId)
        {
            string peer;
            if (clients.TryGetValue(clientId, out peer)) return peer;
            return null;
        }

        internal static void NoteMimic(int id, bool local) { mimicLocal[id] = local; }

        internal static bool LibraryVoiceAllowed(int id)
        {
            bool local;
            if (!mimicLocal.TryGetValue(id, out local)) return true;
            return local;
        }

        internal static void Maintain()
        {
            RetireFinished();
            if (diskFailures > 0)
            {
                diskFailures = 0;
                ReportWriteFailure();
            }
            if (!enabled || folder == null) return;
            if (DateTime.UtcNow < nextPrune) return;
            nextPrune = DateTime.UtcNow.AddSeconds(60);
            PruneAge(maxAge);
        }

        internal static void Close()
        {
            FlushDisk();
            ReleaseClip();
            mimicLocal.Clear();
            clients.Clear();
            enabled = false;
        }

        internal static void ReportCapture(int saved)
        {
            if (Notice != null) Notice("Voice library: saved " + saved + " phrase(s); " +
                Count + "/" + Capacity + (sessionOnly ? " in memory." : " on disk."));
        }

        internal static void UseFolder(string path, string peer)
        {
            enabled = true;
            sessionOnly = false;
            localOnly = false;
            folder = path;
            clipsFolder = Path.Combine(path, "clips");
            localPeer = peer == null ? "" : peer;
            phrases.Clear();
            activePeer = null;
            lastPlayedId = null;
            try
            {
                Directory.CreateDirectory(clipsFolder);
                Load();
            }
            catch (Exception)
            {
                phrases.Clear();
                folder = null;
                clipsFolder = null;
                if (Notice != null) Notice("Voice library could not read its archive. Existing files were kept.");
            }
        }

        private static bool DeleteStore(string directory)
        {
            if (directory == null || directory.Length == 0 || !Directory.Exists(directory)) { LastStatus = "absent"; return true; }
            if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) { LastStatus = "refused"; return false; }
            try
            {
                string clips = Path.Combine(directory, "clips");
                if (Directory.Exists(clips) && (File.GetAttributes(clips) & FileAttributes.ReparsePoint) == 0) Directory.Delete(clips, true);
                string index = Path.Combine(directory, "index.tsv");
                if (File.Exists(index)) File.Delete(index);
                if (File.Exists(index + ".tmp")) File.Delete(index + ".tmp");
                if (File.Exists(index + ".bak")) File.Delete(index + ".bak");
                LastStatus = "deleted";
                return true;
            }
            catch (Exception)
            {
                LastStatus = "delete-failed";
                if (Notice != null) Notice("Voice library could not delete its files.");
                return false;
            }
        }

        private static void DropUnowned()
        {
            if (!localOnly || localPeer == null || localPeer.Length == 0) return;
            bool changed = false;
            for (int i = phrases.Count - 1; i >= 0; i--)
            {
                if (phrases[i].PeerId == localPeer) continue;
                try { if (clipsFolder != null) File.Delete(Path.Combine(clipsFolder, phrases[i].Id + ".wav")); }
                catch (Exception) { }
                phrases.RemoveAt(i);
                changed = true;
            }
            if (changed) Save();
        }

        private static void PruneAge(int days)
        {
            if (days <= 0 || folder == null) return;
            long cutoff = DateTime.UtcNow.AddDays(-days).Ticks;
            bool changed = false;
            int removed = 0;
            int failed = 0;
            for (int i = phrases.Count - 1; i >= 0; i--)
            {
                if (phrases[i].CreatedUtc >= cutoff) continue;
                try
                {
                    string file = Path.Combine(clipsFolder, phrases[i].Id + ".wav");
                    if (File.Exists(file)) File.Delete(file);
                    phrases.RemoveAt(i);
                    removed++;
                    changed = true;
                }
                catch (Exception) { failed++; }
            }
            if (changed) Save();
            if (removed > 0 && Notice != null) Notice("Voice library removed " + removed + " expired phrases.");
            if (failed > 0 && Notice != null) Notice("Voice library could not delete " + failed + " files.");
        }

        internal static string PeerForRecording(string clipName, string ownPeer, string localPlayerName)
        {
            if (ownPeer == null || ownPeer.Length == 0) ownPeer = "peer-local";
            string stem = FileStem(clipName);
            if (stem.Length == 0) return null;
            if (stem.StartsWith("MicrophoneRawAudio", StringComparison.Ordinal) || stem.StartsWith("PreprocessorOutputAudio", StringComparison.Ordinal))
                return ownPeer;
            string speaker = SpeakerFromDiagnostic(stem);
            if (speaker == null) return null;
            if (localPlayerName != null && localPlayerName.Length > 0 && string.Equals(speaker, localPlayerName, StringComparison.Ordinal))
                return ownPeer;
            return Anonymous(speaker);
        }

        internal static int Capture(float[] mono, int frequency, string peerId, long createdUtc)
        {
            if (!enabled || mono == null || !ValidPeer(peerId) || frequency < 8000 || frequency > 96000) return 0;
            if (localOnly && peerId != localPeer) return 0;
            if (folder == null && !sessionOnly) return 0;
            List<float[]> slices = Slice(mono, frequency);
            int added = 0;
            for (int i = 0; i < slices.Count; i++)
                if (Store(slices[i], frequency, peerId, createdUtc + i)) added++;
            return added;
        }

        internal static void Remember(AudioClip clip, string peerId)
        {
            if (!enabled || clip == null) return;
            if (localOnly && peerId != localPeer) return;
            if (folder == null && !sessionOnly) return;
            float[] mono = ReadMono(clip);
            if (mono == null) return;
            Capture(mono, clip.frequency, peerId, DateTime.UtcNow.Ticks);
        }

        internal static Phrase ChoosePhrase()
        {
            if (phrases.Count == 0) return null;
            List<Phrase> owned = PhrasesOf(activePeer);
            if (owned.Count == 0)
            {
                activePeer = PickPeer();
                owned = PhrasesOf(activePeer);
            }
            return Take(owned);
        }

        internal static Phrase ChooseForDonor(string peer)
        {
            List<Phrase> owned;
            if (peer != null && peer.Length > 0)
            {
                owned = PhrasesOf(peer);
                if (owned.Count == 0) return null;
                activePeer = peer;
            }
            else
            {
                owned = PhrasesOf(activePeer);
                if (owned.Count == 0)
                {
                    activePeer = PickPeer();
                    owned = PhrasesOf(activePeer);
                }
            }
            return Take(PreferFresh(owned));
        }

        internal static Phrase ChooseForCrew()
        {
            List<Phrase> crew = new List<Phrase>();
            List<Phrase> different = new List<Phrase>();
            for (int i = 0; i < phrases.Count; i++)
            {
                Phrase phrase = phrases[i];
                if (phrase.PeerId != localPeer && !peerOwners.ContainsKey(phrase.PeerId)) continue;
                crew.Add(phrase);
                if (phrase.PeerId != lastCrewPeer) different.Add(phrase);
            }
            Phrase selected = Take(PreferFresh(different.Count == 0 ? crew : different));
            if (selected != null) lastCrewPeer = selected.PeerId;
            return selected;
        }

        internal static int AcceptRemote(float[] pcm, int frequency, string peerId, long createdUtc)
        {
            if (!enabled || pcm == null || !ValidPeer(peerId) || frequency < 8000 || frequency > WireRate) return 0;
            if (localOnly && peerId != localPeer) return 0;
            if (folder == null && !sessionOnly) return 0;
            int min = (int)(frequency * MinSeconds);
            int max = frequency * (int)MaxSeconds;
            if (pcm.Length < min || pcm.Length > max) return Capture(pcm, frequency, peerId, createdUtc);
            return Store(pcm, frequency, peerId, createdUtc) ? 1 : 0;
        }

        private static Phrase Take(List<Phrase> owned)
        {
            if (owned == null || owned.Count == 0) return null;
            List<Phrase> pool = new List<Phrase>();
            for (int i = 0; i < owned.Count; i++)
            {
                if (owned.Count > 1 && owned[i].Id == lastPlayedId) continue;
                pool.Add(owned[i]);
            }
            if (pool.Count == 0) pool = owned;
            Phrase pick = Weighted(pool);
            pick.PlayCount++;
            pick.LastPlayedUtc = DateTime.UtcNow.Ticks;
            lastPlayedId = pick.Id;
            Save();
            return pick;
        }

        private static List<Phrase> PreferFresh(List<Phrase> owned)
        {
            if (owned == null || sessionStart <= 0) return owned;
            List<Phrase> fresh = new List<Phrase>();
            for (int i = 0; i < owned.Count; i++)
                if (owned[i].CreatedUtc >= sessionStart) fresh.Add(owned[i]);
            return fresh.Count > 0 ? fresh : owned;
        }

        internal static AudioClip ChooseClip() { return ChooseClip(0); }

        internal static AudioClip ChooseClip(int owner)
        {
            return ClipFromSamples(ChoosePhrase(), owner);
        }

        internal static AudioClip ClipFromSamples(Phrase phrase, int owner)
        {
            if (phrase == null || phrase.Pcm == null || phrase.Pcm.Length == 0) return null;
            return ClipFromSamples(phrase.Pcm, phrase.Frequency, owner);
        }

        internal static AudioClip ClipFromSamples(float[] pcm, int frequency, int owner)
        {
            if (pcm == null || pcm.Length == 0 || frequency < 8000) return null;
            AudioClip previous;
            if (liveClips.TryGetValue(owner, out previous) && previous != null) UnityEngine.Object.Destroy(previous);
            AudioClip clip = AudioClip.Create("cega-voice", pcm.Length, 1, frequency, false);
            if (clip == null) return null;
            clip.SetData(pcm, 0);
            liveClips[owner] = clip;
            playing = clip;
            RetireFinished();
            return clip;
        }

        internal static void ReleaseOwner(int owner)
        {
            AudioClip clip;
            liveClips.TryGetValue(owner, out clip);
            liveClips.Remove(owner);
            mimicLocal.Remove(owner);
            if (clip == null) return;
            if (clip == playing)
            {
                if (!retired.Contains(clip)) retired.Add(clip);
                return;
            }
            UnityEngine.Object.Destroy(clip);
        }

        private static void RetireFinished()
        {
            for (int i = retired.Count - 1; i >= 0; i--)
            {
                AudioClip clip = retired[i];
                if (clip != null && clip == playing) continue;
                if (clip != null) UnityEngine.Object.Destroy(clip);
                retired.RemoveAt(i);
            }
        }

        internal static void ReleaseClip()
        {
            List<AudioClip> clips = new List<AudioClip>(liveClips.Values);
            liveClips.Clear();
            clips.AddRange(retired);
            retired.Clear();
            for (int i = 0; i < clips.Count; i++) if (clips[i] != null) UnityEngine.Object.Destroy(clips[i]);
            playing = null;
        }

        internal static void SetActivePeer(string peer) { activePeer = peer; }
        internal static void ForgetLast() { lastPlayedId = null; }

        private static Phrase Weighted(List<Phrase> pool)
        {
            double total = 0;
            for (int i = 0; i < pool.Count; i++) total += Weight(pool[i].PlayCount);
            double cursor = NextUnit() * total;
            for (int i = 0; i < pool.Count; i++)
            {
                cursor -= Weight(pool[i].PlayCount);
                if (cursor <= 0) return pool[i];
            }
            return pool[pool.Count - 1];
        }

        private static string PickPeer()
        {
            List<string> peers = new List<string>();
            List<double> weights = new List<double>();
            for (int i = 0; i < phrases.Count; i++)
            {
                int at = peers.IndexOf(phrases[i].PeerId);
                if (at < 0)
                {
                    peers.Add(phrases[i].PeerId);
                    weights.Add(Weight(phrases[i].PlayCount));
                }
                else weights[at] += Weight(phrases[i].PlayCount);
            }
            if (peers.Count == 0) return null;
            double total = 0;
            for (int i = 0; i < weights.Count; i++) total += weights[i];
            double cursor = NextUnit() * total;
            for (int i = 0; i < peers.Count; i++)
            {
                cursor -= weights[i];
                if (cursor <= 0) return peers[i];
            }
            return peers[peers.Count - 1];
        }

        private static List<Phrase> PhrasesOf(string peer)
        {
            List<Phrase> owned = new List<Phrase>();
            if (peer == null) return owned;
            for (int i = 0; i < phrases.Count; i++)
                if (phrases[i].PeerId == peer) owned.Add(phrases[i]);
            return owned;
        }

        private static bool Store(float[] pcm, int frequency, string peerId, long createdUtc)
        {
            string fingerprint = Fingerprint(pcm, frequency);
            for (int i = 0; i < phrases.Count; i++)
                if (phrases[i].Fingerprint == fingerprint) return false;
            Phrase phrase = new Phrase();
            phrase.Id = Guid.NewGuid().ToString("N");
            phrase.PeerId = peerId;
            phrase.Fingerprint = fingerprint;
            phrase.CreatedUtc = createdUtc;
            phrase.Frequency = frequency;
            phrase.Pcm = pcm;
            int speakerCount = 0;
            for (int i = 0; i < phrases.Count; i++) if (phrases[i].PeerId == peerId) speakerCount++;
            int oldest = speakerCount >= PerSpeaker ? OldestWhere(peerId) : (phrases.Count >= Capacity ? OldestIndex() : -1);
            Phrase evicted = oldest < 0 ? null : phrases[oldest];
            string path = folder == null ? null : Path.Combine(clipsFolder, phrase.Id + ".wav");
            try
            {
                if (path != null && !DeferDisk) WriteWav(path, pcm, frequency);
                if (evicted != null) phrases.RemoveAt(oldest);
                phrases.Add(phrase);
            }
            catch (Exception)
            {
                if (path != null)
                    try { File.Delete(path); } catch (Exception) { }
                ReportWriteFailure();
                return false;
            }
            if (path != null && DeferDisk)
            {
                if (!QueuePhraseFiles(path, pcm, frequency, evicted))
                {
                    phrases.Remove(phrase);
                    if (evicted != null) phrases.Insert(oldest, evicted);
                    return false;
                }
            }
            else if (path != null && !Save())
            {
                phrases.Remove(phrase);
                if (evicted != null) phrases.Insert(oldest, evicted);
                try { File.Delete(path); } catch (Exception) { }
                return false;
            }
            if (evicted != null)
            {
                if (path != null && !DeferDisk)
                    try { File.Delete(Path.Combine(clipsFolder, evicted.Id + ".wav")); } catch (Exception) { }
                if (evicted.Id == lastPlayedId) lastPlayedId = null;
            }
            if (peerId == localPeer && PhraseStored != null) PhraseStored(phrase);
            return true;
        }

        private static int OldestWhere(string peer)
        {
            int oldest = -1;
            for (int i = 0; i < phrases.Count; i++)
            {
                if (peer != null && phrases[i].PeerId != peer) continue;
                if (oldest < 0 || phrases[i].CreatedUtc < phrases[oldest].CreatedUtc ||
                    (phrases[i].CreatedUtc == phrases[oldest].CreatedUtc && string.CompareOrdinal(phrases[i].Id, phrases[oldest].Id) < 0))
                    oldest = i;
            }
            return oldest;
        }

        private static int OldestIndex() { return OldestWhere(null); }

        private static List<float[]> Slice(float[] mono, int frequency)
        {
            List<float[]> slices = new List<float[]>();
            int start;
            int end;
            Trim(mono, frequency, out start, out end);
            int min = (int)(frequency * MinSeconds);
            int max = frequency * (int)MaxSeconds;
            if (end - start < min) return slices;
            int offset = start;
            while (offset + min <= end && slices.Count < 10)
            {
                int take = Math.Min(max, end - offset);
                if (take < min) break;
                float[] slice = new float[take];
                Array.Copy(mono, offset, slice, 0, take);
                slices.Add(slice);
                offset += take;
                if (end - offset < min) break;
            }
            return slices;
        }

        private static void Trim(float[] mono, int frequency, out int start, out int end)
        {
            int window = Math.Max(1, frequency / 50);
            start = 0;
            end = mono.Length;
            int last = mono.Length - window;
            if (last < 0) return;
            for (int i = 0; i <= last; i += window)
            {
                if (Audible(mono, i, window)) { start = i; break; }
                start = mono.Length;
            }
            for (int i = last; i >= 0; i -= window)
            {
                if (Audible(mono, i, window)) { end = Math.Min(mono.Length, i + window); break; }
                end = 0;
            }
            if (end < start) end = start;
        }

        private static bool Audible(float[] mono, int offset, int count)
        {
            double energy = 0;
            for (int i = 0; i < count; i++)
            {
                float value = mono[offset + i];
                energy += value * value;
            }
            return energy >= count * 0.0001;
        }

        private static float[] ReadMono(AudioClip clip)
        {
            if (clip.channels < 1 || clip.channels > 2 || clip.frequency < 8000 || clip.frequency > 96000) return null;
            if (clip.loadType != AudioClipLoadType.DecompressOnLoad || clip.loadState != AudioDataLoadState.Loaded) return null;
            int frames = clip.samples;
            int cap = clip.frequency * MaxCaptureSeconds;
            if (frames > cap) frames = cap;
            if (frames <= 0) return null;
            float[] interleaved = new float[frames * clip.channels];
            if (!clip.GetData(interleaved, 0)) return null;
            if (clip.channels == 1) return interleaved;
            float[] mono = new float[frames];
            for (int i = 0; i < frames; i++) mono[i] = 0.5f * (interleaved[i * 2] + interleaved[i * 2 + 1]);
            return mono;
        }

        private static WireClip ReadFirst(byte[] packet)
        {
            if (VoiceWire.Reject(packet) != null || packet[2] != 0) return null;
            int kind = packet[1];
            if (kind != 2 && kind != 3) return null;
            int cursor = kind == 3 ? 24 : 20;
            WireClip clip = new WireClip();
            clip.Kind = kind;
            if (kind == 3)
            {
                clip.PlaybackOp = VoiceWire.ReadOp(packet);
                if (packet.Length < cursor + 9) return null;
                clip.ObjectId = unchecked((ulong)ReadLong(packet, cursor));
                cursor += 8;
            }
            if (cursor >= packet.Length) return null;
            int nameLength = packet[cursor];
            cursor++;
            if (nameLength <= 0 || packet.Length < cursor + nameLength + 16) return null;
            clip.PeerId = Encoding.UTF8.GetString(packet, cursor, nameLength);
            if (!ValidPeer(clip.PeerId)) return null;
            cursor += nameLength;
            clip.CreatedUtc = ReadLong(packet, cursor);
            cursor += 8;
            clip.Frequency = ReadInt(packet, cursor);
            cursor += 4;
            int total = ReadInt(packet, cursor);
            cursor += 4;
            int max = clip.Frequency * (int)MaxSeconds;
            if (clip.Frequency < 8000 || clip.Frequency > WireRate || total <= 0 || total > max) return null;
            int samples = (packet.Length - cursor) / 2;
            if (samples <= 0 || samples > total) return null;
            clip.Pcm = new float[total];
            ReadSamples(packet, cursor, clip.Pcm, 0, samples);
            return clip;
        }

        private static int SamplesIn(byte[] packet, bool first, int kind)
        {
            int header = kind == 3 ? 24 : 20;
            if (packet == null || packet.Length < header) return 0;
            if (first)
            {
                int cursor = header + (kind == 3 ? 8 : 0);
                if (packet.Length <= cursor) return 0;
                int nameLength = packet[cursor];
                if (nameLength <= 0) return 0;
                cursor += 1 + nameLength + 16;
                if (packet.Length < cursor) return 0;
                header = cursor;
            }
            return Math.Max(0, (packet.Length - header) / 2);
        }

        private static void ReadSamples(byte[] packet, int cursor, float[] target, int offset, int samples)
        {
            for (int i = 0; i < samples; i++)
            {
                short value = (short)(packet[cursor] | (packet[cursor + 1] << 8));
                target[offset + i] = value / 32767f;
                cursor += 2;
            }
        }

        private static void WriteShort(byte[] packet, int cursor, short value)
        {
            packet[cursor] = (byte)(value & 255);
            packet[cursor + 1] = (byte)((value >> 8) & 255);
        }

        private static void WriteInt(byte[] packet, int cursor, int value)
        {
            WriteShort(packet, cursor, (short)(value & 65535));
            WriteShort(packet, cursor + 2, (short)((value >> 16) & 65535));
        }

        private static void WriteULong(byte[] packet, int cursor, ulong value)
        {
            WriteInt(packet, cursor, unchecked((int)(value & 4294967295UL)));
            WriteInt(packet, cursor + 4, unchecked((int)(value >> 32)));
        }

        private static int ReadInt(byte[] packet, int cursor)
        {
            return (packet[cursor] & 255) | ((packet[cursor + 1] & 255) << 8) | ((packet[cursor + 2] & 255) << 16) | ((packet[cursor + 3] & 255) << 24);
        }

        private static long ReadLong(byte[] packet, int cursor)
        {
            uint low = unchecked((uint)ReadInt(packet, cursor));
            uint high = unchecked((uint)ReadInt(packet, cursor + 4));
            return ((long)high << 32) | low;
        }

        private static float[] Downsample(float[] pcm, int from, int to)
        {
            int count = (int)((long)pcm.Length * to / from);
            if (count < 1) count = 1;
            float[] result = new float[count];
            for (int i = 0; i < count; i++)
            {
                int start = (int)((long)i * from / to);
                int end = (int)((long)(i + 1) * from / to);
                if (end <= start) end = start + 1;
                if (end > pcm.Length) end = pcm.Length;
                double sum = 0;
                for (int sample = start; sample < end; sample++) sum += pcm[sample];
                result[i] = (float)(sum / (end - start));
            }
            return result;
        }

        private static string Fingerprint(float[] pcm, int frequency)
        {
            StringBuilder text = new StringBuilder();
            text.Append(pcm.Length / frequency);
            text.Append(':');
            int points = 64;
            for (int point = 0; point < points; point++)
            {
                int at = point == points - 1 ? pcm.Length - 1 : point * pcm.Length / points;
                float value = pcm[at];
                if (value > 1f) value = 1f;
                if (value < -1f) value = -1f;
                int quantized = (int)Math.Round((value + 1d) * 7.5d);
                if (quantized < 0) quantized = 0;
                if (quantized > 15) quantized = 15;
                text.Append(quantized.ToString("x"));
            }
            return text.ToString();
        }

        private static string SpeakerFromDiagnostic(string stem)
        {
            string body = null;
            if (stem.StartsWith("Decoded_", StringComparison.Ordinal)) body = stem.Substring("Decoded_".Length);
            else if (stem.StartsWith("Output_", StringComparison.Ordinal)) body = stem.Substring("Output_".Length);
            else return null;
            int last = body.LastIndexOf('_');
            if (last <= 0) return null;
            int previous = body.LastIndexOf('_', last - 1);
            if (previous <= 0) return null;
            if (!AllDigits(body.Substring(last + 1)) || !AllDigits(body.Substring(previous + 1, last - previous - 1))) return null;
            string speaker = body.Substring(0, previous);
            return speaker.Length == 0 ? null : speaker;
        }

        private static string Anonymous(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                char[] hex = new char[32];
                for (int i = 0; i < 16; i++)
                {
                    hex[i * 2] = Hex(hash[i] >> 4);
                    hex[i * 2 + 1] = Hex(hash[i] & 15);
                }
                return "peer-" + new string(hex);
            }
        }

        private static char Hex(int value) { return (char)(value < 10 ? '0' + value : 'a' + value - 10); }

        private static bool AllDigits(string text)
        {
            if (text.Length == 0) return false;
            for (int i = 0; i < text.Length; i++) if (text[i] < '0' || text[i] > '9') return false;
            return true;
        }

        private static bool ValidPeer(string peer)
        {
            return peer != null && peer.StartsWith("peer-", StringComparison.Ordinal) && peer.Length >= 8 && peer.Length <= 80 && peer.IndexOf('\t') < 0 && peer.IndexOf('\n') < 0 && peer.IndexOf('\r') < 0;
        }

        private static string FileStem(string clipName)
        {
            if (clipName == null) return "";
            string text = clipName.Replace('\\', '/');
            int query = text.IndexOf('?');
            if (query >= 0) text = text.Substring(0, query);
            int slash = text.LastIndexOf('/');
            if (slash >= 0) text = text.Substring(slash + 1);
            if (text.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) text = text.Substring(0, text.Length - 4);
            return text;
        }

        private static string ReadPeer(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    string saved = File.ReadAllText(path).Trim();
                    if (ValidPeer(saved)) return saved;
                }
            }
            catch (Exception) { }
            return "";
        }

        private static double NextUnit()
        {
            double value = Unit != null ? Unit() : rng.NextDouble();
            if (value < 0) return 0;
            if (value > 0.999999) return 0.999999;
            return value;
        }

    }
}
