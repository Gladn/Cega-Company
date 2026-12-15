using System;
using System.Security.Cryptography;
using System.Text;

namespace CEGACompany
{
    internal sealed class ContextShot
    {
        internal string Role;
        internal string Phase;
        internal string Moon;
        internal int? Seed;
        internal string Scene;
        internal string Area;
        internal int Frame;
        internal long MonotonicMs;
        internal string Status;

        internal ContextShot Copy()
        {
            return new ContextShot
            {
                Role = Role,
                Phase = Phase,
                Moon = Moon,
                Seed = Seed,
                Scene = Scene,
                Area = Area,
                Frame = Frame,
                MonotonicMs = MonotonicMs,
                Status = Status
            };
        }
    }

    internal static class LogContract
    {
        internal static string MeshName(string message)
        {
            if (string.IsNullOrEmpty(message)) return null;
            const string prefix = "Source mesh ";
            int at = message.IndexOf(prefix, StringComparison.Ordinal);
            if (at < 0) return null;
            int start = at + prefix.Length;
            const string suffix = " is skipped because it does not allow read access";
            int end = message.IndexOf(suffix, start, StringComparison.Ordinal);
            if (end <= start) return null;
            return message.Substring(start, end - start);
        }

        internal static string NavMeshDetail(string mesh)
        {
            bool ignored;
            string name = DiagnosticsText.CleanLimited(mesh, 160, out ignored);
            return "{\"meshName\":" + Quote(name) + ",\"isReadable\":null,\"reportedUnreadable\":true,\"result\":\"source_skipped\",\"attribution\":\"unknown\",\"stackStatus\":\"not_provided\",\"capture\":\"partial\"}";
        }

        internal static string Bound(string detail)
        {
            if (string.IsNullOrEmpty(detail)) return null;
            if (detail.Length > 0 && detail[0] != '{') return "{\"capture\":\"partial\",\"truncatedFields\":[\"detail\"]}";
            if (Encoding.UTF8.GetByteCount(detail) <= 24 * 1024) return detail;
            return "{\"capture\":\"partial\",\"truncatedFields\":[\"detail\"]}";
        }

        internal static string StackStatus(string stack)
        {
            return string.IsNullOrEmpty(stack) ? "not_provided" : "provided";
        }

        internal static string Fingerprint(string eventType, string message, string stack)
        {
            StringBuilder body = new StringBuilder();
            body.Append(eventType ?? "").Append('\n').Append(FirstLine(message));
            if (!string.IsNullOrEmpty(stack))
            {
                string[] lines = stack.Split(new[] { '\n' }, StringSplitOptions.None);
                int kept = 0;
                for (int i = 0; i < lines.Length && kept < 4; i++)
                {
                    string line = lines[i].Trim();
                    if (line.StartsWith("at ", StringComparison.Ordinal) || line.IndexOf("wrapper dynamic-method", StringComparison.Ordinal) >= 0 || line.IndexOf("DMD<", StringComparison.Ordinal) >= 0)
                    {
                        body.Append('\n').Append(line);
                        kept++;
                    }
                }
            }
            byte[] hash;
            using (SHA256 sha = SHA256.Create()) hash = sha.ComputeHash(Encoding.UTF8.GetBytes(body.ToString()));
            StringBuilder hex = new StringBuilder(16);
            for (int i = 0; i < 8; i++) hex.Append(hash[i].ToString("x2"));
            return hex.ToString();
        }

        static string FirstLine(string message)
        {
            if (string.IsNullOrEmpty(message)) return "";
            int cut = message.IndexOf('\n');
            return cut < 0 ? message : message.Substring(0, cut);
        }

        internal static string Quote(string value)
        {
            if (value == null) return "null";
            return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }
    }
}
