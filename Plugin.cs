// SlingerMegaBarrel 1.0.1 - Slinger Mega Barrel Bomb.
//
// Shoots a Mega Barrel Bomb with the slinger. A key (Delete) loads the slinger; then every aimed slinger shot of the main player carries
// a barrel. The game's own shot does the flying, the homing and the hit. The mod lets the game make one real Mega Barrel Bomb for it,
// carries that barrel behind the shot, puts it where the shot ended and lets the game blow it up. The bomb is taken from the pouch.
//
// The files:
//   Plugin.cs       this file: start and stop, what happens every frame, the log
//   Launcher.cs     which shots carry a barrel, how many at a time, what they cost
//   BarrelShot.cs   one shot from the trigger to the blast
//   Flight.cs       where the barrel is behind the shot, and how it tumbles
//   ShotHook.cs     the hook on the game's "shoot the slinger" function
//   Burst.cs        the Sword & Shield's aimed slinger bursts, which are normal shots while a barrel is loaded
//   FuseNote.cs     tells MultiplyingMegaBarrels which barrels this mod blows up
//   Game.cs         the code places, the reads and the calls into the game
//   Keys.cs, Config.cs, Screen.cs, Overlay.cs, Mem.cs
//
// Safety: works only on game build 421810 and only when each code place is found by its bytes exactly once. A barrel that does not look
// as expected is taken away, and the mod stops until the next quest. Nothing in the game's files or in the save data is written; items
// are used up by the game's own functions.
//
// With SnsBurstFirst: that mod keeps the Sword & Shield in Slinger Burst mode. The mode is left as it is (see Burst.cs).
//
// With MultiplyingMegaBarrels: a barrel shot with the slinger starts that mod's chain like a placed one (FuseNote.cs). Each mod touches
// only the barrels it made itself, and each works without the other.
//
// Note: menu mods read the private fields _config and _ready by name; keep these names.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using SharpPluginLoader.Core;
using SharpPluginLoader.Core.Configuration;
using SharpPluginLoader.Core.Entities;
using SharpPluginLoader.Core.Memory;

namespace SlingerMegaBarrel
{
    public partial class Plugin : IPlugin
    {
        public string Name => "SlingerMegaBarrel";
        public string Author => "LoneWolfYamamoto";
        private const string Ver = "1.0.1";
        private const string Tag = "[SlingerMegaBarrel] ";

        private Config _config;
        private bool _ready;                             // the menu shows the mod as off while this is false
        private readonly ShotHook _shots = new();
        private Launcher _launcher;
        private readonly Overlay _overlay = new();
        private readonly LoadKey _key = new();
        private ShootFn _hookFn;                         // keeps the delegate alive as long as the plugin
        private Hook<ShootFn> _hook;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private double Now => _clock.Elapsed.TotalSeconds;

        public PluginData Initialize() => new PluginData();

        // ---------- start and stop ----------
        public void OnLoad()
        {
            EmbeddedModMenu.EmbeddedMenu.Attach(this);
            try
            {
                LoadConfig();
                _cfgGuard = new ConfigGuard(BeforeConfigUnload);
                _seen = _config.Seen();
                if (_config.WriteLog) OpenLog();
                _launcher = new Launcher(_shots, Write);
                _launcher.LogOn(_w != null);
                string off = Install();
                _ready = off == null;
                string msg = _ready ? $"{Ver} on" : $"{Ver} is OFF, nothing is changed: {off}";
                foreach (var part in _ready ? new[] { Game.WhyNoPouch, Game.WhyNoBox, Game.WhyNoSecondWay } : Array.Empty<string>()) if (part != null) msg += "; without: " + part;
                if (_ready) Log.Info(Tag + msg); else Log.Warn(Tag + msg);
                Write("SlingerMegaBarrel " + msg);
                Write("settings: " + Describe());
            }
            catch (Exception e)
            {
                _ready = false;
                _config ??= new Config();
                try { Log.Error($"{Tag}start failed, nothing is changed: {e.GetType().Name}: {e.Message}"); } catch { }
            }
        }

