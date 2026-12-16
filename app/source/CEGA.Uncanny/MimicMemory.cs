namespace CEGACompany
{
    public enum MemoryPhase
    {
        Dead,
        Stunned,
        Special,
        Attack,
        Chase,
        PlayerAct,
        Imitate,
        Search
    }

    public enum MemoryAct
    {
        None,
        Pause,
        Crouch,
        Glance,
        Toward
    }

    public sealed class MemoryProfile
    {
        public ulong SessionId;
        public bool Used;
        public int Observations;
        public float First;
        public float Last;
        public float LastSample;
        public int Walks;
        public int Runs;
        public int Crouches;
        public int Stops;
        public float StopSeconds;
        public readonly int[] Emotes = new int[32];
        public readonly int[] Items = new int[16];
        public readonly float[] X = new float[64];
        public readonly float[] Y = new float[64];
        public readonly float[] Z = new float[64];
        public readonly float[] When = new float[64];
        public int Points;
        public int Write;
        public float LastPoint;
        public float LastX;
        public float LastY;
        public float LastZ;
        public bool HasPoint;
    }

    public static class MimicMemory
    {
        public const int MaxPlayers = 32;
        public const int MaxPoints = 64;
        public const float PointAge = 120f;
        public const float Warmup = 30f;
        public const float SampleGap = 0.5f;
        public const float PointGap = 2f;
        public const float PointDistance = 2.5f;

        public static bool NoteMotion(MemoryProfile profile, float now, int mode, float step)
        {
            if (profile == null) return false;
            if (profile.LastSample > 0f && now - profile.LastSample < SampleGap) return false;
            profile.LastSample = now;
            if (profile.First <= 0f) profile.First = now;
            profile.Last = now;
            profile.Observations++;
            if (mode == 1) profile.Runs++;
            else if (mode == 2) profile.Crouches++;
            else if (mode == 3)
            {
                profile.Stops++;
                profile.StopSeconds += step;
            }
            else profile.Walks++;
            return true;
        }

        public static bool NotePoint(MemoryProfile profile, float now, float x, float y, float z)
        {
            if (profile == null) return false;
            if (!profile.HasPoint)
            {
                Push(profile, now, x, y, z);
                return true;
            }
            float dx = x - profile.LastX;
            float dy = y - profile.LastY;
            float dz = z - profile.LastZ;
            if (dx * dx + dy * dy + dz * dz < PointDistance * PointDistance) return false;
            if (now - profile.LastPoint < PointGap) return false;
            Push(profile, now, x, y, z);
            return true;
        }

        public static void NoteEmote(MemoryProfile profile, int emote)
        {
            if (profile == null || emote < 0 || emote >= profile.Emotes.Length) return;
            profile.Emotes[emote]++;
        }

        public static void NoteItem(MemoryProfile profile, int bucket)
        {
            if (profile == null || bucket < 0 || bucket >= profile.Items.Length) return;
            profile.Items[bucket]++;
        }

        static readonly float[] keepX = new float[MaxPoints];
        static readonly float[] keepY = new float[MaxPoints];
        static readonly float[] keepZ = new float[MaxPoints];
        static readonly float[] keepWhen = new float[MaxPoints];

        public static void DropOldPoints(MemoryProfile profile, float now)
        {
            if (profile == null || profile.Points == 0) return;
            int kept = 0;
            int cursor = profile.Write - profile.Points;
            if (cursor < 0) cursor += MaxPoints;
            for (int i = 0; i < profile.Points; i++)
            {
                int index = (cursor + i) % MaxPoints;
                if (now - profile.When[index] > PointAge) continue;
                keepX[kept] = profile.X[index];
                keepY[kept] = profile.Y[index];
                keepZ[kept] = profile.Z[index];
                keepWhen[kept] = profile.When[index];
                kept++;
            }
            for (int i = 0; i < kept; i++)
            {
                profile.X[i] = keepX[i];
                profile.Y[i] = keepY[i];
                profile.Z[i] = keepZ[i];
                profile.When[i] = keepWhen[i];
            }
            profile.Points = kept;
            profile.Write = kept % MaxPoints;
        }

        public static void ClearRoutes(MemoryProfile profile)
        {
            if (profile == null) return;
            profile.Points = 0;
            profile.Write = 0;
            profile.HasPoint = false;
            profile.LastPoint = 0f;
        }

        public static bool TryPoint(MemoryProfile profile, float now, int roll, out float x, out float y, out float z)
        {
            x = 0f;
            y = 0f;
            z = 0f;
            if (profile == null || profile.Points == 0) return false;
            int cursor = profile.Write - profile.Points;
            if (cursor < 0) cursor += MaxPoints;
            int pick = roll % profile.Points;
            if (pick < 0) pick += profile.Points;
            for (int n = 0; n < profile.Points; n++)
            {
                int index = (cursor + ((pick + n) % profile.Points)) % MaxPoints;
                if (now - profile.When[index] > PointAge) continue;
                x = profile.X[index];
                y = profile.Y[index];
                z = profile.Z[index];
                return true;
            }
            return false;
        }

        public static bool RetainProfile(ulong id, ulong[] live, int liveCount, ulong[] held, int heldCount)
        {
            if (live != null)
            {
                int count = liveCount < 0 ? 0 : liveCount;
                if (count > live.Length) count = live.Length;
                for (int i = 0; i < count; i++) if (live[i] == id) return true;
            }
            if (held != null)
            {
                int count = heldCount < 0 ? 0 : heldCount;
                if (count > held.Length) count = held.Length;
                for (int i = 0; i < count; i++) if (held[i] == id) return true;
            }
            return false;
        }

        public static bool PosesReady;

        public static MemoryPhase Decide(bool dead, bool stunned, bool special, bool playerAct, bool hasTarget, bool moving, string personality)
        {
            if (dead) return MemoryPhase.Dead;
            if (stunned) return MemoryPhase.Stunned;
            if (special) return MemoryPhase.Special;
            if (playerAct) return MemoryPhase.PlayerAct;
            if (hasTarget && moving && personality == "Aggressive") return MemoryPhase.Attack;
            if (hasTarget && !moving) return MemoryPhase.Imitate;
            if (hasTarget) return MemoryPhase.Chase;
            return MemoryPhase.Search;
        }

        public static MemoryAct Choose(MemoryProfile profile, ulong appearanceDonor, ulong behaviourDonor, MemoryPhase phase, bool enabled, bool routes, float now, int roll)
        {
            if (!enabled || profile == null) return MemoryAct.None;
            if (profile.SessionId != appearanceDonor || appearanceDonor != behaviourDonor) return MemoryAct.None;
            if (phase != MemoryPhase.Search && phase != MemoryPhase.Imitate) return MemoryAct.None;
            if (profile.First <= 0f || now - profile.First < Warmup || profile.Observations < 8) return MemoryAct.None;
            int unit = roll % 100;
            if (unit < 0) unit += 100;
            if (profile.Stops > profile.Walks && unit < 35) return MemoryAct.Pause;
            if (profile.Crouches > profile.Walks && unit < 55 && PosesReady) return MemoryAct.Crouch;
            if (routes && profile.Points > 0 && unit < 80) return MemoryAct.Toward;
            if (unit < 92 && PosesReady) return MemoryAct.Glance;
            return MemoryAct.None;
        }

        static void Push(MemoryProfile profile, float now, float x, float y, float z)
        {
            int index = profile.Write % MaxPoints;
            profile.X[index] = x;
            profile.Y[index] = y;
            profile.Z[index] = z;
            profile.When[index] = now;
            profile.Write = (index + 1) % MaxPoints;
            if (profile.Points < MaxPoints) profile.Points++;
            profile.LastX = x;
            profile.LastY = y;
            profile.LastZ = z;
            profile.LastPoint = now;
            profile.HasPoint = true;
        }
    }

    public sealed class MemoryBook
    {
        readonly MemoryProfile[] profiles = new MemoryProfile[MimicMemory.MaxPlayers];

        public MemoryProfile Find(ulong sessionId)
        {
            for (int i = 0; i < profiles.Length; i++)
            {
                MemoryProfile profile = profiles[i];
                if (profile != null && profile.Used && profile.SessionId == sessionId) return profile;
            }
            return null;
        }

        public MemoryProfile Open(ulong sessionId)
        {
            MemoryProfile existing = Find(sessionId);
            if (existing != null) return existing;
            for (int i = 0; i < profiles.Length; i++)
            {
                if (profiles[i] != null && profiles[i].Used) continue;
                if (profiles[i] == null) profiles[i] = new MemoryProfile();
                MemoryProfile profile = profiles[i];
                profile.Used = true;
                profile.SessionId = sessionId;
                profile.Observations = 0;
                profile.First = 0f;
                profile.Last = 0f;
                profile.LastSample = 0f;
                profile.Walks = 0;
                profile.Runs = 0;
                profile.Crouches = 0;
                profile.Stops = 0;
                profile.StopSeconds = 0f;
                profile.Points = 0;
                profile.Write = 0;
                profile.HasPoint = false;
                for (int e = 0; e < profile.Emotes.Length; e++) profile.Emotes[e] = 0;
                for (int n = 0; n < profile.Items.Length; n++) profile.Items[n] = 0;
                return profile;
            }
            return null;
        }

        public int ReleaseExcept(ulong[] keep, int count)
        {
            int freed = 0;
            for (int i = 0; i < profiles.Length; i++)
            {
                MemoryProfile profile = profiles[i];
                if (profile == null || !profile.Used) continue;
                bool held = false;
                int limit = keep == null ? 0 : count;
                for (int k = 0; k < limit; k++) if (keep[k] == profile.SessionId) held = true;
                if (held) continue;
                profile.Used = false;
                freed++;
            }
            return freed;
        }

        public void Release(ulong sessionId)
        {
            for (int i = 0; i < profiles.Length; i++)
            {
                MemoryProfile profile = profiles[i];
                if (profile != null && profile.Used && profile.SessionId == sessionId) profile.Used = false;
            }
        }

        public void ClearRoutes()
        {
            for (int i = 0; i < profiles.Length; i++) MimicMemory.ClearRoutes(profiles[i]);
        }

        public void Clear()
        {
            for (int i = 0; i < profiles.Length; i++)
            {
                if (profiles[i] != null) profiles[i].Used = false;
            }
        }

        public int CopyUsed(ulong[] ids)
        {
            if (ids == null) return 0;
            int count = 0;
            for (int i = 0; i < profiles.Length && count < ids.Length; i++)
            {
                MemoryProfile profile = profiles[i];
                if (profile == null || !profile.Used) continue;
                ids[count] = profile.SessionId;
                count++;
            }
            return count;
        }

        public int Used
        {
            get
            {
                int count = 0;
                for (int i = 0; i < profiles.Length; i++) if (profiles[i] != null && profiles[i].Used) count++;
                return count;
            }
        }
    }
}
