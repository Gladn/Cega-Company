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
        private static void Load()
        {
            string index = Path.Combine(folder, "index.tsv");
            recoveredIndex = false;
            if (TryLoad(index)) return;
            if (TryLoad(index + ".bak"))
            {
                recoveredIndex = true;
                if (Notice != null) Notice("Voice library loaded its last readable backup index.");
                return;
            }
            if (File.Exists(index) || File.Exists(index + ".bak"))
                throw new IOException("The voice library index could not be read.");
        }

        private static bool TryLoad(string index)
        {
            if (!File.Exists(index)) return false;
            string[] lines;
            try { lines = File.ReadAllText(index, Encoding.UTF8).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries); }
            catch (IOException) { return false; }
            if (lines.Length == 0 || lines[0].Trim() != "1") return false;
            List<Phrase> loaded = new List<Phrase>();
            string loadedActive = null;
            string loadedLast = null;
            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i].Trim('\r');
                if (line.StartsWith("A\t", StringComparison.Ordinal)) loadedActive = line.Substring(2);
                else if (line.StartsWith("L\t", StringComparison.Ordinal)) loadedLast = line.Substring(2);
                else if (line.StartsWith("P\t", StringComparison.Ordinal))
                {
                    string[] parts = line.Split('\t');
                    Guid id;
                    if (parts.Length != 8 || !Guid.TryParseExact(parts[1], "N", out id)) return false;
                    Phrase phrase = new Phrase();
                    phrase.Id = parts[1];
                    if (!long.TryParse(parts[2], out phrase.CreatedUtc) || !long.TryParse(parts[3], out phrase.LastPlayedUtc) || !int.TryParse(parts[4], out phrase.PlayCount) || !int.TryParse(parts[7], out phrase.Frequency)) return false;
                    phrase.PeerId = parts[5];
                    phrase.Fingerprint = parts[6];
                    if (!ValidPeer(phrase.PeerId)) continue;
                    float[] pcm = ReadWav(Path.Combine(clipsFolder, phrase.Id + ".wav"), phrase.Frequency);
                    if (pcm == null) continue;
                    phrase.Pcm = pcm;
                    loaded.Add(phrase);
                }
            }
            phrases.Clear();
            phrases.AddRange(loaded);
            activePeer = loadedActive;
            lastPlayedId = loadedLast;
            return true;
        }

        private static string IndexText()
        {
            StringBuilder body = new StringBuilder();
            body.Append("1\n");
            if (activePeer != null) body.Append("A\t").Append(activePeer).Append('\n');
            if (lastPlayedId != null) body.Append("L\t").Append(lastPlayedId).Append('\n');
            for (int i = 0; i < phrases.Count; i++)
            {
                Phrase phrase = phrases[i];
                body.Append("P\t").Append(phrase.Id).Append('\t').Append(phrase.CreatedUtc).Append('\t').Append(phrase.LastPlayedUtc).Append('\t').Append(phrase.PlayCount).Append('\t').Append(phrase.PeerId).Append('\t').Append(phrase.Fingerprint).Append('\t').Append(phrase.Frequency).Append('\n');
            }
            return body.ToString();
        }

        private static void WriteIndexFile(string index, string text, bool keepBackup)
        {
            string temp = index + ".tmp";
            File.WriteAllText(temp, text, new UTF8Encoding(false));
            if (File.Exists(index)) File.Replace(temp, index, keepBackup ? null : index + ".bak");
            else File.Move(temp, index);
        }

        private static bool Save()
        {
            if (folder == null) return false;
            if (DeferDisk)
            {
                string body = IndexText();
                bool backup = recoveredIndex;
                lock (diskGate)
                {
                    pendingIndexBody = body;
                    pendingIndexBackup = backup;
                    recoveredIndex = false;
                    EnsureDiskThread();
                    Monitor.Pulse(diskGate);
                }
                return true;
            }
            try
            {
                WriteIndexFile(Path.Combine(folder, "index.tsv"), IndexText(), recoveredIndex);
                recoveredIndex = false;
                return true;
            }
            catch (Exception)
            {
                ReportWriteFailure();
                return false;
            }
        }

        private static void ReportWriteFailure()
        {
            if (LastStatus == "write-failed") return;
            LastStatus = "write-failed";
            if (Notice != null) Notice("Voice library could not save a phrase or its index.");
        }

        private static void WriteWav(string path, float[] pcm, int frequency)
        {
            using (FileStream stream = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                int data = pcm.Length * 2;
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + data);
                writer.Write(Encoding.ASCII.GetBytes("WAVE"));
                writer.Write(Encoding.ASCII.GetBytes("fmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(frequency);
                writer.Write(frequency * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(data);
                for (int i = 0; i < pcm.Length; i++)
                {
                    float sample = pcm[i];
                    if (sample > 1f) sample = 1f;
                    if (sample < -1f) sample = -1f;
                    writer.Write((short)Math.Round(sample * 32767d));
                }
            }
        }

        private static float[] ReadWav(string path, int frequency)
        {
            try
            {
                if (!File.Exists(path)) return null;
                byte[] bytes = File.ReadAllBytes(path);
                int data = -1;
                for (int i = 12; i + 8 < bytes.Length; i++)
                {
                    if (bytes[i] == 'd' && bytes[i + 1] == 'a' && bytes[i + 2] == 't' && bytes[i + 3] == 'a')
                    {
                        data = i + 8;
                        break;
                    }
                }
                if (data < 0 || (bytes.Length - data) % 2 != 0) return null;
                int samples = (bytes.Length - data) / 2;
                if (samples < frequency) return null;
                float[] pcm = new float[samples];
                for (int i = 0; i < samples; i++)
                {
                    short value = BitConverter.ToInt16(bytes, data + i * 2);
                    pcm[i] = value / 32768f;
                }
                return pcm;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private sealed class DiskJob
        {
            public string WavPath;
            public float[] Pcm;
            public int Frequency;
            public string IndexPath;
            public string IndexBody;
            public bool KeepBackup;
            public string DeletePath;
        }

        private static bool QueuePhraseFiles(string path, float[] pcm, int frequency, Phrase evicted)
        {
            try
            {
                DiskJob job = new DiskJob();
                job.WavPath = path;
                job.Pcm = pcm;
                job.Frequency = frequency;
                job.IndexPath = Path.Combine(folder, "index.tsv");
                job.IndexBody = IndexText();
                job.KeepBackup = recoveredIndex;
                job.DeletePath = evicted == null ? null : Path.Combine(clipsFolder, evicted.Id + ".wav");
                recoveredIndex = false;
                int bytes = pcm == null ? 0 : pcm.Length * 4;
                lock (diskGate)
                {
                    if (diskJobs.Count >= MaxDiskJobs || queuedBytes + bytes > MaxDiskBytes)
                        return false;
                    diskJobs.Enqueue(job);
                    queuedBytes += bytes;
                    pendingIndexBody = null;
                    EnsureDiskThread();
                    Monitor.Pulse(diskGate);
                }
                return true;
            }
            catch (Exception)
            {
                ReportWriteFailure();
                return false;
            }
        }

        internal static int LastDiskThread;

        internal static void FlushDisk()
        {
            lock (diskGate)
            {
                while (diskJobs.Count > 0 || diskBusy || pendingIndexBody != null)
                    Monitor.Wait(diskGate);
            }
        }

        private static void EnsureDiskThread()
        {
            if (diskThread != null) return;
            diskThread = new Thread(DiskLoop);
            diskThread.IsBackground = true;
            diskThread.Name = "CEGA voice disk";
            diskThread.Start();
        }

        private static void DiskLoop()
        {
            while (true)
            {
                DiskJob job;
                lock (diskGate)
                {
                    while (diskJobs.Count == 0 && pendingIndexBody == null)
                    {
                        diskBusy = false;
                        Monitor.PulseAll(diskGate);
                        Monitor.Wait(diskGate);
                    }
                    if (diskJobs.Count > 0)
                    {
                        job = diskJobs.Dequeue();
                        if (job.Pcm != null)
                        {
                            queuedBytes -= job.Pcm.Length * 4;
                            if (queuedBytes < 0) queuedBytes = 0;
                        }
                    }
                    else
                    {
                        job = new DiskJob();
                        job.IndexPath = folder == null ? null : Path.Combine(folder, "index.tsv");
                        job.IndexBody = pendingIndexBody;
                        job.KeepBackup = pendingIndexBackup;
                        pendingIndexBody = null;
                    }
                    diskBusy = true;
                }
                try { if (job.IndexPath != null || job.WavPath != null) WriteJob(job); }
                catch (Exception) { Interlocked.Increment(ref diskFailures); }
            }
        }

        private static void WriteJob(DiskJob job)
        {
            LastDiskThread = Thread.CurrentThread.ManagedThreadId;
            if (job.WavPath != null) WriteWav(job.WavPath, job.Pcm, job.Frequency);
            if (job.IndexPath != null) WriteIndexFile(job.IndexPath, job.IndexBody, job.KeepBackup);
            if (job.DeletePath != null)
                try { File.Delete(job.DeletePath); } catch (Exception) { }
        }

        internal static class VoiceAdmission
        {
            internal const int MaxGlobalBags = 64;
            internal const int MaxBagsPerSender = 32;
            internal const int MaxBufferedBytes = 8 * 1024 * 1024;

            internal static bool DirectionAllows(int kind, bool receiverIsServer, bool senderIsServer, bool senderIsLocal)
            {
                if (kind == 1 || kind == 2) return receiverIsServer && !senderIsLocal;
                if (kind == 3) return !receiverIsServer && senderIsServer;
                return false;
            }

            internal static string BagKey(int lobby, ulong sender, int kind, string messageId)
            {
                return lobby + ":" + sender + ":" + kind + ":" + messageId;
            }

            internal enum BagDecision { Accept, IgnoreDuplicate, DropConflict, Reject }

            internal static BagDecision DecideBag(bool exists, int existingParts, int incomingParts, bool slotFilled, bool sameBytes, int globalBags, int senderBags, int buffered, int payloadLength)
            {
                if (payloadLength < 0) return BagDecision.Reject;
                if (exists && existingParts != incomingParts) return BagDecision.DropConflict;
                if (exists && slotFilled) return sameBytes ? BagDecision.IgnoreDuplicate : BagDecision.DropConflict;
                if (!exists && (globalBags >= MaxGlobalBags || senderBags >= MaxBagsPerSender)) return BagDecision.Reject;
                long next = (long)buffered + payloadLength;
                if (next > MaxBufferedBytes) return BagDecision.Reject;
                return BagDecision.Accept;
            }

            internal static bool SameChunk(byte[] left, byte[] right)
            {
                if (left == null || right == null || left.Length != right.Length) return false;
                for (int i = 0; i < left.Length; i++) if (left[i] != right[i]) return false;
                return true;
            }
        }
    }
}
