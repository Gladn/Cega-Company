using System;
using System.Reflection;
using Unity.Netcode;

namespace CEGACompany
{
    internal static class RpcExecution
    {
        private static FieldInfo rpcStage;
        private static int executeStage;

        internal static void Validate()
        {
            if (rpcStage != null) return;
            FieldInfo stage = PatchTarget.RequireField(typeof(NetworkBehaviour), "__rpc_exec_stage");
            if (!stage.FieldType.IsEnum || !Enum.IsDefined(stage.FieldType, "Execute"))
                throw new MissingFieldException("Unsupported Netcode RPC execution stage.");
            executeStage = Convert.ToInt32(Enum.Parse(stage.FieldType, "Execute"));
            if (executeStage != 1)
                throw new MissingFieldException("Unsupported Netcode RPC execution stage.");
            rpcStage = stage;
        }

        internal static bool Receiving(NetworkBehaviour owner)
        {
            return Convert.ToInt32(rpcStage.GetValue(owner)) == executeStage;
        }
    }
}
