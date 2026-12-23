// Launcher.cs - Slinger Mega Barrel Bomb: which slinger shots carry a barrel, how many at a time, and what they cost.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;

namespace SlingerMegaBarrel
{
    // the short messages on the screen
    internal enum Notice { None, Loaded, Unloaded, NotHere, NoBomb, TooClose, NotOnFoot, NoGround, Stopped }

    internal sealed class Launcher : IShotHost
    {
        public const int MostInAir = 3;
        public const double LeastBetween = 0.4;          // seconds
        public const int Endless = int.MaxValue;
        private const double CountEvery = 0.25;

        private readonly Action<string> _log;
        private readonly ShotHook _hook;
        private readonly AimedBurst _burst = new();
        private readonly List<BarrelShot> _shots = new(MostInAir);
        private readonly List<long> _left = new();       // barrels whose shot was forgotten while something was being loaded
        private long _hunter;
        private int _stage = -1;
        private double _now, _lastShot = -100, _countAt;
        private int _number;
        private string _placeText;
        private Config _c;

        public Launcher(ShotHook hook, Action<string> log) { _hook = hook; _log = log; }

        public bool Loaded { get; private set; }
        public string Stopped { get; private set; }      // why the mod does nothing for the rest of the quest
        public bool Here { get; private set; }           // on a map to hunt in, and nothing is being loaded
        public bool Aiming { get; private set; }
        public bool NoAmmo { get; private set; }         // the slinger is empty: the game makes no shot at all
        public bool Burst { get; private set; }          // the next aimed shot would be a slinger burst, which carries no barrel
        public int Bombs { get; private set; } = -1;     // that the next shots can use; Endless, or -1 when the pouch cannot be read
        public int InAir => _shots.Count;
        public Notice Notice { get; private set; }
        public double NoticeAt { get; private set; } = -100;
        public Vector3 LastBlast { get; private set; }
        public int Blasts { get; private set; }          // goes up with every barrel that blew up
        public readonly int[] Outcomes = new int[Enum.GetValues<Outcome>().Length];
        public int Accepted, Refused, BombsUsed;

        private void Tell(Notice n) { Notice = n; NoticeAt = _now; }

        // ---------- loading ----------
        public void Load(bool on)
        {
            if (on && !Here) { Tell(Notice.NotHere); return; }
            if (on && Stopped != null) { Tell(Notice.Stopped); return; }
            if (Loaded == on) return;
            Loaded = on;
            _countAt = 0;
            _hook.Clear();
            Tell(on ? Notice.Loaded : Notice.Unloaded);
            _log(on ? "barrel loaded" : "barrel unloaded");
        }

        // ---------- every frame (the game thread) ----------
        public void Frame(double now, long hunter, Config c)
        {
            _now = now;
            _c = c;
            if (hunter != _hunter)
            {
                if (_hunter != 0) Drop("the hunter is gone");
                _hunter = hunter;
                _hook.Clear();
            }
            string busy = null;
            int? stage = hunter != 0 ? Game.StageNow(now, out busy) : null;
            string place = hunter == 0 ? "no hunter" : stage == null ? busy : $"stage {stage}";
            if (place != _placeText) { _placeText = place; _log("place: " + place); }
            if (stage is { } s && s != _stage)
            {
                if (_stage != -1) NewQuest($"stage {_stage} -> {s}");
                _stage = s;
            }
            Here = stage is { } h && Game.IsHuntingStage(h) && Game.PositionOf(hunter, out _);
            if (!Here)
            {
                if (_shots.Count > 0) Drop(place);
                _hook.Clear();
                _hook.Armed = false;
                Volatile(hunter);
                Aiming = NoAmmo = Burst = false;
                if (stage != null) Bursts(hunter, false);   // nothing is written while something is being loaded
                if (stage != null && Loaded) { Loaded = false; _log("barrel unloaded: not on a map to hunt in"); }
                return;
            }
            if (_left.Count > 0) TakeLeft();
            bool ready = Loaded && c.Enabled && Stopped == null;
            _hook.Armed = ready;
            Volatile(hunter);
            Aiming = ready && Game.Aiming(hunter);
            NoAmmo = Game.SlingerEmpty(hunter);
            if (ready && now >= _countAt) { _countAt = now + CountEvery; Bombs = CountBombs(); }
            // With no bomb left, a burst is a burst again.
            Bursts(hunter, ready && BombLeft);
            string aim = Aiming ? Game.ActionOf(hunter, out _, out _) : null;
            Burst = BombLeft && ((Game.SnsBurstAim(aim) && !_burst.Normal) || Game.GuardBurstAim(aim));

            Game.PositionOf(hunter, out var at);
            while (_hook.Take(out var shot))
                if (ready) Consider(shot, at);
            for (int i = 0; i < _shots.Count; i++)
            {
                var shot = _shots[i];
                shot.Frame(now, at);
                if (shot.Step != Step.Done) continue;
                _shots.RemoveAt(i--);
                Ended(shot);
                if (Stopped != null) return;             // the others were taken away
            }
        }

