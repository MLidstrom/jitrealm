using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace JitRealm.Mud.Network.Ssh;

/// <summary>
/// The server's SSH identity: an ECDSA P-256 key that is created on the first start and then kept,
/// so players see the same fingerprint every time and their client can warn about a changed key.
/// </summary>
public sealed class SshHostKey
{
    /// <summary>
    /// SSH name of the host key algorithm.
    /// </summary>
    public const string Algorithm = "ecdsa-sha2-nistp256";

    private const string CurveName = "nistp256";

    private SshHostKey(string pem, string fingerprint)
    {
        Pem = pem;
        Fingerprint = fingerprint;
    }

    /// <summary>
    /// The private key in PEM form, as the SSH server wants it.
    /// </summary>
    public string Pem { get; }

    /// <summary>
    /// Fingerprint as OpenSSH and PuTTY show it, for example "SHA256:abc...".
    /// </summary>
    public string Fingerprint { get; }

    /// <summary>
    /// Read the key at <paramref name="path"/>, or create one there if the file does not exist.
    /// A file that exists but cannot be read as a P-256 key is never replaced: that would silently
    /// change the server's identity, so it is reported instead.
    /// </summary>
    public static SshHostKey LoadOrCreate(string path)
    {
        var fullPath = Path.GetFullPath(path);

        if (File.Exists(fullPath))
        {
            try
            {
                return FromPem(File.ReadAllText(fullPath));
            }
            catch (Exception ex) when (ex is CryptographicException or ArgumentException or InvalidDataException)
            {
                throw new InvalidDataException(
                    $"The SSH host key file '{fullPath}' is not a usable ECDSA P-256 private key ({ex.Message}). " +
                    "It was left untouched. Fix or remove it to let the server create a new key.", ex);
            }
        }

        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var pem = ecdsa.ExportPkcs8PrivateKeyPem();
        Write(fullPath, pem);
        return FromPem(pem);
    }

    internal static SshHostKey FromPem(string pem)
    {
        using var ecdsa = ECDsa.Create();
        ecdsa.ImportFromPem(pem);

        var parameters = ecdsa.ExportParameters(includePrivateParameters: false);
        if (parameters.Curve.Oid.Value != ECCurve.NamedCurves.nistP256.Oid.Value)
            throw new InvalidDataException("The key is not on the NIST P-256 curve.");

        return new SshHostKey(pem, ComputeFingerprint(parameters));
    }

    private static string ComputeFingerprint(ECParameters parameters)
    {
        var point = new byte[1 + parameters.Q.X!.Length + parameters.Q.Y!.Length];
        point[0] = 0x04; // uncompressed point
        parameters.Q.X.CopyTo(point, 1);
        parameters.Q.Y.CopyTo(point, 1 + parameters.Q.X.Length);

        using var blob = new MemoryStream();
        WriteString(blob, Encoding.ASCII.GetBytes(Algorithm));
        WriteString(blob, Encoding.ASCII.GetBytes(CurveName));
        WriteString(blob, point);

        var hash = SHA256.HashData(blob.ToArray());
        return "SHA256:" + Convert.ToBase64String(hash).TrimEnd('=');
    }

    private static void WriteString(Stream stream, byte[] value)
    {
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(length, (uint)value.Length);
        stream.Write(length);
        stream.Write(value);
    }

    private static void Write(string fullPath, string pem)
    {
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        // Write beside the target first so a crash never leaves a half-written key behind.
        var temp = fullPath + ".tmp";
        var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;

        using (var file = new FileStream(temp, options))
        using (var writer = new StreamWriter(file, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
            writer.Write(pem);

        File.Move(temp, fullPath, overwrite: false);
    }
}
