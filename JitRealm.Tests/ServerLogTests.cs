using JitRealm.Mud.Configuration;
using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;
using Xunit;

namespace JitRealm.Tests;

public sealed class ServerLogTests
{
    private static ILoggerFactory Factory(string path, int maxMegabytes = 20) =>
        Log.CreateFactory(null, new ServerLogSettings { Path = path, MaxMegabytes = maxMegabytes });

    // The logger keeps the file open while the process runs, so it is read the way a viewer would
    private static string Read(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return new StreamReader(stream).ReadToEnd();
    }

    [Fact]
    public void WhatIsLoggedIsWrittenToTheFileWithItsErrors()
    {
        var root = Directory.CreateTempSubdirectory("jitrealm-serverlog-").FullName;
        try
        {
            var path = Path.Combine(root, "logs", "server.log");
            using (var factory = Factory(path))
            {
                factory.CreateLogger("Memory").LogWarning("Slow database");
                factory.CreateLogger("World").LogError(new InvalidOperationException("broken"), "Failed {Thing}", "to compile");
            }

            var text = Read(path);
            Assert.Contains("warn Memory: Slow database", text);
            Assert.Contains("fail World: Failed to compile", text);
            Assert.Contains("InvalidOperationException: broken", text);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ALogOverItsLimitIsStartedOver()
    {
        var root = Directory.CreateTempSubdirectory("jitrealm-serverlog-").FullName;
        try
        {
            var path = Path.Combine(root, "server.log");
            using (var factory = Factory(path, maxMegabytes: 1))
            {
                var logger = factory.CreateLogger("Test");
                for (var i = 0; i < 1100; i++)
                    logger.LogInformation("{Line}", new string('x', 1024));
            }

            Assert.True(new FileInfo(path + ".1").Length > 1024 * 1024);
            Assert.True(new FileInfo(path).Length < 1024 * 1024);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void AFileThatCannotBeWrittenDoesNotStopTheGame()
    {
        var root = Directory.CreateTempSubdirectory("jitrealm-serverlog-").FullName;
        try
        {
            // The path is a directory
            using var factory = Factory(root);

            factory.CreateLogger("Test").LogInformation("still running");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