        // The Sword & Shield's aimed bursts are normal shots while a barrel can be shot.
        private void Bursts(long hunter, bool normal)
        {
            if (hunter != 0 && _burst.Set(hunter, normal)) _log(normal ? "Sword & Shield: an aimed burst is a normal shot now" : "Sword & Shield: an aimed burst is a burst again");
        }

        // the plugin goes: hunter is the one of right now
        public void GiveBack(long hunter) => Bursts(hunter, false);

        private void Volatile(long hunter) => System.Threading.Volatile.Write(ref _hook.Hunter, hunter);

        // A shot was fired with a barrel loaded: does it carry one?
        private void Consider(NewShot shot, Vector3 at)
        {
            double firedAt = Math.Min(_now, _now - (Stopwatch.GetTimestamp() - shot.Ticks) / (double)Stopwatch.Frequency);
            string action = Game.ActionOf(_hunter, out int set, out int id);
            string why = Game.WhyNotNormal(shot.Stone, _hunter);
            Notice say = Notice.None;
            if (why == null && !Game.OnFoot(action)) { why = "not on foot"; say = Notice.NotOnFoot; }
            else if (why == null && Game.InCutscene(_hunter)) why = "a cutscene";
            else if (why == null && _now - _lastShot < LeastBetween) why = $"too soon, {_now - _lastShot:0.00} s after the last one";
            else if (why == null && _shots.Count >= MostInAir) why = "enough barrels in the air";
            else if (why == null && !HasBomb(out why)) say = Notice.NoBomb;
            if (_logOn) _log($"SHOT thread {shot.Thread}, OnUpdate thread {Environment.CurrentManagedThreadId}, {(_now - firedAt) * 1000:0.0} ms ago, start ({shot.Start.X:0},{shot.Start.Y:0},{shot.Start.Z:0}), " +
                             $"hunter ({at.X:0},{at.Y:0},{at.Z:0}), action {set}:{id} {action ?? "?"}, {Game.StoneText(shot.Stone, _hunter)}");
            if (why != null)
            {
                Refused++;
                _log("normal shot: " + why);
                if (say != Notice.None) Tell(say);
                return;
            }
            // the muzzle is within a few metres of the hunter; anything else means that the place was not set yet
            var start = Game.Finite(shot.Start) && Vector3.Distance(shot.Start, at) < 500f ? shot.Start : at + new Vector3(0f, 130f, 0f);
            Game.ReadStone(shot.Stone, _hunter, out var stone);
            var direction = Game.Finite(stone.Direction) && stone.Direction.LengthSquared() is > 0.5f and < 2f ? Vector3.Normalize(stone.Direction) : Vector3.UnitZ;
            _lastShot = _now;
            Accepted++;
            var s = new BarrelShot(++_number, this, _hunter, shot.Stone, start, direction, firedAt);
            _shots.Add(s);
            _log($"#{s.Number} carries a barrel; bombs {(Bombs == Endless ? "endless" : Bombs)}, cost {_c.Cost}, in the air {_shots.Count}");
        }

        private void Ended(BarrelShot shot)
        {
            Outcomes[(int)shot.Outcome]++;
            _countAt = 0;
            switch (shot.Outcome)
            {
                case Outcome.Blew:
                case Outcome.BlownEarly: LastBlast = shot.BlastAt; Blasts++; break;
                case Outcome.TooClose: Tell(Notice.TooClose); break;
                case Outcome.NoBomb: Tell(Notice.NoBomb); break;
                case Outcome.NoGround: Tell(Notice.NoGround); break;
                case Outcome.Problem: Stop(shot.Problem); break;
            }
        }

