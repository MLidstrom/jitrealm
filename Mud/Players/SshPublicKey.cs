using System.Security.Cryptography;
using System.Text;

namespace JitRealm.Mud.Players;

/// <summary>
/// A public key a player has authorized for SSH login, in the one-line OpenSSH format
/// ("ecdsa-sha2-nistp256 AAAA... comment"). Only the key blob is compared at login.
/// </summary>
public sealed record SshPublicKey(string Algorithm, byte[] Blob, string Comment)
{
    private static readonly HashSet<string> SupportedAlgorithms = new(StringComparer.Ordinal)
    {
        "ecdsa-sha2-nistp256", "ecdsa-sha2-nistp384", "ecdsa-sha2-nistp521", "ssh-rsa"
    };

    private const int MaxBlobBytes = 2048;
    private const int MaxCommentLength = 60;

    /// <summary>
    /// "SHA256:..." as shown by ssh-keygen -l.
    /// </summary>
    public string Fingerprint => "SHA256:" + Convert.ToBase64String(SHA256.HashData(Blob)).TrimEnd('=');

    /// <summary>
    /// The text stored in the account file and accepted back by <see cref="TryParse"/>.
    /// </summary>
    public string ToLine() => Comment.Length == 0
        ? $"{Algorithm} {Convert.ToBase64String(Blob)}"
        : $"{Algorithm} {Convert.ToBase64String(Blob)} {Comment}";

    public bool Matches(byte[] blob) => CryptographicOperations.FixedTimeEquals(Blob, blob);

    /// <summary>
    /// Parses an OpenSSH public key line. Returns an error text, or null on success.
    /// </summary>
    public static string? TryParse(string line, out SshPublicKey key)
    {
        key = null!;
        var parts = line.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2)
            return "Expected: <algorithm> <base64 key> [comment]";

        if (!SupportedAlgorithms.Contains(parts[0]))
            return $"Unsupported key type '{parts[0]}'. Use an ECDSA (ecdsa-sha2-nistp256/384/521) or RSA key; the server cannot verify ed25519 keys.";

        byte[] blob;
        try
        {
            blob = Convert.FromBase64String(parts[1]);
        }
        catch (FormatException)
        {
            return "The key is not valid base64. Paste the whole line from your .pub file.";
        }

        if (blob.Length is < 8 or > MaxBlobBytes)
            return "The key has an unreasonable size.";

        // The blob starts with its own algorithm name; it must agree with the one in the line.
        var length = (blob[0] << 24) | (blob[1] << 16) | (blob[2] << 8) | blob[3];
        if (length <= 0 || length > blob.Length - 4 || Encoding.ASCII.GetString(blob, 4, length) != parts[0])
            return "The key data does not match its algorithm name.";

        var comment = parts.Length == 3 ? new string(parts[2].Where(c => c >= ' ' && c < 127).ToArray()) : "";
        if (comment.Length > MaxCommentLength)
            comment = comment[..MaxCommentLength];

        key = new SshPublicKey(parts[0], blob, comment);
        return null;
    }
}
