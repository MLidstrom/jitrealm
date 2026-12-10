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

    /// <summary>
    /// Where the world source is read and edited. The World folder in the working directory wins,
    /// so what is changed at runtime is the original and not the copy a build puts in bin/. The copy
    /// next to the executable is used only when the working directory has no such folder, as when a
    /// published server is started from somewhere else.
    /// </summary>
    public static string ResolveWorld(string path, string? workingDirectory = null, string? baseDirectory = null)
    {
        var local = Resolve(path, workingDirectory);
        return Directory.Exists(local)
            ? local
            : Path.GetFullPath(path, baseDirectory ?? AppContext.BaseDirectory);
    }
}