        // null when the hook is in place, otherwise why not
        private string Install()
        {
            var module = Process.GetCurrentProcess().MainModule;
            long exe = module?.BaseAddress.ToInt64() ?? 0;
            uint stamp = 0;
            if (exe != 0 && Mem.TryRead(exe + 0x3C, out int header) && header > 0 && header < 0x1000) Mem.TryRead(exe + header + 8, out stamp);
            if (stamp != Game.Build421810) return $"the game is not version 15.23 (build 421810); its exe has the timestamp 0x{stamp:X8}";
            Mem.ExeLo = exe;
            Mem.ExeHi = exe + module.ModuleMemorySize;
            Game.Locate(exe, p => (PatternScanner.Scan(p) ?? new List<nint>()).Select(a => (long)a).ToList());
            if (Game.WhyOff != null) return Game.WhyOff;
            _hookFn = _shots.OnShoot;
            _hook = Hook.Create<ShootFn>(Game.ShootAt, _hookFn);
            if (_hook == null) return "the hook could not be created";
            _shots.SetOriginal(_hook.Original);
            return _hook.IsEnabled ? null : "the hook could not be switched on";
        }

        // May run on another thread than the game's, but never at the same time as OnUpdate (the loader holds one lock for both).
        // Not called when the game is closed; then there is nothing to put back.
        public void OnUnload()
        {
            EmbeddedModMenu.EmbeddedMenu.Detach();
            _unloading = true;
            bool was = _ready;
            _ready = false;
            _shots.Armed = false;
            _overlay.Publish(null);
            try { _launcher?.TakeAll("unload"); } catch { }
            try { FuseNote.Clear(); } catch { }
            try { if (was) _launcher?.GiveBack(MainHunter()); } catch { }
            try { _hook?.Disable(); } catch { }
            try { _cfgGuard?.Dispose(); } catch { }
            try { Summary("unload"); } catch { }
            CloseLog();
        }

        // ---------- config ----------
        private (bool, string, int, float, bool, bool, bool) _seen;
        private double _saveAt = -1;
        private volatile bool _saveBroken;
        private ConfigGuard _cfgGuard;
        private volatile bool _unloading;

        private void LoadConfig()
        {
            try { _config = ConfigManager.GetConfig<Config>(this) ?? throw new InvalidDataException("empty"); }
            catch (Exception e)
            {
                _config = new Config();
                _saveBroken = true;
                Log.Warn($"{Tag}could not read SlingerMegaBarrel.json: the defaults are used and the file is NOT overwritten: {e.Message}");
                return;
            }
            _config.ClampAll();
            SaveConfig();   // writes the file with every setting
        }

        private void SaveConfig()
        {
            if (_saveBroken) return;
            try { ConfigManager.SaveConfig<Config>(this); }
            catch (Exception e) { Error("saving SlingerMegaBarrel.json", e); }
        }

        // SharpPluginLoader saves the cached config typed as IConfig when it unloads the plugin (Name and Version only). It
        // disposes the plugin's IDisposable fields first, so this guard saves the full file and takes it out of the cache.
        private sealed class ConfigGuard : IDisposable
        {
            private Action _a;
            public ConfigGuard(Action a) { _a = a; }
            public void Dispose() { var a = _a; _a = null; try { a?.Invoke(); } catch { } }
        }

        private bool _configClosed;
        private void BeforeConfigUnload()
        {
            if (_configClosed) return;
            _configClosed = true;
            _unloading = true;
            SaveConfig();
            try
            {
                var f = typeof(ConfigManager).GetField("Configs", BindingFlags.NonPublic | BindingFlags.Static);
                if (f?.GetValue(null) is IDictionary d && d.Contains(Author + ":" + Name)) d.Remove(Author + ":" + Name);
            }
            catch { }
        }

        // the settings screen and menu mods write into the config object; the change is noticed here and saved a little later
        private void WatchSettings(double now)
        {
            var seen = _config.Seen();
            if (!seen.Equals(_seen))
            {
                _seen = seen;
                _saveAt = now + 1.5;   // once the last change is 1.5 s old
                if (_config.WriteLog && _w == null) OpenLog();
                Write("settings: " + Describe());
                if (!_config.WriteLog && _w != null) { Summary("log off"); CloseLog(); }
                _launcher?.LogOn(_w != null);
            }
            if (_saveAt >= 0 && now >= _saveAt) { _saveAt = -1; SaveConfig(); }
        }

