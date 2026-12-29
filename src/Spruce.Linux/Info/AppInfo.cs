using System.Reflection;

namespace Spruce.Linux.Info;

/// <summary>What the info window says about Spruce. Version and copyright come from the csproj, so they exist only once.</summary>
public static class AppInfo
{
    public static string Name => "Spruce";

    public static string Description => "Portables Screenshot-Werkzeug für Anleitungen";

    public static string Version
    {
        get
        {
            var version = typeof(AppInfo).Assembly.GetName().Version;
            return version is null ? "unbekannt" : $"{version.Major}.{version.Minor}.{version.Build}";
        }
    }

    public static string VersionLine => $"Version {Version} für Linux";

    public static string Copyright => typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright ?? "";

    public static string LicenseName => "GNU General Public License, Version 3 (GPL-3.0)";

    /// <summary>The notices section 5 d of the GPL expects from an interactive program: no warranty, may be passed on, where the licence is.</summary>
    public static string LicenseNotice =>
        "Freie Software: Sie dürfen Spruce nutzen, verändern und unter denselben Bedingungen weitergeben. " +
        "Es besteht keinerlei Garantie, soweit gesetzlich zulässig.";

    /// <summary>Shown as plain text, not as a link: Spruce never opens a network connection (CLAUDE.md rule 3).</summary>
    public static string SourceCode => "github.com/Bastis0/spruce";

    public static string LicenseFiles =>
        "Der vollständige Lizenztext (LICENSE.txt), der Urheberhinweis (NOTICE.txt) und die Komponenten Dritter " +
        "(THIRD-PARTY-NOTICES.txt) liegen im AppImage unter usr/share/doc/spruce.";
}
