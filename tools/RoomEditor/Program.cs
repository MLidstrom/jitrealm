using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using JitRealm.Mud.Persistence;
using JitRealm.Mud.Spatial;
using Microsoft.Extensions.FileProviders;

// The room editor: a program of its own that reads and writes the rooms under World/ and the material
// library of the graphical client. Whoever can reach it can write code that the game server compiles,
// so it listens on this machine only.
//
//   dotnet run --project tools/RoomEditor -c Release [-- --root <repo> --world <folder> --port 8095]

string? Argument(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

var root = Path.GetFullPath(Argument("--root") ?? FindRoot());
var world = Path.GetFullPath(Argument("--world") ?? Path.Combine(root, "World"));
var port = int.TryParse(Argument("--port"), out var p) ? p : 8095;
var library = Path.Combine(root, "web", "static", "assets", "materials");
var libraryFile = Path.Combine(library, "materials.json");
var backups = Path.Combine(root, "save", "roomeditor");
Directory.CreateDirectory(library);

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    ContentRootPath = Path.Combine(root, "tools", "RoomEditor"),
    WebRootPath = Path.Combine(root, "tools", "RoomEditor", "wwwroot")
});
builder.WebHost.UseUrls($"http://127.0.0.1:{port}");
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 32 * 1024 * 1024);
var app = builder.Build();

// A page on another site must not reach the editor: not by another name for this address, and not by
// sending a request here
app.Use(async (context, next) =>
{
    var host = context.Request.Host.Host;
    var local = host is "127.0.0.1" or "localhost";
    var writes = !HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method);
    var origin = context.Request.Headers.Origin.ToString();
    if (!local || (writes && (context.Request.Headers["X-Room-Editor"] != "1"
        || (origin.Length > 0 && origin != $"http://{context.Request.Host}"))))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }
    context.Response.Headers.CacheControl = "no-store";
    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(library), RequestPath = "/materials" });

(TileCatalog? Tiles, string? Error) Tiles() => TileCatalog.Load(Path.Combine(world, "data", "tiles.json"));

JsonObject Materials()
{
    if (!File.Exists(libraryFile))
        return new JsonObject();
    return JsonNode.Parse(File.ReadAllText(libraryFile))?["materials"]?.AsObject().DeepClone().AsObject() ?? new JsonObject();
}

// Which tile of the catalogue a material counts as, and the other way round
string TileOfMaterial(JsonObject materials, string material) =>
    materials[material]?["tile"]?.GetValue<string>() is { Length: > 0 } tile ? tile : "floor_stone";
string MaterialOfTile(JsonObject materials, string tile) =>
    materials.FirstOrDefault(m => m.Value?["tile"]?.GetValue<string>() == tile).Key ?? tile;

// A room file under the world's room folder, or null
string? RoomPath(string? relative)
{
    if (relative is null || !Regex.IsMatch(relative, @"^[A-Za-z0-9_\-]+(/[A-Za-z0-9_\-]+)*\.cs$"))
        return null;
    var rooms = Directory.Exists(Path.Combine(world, "Rooms")) ? Path.Combine(world, "Rooms") : Path.Combine(world, "rooms");
    return Path.GetFullPath(Path.Combine(rooms, relative));
}

app.MapGet("/api/rooms", () =>
{
    var rooms = Directory.Exists(Path.Combine(world, "Rooms")) ? Path.Combine(world, "Rooms") : Path.Combine(world, "rooms");
    return Directory.EnumerateFiles(rooms, "*.cs", SearchOption.AllDirectories)
        .Where(f => Regex.IsMatch(File.ReadAllText(f), @"RoomBase\b|IHasFloorPlan|IHasRoomDesign"))
        .Select(f => Path.GetRelativePath(rooms, f).Replace('\\', '/'))
        .Order(StringComparer.OrdinalIgnoreCase);
});

app.MapGet("/api/catalog", () =>
{
    var (tiles, error) = Tiles();
    return tiles is null
        ? Results.Problem(error)
        : Results.Json(new
        {
            tiles = tiles.All.OrderBy(t => t.Name, StringComparer.Ordinal),
            materials = Materials(),
            blueprints = new[] { "npcs", "Items" }.SelectMany(folder =>
                Directory.Exists(Path.Combine(world, folder))
                    ? Directory.EnumerateFiles(Path.Combine(world, folder), "*.cs")
                        .Select(f => $"{folder}/{Path.GetFileName(f)}")
                    : [])
        });
});

app.MapGet("/api/room", (string path) =>
{
    var file = RoomPath(path);
    if (file is null || !File.Exists(file))
        return Results.NotFound(new { errors = new[] { "There is no such room." } });
    var (tiles, error) = Tiles();
    if (tiles is null)
        return Results.BadRequest(new { errors = new[] { error } });
    var materials = Materials();
    var (room, fault) = RoomDesignFile.Read(File.ReadAllText(file), tiles, t => MaterialOfTile(materials, t));
    return room is null ? Results.BadRequest(new { errors = new[] { fault } }) : Results.Json(room);
});