        // ---------- every frame (the game thread) ----------
        // for the settings screen, which is drawn by another thread
        private volatile bool _loadedNow, _hereNow, _stoppedNow, _payProblem;
        private volatile int _bombsNow = -1;
        private volatile bool _noAmmoNow;
        private volatile int _loadAsked;                 // the box on the screen: 1 = load, -1 = unload
        private volatile string _questEvent;

        internal Func<long> MainHunter = () => Player.MainPlayer?.Instance ?? 0;

        public void OnUpdate(float deltaTime)
        {
            EmbeddedModMenu.EmbeddedMenu.Update();
            if (_config == null || _unloading) return;
            try
            {
                double now = Now;
                WatchSettings(now);
                if (!_ready) return;
                long hunter = 0;
                try { hunter = MainHunter(); } catch { hunter = 0; }
                Tick(now, hunter);
            }
            catch (Exception e)
            {
                _overlay.Publish(null);
                Error("OnUpdate", e);
                try { _launcher.Stop($"an error: {e.GetType().Name}: {e.Message}"); } catch { }
            }
        }

        private void Tick(double now, long hunter)
        {
            if (_questEvent is { } quest)
            {
                _questEvent = null;
                Summary(quest);
                _launcher.NewQuest(quest);
            }
            _launcher.Frame(now, hunter, _config);

            if (_key.Set(_config.Key)) Write($"key '{_config.Key}': {(_key.Unknown ? "not a key name" : _key.Code == 0 ? "none" : $"0x{_key.Code:X}")}");
            bool pressed = _key.Pressed();
            int asked = System.Threading.Interlocked.Exchange(ref _loadAsked, 0);
            if (_config.Enabled && hunter != 0)
            {
                if (pressed) _launcher.Load(!_launcher.Loaded);
                else if (asked != 0) _launcher.Load(asked > 0);
            }

            _loadedNow = _launcher.Loaded;
            _hereNow = _launcher.Here;
            _stoppedNow = _launcher.Stopped != null;
            _bombsNow = _launcher.Bombs;
            _noAmmoNow = _launcher.NoAmmo;
            _payProblem = _launcher.PayProblem != null;
            _overlay.Publish(hunter == 0 ? null : Overlay.Choose(_launcher, _config, now, Game.InCutscene(hunter)));
            if (_launcher.Stopped != _stopLogged)
            {
                _stopLogged = _launcher.Stopped;
                if (_stopLogged != null) Log.Warn($"{Tag}no more barrels for this quest: {_stopLogged}");
            }
            if (_shots.Faults > 0 && !_faultLogged) { _faultLogged = true; Log.Warn(Tag + "the shot hook had an error; that shot stayed a normal one"); }
            if (_w != null) WatchDamage(now);
        }
        private string _stopLogged;
        private bool _faultLogged;

        public void OnQuestEnter(int questId) => _questEvent = $"quest {questId} entered";
        public void OnQuestLeave(int questId) => _questEvent = $"quest {questId} left";

        // ---------- the text on the screen (the render thread) ----------
        public void OnImGuiFreeRender()
        {
            EmbeddedModMenu.EmbeddedMenu.Draw();
            if (_unloading || !_ready) return;
            try { _overlay.Draw(); }
            catch (Exception e) { Error("the text on the screen", e); }
        }

        // ---------- log ----------
        private const int MostLines = 6000;              // per file
        private volatile StreamWriter _w;
        private readonly object _logLock = new();
        private int _errors, _lines;
        private bool _logFailed;

