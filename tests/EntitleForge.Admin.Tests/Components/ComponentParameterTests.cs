using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using EntitleForge.Admin.Components.Shared;
using Microsoft.AspNetCore.Components;

namespace EntitleForge.Admin.Tests.Components;

/// <summary>
/// Checks that pages only pass parameters that a component has. The compiler accepts any name, and the page then fails when it is opened.
/// </summary>
public sealed partial class ComponentParameterTests
{
    /// <summary>
    /// Every attribute on one of the app's own components names one of its parameters.
    /// </summary>
    [Fact]
    public void Components_are_only_given_parameters_they_have()
    {
        var components = typeof(LicenseTable).Assembly.GetTypes()
            .Where(t => typeof(IComponent).IsAssignableFrom(t) && !t.IsAbstract)
            .ToLookup(t => t.Name);
        var root = ComponentsFolder();
        var errors = new List<string>();
        var checkedTags = 0;

        foreach (var file in Directory.EnumerateFiles(root, "*.razor", SearchOption.AllDirectories))
        {
            var source = RazorComment().Replace(File.ReadAllText(file), "");
            foreach (Match start in ComponentStart().Matches(source))
            {
                var name = start.Groups["name"].Value;
                if (!components.Contains(name)) continue;

                var tag = ComponentTag().Match(source, start.Index);
                if (!tag.Success)
                {
                    errors.Add($"{Path.GetRelativePath(root, file)}: this test can't read the <{name}> tag.");
                    continue;
                }

                checkedTags++;
                foreach (var attribute in tag.Groups["attribute"].Captures.Select(c => c.Value))
                {
                    if (ParameterName(attribute) is { } parameter && !components[name].Any(t => HasParameter(t, parameter)))
                        errors.Add($"{Path.GetRelativePath(root, file)}: <{name}> has no parameter {parameter}.");
                }
            }
        }

        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
        Assert.True(checkedTags > 50, $"Only {checkedTags} component tags were found.");
    }

    /// <summary>
    /// Returns the parameter that an attribute sets, or null for a directive such as @key.
    /// </summary>
    private static string? ParameterName(string attribute)
    {
        if (attribute.StartsWith("@bind-", StringComparison.Ordinal)) return attribute["@bind-".Length..].Split(':')[0];
        return attribute.StartsWith('@') ? null : attribute;
    }

    /// <summary>
    /// Returns whether a component has a parameter. Blazor ignores case in their names.
    /// </summary>
    private static bool HasParameter(Type component, string name)
    {
        var parameters = component.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Select(p => (p.Name, Parameter: p.GetCustomAttribute<ParameterAttribute>()))
            .Where(p => p.Parameter is not null);
        return parameters.Any(p => p.Parameter!.CaptureUnmatchedValues || string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Finds the app's components from the place of this source file.
    /// </summary>
    private static string ComponentsFolder([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "..", "src", "EntitleForge.Admin", "Components"));

    [GeneratedRegex(@"@\*.*?\*@", RegexOptions.Singleline)]
    private static partial Regex RazorComment();

    [GeneratedRegex(@"<(?<name>[A-Z]\w*)(?=[\s/>])")]
    private static partial Regex ComponentStart();

    // A value is either "@(...)", which can hold quotes and nested parentheses, or anything up to the next quote.
    [GeneratedRegex(@"\G<\w+(?:\s+(?<attribute>@?[\w:-]+)(?:=(?:""@\((?>[^()]+|\((?<open>)|\)(?<-open>))*(?(open)(?!))\)""|""[^""]*""|[^\s""/>]+))?)*\s*/?>")]
    private static partial Regex ComponentTag();
}
