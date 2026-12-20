using System;
using System.Globalization;
using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// Which version and which build this is, so players can see at a glance whether everyone has the same one.
    /// The versions before 1.0 followed the stages (0.9 = stage 9); "rc" marks a release candidate handed out for
    /// testing and counts up with each one. 1.0.0 is the first final release (19.12.2026), 1.1.0 reworks the New Game screen (20.12.2026). The build stamp is the time the player was built, written by the editor's build step.
    /// </summary>
    public static class BuildInfo
    {
        /// <summary>Raise with every build handed out; also the Windows file version (PlayerSettings.bundleVersion).</summary>
        public const string Version = "1.1.0";

        /// <summary>Resources file the build step writes, "yyyyMMdd-HHmm".</summary>
        public const string StampResource = "BuildStamp";

        static string stamp;

        /// <summary>The time of the build, "20261217-2214"; "editor" when running in the editor.</summary>
        public static string Stamp
        {
            get
            {
                if (stamp != null) return stamp;
                TextAsset file = Resources.Load<TextAsset>(StampResource);
                stamp = file != null ? file.text.Trim() : "editor";
                return stamp;
            }
        }

        /// <summary>Version and build together; LAN players must have exactly the same.</summary>
        public static string Id => $"{Version}+{Stamp}";

        /// <summary>"0.9.0 RC1".</summary>
        public static string ShortVersion => Version.Replace("-rc", " RC");

        /// <summary>"17.12.2026 22:14", or the raw stamp.</summary>
        public static string BuildTime =>
            DateTime.TryParseExact(Stamp, "yyyyMMdd-HHmm", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime time)
                ? time.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture)
                : Stamp;

        /// <summary>The small line on the start page.</summary>
        public static string Label => $"Version {ShortVersion}  ·  Build {BuildTime}{(Debug.isDebugBuild ? "  ·  test build" : "")}";

        /// <summary>A shorter form for notes: "0.9.0 RC1, build 17.12.2026 22:14".</summary>
        public static string Describe(string id)
        {
            int plus = id.IndexOf('+');
            string version = plus >= 0 ? id.Substring(0, plus) : id;
            string build = plus >= 0 ? id.Substring(plus + 1) : "?";
            if (DateTime.TryParseExact(build, "yyyyMMdd-HHmm", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime time))
                build = time.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
            return $"{version.Replace("-rc", " RC")}, build {build}";
        }
    }
}
