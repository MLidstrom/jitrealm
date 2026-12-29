using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;

namespace JitRealm.Mud.Network.Web;

/// <summary>
/// The security headers. Everything the client needs comes from this server. SvelteKit starts from
/// a script written into index.html, so that script is allowed by its hash and nothing else inline is.
/// </summary>
public sealed partial class WebHeaders
{
    private readonly IFileProvider? _files;
    private readonly object _lock = new();
    private DateTimeOffset _indexWritten;
    private string? _policy;

    public WebHeaders(IFileProvider? files) => _files = files;

    public void Apply(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers.ContentSecurityPolicy = Policy();
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=(), usb=()";
        headers["Cross-Origin-Opener-Policy"] = "same-origin";
        if (context.Request.IsHttps)
            headers.StrictTransportSecurity = "max-age=31536000";

        var path = context.Request.Path;
        if (path.StartsWithSegments("/api"))
            headers.CacheControl = "no-store";
        else if (path.StartsWithSegments("/_app/immutable"))
            headers.CacheControl = "public, max-age=31536000, immutable";
        else
            // Kept, but asked about each time: the pictures under assets/ change without changing name,
            // and without this a browser decides by itself how long an old one is good
            headers.CacheControl = "no-cache";
    }

    private string Policy()
    {
        var index = _files?.GetFileInfo("index.html");
        var written = index is { Exists: true } ? index.LastModified : default;

        lock (_lock)
        {
            // The client can be rebuilt while the server runs
            if (_policy is not null && written == _indexWritten)
                return _policy;

            var scripts = new StringBuilder("'self'");
            if (index is { Exists: true })
            {
                using var reader = new StreamReader(index.CreateReadStream());
                // The browser hashes the text as its parser leaves it, with LF line endings
                foreach (Match match in InlineScript().Matches(reader.ReadToEnd().ReplaceLineEndings("\n")))
                {
                    var hash = SHA256.HashData(Encoding.UTF8.GetBytes(match.Groups[1].Value));
                    scripts.Append(" 'sha256-").Append(Convert.ToBase64String(hash)).Append('\'');
                }
            }

            _indexWritten = written;
            return _policy =
                $"default-src 'self'; script-src {scripts}; style-src 'self'; style-src-attr 'unsafe-hashes' 'sha256-{AnnouncerStyleHash}'; img-src 'self' data: blob:; " +
                "font-src 'self'; connect-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
        }
    }

    // SvelteKit writes one element with a style attribute (its hidden screen reader announcer). Without
    // this the browser logs a policy violation on every page. Only that exact style is allowed, so style
    // attributes in general stay blocked. The hash is of the style text in SvelteKit's root component;
    // an upgrade that changes it shows up as a console error in the E2E test.
    private const string AnnouncerStyleHash = "S8qMpvofolR8Mpjy4kQvEm7m1q8clzU4dfDH0AmvZjo=";

    [GeneratedRegex(@"<script(?![^>]*\ssrc=)[^>]*>(.*?)</script>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex InlineScript();
}
