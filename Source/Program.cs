using System;

namespace PineappleMadhouse
{
    public static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            if (Array.IndexOf(args, "--selftest") >= 0) return SelfTest.Run();
            using (var game = new Game1(args)) game.Run();
            return 0;
        }
    }
}
