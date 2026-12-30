using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace StarCitizenDiag.Core.Tests;

/// <summary>
/// Parses WPF XAML as XML so resource bugs can be caught on Linux, where WPF cannot run.
/// StaticResource keys must exist and be declared before use. Application resources from
/// App.xaml are treated as already defined when auditing a Window.
/// </summary>
internal static class XamlResourceAuditor
{
    private static readonly XNamespace XamlNs = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly Regex ResourceRef = new(
        @"\{(?<kind>StaticResource|DynamicResource)\s+(?:\{x:Type\s+(?<type>[^}]+)\}|(?<key>[^}]+))\}",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static IReadOnlyList<string> AuditProject(string appDirectory)
    {
        var files = Directory.GetFiles(appDirectory, "*.xaml", SearchOption.AllDirectories)
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (files.Count == 0)
            return ["No .xaml files found in " + appDirectory];

        var appXaml = files.FirstOrDefault(f => Path.GetFileName(f).Equals("App.xaml", StringComparison.OrdinalIgnoreCase));
        var appKeys = appXaml is null
            ? new HashSet<string>(StringComparer.Ordinal)
            : CollectDefinedKeys(XDocument.Load(appXaml));

        var errors = new List<string>();
        foreach (var file in files)
        {
            var isApp = appXaml is not null && Path.GetFullPath(file) == Path.GetFullPath(appXaml);
            errors.AddRange(AuditFile(file, isApp ? null : appKeys));
        }
        return errors;
    }

    public static IReadOnlyList<string> AuditFile(string path, IReadOnlySet<string>? applicationKeys)
    {
        var doc = XDocument.Load(path, LoadOptions.SetLineInfo);
        var defined = new HashSet<string>(StringComparer.Ordinal);
        if (applicationKeys is not null)
        {
            foreach (var key in applicationKeys)
                defined.Add(key);
        }

        var errors = new List<string>();
        var fileName = Path.GetFileName(path);

        foreach (var element in doc.Descendants())
        {
            foreach (var attribute in element.Attributes())
            {
                foreach (Match match in ResourceRef.Matches(attribute.Value))
                {
                    var key = ResourceKey(match);
                    var kind = match.Groups["kind"].Value;
                    var line = (attribute as System.Xml.IXmlLineInfo)?.LineNumber
                               ?? (element as System.Xml.IXmlLineInfo)?.LineNumber
                               ?? 0;

                    if (kind == "StaticResource")
                    {
                        if (!defined.Contains(key))
                        {
                            errors.Add($"{fileName}:{line}: StaticResource '{key}' is missing or declared after use.");
                        }
                    }
                }
            }

            RegisterDefinitions(element, defined);
        }

        // DynamicResource may resolve later, but the key still has to exist in this file or App.xaml.
        var allKeys = CollectDefinedKeys(doc);
        if (applicationKeys is not null)
        {
            foreach (var key in applicationKeys)
                allKeys.Add(key);
        }

        foreach (var element in doc.Descendants())
        {
            foreach (var attribute in element.Attributes())
            {
                foreach (Match match in ResourceRef.Matches(attribute.Value))
                {
                    if (match.Groups["kind"].Value != "DynamicResource")
                        continue;
                    var key = ResourceKey(match);
                    if (!allKeys.Contains(key))
                    {
                        var line = (attribute as System.Xml.IXmlLineInfo)?.LineNumber ?? 0;
                        errors.Add($"{fileName}:{line}: DynamicResource '{key}' is not defined.");
                    }
                }
            }
        }

        return errors;
    }

    public static HashSet<string> CollectDefinedKeys(XDocument doc)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var element in doc.Descendants())
            RegisterDefinitions(element, keys);
        return keys;
    }

    private static void RegisterDefinitions(XElement element, HashSet<string> defined)
    {
        var key = element.Attribute(XamlNs + "Key")?.Value;
        if (!string.IsNullOrWhiteSpace(key))
            defined.Add(key.Trim());

        if (element.Name.LocalName == "Style" && string.IsNullOrWhiteSpace(key))
        {
            var targetType = element.Attribute("TargetType")?.Value;
            var typeName = NormalizeTypeName(targetType);
            if (!string.IsNullOrEmpty(typeName))
                defined.Add("Type:" + typeName);
        }
    }

    private static string ResourceKey(Match match)
    {
        if (match.Groups["type"].Success)
            return "Type:" + NormalizeTypeName(match.Groups["type"].Value);
        return match.Groups["key"].Value.Trim();
    }

    private static string NormalizeTypeName(string? targetType)
    {
        if (string.IsNullOrWhiteSpace(targetType))
            return "";
        var value = targetType.Trim();
        var typeMatch = Regex.Match(value, @"\{x:Type\s+([^}]+)\}");
        if (typeMatch.Success)
            value = typeMatch.Groups[1].Value.Trim();
        var colon = value.LastIndexOf(':');
        return colon >= 0 ? value[(colon + 1)..] : value;
    }
}
