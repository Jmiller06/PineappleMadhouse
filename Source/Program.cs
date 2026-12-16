using System;

namespace PineappleMadhouse
{
    public static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            // Must run first: when Setup.exe or the updater starts the game to install,
            // update or uninstall it, Velopack handles that here and exits.
            Velopack.VelopackApp.Build().Run();

            if (Array.IndexOf(args, "--selftest") >= 0) return SelfTest.Run();
            using (var game = new Game1(args)) game.Run();
            return 0;
        }
    }
}
