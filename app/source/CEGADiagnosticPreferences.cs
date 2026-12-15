using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace CEGACompany
{
    internal static class DiagnosticSession
    {
        internal static string Current;
    }

    internal static class DiagnosticPreference
    {
        internal enum Decision
        {
            Allow,
            Deny,
            WriteDisabled,
            MirrorOff
        }

        internal static Decision Evaluate(bool configUpload, string mode, bool fileExists, string json)
        {
            bool configOff = !configUpload || string.Equals(mode, "Off", StringComparison.OrdinalIgnoreCase);
            bool? upload = fileExists ? ReadUpload(json) : null;
            if (configOff)
            {
                // A config opt-out is durable. An update that restores the default config must still see upload:false.
                return Decision.WriteDisabled;
            }
            if (!fileExists) return Decision.Deny;
            if (upload == true) return Decision.Allow;
            if (upload == false) return Decision.MirrorOff;
            return Decision.Deny;
        }

        internal static string UploadFolder(string local)
        {
            return Path.Combine(local, "CEGA Company", "Diagnostics", "OptIn");
        }

        internal static string ReadToken(string folder)
        {
            try
            {
                string token = File.ReadAllText(Path.Combine(folder, "install-token")).Trim();
                return Regex.IsMatch(token, "\\A[a-f0-9]{64}\\z") ? token : null;
            }
            catch (Exception) { return null; }
        }

        internal static string ReadInstalledVersion(string dataPath)
        {
            try
            {
                if (string.IsNullOrEmpty(dataPath)) return "unknown";
                DirectoryInfo parent = Directory.GetParent(dataPath);
                if (parent == null) return "unknown";
                string receipt = Path.Combine(parent.FullName, "CegaCompany-install.json");
                Match match = Regex.Match(File.ReadAllText(receipt), "\"version\"\\s*:\\s*\"(\\d+\\.\\d+)\"");
                return match.Success ? match.Groups[1].Value : "unknown";
            }
            catch (Exception) { return "unknown"; }
        }

        internal static bool? ReadUpload(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            int index = 0;
            if (!Skip(json, ref index) || json[index] != '{') return null;
            index++;
            bool saw = false;
            bool value = false;
            while (true)
            {
                if (!Skip(json, ref index)) return null;
                if (json[index] == '}') return saw ? (bool?)value : null;
                string key = ReadString(json, ref index);
                if (key == null) return null;
                if (!Skip(json, ref index) || json[index] != ':') return null;
                index++;
                if (!Skip(json, ref index)) return null;
                if (key == "upload")
                {
                    if (saw || !ReadBool(json, ref index, out value)) return null;
                    saw = true;
                }
                else if (!SkipValue(json, ref index)) return null;
                if (!Skip(json, ref index)) return null;
                if (json[index] == ',')
                {
                    index++;
                    if (!Skip(json, ref index) || json[index] == '}') return null;
                    continue;
                }
                if (json[index] == '}')
                {
                    index++;
                    if (Skip(json, ref index)) return null;
                    return saw ? (bool?)value : null;
                }
                return null;
            }
        }

        static bool Skip(string json, ref int index)
        {
            while (index < json.Length && char.IsWhiteSpace(json[index])) index++;
            return index < json.Length;
        }

        static string ReadString(string json, ref int index)
        {
            if (index >= json.Length || json[index] != '"') return null;
            index++;
            var builder = new StringBuilder();
            while (index < json.Length)
            {
                char current = json[index++];
                if (current == '"') return builder.ToString();
                if (current != '\\')
                {
                    builder.Append(current);
                    continue;
                }
                if (index >= json.Length) return null;
                char escaped = json[index++];
                if (escaped == '"' || escaped == '\\' || escaped == '/') builder.Append(escaped);
                else if (escaped == 'b') builder.Append('\b');
                else if (escaped == 'f') builder.Append('\f');
                else if (escaped == 'n') builder.Append('\n');
                else if (escaped == 'r') builder.Append('\r');
                else if (escaped == 't') builder.Append('\t');
                else if (escaped == 'u')
                {
                    if (index + 4 > json.Length) return null;
                    int code;
                    if (!int.TryParse(json.Substring(index, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code)) return null;
                    builder.Append((char)code);
                    index += 4;
                }
                else return null;
            }
            return null;
        }

        static bool ReadBool(string json, ref int index, out bool value)
        {
            value = false;
            if (Match(json, ref index, "true"))
            {
                value = true;
                return true;
            }
            return Match(json, ref index, "false");
        }

        static bool Match(string json, ref int index, string token)
        {
            if (index + token.Length > json.Length) return false;
            if (string.CompareOrdinal(json, index, token, 0, token.Length) != 0) return false;
            index += token.Length;
            return true;
        }

        static bool SkipValue(string json, ref int index)
        {
            if (index >= json.Length) return false;
            char current = json[index];
            if (current == '"') return ReadString(json, ref index) != null;
            if (current == '{') return SkipContainer(json, ref index, '{', '}');
            if (current == '[') return SkipContainer(json, ref index, '[', ']');
            if (current == 't') return Match(json, ref index, "true");
            if (current == 'f') return Match(json, ref index, "false");
            if (current == 'n') return Match(json, ref index, "null");
            if (current == '-' || char.IsDigit(current))
            {
                index++;
                while (index < json.Length)
                {
                    char digit = json[index];
                    if (!char.IsDigit(digit) && digit != '.' && digit != 'e' && digit != 'E' && digit != '+' && digit != '-') break;
                    index++;
                }
                return true;
            }
            return false;
        }

        static bool SkipContainer(string json, ref int index, char open, char close)
        {
            int depth = 0;
            bool inString = false;
            while (index < json.Length)
            {
                char current = json[index++];
                if (inString)
                {
                    if (current == '\\' && index < json.Length)
                    {
                        index++;
                        continue;
                    }
                    if (current == '"') inString = false;
                    continue;
                }
                if (current == '"')
                {
                    inString = true;
                    continue;
                }
                if (current == open) depth++;
                else if (current == close)
                {
                    depth--;
                    if (depth == 0) return true;
                }
            }
            return false;
        }
    }
}