app.MapPut("/api/room", async (string path, RoomDoc room) =>
{
    var file = RoomPath(path);
    if (file is null || !File.Exists(file))
        return Results.NotFound(new { errors = new[] { "There is no such room." } });
    var (tiles, error) = Tiles();
    if (tiles is null)
        return Results.BadRequest(new { errors = new[] { error } });
    var materials = Materials();
    var source = await File.ReadAllTextAsync(file);
    var (changed, errors) = RoomDesignFile.Write(source, room, tiles, m => TileOfMaterial(materials, m));
    if (changed is null)
        return Results.BadRequest(new { errors });

    Directory.CreateDirectory(backups);
    await File.WriteAllTextAsync(Path.Combine(backups, $"{path.Replace('/', '_')}.{DateTime.Now:yyyyMMdd-HHmmss}.bak"), source);
    await AtomicFile.WriteTextAsync(file, changed);
    return Results.Json(new { saved = true });
});

// A new room from the same template as the in-game "create room"
app.MapPost("/api/room", async (string path) =>
{
    var file = RoomPath(path);
    if (file is null)
        return Results.BadRequest(new { errors = new[] { "A name is letters, digits, - and _, ending in .cs." } });
    if (File.Exists(file))
        return Results.BadRequest(new { errors = new[] { "There is a room of that name already." } });

    var name = Path.GetFileNameWithoutExtension(file).Replace('_', ' ').Replace('-', ' ');
    name = char.ToUpperInvariant(name[0]) + name[1..];
    var className = string.Concat(Regex.Split(Path.GetFileNameWithoutExtension(file), "[_-]+")
        .Where(part => part.Length > 0).Select(part => char.ToUpperInvariant(part[0]) + part[1..]));
    if (className.Length == 0 || char.IsDigit(className[0]))
        className = "Room" + className;

    var source = (await File.ReadAllTextAsync(Path.Combine(world, "templates", "room.template")))
        .Replace("{{NAME}}", name).Replace("{{CLASS_NAME}}", className).Replace("{{DESCRIPTION}}", "A new room.");
    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
    await AtomicFile.WriteTextAsync(file, source);
    return Results.Json(new { created = true });
});

// A sprite map made in the editor: the picture, where each frame is, and the materials that use them
app.MapPost("/api/atlas", async (AtlasUpload upload) =>
{
    var name = new Regex("^[a-z0-9_]{1,40}$");
    if (upload.Name is null || !name.IsMatch(upload.Name) || upload.Name is "materials" or "objects" or "furniture")
        return Results.BadRequest(new { errors = new[] { "The name of a sprite map is a-z, 0-9 and _." } });
    if (upload.Materials is not { Count: > 0 } || upload.Materials.Keys.Any(k => !name.IsMatch(k)))
        return Results.BadRequest(new { errors = new[] { "A material name is a-z, 0-9 and _." } });

    byte[] png;
    try
    {
        png = Convert.FromBase64String(upload.Png ?? "");
    }
    catch (FormatException)
    {
        return Results.BadRequest(new { errors = new[] { "The picture is damaged." } });
    }
    if (png.Length < 8 || png[0] != 0x89 || png[1] != 'P' || png[2] != 'N' || png[3] != 'G')
        return Results.BadRequest(new { errors = new[] { "The picture is not a PNG." } });

    var materials = Materials();
    // The picture is replaced, so what used the old one and is not in the new one goes with it
    foreach (var gone in materials.Where(m => m.Value?["atlas"]?.GetValue<string>() == upload.Name)
                 .Select(m => m.Key).ToList())
        materials.Remove(gone);
    foreach (var (id, material) in upload.Materials)
        materials[id] = material?.DeepClone();

    var indented = new JsonSerializerOptions { WriteIndented = true };
    await File.WriteAllBytesAsync(Path.Combine(library, upload.Name + ".png"), png);
    await AtomicFile.WriteTextAsync(Path.Combine(library, upload.Name + ".json"), upload.Sheet!.ToJsonString(indented));
    await AtomicFile.WriteTextAsync(libraryFile, new JsonObject { ["materials"] = materials }.ToJsonString(indented));
    return Results.Json(new { saved = true });
});

Console.WriteLine($"Room editor on http://127.0.0.1:{port}  (world: {world})");
app.Run();

static string FindRoot()
{
    for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        if (File.Exists(Path.Combine(dir.FullName, "JitRealm.csproj")))
            return dir.FullName;
    throw new InvalidOperationException("Run the editor inside the repository, or give --root.");
}

internal sealed record AtlasUpload(string? Name, string? Png, JsonObject? Sheet, Dictionary<string, JsonNode?>? Materials);
