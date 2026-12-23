// Keys.cs - Slinger Mega Barrel Bomb: the key that loads and unloads the slinger.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;

namespace SlingerMegaBarrel
{
    internal sealed class LoadKey
    {
        // offered on the settings screen; the json takes every name that Parse knows
        public static readonly string[] Offered =
        {
            "Delete", "Insert", "Home", "End", "PageUp", "PageDown", "Pause", "F6", "F7", "F8", "F11",
            "NumPad0", "NumPad1", "NumPad2", "NumPad3", "NumPad4", "NumPad5", "NumPad6", "NumPad7", "NumPad8", "NumPad9",
        };

        private static readonly Dictionary<string, int> Named = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Delete"] = 0x2E, ["Del"] = 0x2E, ["Insert"] = 0x2D, ["Ins"] = 0x2D, ["Home"] = 0x24, ["End"] = 0x23,
            ["PageUp"] = 0x21, ["PageDown"] = 0x22, ["Pause"] = 0x13,
        };

        // 0 = not a key name
        internal static int ParseKey(string s)
        {
            s = (s ?? "").Trim();
            if (Named.TryGetValue(s, out int v)) return v;
            if (s.Length >= 2 && (s[0] == 'F' || s[0] == 'f') && int.TryParse(s.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out int f) && f >= 1 && f <= 12) return 0x6F + f;
            if (s.Length == 7 && s.StartsWith("NumPad", StringComparison.OrdinalIgnoreCase) && char.IsAsciiDigit(s[6])) return 0x60 + (s[6] - '0');
            if (s.Length == 1 && char.IsAsciiLetterOrDigit(s[0])) return char.ToUpperInvariant(s[0]);
            return 0;
        }

        private string _name;
        private int _mods;                               // 1 Ctrl, 2 Shift, 4 Alt
        private bool _down;
        public int Code { get; private set; }
        public bool Unknown { get; private set; }        // the setting is not a key name

        // reads the setting again when it has changed; true when it did
        public bool Set(string name)
        {
            name ??= "";
            if (name == _name) return false;
            _name = name;
            Code = _mods = 0;
            Unknown = false;
            _down = true;                                // a key that is held right now counts only after it was released
            if (name.Trim().Length == 0) return true;
            var parts = name.Split('+');
            int mods = 0;
            for (int i = 0; i < parts.Length - 1; i++)
            {
                string m = parts[i].Trim();
                int bit = m.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || m.Equals("Control", StringComparison.OrdinalIgnoreCase) ? 1
                        : m.Equals("Shift", StringComparison.OrdinalIgnoreCase) ? 2 : m.Equals("Alt", StringComparison.OrdinalIgnoreCase) ? 4 : 0;
                if (bit == 0) { Unknown = true; return true; }
                mods |= bit;
            }
            Code = ParseKey(parts[^1]);
            Unknown = Code == 0;
            _mods = mods;
            return true;
        }

        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

        internal Func<int, bool> IsDown = key => (GetAsyncKeyState(key) & 0x8000) != 0;
        internal Func<bool> InFront = () =>
        {
            var w = GetForegroundWindow();
            if (w == IntPtr.Zero) return false;
            GetWindowThreadProcessId(w, out uint process);
            return process == (uint)Environment.ProcessId;
        };

        // True on the frame the key goes down while the game is in front. Ctrl and Alt must be as in the setting; Shift that is not in the
        // setting does not matter, because it is the key for running.
        public bool Pressed()
        {
            if (Code == 0) return false;
            bool down = IsDown(Code);
            bool edge = down && !_down;
            _down = down;
            if (!edge || !InFront()) return false;
            int mods = (IsDown(0x11) ? 1 : 0) | (IsDown(0x10) ? 2 : 0) | (IsDown(0x12) ? 4 : 0);
            return (mods & 5) == (_mods & 5) && ((_mods & 2) == 0 || (mods & 2) != 0);
        }
    }
}
