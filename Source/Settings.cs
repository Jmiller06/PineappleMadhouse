using System;
using System.IO;
using System.Text.Json;

namespace PineappleMadhouse
{
    /// <summary>
    /// What the game remembers between runs: your name, the last address you joined and the volume
    /// sliders. Kept in the user folder next to the maps, so updates don't wipe it.
    /// </summary>
    public class Settings
    {
        public string Name;
        public string Address = "127.0.0.1";
        /// <summary>Volume of everything, then of each kind of sound, from 0 to 1.</summary>
        public float Master = 0.8f, Weapons = 1f, Movement = 1f, Hits = 1f, Menu = 1f;

        static readonly JsonSerializerOptions Json = new JsonSerializerOptions { IncludeFields = true, WriteIndented = true };

        public static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PineappleMadhouse", "settings.json");

        /// <summary>Never throws: a missing or broken file just means the defaults.</summary>
        public static Settings Load(string path = null)
        {
            try
            {
                var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path ?? FilePath), Json);
                if (s != null) { s.Tidy(); return s; }
            }
            catch (Exception) { }
            return new Settings();
        }

        public void Save(string path = null)
        {
            path = path ?? FilePath;
            try
            {
                Tidy();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                // Write then swap, so a crash mid-write can't leave half a file.
                File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(this, Json));
                File.Move(path + ".tmp", path, true);
            }
            catch (Exception e) { Console.WriteLine("[pineapple] could not save settings: " + e.Message); }
        }

        void Tidy()
        {
            if (Name != null) Name = NetX.CleanName(Name);
            if (string.IsNullOrWhiteSpace(Address) || Address.Length > 40) Address = "127.0.0.1";
            Master = V(Master); Weapons = V(Weapons); Movement = V(Movement); Hits = V(Hits); Menu = V(Menu);
        }

        static float V(float v) => float.IsFinite(v) ? Math.Clamp(v, 0f, 1f) : 1f;
    }
}
