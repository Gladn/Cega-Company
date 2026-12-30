namespace CEGACompany
{
    // A network slot is reusable. Tokens identify a single body generation.
    public sealed class MemoryRoster
    {
        const int MaxActors = 128;
        struct Donor { public ulong Slot, Token; public int Body; public bool Seen, Connected; }
        struct Actor { public int Id; public ulong Token; public bool Used, Seen; }
        readonly Donor[] donors = new Donor[MimicMemory.MaxPlayers];
        readonly Actor[] actors = new Actor[MaxActors];
        readonly ulong[] scratch = new ulong[MimicMemory.MaxPlayers];
        readonly MemoryBook book;
        readonly System.Action<string, ulong, long> status;
        ulong nextToken = 1;

        public MemoryRoster(MemoryBook book) : this(book, null) { }
        public MemoryRoster(MemoryBook book, System.Action<string, ulong, long> status)
        { this.book = book; this.status = status; }

        // Empty MoreCompany bodies can be spawned with client ID 0, just like the host.
        public static bool MatchesPlayer(System.Collections.Generic.Dictionary<ulong, int> slots,
            ulong client, int index, bool controlled, bool dead, bool localHost = false)
        {
            int mapped;
            // The server may only list remote clients in ClientPlayerList.
            return (controlled || dead) && (localHost ||
                (slots != null && slots.TryGetValue(client, out mapped) && mapped == index));
        }

        void Report(string state, MemoryProfile profile)
        {
            if (status != null && profile != null) status(state, profile.SessionId, profile.Revision);
        }

        public void Begin()
        {
            for (int i = 0; i < donors.Length; i++) donors[i].Seen = false;
            for (int i = 0; i < actors.Length; i++) actors[i].Seen = false;
        }

        public MemoryProfile Observe(ulong slot, int body, bool alive)
        {
            if (body == 0) return null;
            int free = -1;
            for (int i = 0; i < donors.Length; i++)
            {
                Donor d = donors[i];
                if (d.Token == 0) { if (free < 0) free = i; continue; }
                if (d.Slot != slot) continue;
                MemoryProfile previous = book.Find(d.Token);
                if (!d.Connected || d.Body != body || (alive && previous != null && previous.Frozen))
                {
                    free = i;
                    break;
                }
                donors[i].Seen = true;
                if (previous != null && !alive && !previous.Frozen)
                { previous.Frozen = true; Report("frozen", previous); }
                return previous;
            }
            if (free < 0) return null;
            ulong token = nextToken++;
            MemoryProfile profile = book.Open(token);
            if (profile == null) return null;
            profile.Frozen = !alive;
            donors[free] = new Donor { Slot = slot, Token = token, Body = body, Seen = true, Connected = true };
            Report("created", profile);
            return profile;
        }

        public ulong BindActor(int actor, ulong slot, int body)
        {
            if (actor == 0) return 0;
            int free = -1;
            for (int i = 0; i < actors.Length; i++)
            {
                if (!actors[i].Used) { if (free < 0) free = i; continue; }
                if (actors[i].Id != actor) continue;
                actors[i].Seen = true;
                return actors[i].Token;
            }
            if (free < 0) return 0;
            for (int i = 0; i < donors.Length; i++)
            {
                Donor d = donors[i];
                if (d.Token == 0 || d.Slot != slot || d.Body != body || book.Find(d.Token) == null) continue;
                actors[free] = new Actor { Id = actor, Token = d.Token, Used = true, Seen = true };
                Report("retained", book.Find(d.Token));
                return d.Token;
            }
            return 0;
        }

        public int End()
        {
            for (int i = 0; i < donors.Length; i++)
            {
                if (donors[i].Token == 0) continue;
                donors[i].Connected = donors[i].Seen;
                MemoryProfile p = book.Find(donors[i].Token);
                if (!donors[i].Seen && p != null && !p.Frozen)
                { p.Frozen = true; Report("frozen", p); }
            }
            for (int i = 0; i < actors.Length; i++)
                if (actors[i].Used && !actors[i].Seen) actors[i] = new Actor();
            int count = book.CopyUsed(scratch);
            int released = 0;
            for (int i = 0; i < count; i++)
            {
                bool retained = false;
                for (int j = 0; j < donors.Length && !retained; j++)
                    retained = donors[j].Connected && donors[j].Token == scratch[i];
                for (int j = 0; j < actors.Length && !retained; j++)
                    retained = actors[j].Used && actors[j].Token == scratch[i];
                if (!retained) { Report("released", book.Find(scratch[i])); book.Release(scratch[i]); released++; }
            }
            for (int i = 0; i < donors.Length; i++)
                if (donors[i].Token != 0 && !donors[i].Connected && book.Find(donors[i].Token) == null)
                    donors[i] = new Donor();
            return released;
        }

        public void Clear()
        {
            book.Clear();
            System.Array.Clear(donors, 0, donors.Length);
            System.Array.Clear(actors, 0, actors.Length);
        }
    }
}
