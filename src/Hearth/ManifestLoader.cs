using System.Text.Json;

namespace Hearth;

public static class ManifestLoader
{
    public const int SupportedVersion = 1;

    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static Manifest Load(string manifestPath, HostOs os)
    {
        string repoRoot = Path.GetDirectoryName(manifestPath)!;
        using JsonDocument document = Parse(manifestPath);
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw Error(manifestPath, "the top level must be an object.");
        }

        if (!root.TryGetProperty("version", out JsonElement version)
            || version.ValueKind != JsonValueKind.Number
            || !version.TryGetInt32(out int versionNumber)
            || versionNumber != SupportedVersion)
        {
            throw Error(manifestPath, $"'version' must be {SupportedVersion}.");
        }

        if (!root.TryGetProperty("modules", out JsonElement modules) || modules.ValueKind != JsonValueKind.Object)
        {
            throw Error(manifestPath, "'modules' must be an object that maps module names to lists of placements.");
        }

        List<ModuleDeclaration> moduleDeclarations = [];
        foreach (JsonProperty module in modules.EnumerateObject())
        {
            moduleDeclarations.Add(ReadModule(manifestPath, repoRoot, os, module));
        }

        return new Manifest(manifestPath, repoRoot, moduleDeclarations);
    }

    private static JsonDocument Parse(string manifestPath)
    {
        try
        {
            return JsonDocument.Parse(File.ReadAllText(manifestPath), DocumentOptions);
        }
        catch (JsonException exception)
        {
            throw new HearthException($"{manifestPath}: invalid JSON: {exception.Message}", exception);
        }
    }

    private static ModuleDeclaration ReadModule(string manifestPath, string repoRoot, HostOs os, JsonProperty module)
    {
        if (module.Value.ValueKind != JsonValueKind.Array)
        {
            throw Error(manifestPath, $"modules.{module.Name} must be a list of placements.");
        }

        List<PlacementDeclaration> placements = [];
        int index = 0;
        foreach (JsonElement placement in module.Value.EnumerateArray())
        {
            placements.Add(ReadPlacement(manifestPath, repoRoot, os, module.Name, index, placement));
            index++;
        }

        return new ModuleDeclaration(module.Name, placements);
    }

    private static PlacementDeclaration ReadPlacement(string manifestPath, string repoRoot, HostOs os, string module, int index, JsonElement placement)
    {
        string location = $"modules.{module}[{index}]";
        if (placement.ValueKind != JsonValueKind.Object
            || !placement.TryGetProperty("source", out JsonElement sourceElement)
            || sourceElement.ValueKind != JsonValueKind.String)
        {
            throw Error(manifestPath, $"{location} must be an object with a 'source' string.");
        }

        string source = sourceElement.GetString()!;
        PlacementDeclaration declaration = placement.TryGetProperty("target", out JsonElement target)
            ? ReadTarget(manifestPath, module, index, source, target)
            : throw Error(manifestPath, $"{location} (source '{source}') has no 'target'.");
        declaration = declaration with { OnlyIfParentExists = ReadOnlyIfParentExists(manifestPath, declaration, placement) };

        string sourcePath = Path.GetFullPath(Path.Combine(repoRoot, source));
        if (Path.IsPathRooted(source) || !PathComparison.IsWithin(sourcePath, repoRoot, os))
        {
            throw Error(manifestPath, $"{declaration.Describe()}: the source '{source}' is outside the repo.");
        }

        if (!File.Exists(sourcePath) && !Directory.Exists(sourcePath))
        {
            throw Error(manifestPath, $"{declaration.Describe()}: the source does not exist: {sourcePath}");
        }

        foreach (string? path in new[] { declaration.WindowsTarget, declaration.LinuxTarget })
        {
            if (path is not null)
            {
                RequireKnownTokens(manifestPath, declaration, path);
            }
        }

        return declaration;
    }

    private static PlacementDeclaration ReadTarget(string manifestPath, string module, int index, string source, JsonElement target)
    {
        string location = $"modules.{module}[{index}] (source '{source}')";
        switch (target.ValueKind)
        {
            case JsonValueKind.String:
                string both = target.GetString()!;
                return new PlacementDeclaration(module, index, source, both, both);
            case JsonValueKind.Object:
                return new PlacementDeclaration(
                    module,
                    index,
                    source,
                    ReadOptionalString(manifestPath, location, target, "windows"),
                    ReadOptionalString(manifestPath, location, target, "linux"));
            default:
                throw Error(manifestPath, $"{location}: 'target' must be a path or an object with 'windows' and 'linux' paths.");
        }
    }

    private static bool ReadOnlyIfParentExists(string manifestPath, PlacementDeclaration declaration, JsonElement placement)
    {
        if (!placement.TryGetProperty("onlyIfParentExists", out JsonElement value))
        {
            return false;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw Error(manifestPath, $"{declaration.Describe()}: 'onlyIfParentExists' must be true or false."),
        };
    }

    private static string? ReadOptionalString(string manifestPath, string location, JsonElement target, string name)
    {
        if (!target.TryGetProperty(name, out JsonElement value))
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : throw Error(manifestPath, $"{location}: 'target.{name}' must be a path.");
    }

    private static void RequireKnownTokens(string manifestPath, PlacementDeclaration declaration, string path)
    {
        foreach (string token in PathTokens.Find(path))
        {
            if (!PathTokens.Known.Contains(token))
            {
                throw Error(manifestPath, $"{declaration.Describe()}: unknown token '{{{token}}}' in target '{path}'.");
            }
        }
    }

    private static HearthException Error(string manifestPath, string message)
    {
        return new HearthException($"{manifestPath}: {message}");
    }
}
