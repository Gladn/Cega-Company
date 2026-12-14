using System;
using System.Reflection;
using HarmonyLib;

namespace CEGACompany
{
    internal static class PatchTarget
    {
        internal static Type RequireType(string name)
        {
            Type type = AccessTools.TypeByName(name);
            if (type == null) throw new TypeLoadException(name);
            return type;
        }

        internal static FieldInfo RequireField(Type type, string name)
        {
            FieldInfo field = AccessTools.Field(type, name);
            if (field == null) throw new MissingFieldException(type.FullName, name);
            return field;
        }

        internal static MethodInfo RequireMethod(Type type, string name)
        {
            MethodInfo method = AccessTools.Method(type, name);
            if (method == null) throw new MissingMethodException(type.FullName, name);
            return method;
        }

        internal static void Apply(Harmony harmony, Type patchType, MethodInfo original,
            string prefix = null, string postfix = null, string transpiler = null)
        {
            harmony.Patch(original,
                prefix == null ? null : new HarmonyMethod(patchType, prefix),
                postfix == null ? null : new HarmonyMethod(patchType, postfix),
                transpiler == null ? null : new HarmonyMethod(patchType, transpiler));
        }
    }
}
