using System.Text;

namespace JitRealm.Mud.Persistence;

/// <summary>
/// Replaces a file in one step: the new content goes to a temporary file in the same folder,
/// which then takes the place of the old one. An interrupted write leaves the old file as it was.
/// </summary>
internal static class AtomicFile
{
    // Windows refuses to replace a file that something else, such as a virus scanner, has open
    private const int Attempts = 20;
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(25);
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    public static async Task WriteAsync(string path, Func<Stream, Task> write)
    {
        var temp = TemporaryFor(path);
        try
        {
            await using (var stream = File.Create(temp))
            {
                await write(stream);
                // On disk before it replaces the old file, or a power cut could leave it empty
                stream.Flush(flushToDisk: true);
            }

            Replace(temp, path);
        }
        finally
        {
            File.Delete(temp); // Nothing to delete when the move succeeded
        }
    }

    public static Task WriteTextAsync(string path, string content) =>
        WriteAsync(path, stream => stream.WriteAsync(Utf8.GetBytes(content)).AsTask());

    public static void WriteText(string path, string content)
    {
        var temp = TemporaryFor(path);
        try
        {
            using (var stream = File.Create(temp))
            {
                stream.Write(Utf8.GetBytes(content));
                stream.Flush(flushToDisk: true);
            }

            Replace(temp, path);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    private static string TemporaryFor(string path)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, $"{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
    }

    private static void Replace(string temp, string path)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(temp, path, overwrite: true);
                return;
            }
            catch (Exception ex) when (attempt < Attempts && ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(Pause);
            }
        }
    }
}
