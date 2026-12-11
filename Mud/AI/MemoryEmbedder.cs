using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;
using Pgvector;

namespace JitRealm.Mud.AI;

/// <summary>
/// Embeddings that fit the database columns.
/// </summary>
internal sealed class MemoryEmbedder(ILlmService llm, int dimensions)
{
    /// <summary>
    /// The embedding of a text, or null if there is none or it has the wrong size.
    /// The text is then stored or searched without it.
    /// </summary>
    public async Task<Vector?> EmbedAsync(string text, CancellationToken cancellationToken = default)
    {
        var values = await llm.EmbedAsync(text, cancellationToken);
        if (values is null)
            return null;

        if (values.Length == dimensions)
            return new Vector(values);

        Log.For("Memory").LogWarning(
            "The embedding model returned {Actual} dimensions but Memory.EmbeddingDimensions is {Expected}; not using it",
            values.Length, dimensions);
        return null;
    }
}