        private void OpenLog()
        {
            if (_logFailed) return;
            try
            {
                var exe = Process.GetCurrentProcess().MainModule?.FileName;
                var root = exe != null ? Path.GetDirectoryName(exe) : Environment.CurrentDirectory;
                var dir = Path.Combine(root, "nativePC", "plugins", "CSharp", "SlingerMegaBarrel", "logs");
                Directory.CreateDirectory(dir);
                var fs = new FileStream(Path.Combine(dir, $"SlingerMegaBarrel_{DateTime.Now:yyyy-MM-dd_HHmmss}.log"), FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                _lines = 0;
                _w = new StreamWriter(fs, new UTF8Encoding(false)) { AutoFlush = true };
                Write($"SlingerMegaBarrel {Ver} log");
            }
            catch (Exception e) { _w = null; _logFailed = true; Log.Warn($"{Tag}could not open its own log file: {e.Message}"); }
        }

        private void CloseLog()
        {
            lock (_logLock) { try { _w?.Dispose(); } catch { } _w = null; }
        }

        private void Write(string s)
        {
            if (_w == null) return;
            lock (_logLock)
            {
                if (_lines > MostLines && !s.StartsWith("SUMMARY", StringComparison.Ordinal)) return;
                if (_lines++ == MostLines) s = "the log is full, only summaries follow";
                try { _w?.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {s}"); } catch { }
            }
        }

        // unexpected errors: the first ones are written, then they are only counted
        private void Error(string where, Exception e)
        {
            int n = System.Threading.Interlocked.Increment(ref _errors);
            if (n <= 20) Write($"ERROR in {where}: {e.GetType().Name}: {e.Message}\n{e.StackTrace}");
            try
            {
                if (n <= 3) Log.Error($"{Tag}error in {where}: {e.GetType().Name}: {e.Message}");
                else if (n == 4) Log.Error(Tag + "more errors; they are not written until the game is restarted");
            }
            catch { }
        }

        private string Describe()
        {
            var c = _config;
            return $"Enabled {c.Enabled}, key '{c.Key}', Cost {c.Cost}, MinDistance {c.MinDistance:0.#} m, ShowText {c.ShowText}, Language {c.Language}";
        }

        private void Summary(string why)
        {
            if (_w == null || _launcher == null) return;
            var l = _launcher;
            var ends = string.Join(", ", Enum.GetValues<Outcome>().Where(o => o != Outcome.None).Select(o => $"{o} {l.Outcomes[(int)o]}"));
            Write($"SUMMARY ({why}), since the start: shots by the hunter {_shots.Calls}, noted with a barrel loaded {_shots.Noted}, lost {_shots.Lost}, carried a barrel {l.Accepted}, " +
                  $"normal {l.Refused}; {ends}; bombs used {l.BombsUsed}; errors {_errors}, in the hook {_shots.Faults}{(l.Stopped != null ? "; STOPPED: " + l.Stopped : "")}");
        }

        // What the blasts did to the monsters: their health before a blast and every half second after it. Only for the log.
        private readonly Dictionary<long, float> _healthBefore = new();
        private int _blastsSeen;
        private double _damageUntil, _healthAt;
        internal Func<List<long>> Monsters = () => Monster.GetAllMonsters().Select(m => m?.Instance ?? 0).Select(a => (long)a).ToList();

        private void WatchDamage(double now)
        {
            if (_launcher.Blasts != _blastsSeen)
            {
                _blastsSeen = _launcher.Blasts;
                _damageUntil = now + 2.0;
                _healthAt = now + 0.5;
            }
            bool after = now < _damageUntil;
            if (now < _healthAt || (!after && _launcher.InAir == 0)) return;
            _healthAt = now + (after ? 0.5 : 0.1);
            List<long> monsters;
            try { monsters = Monsters(); } catch { return; }
            foreach (long at in monsters)
            {
                if (at == 0 || !Mem.TryRead(Mem.Ptr(at + 0x7670) + 0x64, out float health)) continue;
                if (after && _healthBefore.TryGetValue(at, out float before) && before != health)
                {
                    float far = Game.PositionOf(at, out var p) ? System.Numerics.Vector3.Distance(p, _launcher.LastBlast) : -1f;
                    Write($"DAMAGE monster {at & 0xFFFFFF:X}: health {before:0} -> {health:0} ({before - health:0}), {far:0} from the blast");
                }
                _healthBefore[at] = health;
            }
            if (_healthBefore.Count > 200) _healthBefore.Clear();
        }
    }
}
