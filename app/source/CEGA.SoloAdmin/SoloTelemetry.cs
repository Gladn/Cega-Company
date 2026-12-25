namespace Cega.SoloAdmin
{
    internal static class SoloTelemetry
    {
        private static int sequence;

        // Only fixed action and reason tokens are emitted. No positions or player names.
        internal static void Result(string eventType, string stage, string action, string reason)
        {
            if (SoloAdminPlugin.Log == null) return;
            int id = unchecked(++sequence);
            SoloAdminPlugin.Log.LogInfo("CEGA outcome: SoloAdmin." + eventType + " op=admin-" + id +
                " stage=" + stage + " action=" + action + " reasonCode=" + reason);
        }
    }
}
