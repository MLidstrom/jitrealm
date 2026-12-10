using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text;
using JitRealm.Mud.Security;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace JitRealm.Mud;

/// <summary>
/// The base classes in World/std/, compiled together into one assembly that every other blueprint
/// is compiled against. A change to any of those files makes a new library.
/// </summary>
internal sealed class StdLibrary
{
    public const string Folder = "std/";

    public required AssemblyLoadContext Alc { get; init; }
    public required Assembly Assembly { get; init; }
    public required MetadataReference Reference { get; init; }
    public required string SourceHash { get; init; }

    /// <summary>Blueprint ID (std/player.cs) to the object type declared in that file.</summary>
    public required IReadOnlyDictionary<string, Type> Types { get; init; }

    public static bool Contains(string blueprintId) => blueprintId.StartsWith(Folder, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Compiles world source, with the same sandbox rules for base classes and blueprints.
/// </summary>
internal static class WorldCompiler
{
    public static string Hash(string source) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source)));

    /// <summary>The std source files by blueprint ID, in a stable order.</summary>
    public static async Task<IReadOnlyList<(string Id, string Path, string Code)>> ReadStdAsync(string worldRoot)
    {
        var folder = Path.Combine(worldRoot, "std");
        if (!Directory.Exists(folder))
            return [];

        var files = new List<(string, string, string)>();
        foreach (var path in Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories).Order(StringComparer.OrdinalIgnoreCase))
        {
            var id = Path.GetRelativePath(worldRoot, path).Replace('\\', '/');
            files.Add((id, path, await File.ReadAllTextAsync(path)));
        }
        return files;
    }

    public static string Hash(IReadOnlyList<(string Id, string Path, string Code)> files) =>
        Hash(string.Concat(files.Select(f => $"{f.Id}\0{f.Code}\0")));

    /// <summary>Returns null when the world has no std folder.</summary>
    public static async Task<StdLibrary?> CompileStdAsync(string worldRoot)
    {
        var files = await ReadStdAsync(worldRoot);
        if (files.Count == 0)
            return null;

        var trees = files.Select(f => CSharpSyntaxTree.ParseText(f.Code, path: f.Path)).ToArray();
        var compilation = Create("JitRealmStd", trees, SafeReferences.GetSafeReferences());
        var image = Emit(compilation, "std");

        var alc = new AssemblyLoadContext($"ALC_std_{Guid.NewGuid():N}", isCollectible: true);
        var assembly = alc.LoadFromStream(new MemoryStream(image));

        var types = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < files.Count; i++)
        {
            var model = compilation.GetSemanticModel(trees[i]);
            var type = trees[i].GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>()
                .Select(c => model.GetDeclaredSymbol(c))
                .Select(s => s is null ? null : assembly.GetType(s.ToDisplayString()))
                .FirstOrDefault(IsObjectType);
            if (type is not null)
                types[files[i].Id] = type;
        }

        return new StdLibrary
        {
            Alc = alc,
            Assembly = assembly,
            Reference = MetadataReference.CreateFromImage(image),
            SourceHash = Hash(files),
            Types = types
        };
    }

    public static async Task<BlueprintHandle> CompileBlueprintAsync(string worldRoot, string blueprintId, StdLibrary? std)
    {
        // Normalize path separators for the current platform
        var platformPath = blueprintId.Replace('/', Path.DirectorySeparatorChar)
                                       .Replace('\\', Path.DirectorySeparatorChar);
        var sourcePath = Path.Combine(worldRoot, platformPath);
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException($"Blueprint source not found: {sourcePath}");

        var mtime = File.GetLastWriteTimeUtc(sourcePath);
        var code = await File.ReadAllTextAsync(sourcePath);

        // A blueprint inside std/ is already part of the library
        if (std is not null && StdLibrary.Contains(blueprintId))
        {
            if (!std.Types.TryGetValue(blueprintId, out var stdType))
                throw new InvalidOperationException($"No IMudObject implementation in {blueprintId}");

            return new BlueprintHandle
            {
                BlueprintId = blueprintId,
                Alc = null,
                Assembly = std.Assembly,
                ObjectType = stdType,
                SourceMtime = mtime,
                SourceHash = Hash(code)
            };
        }

        var references = std is null
            ? SafeReferences.GetSafeReferences()
            : [.. SafeReferences.GetSafeReferences(), std.Reference];
        var compilation = Create($"JitRealmBP_{Guid.NewGuid():N}", [CSharpSyntaxTree.ParseText(code, path: sourcePath)], references);
        var image = Emit(compilation, blueprintId);

        var alc = new AssemblyLoadContext($"ALC_{blueprintId}_{Guid.NewGuid():N}", isCollectible: true);
        if (std is not null)
            alc.Resolving += (_, name) => name.Name == std.Assembly.GetName().Name ? std.Assembly : null;
        var asm = alc.LoadFromStream(new MemoryStream(image));

        var type = asm.GetTypes().FirstOrDefault(IsObjectType)
            ?? throw new InvalidOperationException($"No IMudObject implementation in {blueprintId}");

        return new BlueprintHandle
        {
            BlueprintId = blueprintId,
            Alc = alc,
            Assembly = asm,
            ObjectType = type,
            SourceMtime = mtime,
            SourceHash = Hash(code)
        };
    }

    private static bool IsObjectType(Type? t) =>
        t is { IsAbstract: false, IsInterface: false } && typeof(IMudObject).IsAssignableFrom(t);

    /// <summary>The usual usings, so world files need not repeat them.</summary>
    private static readonly SyntaxTree GlobalUsings = CSharpSyntaxTree.ParseText(
        "global using System; global using System.Collections.Generic; global using System.Linq; global using System.Threading.Tasks;");

    private static CSharpCompilation Create(string assemblyName, IEnumerable<SyntaxTree> trees, IEnumerable<MetadataReference> references) =>
        CSharpCompilation.Create(assemblyName, trees.Append(GlobalUsings), references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

    private static byte[] Emit(CSharpCompilation compilation, string what)
    {
        // Security validation: check for forbidden namespaces and types
        var validation = new ForbiddenSymbolValidator().Validate(compilation);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException(
                $"Security validation failed for {what}:{Environment.NewLine}{string.Join(Environment.NewLine, validation.Errors)}");
        }

        using var stream = new MemoryStream();
        var emit = compilation.Emit(stream);
        if (!emit.Success)
        {
            var errors = string.Join(Environment.NewLine,
                emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString()));
            throw new InvalidOperationException($"Compile failed for {what}:{Environment.NewLine}{errors}");
        }

        return stream.ToArray();
    }
}
