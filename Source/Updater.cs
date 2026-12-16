using System;
using System.Threading.Tasks;
using Velopack;
using Velopack.Sources;

namespace PineappleMadhouse
{
    /// <summary>
    /// The game's version, from &lt;Version&gt; in PineappleMadhouse.csproj. Releases are built from it,
    /// the updater compares against it, and a host only lets in players on the same one.
    /// </summary>
    public static class GameVersion
    {
        public static readonly string Current = Read();

        static string Read()
        {
            var v = typeof(GameVersion).Assembly.GetName().Version;
            return v == null ? "0.0.0" : v.Major + "." + v.Minor + "." + v.Build;
        }

        /// <summary>Negative when a is older than b, positive when newer, 0 when the same or unreadable.</summary>
        public static int Compare(string a, string b)
        {
            if (Version.TryParse(a ?? "", out var va) && Version.TryParse(b ?? "", out var vb)) return va.CompareTo(vb);
            return string.CompareOrdinal(a ?? "", b ?? "");
        }

        /// <summary>What a guest is told when the host turns them away for being on another version.</summary>
        public static string MismatchMessage(string host, string mine)
        {
            int c = Compare(mine, host);
            if (c < 0) return "YOUR GAME IS OUT OF DATE (" + mine + "). THE HOST IS ON VERSION " + host + ". RESTART THE GAME TO UPDATE, THEN JOIN AGAIN.";
            if (c > 0) return "THE HOST IS ON VERSION " + host + ", OLDER THAN YOURS (" + mine + "). THE HOST NEEDS TO RESTART THEIR GAME TO UPDATE.";
            return "THE HOST IS ON VERSION " + host + ", YOU ARE ON " + mine + ". UPDATE BOTH AND TRY AGAIN.";
        }
    }

    /// <summary>
    /// Keeps an installed copy of the game up to date from the GitHub repo's Releases. At start it asks
    /// GitHub for the newest release, downloads it in the background, and (from the menu) restarts into
    /// it. A copy that wasn't installed with Setup.exe (a dev build run with `dotnet run`) does nothing.
    /// </summary>
    public sealed class Updater
    {
        public const string RepoUrl = "https://github.com/Jmiller06/PineappleMadhouse";

        /// <summary>One line for the menu: what the updater is doing, or "" when there's nothing to say.</summary>
        public string Status { get; private set; } = "";

        /// <summary>An update is downloaded: call ApplyAndRestart when it's a good moment (not mid-game).</summary>
        public bool ReadyToRestart { get; private set; }

        UpdateManager manager;
        UpdateInfo update;

        /// <summary>Starts the check in the background. Never throws: no network just means no update today.</summary>
        public void Start()
        {
            try
            {
                manager = new UpdateManager(new GithubSource(RepoUrl, null, false));
                if (!manager.IsInstalled) return;
            }
            catch (Exception e)
            {
                Console.WriteLine("[pineapple] updater unavailable: " + e.Message);
                return;
            }
            Status = "CHECKING FOR UPDATES...";
            Task.Run(CheckAndDownload);
        }

        async Task CheckAndDownload()
        {
            try
            {
                update = await manager.CheckForUpdatesAsync();
                if (update == null) { Status = ""; return; }
                string v = update.TargetFullRelease.Version.ToString();
                Status = "DOWNLOADING UPDATE " + v + "...";
                await manager.DownloadUpdatesAsync(update, p => Status = "DOWNLOADING UPDATE " + v + "... " + p + "%");
                Status = "UPDATE " + v + " READY, RESTARTING...";
                ReadyToRestart = true;
            }
            catch (Exception e)
            {
                Console.WriteLine("[pineapple] update check failed: " + e.Message);
                Status = "";
            }
        }

        /// <summary>
        /// Swaps in the downloaded version and starts the game again. If this is never called (the
        /// player went straight into a game), Velopack applies the download the next time the game starts.
        /// </summary>
        public void ApplyAndRestart()
        {
            if (!ReadyToRestart || manager == null || update == null) return;
            ReadyToRestart = false;
            try { manager.ApplyUpdatesAndRestart(update); }
            catch (Exception e) { Console.WriteLine("[pineapple] could not apply update: " + e.Message); Status = ""; }
        }
    }
}
