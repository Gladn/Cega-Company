using System;
using System.Runtime.CompilerServices;

namespace CEGACompany
{
    // Unity adapters use this on the main thread. A stale operation cannot release a newer lease.
    public sealed class AiLeaseBook<T> where T : class
    {
        sealed class Lease { public long Operation; public ulong Owner; public Action Cancel; }
        readonly ConditionalWeakTable<T, Lease> leases = new ConditionalWeakTable<T, Lease>();

        public bool Acquire(T actor, long operation, ulong owner, Action cancel)
        {
            if (actor == null || operation == 0 || cancel == null) return false;
            Lease lease = leases.GetValue(actor, delegate(T key) { return new Lease(); });
            if (lease.Operation != 0) return false;
            lease.Operation = operation; lease.Owner = owner; lease.Cancel = cancel;
            return true;
        }

        public bool Owns(T actor, long operation, ulong owner)
        {
            Lease lease;
            return actor != null && operation != 0 && leases.TryGetValue(actor, out lease)
                && lease.Operation == operation && lease.Owner == owner;
        }

        public void Release(T actor, long operation, ulong owner)
        {
            if (!Owns(actor, operation, owner)) return;
            Lease lease;
            if (!leases.TryGetValue(actor, out lease)) return;
            lease.Operation = 0; lease.Cancel = null;
        }

        public void Preempt(T actor)
        {
            Lease lease;
            if (actor == null || !leases.TryGetValue(actor, out lease) || lease.Operation == 0) return;
            long operation = lease.Operation;
            ulong owner = lease.Owner;
            Action cancel = lease.Cancel;
            try { if (cancel != null) cancel(); }
            finally { Release(actor, operation, owner); }
        }
    }
}
