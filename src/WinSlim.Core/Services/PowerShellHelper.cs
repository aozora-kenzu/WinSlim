using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using WinSlim.Core.Services.Abstractions;

namespace WinSlim.Core.Services;

// Helper internal untuk escaping, encoding perintah, dan pembersihan output/CLIXML PowerShell & konsol
internal static partial class PowerShellHelper
{
    private const string ScriptPrefix =
        "[Console]::OutputEncoding = [System.Text.Encoding]::UTF8; $OutputEncoding = [System.Text.Encoding]::UTF8; $ProgressPreference = 'SilentlyContinue'; ";

    public static string EscapeSingleQuoted(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var cleaned = value
            .Replace("\r", string.Empty)
            .Replace("\n", string.Empty)
            .Replace("\0", string.Empty);

        return cleaned.Replace("'", "''");
    }

    public static string EncodeCommand(string script)
    {
        var fullScript = ScriptPrefix + script;
        return Convert.ToBase64String(Encoding.Unicode.GetBytes(fullScript));
    }

    public static string BuildArguments(string script) =>
        $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {EncodeCommand(script)}";

    public static string CleanCliXml(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var working = raw;
        if (working.Contains("#< CLIXML", StringComparison.OrdinalIgnoreCase)
            || working.Contains("<Objs", StringComparison.OrdinalIgnoreCase))
        {
            working = ExtractFromCliXml(working);
            if (string.IsNullOrWhiteSpace(working))
            {
                return string.Empty;
            }
        }

        // Dekode escape karakter PowerShell CLIXML seperti _x000D__x000A_
        working = CliXmlHexEscapeRegex().Replace(working, m =>
        {
            var code = int.Parse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return char.ConvertFromUtf32(code);
        });

        var rawLines = working.Split(["\r\n", "\n", "\r"], StringSplitOptions.None);
        var collected = new List<string>();
        foreach (var rawLine in rawLines)
        {
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line))
            {
                continue;
            }

            if (line.StartsWith("At line:", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("At char:", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("+ CategoryInfo", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("+ FullyQualifiedErrorId", StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            if (collected.Count > 0 && (line.StartsWith("+ ", StringComparison.Ordinal) || line.All(c => c == '~' || c == '+')))
            {
                break;
            }

            collected.Add(line);
        }

        if (collected.Count == 0)
        {
            return string.Empty;
        }

        var joined = string.Join(" ", collected);
        return WhitespaceCollapseRegex().Replace(joined, " ").Trim();
    }

    public static string CleanConsoleOutput(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var noAnsi = AnsiEscapeRegex().Replace(raw, string.Empty);
        var rawLines = noAnsi.Split('\n');
        var cleanLines = new List<string>();

        foreach (var rawLine in rawLines)
        {
            var crParts = rawLine.Split('\r');
            string? picked = null;
            for (var i = crParts.Length - 1; i >= 0; i--)
            {
                var seg = crParts[i].Trim();
                if (string.IsNullOrEmpty(seg))
                {
                    continue;
                }

                if (seg.All(c => c is '-' or '\\' or '|' or '/' or '█' or '▒' or '░' or ' '))
                {
                    continue;
                }

                picked = WhitespaceCollapseRegex().Replace(seg, " ").Trim();
                break;
            }

            if (!string.IsNullOrEmpty(picked))
            {
                cleanLines.Add(picked);
            }
        }

        return cleanLines.Count == 0 ? string.Empty : string.Join(" | ", cleanLines);
    }

    public static string ExtractError(ProcessExecutionResult res, string fallback)
    {
        var err = CleanCliXml(res.StandardError);
        if (!string.IsNullOrWhiteSpace(err))
        {
            return err;
        }

        var outErr = CleanConsoleOutput(CleanCliXml(res.StandardOutput));
        if (!string.IsNullOrWhiteSpace(outErr))
        {
            return outErr;
        }

        return fallback;
    }

    private static string ExtractFromCliXml(string raw)
    {
        var body = CliXmlHeaderRegex().Replace(raw, string.Empty);
        body = XmlDeclarationRegex().Replace(body, string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(body))
        {
            return string.Empty;
        }

        try
        {
            var doc = XDocument.Parse($"<Root>{body}</Root>");
            var strings = doc.Descendants().Where(e => e.Name.LocalName.Equals("S", StringComparison.OrdinalIgnoreCase)).ToList();

            var errors = strings
                .Where(e => string.Equals(e.Attribute("S")?.Value, "Error", StringComparison.OrdinalIgnoreCase))
                .Select(e => e.Value)
                .ToList();

            if (errors.Count > 0)
            {
                return string.Concat(errors);
            }

            var warnings = strings
                .Where(e => string.Equals(e.Attribute("S")?.Value, "Warning", StringComparison.OrdinalIgnoreCase))
                .Select(e => e.Value)
                .ToList();

            return warnings.Count > 0 ? string.Concat(warnings) : string.Empty;
        }
        catch
        {
            // Fallback bila XML terpotong atau tidak valid
            var errorMatches = CliXmlErrorTagRegex().Matches(body);
            if (errorMatches.Count > 0)
            {
                var sb = new StringBuilder();
                foreach (Match m in errorMatches)
                {
                    sb.Append(WebUtility.HtmlDecode(m.Groups[1].Value));
                }
                return sb.ToString();
            }

            var withoutProgress = CliXmlProgressObjRegex().Replace(body, string.Empty);
            var stripped = XmlTagRegex().Replace(withoutProgress, " ");
            return WebUtility.HtmlDecode(stripped);
        }
    }

    [GeneratedRegex(@"#<\s*CLIXML\s*", RegexOptions.IgnoreCase)]
    private static partial Regex CliXmlHeaderRegex();

    [GeneratedRegex(@"<\?xml[^>]*\?>", RegexOptions.IgnoreCase)]
    private static partial Regex XmlDeclarationRegex();

    [GeneratedRegex(@"_x([0-9A-Fa-f]{4})_")]
    private static partial Regex CliXmlHexEscapeRegex();

    [GeneratedRegex(@"<S\b[^>]*\bS=""Error""[^>]*>(.*?)</S>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex CliXmlErrorTagRegex();

    [GeneratedRegex(@"<Obj\b[^>]*\bS=""progress""[^>]*>.*?</Obj>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex CliXmlProgressObjRegex();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex XmlTagRegex();

    [GeneratedRegex(@"\x1B\[[0-9;?]*[ -/]*[@-~]")]
    private static partial Regex AnsiEscapeRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceCollapseRegex();
}
