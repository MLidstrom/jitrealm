using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace JitRealm.Mud.Players;

/// <summary>A secret given out once, in a cookie or a link. Only its hash is kept, which cannot open anything.</summary>
public static class SecretToken
{
    public static string Create() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    public static string HashOf(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
