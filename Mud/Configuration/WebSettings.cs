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
}
