using System;
using System.Reflection;
using UnityEngine;

namespace CEGACompany
{
    internal static class BaitBridge
    {
        static MethodInfo lease;
        static bool resolved;
        static int waits;

        internal static int State(EnemyAI enemy)
        {
            if (enemy == null) return -1;
            if (lease == null && resolved && waits < 30)
            {
                waits++;
                return -1;
            }
            if (lease == null)
            {
                waits = 0;
                resolved = true;
                Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < loaded.Length && lease == null; i++)
                {
                    Type type = loaded[i].GetType("CEGACompany.UncannyPlugin");
                    if (type == null) continue;
                    lease = type.GetMethod("Lease", BindingFlags.Public | BindingFlags.Static);
                }
            }
            if (lease == null) return -1;
            try
            {
                object value = lease.Invoke(null, new object[] { enemy.GetInstanceID() });
                if (value is int) return (int)value;
            }
            catch (Exception)
            {
                return -1;
            }
            return -1;
        }
    }
}
