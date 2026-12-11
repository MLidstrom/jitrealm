using System.Reflection;

namespace JitRealm.Tests;

internal static class Repository
{
    /// <summary>
    /// Where the source tree is: JITREALM_REPO_ROOT if set, otherwise where the tests were built from.
    /// </summary>
    public static string Root { get; } = Path.GetFullPath(
        Environment.GetEnvironmentVariable("JITREALM_REPO_ROOT") is { Length: > 0 } configured
            ? configured
            : typeof(Repository).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .Single(a => a.Key == "RepositoryRoot").Value!);
}
