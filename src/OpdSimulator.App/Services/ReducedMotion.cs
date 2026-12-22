using System;
using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Serilog;

namespace OpdSimulator.App.Services;

/// <summary>
/// OS reduced-motion support (NFR-7): reads the platform preference and
/// collapses the four motion duration tokens to <c>MotionDurationReduced</c>
/// (0 ms) while it is requested. All animation consumers use those tokens, so
/// no control needs a second code path.
/// </summary>
internal static class ReducedMotion
{
    private const uint SpiGetClientAreaAnimation = 0x1042;

    private static readonly string[] DurationKeys =
    {
        "MotionDurationFast",
        "MotionDurationMedium",
        "MotionDurationNormal",
        "MotionDurationSlow",
    };

    /// <summary>Reads the current OS reduced-motion preference.</summary>
    /// <returns>True when the platform reports that motion should be reduced.</returns>
    internal static bool IsRequestedByOs() => Detect(
        OperatingSystem.IsWindows(),
        OperatingSystem.IsLinux(),
        OperatingSystem.IsMacOS(),
        ReadWindowsReducedMotion,
        ReadLinuxReducedMotion,
        ReadMacReducedMotion);

    /// <summary>
    /// Pure platform dispatch used by tests so every platform path can be
    /// exercised without changing the host OS. A probe returns null when the
    /// preference cannot be read; that is treated as motion enabled.
    /// </summary>
    /// <param name="isWindows">Whether the host is Windows.</param>
    /// <param name="isLinux">Whether the host is Linux.</param>
    /// <param name="isMacOs">Whether the host is macOS.</param>
    /// <param name="windows">Windows reduced-motion probe.</param>
    /// <param name="linux">Linux reduced-motion probe.</param>
    /// <param name="macOs">macOS reduced-motion probe.</param>
    /// <returns>True when the read preference requests reduced motion.</returns>
    internal static bool Detect(
        bool isWindows,
        bool isLinux,
        bool isMacOs,
        Func<bool?> windows,
        Func<bool?> linux,
        Func<bool?> macOs)
    {
        if (isWindows)
        {
            return windows() == true;
        }

        if (isLinux)
        {
            return linux() == true;
        }

        return isMacOs && macOs() == true;
    }

    /// <summary>
    /// Parses <c>gsettings get org.gnome.desktop.interface enable-animations</c>.
    /// </summary>
    /// <param name="stdout">Command output, e.g. "false".</param>
    /// <returns>True when animations are disabled; false when enabled; null when unparseable.</returns>
    internal static bool? GnomeAnimationsDisabled(string? stdout)
        => stdout?.Trim().ToLowerInvariant() switch
        {
            "false" => true,
            "true" => false,
            _ => null,
        };

    /// <summary>
    /// Parses KDE's <c>AnimationDurationFactor</c>; 0 disables animations.
    /// </summary>
    /// <param name="stdout">Command output, e.g. "0".</param>
    /// <returns>True when animations are disabled; false when enabled; null when unparseable.</returns>
    internal static bool? KdeAnimationsDisabled(string? stdout)
    {
        if (string.IsNullOrWhiteSpace(stdout)
            || !double.TryParse(stdout.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var factor))
        {
            return null;
        }

        return factor <= 0;
    }

    /// <summary>
    /// Applies the reduced-motion choice to the application's motion tokens.
    /// When reduced, the four duration keys are overridden with the theme's
    /// <c>MotionDurationReduced</c> value; otherwise any override is removed so
    /// the values declared in Motion.axaml apply again.
    /// </summary>
    /// <param name="application">The running application owning the resources.</param>
    /// <param name="reducedMotion">Whether reduced motion is requested.</param>
    internal static void Apply(Application application, bool reducedMotion)
    {
        if (!reducedMotion)
        {
            foreach (var key in DurationKeys)
            {
                if (application.Resources.ContainsKey(key))
                {
                    application.Resources.Remove(key);
                }
            }

            return;
        }

        if (!application.TryGetResource("MotionDurationReduced", null, out var value)
            || value is not TimeSpan reduced)
        {
            Log.Warning(
                "Reduced motion was requested but MotionDurationReduced did not resolve; animation durations were left unchanged.");
            return;
        }

        foreach (var key in DurationKeys)
        {
            application.Resources[key] = reduced;
        }
    }

    private static bool? ReadWindowsReducedMotion()
    {
        try
        {
            if (!SystemParametersInfo(SpiGetClientAreaAnimation, 0, out int animationsEnabled, 0))
            {
                return null;
            }

            return animationsEnabled == 0;
        }
        catch
        {
            // Reading the OS preference is best-effort; a missing API must not crash startup.
            return null;
        }
    }

    private static bool? ReadLinuxReducedMotion()
    {
        var gnome = GnomeAnimationsDisabled(RunProbe(
            "gsettings", "get", "org.gnome.desktop.interface", "enable-animations"));
        if (gnome is not null)
        {
            return gnome;
        }

        foreach (var tool in new[] { "kreadconfig6", "kreadconfig5" })
        {
            var kde = KdeAnimationsDisabled(RunProbe(
                tool, "--file", "kdeglobals", "--group", "KDE", "--key", "AnimationDurationFactor"));
            if (kde is not null)
            {
                return kde;
            }
        }

        return null;
    }

    private static bool? ReadMacReducedMotion()
    {
        string? output = RunProbe("defaults", "read", "com.apple.universalaccess", "reduceMotion");
        if (string.IsNullOrWhiteSpace(output))
        {
            return null;
        }

        return output.Trim() switch
        {
            "1" => true,
            "0" => false,
            _ => null,
        };
    }

    private static string? RunProbe(string fileName, params string[] arguments)
    {
        try
        {
            var start = new ProcessStartInfo
            {
                FileName = fileName,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            foreach (var argument in arguments)
            {
                start.ArgumentList.Add(argument);
            }

            using var process = Process.Start(start);
            if (process is null)
            {
                return null;
            }

            if (!process.WaitForExit(500))
            {
                try
                {
                    process.Kill(true);
                }
                catch
                {
                    // The probe process already exited or cannot be killed.
                }

                return null;
            }

            return process.ExitCode == 0 ? process.StandardOutput.ReadToEnd() : null;
        }
        catch
        {
            // Tool absent or execution blocked: preference unknown.
            return null;
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool SystemParametersInfo(
        uint uiAction,
        uint uiParam,
        out int pvParam,
        uint fWinIni);
}
