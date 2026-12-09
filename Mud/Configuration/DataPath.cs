namespace JitRealm.Mud.Configuration;

/// <summary>
/// Where the server keeps what it writes: players, the world save and so on. A relative path is
/// taken from the working directory, so running from the project folder uses ./players and ./save.
/// It is not taken from AppContext.BaseDirectory, which is bin/{config}/{framework}/ and is thrown
/// away by a clean build or a framework upgrade.
/// </summary>
public static class DataPath
{
    public static string Resolve(string path, string? workingDirectory = null) =>
        Path.IsPathRooted(path)
            ? path
            : Path.GetFullPath(path, workingDirectory ?? Directory.GetCurrentDirectory());
}
