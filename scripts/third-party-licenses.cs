// Writes the NuGet packages of the given projects with version and license to a JSON file, for the page
// "Open-Source-Lizenzen". Reads obj/project.assets.json of each project (after restore) and the .nuspec of each
// package from the NuGet package folder; nothing is downloaded.
//
//   dotnet run scripts/third-party-licenses.cs -- <output.json> <project folder> [<project folder> ...]
#:property PublishAot=false
#:property RestorePackagesWithLockFile=false
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: third-party-licenses.cs <output.json> <project folder> [<project folder> ...]");
    return 1;
}

var packages = new SortedDictionary<string, Package>(StringComparer.OrdinalIgnoreCase);
foreach (var project in args[1..])
{
    using var assets = JsonDocument.Parse(File.ReadAllText(Path.Combine(project, "obj", "project.assets.json")));
    var root = assets.RootElement;
    var folders = root.GetProperty("packageFolders").EnumerateObject().Select(f => f.Name).ToList();
    foreach (var library in root.GetProperty("libraries").EnumerateObject())
    {
        if (library.Value.GetProperty("type").GetString() != "package")
        {
            continue;
        }

        var key = library.Name;
        if (packages.ContainsKey(key))
        {
            continue;
        }

        var relative = library.Value.GetProperty("path").GetString()!;
        var folder = folders.Select(f => Path.Combine(f, relative)).FirstOrDefault(Directory.Exists)
            ?? throw new InvalidOperationException($"Package folder of {key} not found; restore first.");
        var nuspec = Directory.GetFiles(folder, "*.nuspec").Single();
        packages[key] = Read(XDocument.Load(nuspec), key);
    }
}

var options = new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[0]))!);
File.WriteAllText(args[0], JsonSerializer.Serialize(packages.Values, options) + "\n");
Console.WriteLine($"Third-party licenses: {packages.Count} NuGet packages written to {args[0]}");
return 0;

static Package Read(XDocument nuspec, string key)
{
    var metadata = nuspec.Root!.Elements().First(e => e.Name.LocalName == "metadata");
    string? Value(string name) => metadata.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Value.Trim();
    var license = metadata.Elements().FirstOrDefault(e => e.Name.LocalName == "license");
    var expression = license?.Attribute("type")?.Value == "expression" ? license.Value.Trim() : null;
    var licenseUrl = Value("licenseUrl");
    var parts = key.Split('/');
    var url = Value("projectUrl");
    return new Package(
        parts[0],
        parts[1],
        expression ?? FromUrl(licenseUrl) ?? "UNKNOWN",
        IsWeb(url) ? url! : $"https://www.nuget.org/packages/{parts[0]}/{parts[1]}");
}

// Old packages name only a license URL; the common ones map to their SPDX name.
static string? FromUrl(string? url) => url is null ? null
    : Regex.IsMatch(url, @"licenses/MIT|/MIT($|\b)", RegexOptions.IgnoreCase) ? "MIT"
    : Regex.IsMatch(url, @"apache\.org/licenses/LICENSE-2\.0", RegexOptions.IgnoreCase) ? "Apache-2.0"
    : null;

static bool IsWeb(string? url) => url is not null && (url.StartsWith("https://", StringComparison.Ordinal) || url.StartsWith("http://", StringComparison.Ordinal));

internal sealed record Package(string Name, string Version, string License, string Url);