        // ---------- stopping ----------
        // Something was not as expected: no more barrels until the next quest or map.
        public void Stop(string why)
        {
            if (Stopped != null) return;
            Stopped = why;
            Loaded = false;
            _hook.Armed = false;
            _hook.Clear();
            TakeAll("the mod stopped");
            Tell(Notice.Stopped);
            _log("STOPPED for this quest: " + why);
        }

        // barrels that are still on their way are taken away without a blast
        public void TakeAll(string why)
        {
            foreach (var s in _shots) { s.TakeAway(why); Outcomes[(int)s.Outcome]++; }
            _shots.Clear();
        }

        // An area is being loaded or the hunter is gone: forget everything, write nothing now. When it was the same map after all, the
        // barrels are taken away as soon as everything is ready again, so that none stays behind in the air.
        private void Drop(string why)
        {
            foreach (var s in _shots)
            {
                if (s.Barrel != 0) _left.Add(s.Barrel);
                s.Forget(why);
                Outcomes[(int)s.Outcome]++;
            }
            _shots.Clear();
        }

        private void TakeLeft()
        {
            foreach (long b in _left)
                if (Game.IsOurs(b) && Game.Look(b) is not (BarrelLook.Blown or BarrelLook.Removed or BarrelLook.Gone) && Game.Remove(b)) _log("a barrel that was left behind is taken away");
            _left.Clear();
        }

        public void NewQuest(string why)
        {
            if (Stopped != null) _log($"works again ({why})");
            Stopped = null;
            Drop(why);
            _left.Clear();                               // the map goes, and the barrels with it
            _hook.Clear();
        }

        // ---------- what a shot costs ----------
        private bool Free => _c.Cost == 2 || _stage == Game.TrainingArea;   // the game itself uses up nothing in the training area
        public string PayProblem => Free ? null : Game.WhyNoPouch != null && (_c.Cost == 0 || Game.WhyNoBox != null) ? Game.WhyNoPouch : null;

        private int CountBombs()
        {
            if (Free) return Endless;
            int pouch = Game.WhyNoPouch == null ? Game.InPouch(_now) : 0;
            if (_c.Cost == 0 || Game.WhyNoBox != null) return pouch;
            int box = Game.InBox(_now);
            return pouch < 0 || box < 0 ? -1 : pouch + box;
        }

        public float MinDistance => Config.Distance(_c.MinDistance) * 100f;

        // Barrels that are already on their way but not paid yet count as used.
        private bool BombLeft
        {
            get
            {
                if (Bombs == Endless) return true;
                int waiting = 0;
                foreach (var s in _shots) if (!s.Paid && s.Barrel != 0) waiting++;
                return Bombs - waiting > 0;
            }
        }

        public bool HasBomb(out string why)
        {
            why = null;
            Bombs = CountBombs();
            if (Bombs == Endless) return true;
            if (Bombs < 0) { why = "the pouch cannot be read"; return false; }
            if (BombLeft) return true;
            why = Bombs == 0 ? "no Mega Barrel Bomb left" : "the last Mega Barrel Bomb is already on its way";
            return false;
        }

        // The game's functions tell nothing when the item is not there, so the count before and after decides.
        public bool Pay(out string text, out bool empty)
        {
            empty = false;
            _countAt = 0;                                // the count on the screen follows at once
            if (Free) { text = _c.Cost == 2 ? "costs nothing" : "training area, costs nothing"; return true; }
            int before = Game.WhyNoPouch == null ? Game.InPouch(_now) : 0;
            if (before < 0) { text = "the pouch cannot be read"; return false; }
            if (before > 0)
            {
                Game.TakeFromPouch(_hunter);
                int after = Game.InPouch(_now);
                text = $"pouch {before} -> {after}";
                if (after == before - 1) { BombsUsed++; return true; }
                text = $"the bomb could not be taken from the pouch ({text})";
                return false;
            }
            if (_c.Cost == 1 && Game.WhyNoBox == null)
            {
                int box = Game.InBox(_now);
                if (box < 0) { text = "the item box cannot be read"; return false; }
                if (box > 0)
                {
                    int left = Game.TakeFromBox();
                    int after = Game.InBox(_now);
                    text = $"box {box} -> {after} (answer {left})";
                    if (after == box - 1) { BombsUsed++; return true; }
                    text = $"the bomb could not be taken from the box ({text})";
                    return false;
                }
            }
            text = "no Mega Barrel Bomb left";
            empty = true;
            return false;
        }

        void IShotHost.Log(string line) => _log(line);
        private bool _logOn;
        public void LogOn(bool on) => _logOn = on;
    }
}
