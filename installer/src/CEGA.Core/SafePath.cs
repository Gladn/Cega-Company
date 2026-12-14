using System.Text.RegularExpressions;

namespace CEGA.Core;

public static class SafePath
{
    public static string Child(string root, string relative)
    {
        if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative) || relative.Contains(':')
            || Regex.IsMatch(relative, @"(^|[\\/])\.\.?([\\/]|$)"))
            throw new InvalidOperationException("Unsafe relative path: " + relative);
        var parent = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var full = Path.GetFullPath(Path.Combine(parent, relative));
        var prefix = parent + Path.DirectorySeparatorChar;
        if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && !full.Equals(parent, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Path escapes root: " + relative);
        var probe = full;
        while (!string.IsNullOrEmpty(probe) && probe.Length >= parent.Length)
        {
            if (Directory.Exists(probe) || File.Exists(probe))
            {
                if ((File.GetAttributes(probe) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidOperationException("Refusing a link/junction: " + probe);
            }
            if (probe.Equals(parent, StringComparison.OrdinalIgnoreCase)) break;
            probe = Path.GetDirectoryName(probe) ?? "";
        }
        return full;
    }

    public static void RejectLinks(string full)
    {
        var probe = Path.GetFullPath(full).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        while (!string.IsNullOrEmpty(probe))
        {
            if (Directory.Exists(probe) || File.Exists(probe))
            {
                if ((File.GetAttributes(probe) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidOperationException("Refusing a link/junction: " + probe);
            }
            var parent = Path.GetDirectoryName(probe);
            if (string.IsNullOrEmpty(parent) || parent.Equals(probe, StringComparison.OrdinalIgnoreCase)) break;
            probe = parent;
        }
    }
}
