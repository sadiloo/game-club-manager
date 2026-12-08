using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace GameClub.Kiosk.Core.Guard;

internal static class InternetFirewallProgramPath
{
    private static readonly Regex PercentEnv = new(
        "%([^%]+)%",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    internal static string Normalize(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return "";
        }

        var trimmed = path.Trim();
        if (trimmed.Length == 0)
        {
            return "";
        }

        trimmed = ExpandPercentEnvironment(trimmed);
        trimmed = trimmed.Replace('/', '\\');
        trimmed = CollapseDotDotSegments(trimmed);
        trimmed = TrimTrailingPathSeparators(trimmed);
        trimmed = TrimTrailingDotsAndSpaces(trimmed);
        return trimmed;
    }

    private static string ExpandPercentEnvironment(string input)
    {
        return PercentEnv.Replace(input, static match =>
        {
            var name = match.Groups[1].Value;
            var value = Environment.GetEnvironmentVariable(name);
            if (!string.IsNullOrEmpty(value))
            {
                return value;
            }

            if (string.Equals(name, "SystemRoot", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "windir", StringComparison.OrdinalIgnoreCase))
            {
                return Environment.GetEnvironmentVariable("SystemRoot")
                    ?? Environment.GetEnvironmentVariable("WINDIR")
                    ?? @"C:\Windows";
            }

            return match.Value;
        });
    }

    private static string CollapseDotDotSegments(string path)
    {
        if (path.Length == 0)
        {
            return path;
        }

        var isUnc = path.StartsWith(@"\\", StringComparison.Ordinal);
        var root = "";
        var rest = path;
        if (isUnc)
        {
            var third = path.IndexOf('\\', 2);
            if (third < 0)
            {
                return path;
            }

            root = path.Substring(0, third + 1);
            rest = path.Substring(third + 1);
        }
        else if (path.Length >= 2 && path[1] == ':')
        {
            root = path.Substring(0, 2);
            rest = path.Length > 2 ? path.Substring(2) : "";
            if (rest.StartsWith("\\", StringComparison.Ordinal))
            {
                rest = rest.Substring(1);
            }
        }

        var parts = rest.Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
        var stack = new List<string>();
        foreach (var part in parts)
        {
            if (part == ".")
            {
                continue;
            }

            if (part == "..")
            {
                if (stack.Count > 0)
                {
                    stack.RemoveAt(stack.Count - 1);
                }

                continue;
            }

            stack.Add(part);
        }

        var sb = new StringBuilder();
        sb.Append(root);
        if (root.Length == 2 && root[1] == ':')
        {
            sb.Append('\\');
        }

        for (var i = 0; i < stack.Count; i++)
        {
            if (i > 0 || (root.Length == 2 && root[1] == ':'))
            {
                if (sb.Length > 0 && sb[sb.Length - 1] != '\\')
                {
                    sb.Append('\\');
                }
            }

            sb.Append(stack[i]);
        }

        return sb.Length == 0 && root.Length > 0 ? root : sb.ToString();
    }

    private static string TrimTrailingPathSeparators(string path)
    {
        if (path.Length <= 3)
        {
            return path;
        }

        while (path.Length > 1
               && (path.EndsWith("\\", StringComparison.Ordinal) || path.EndsWith("/", StringComparison.Ordinal)))
        {
            if (path.Length == 3 && path[1] == ':')
            {
                break;
            }

            path = path.Substring(0, path.Length - 1);
        }

        return path;
    }

    private static string TrimTrailingDotsAndSpaces(string path)
    {
        if (path.Length == 0)
        {
            return path;
        }

        var lastSep = path.LastIndexOf('\\');
        if (lastSep < 0)
        {
            return TrimEndDotsSpaces(path);
        }

        var dir = path.Substring(0, lastSep + 1);
        var file = path.Substring(lastSep + 1);
        return dir + TrimEndDotsSpaces(file);
    }

    private static string TrimEndDotsSpaces(string segment)
    {
        var end = segment.Length;
        while (end > 0 && (segment[end - 1] == '.' || segment[end - 1] == ' '))
        {
            end--;
        }

        return end == segment.Length ? segment : segment.Substring(0, end);
    }
}
