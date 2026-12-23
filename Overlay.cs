// Overlay.cs - Slinger Mega Barrel Bomb: the small text on the screen: the loaded bomb while aiming, and short messages.
//
// The text is always in English. It is made in OnUpdate and only drawn by the render thread.
using System;
using System.Numerics;
using System.Threading;
using ImGuiNET;

namespace SlingerMegaBarrel
{
    internal sealed class Overlay
    {
        private const double MessageSeconds = 2.5;
        private const long StaleMs = 500;                // no OnUpdate for this long: draw nothing

        private volatile string _text;
        private long _tick;
        public string Text => _text;

        public static string Message(Notice n) => n switch
        {
            Notice.Loaded => "Mega Barrel Bomb loaded",
            Notice.Unloaded => "Mega Barrel Bomb unloaded",
            Notice.NotHere => "Not here: only while hunting",
            Notice.NoBomb => "No Mega Barrel Bomb: normal shot",
            Notice.TooClose => "Too close: normal shot",
            Notice.NotOnFoot => "Not on foot: normal shot",
            Notice.NoGround => "No ground under you: normal shot",
            Notice.Stopped => "Stopped for this quest",
            _ => null,
        };

        public static string LoadedText(int bombs, bool noAmmo) =>
            "Mega Barrel Bomb" + (bombs == Launcher.Endless || bombs < 0 ? "" : " x" + bombs) +
            (!noAmmo ? "" : " - slinger is empty");

        public static string BurstText() => "Slinger burst: normal shot";

        // what is to be seen now, or null
        public static string Choose(Launcher l, Config c, double now, bool cutscene)
        {
            if (!c.ShowText || !c.Enabled || cutscene) return null;
            if (l.Notice != Notice.None && now - l.NoticeAt < MessageSeconds) return Message(l.Notice);
            if (!l.Loaded || !l.Aiming) return null;
            return l.Burst && !l.NoAmmo ? BurstText() : LoadedText(l.Bombs, l.NoAmmo);
        }

        public void Publish(string text)
        {
            _text = text;
            Volatile.Write(ref _tick, Environment.TickCount64);
        }

        // the render thread
        public void Draw()
        {
            string s = _text;
            if (s == null || Environment.TickCount64 - Volatile.Read(ref _tick) > StaleMs) return;
            bool begun = false;
            try
            {
                var screen = ImGui.GetIO().DisplaySize;
                // under the reticle, in the middle
                ImGui.SetNextWindowPos(new Vector2(screen.X * 0.5f, screen.Y * 0.64f), ImGuiCond.Always, new Vector2(0.5f, 0f));
                ImGui.SetNextWindowBgAlpha(0.45f);
                begun = true;
                if (ImGui.Begin("###SlingerMegaBarrelText", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoInputs |
                                ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoSavedSettings))
                    ImGui.TextUnformatted(s);
            }
            finally { if (begun) ImGui.End(); }
        }
    }
}
