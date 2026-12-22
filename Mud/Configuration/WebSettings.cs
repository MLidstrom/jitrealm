namespace JitRealm.Mud.Configuration;

/// <summary>
/// The web server for the browser client (docs/plan_web_mobile_client_2026-12-21.md).
/// </summary>
public sealed class WebSettings
{
    /// <summary>Start the web server together with the game server. Also turned on by --web.</summary>
    public bool Enabled { get; set; }

    public int Port { get; set; } = 8080;

    /// <summary>Address to listen on; "any" means all interfaces.</summary>
    public string BindAddress { get; set; } = "127.0.0.1";

    /// <summary>The built client. Relative to the working directory, else to the program's folder.</summary>
    public string StaticPath { get; set; } = "web/build";

    /// <summary>Open WebSocket connections at a time; 0 = no limit.</summary>
    public int MaxConnections { get; set; } = 100;

    /// <summary>A connection that is not in the world after this long is closed; 0 = never.</summary>
    public int LoginTimeoutSeconds { get; set; } = 30;

    /// <summary>How long a login lasts.</summary>
    public int SessionHours { get; set; } = 12;

    /// <summary>How long a login with "remember me" lasts.</summary>
    public int RememberMeDays { get; set; } = 30;

    /// <summary>Behind a reverse proxy: believe X-Forwarded-For and -Proto from <see cref="TrustedProxies"/>.</summary>
    public bool BehindProxy { get; set; }

    public List<string> TrustedProxies { get; set; } = new();

    /// <summary>Origins besides the server's own that may log in and connect, e.g. "https://play.example.com".</summary>
    public List<string> AllowedOrigins { get; set; } = new();

    /// <summary>A certificate file (.pfx) for TLS in the server itself; empty = plain HTTP.</summary>
    public string CertificatePath { get; set; } = "";

    /// <summary>Set it with JITREALM_Web__CertificatePassword, not in a file that is checked in.</summary>
    public string CertificatePassword { get; set; } = "";
}
