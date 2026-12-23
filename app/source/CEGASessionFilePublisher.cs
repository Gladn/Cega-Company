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
