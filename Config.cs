// Config.cs - Slinger Mega Barrel Bomb: the settings (SlingerMegaBarrel.json, next to the DLL).
using System;
using SharpPluginLoader.Core.Configuration;

namespace SlingerMegaBarrel
{
    public class Config : IConfig
    {
        public const float NearestLimit = 0f, FarthestLimit = 15f;
        public const string DefaultKey = "Delete";

        public string Name { get; set; } = "SlingerMegaBarrel";
        // SharpPluginLoader's config-format field. This is not the mod version.
        public string Version { get; set; } = "1";
        public bool Enabled { get; set; } = true;

        // The key that loads the slinger with a Mega Barrel Bomb and unloads it. "" = no key (use the settings screen).
        public string Key { get; set; } = DefaultKey;
        // Where the bomb of a shot comes from: 0 = the item pouch, 1 = the item pouch, then the item box, 2 = nothing is used up.
        public int Cost { get; set; } = 0;
        // A shot that would blow up nearer to the hunter than this stays a normal slinger shot. In metres, 0 to 15.
        // The blast hurts hunters within about 4.5 m.
        public float MinDistance { get; set; } = 5f;
        // The small text on the screen: the loaded bomb while aiming, and short messages.
        public bool ShowText { get; set; } = true;

        // Language of the settings screen: "en" or "ja". The short texts over the game are always in English.
        public string Language { get; set; } = "en";
        // true = the mod writes its own log to SlingerMegaBarrel\logs.
        public bool WriteLog { get; set; } = false;

        internal bool Japanese => string.Equals(Language, "ja", StringComparison.OrdinalIgnoreCase);

        public static float Distance(float v) => float.IsNaN(v) ? new Config().MinDistance : Math.Min(FarthestLimit, Math.Max(NearestLimit, v));

        // values out of range become the nearest allowed value (also in the saved file)
        public void ClampAll()
        {
            Key = (Key ?? "").Trim();
            Cost = Math.Clamp(Cost, 0, 2);
            MinDistance = Distance(MinDistance);
            Language = Japanese ? "ja" : "en";
        }

        // Name, Version, Enabled, Language and WriteLog stay
        internal void Reset()
        {
            var d = new Config();
            Key = d.Key;
            Cost = d.Cost;
            MinDistance = d.MinDistance;
            ShowText = d.ShowText;
        }

        // Everything that can be changed on the screen, to notice a change: the screen and menu mods write into this object directly.
        internal (bool, string, int, float, bool, bool, bool) Seen() => (Enabled, Key, Cost, MinDistance, ShowText, Japanese, WriteLog);
    }
}
