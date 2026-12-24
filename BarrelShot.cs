// BarrelShot.cs - Slinger Mega Barrel Bomb: one slinger shot that carries a barrel, from the trigger to the blast.
//
//   Wait     the game's own shot flies and decides what it hits. The barrel is made only when the shot is far enough away: it would set
//            the barrel off at the muzzle, and a shot that ends within the shortest distance needs none. With a long shortest distance
//            it is made before that is known, so that it is gone from the hunter's feet when the next shot leaves the slinger
//   Setup    the barrel stands at the hunter's feet for a frame or two, because the game looks once for ground under it. Then it is
//            protected: no attack can set it off on its way
//   Fly      each frame the barrel is put on the shot's path, Flight.Gap behind it, tumbling. It is paid as soon as a blast there
//            would be farther away than the shortest distance; a shot that ends before that stays a normal one, and its barrel is taken away
//   Land     the shot ended: the barrel goes there, and one frame passes so that the game has taken over the place
//   Blast    its fuse is lit, and the barrel is watched until it has blown up
//
// The blast, its damage and its effects are the game's own. Nothing is written to a barrel that does not look exactly as expected.
using System;
using System.Globalization;
using System.Numerics;

namespace SlingerMegaBarrel
{
    internal enum Step { Wait, Setup, Fly, Land, Blast, Done }
    internal enum Outcome { None, Blew, BlownEarly, TooClose, NoGround, NoBomb, Removed, Lost, Problem }

    // what a shot asks of the plugin
    internal interface IShotHost
    {
        float MinDistance { get; }                       // units
        bool HasBomb(out string why);                    // is there still a bomb for this shot
        bool Pay(out string text, out bool empty);       // takes it; false: not taken (empty: there was none left)
        void Log(string line);
    }

    internal sealed class BarrelShot
    {
        public const double LongestFlight = 2.5;         // seconds; the game's shots fly 40 m in 0.8 to 1.4 s
        private const double LongestFrame = 0.1;         // a frame counts for no more than this: the shot hardly moves while the game hangs
        private const double LongestTurn = 1 / 30.0;     // the barrel turns on by no more than this in a frame: a sudden turn could bring it to the shot
        private const double LongestWait = 10.0;         // seconds by the clock, whatever the frames were like
        private const double LatestStart = 0.25;         // seconds after the shot; the next barrel shot comes after 0.4 s or later
        private const double LongestSetup = 1.0;
        private const int SetupFrames = 12, WatchFrames = 5;
        private const float FastestShot = 6000f;         // units per second
        private const float Range = 4000f;               // the game's shots end after this way when they hit nothing

        public readonly int Number;
        public readonly long Stone;
        public Step Step { get; private set; } = Step.Wait;
        public Outcome Outcome { get; private set; }
        public string Problem { get; private set; }      // Outcome.Problem: why; the mod stops for the quest
        public long Barrel { get; private set; }
        public bool Paid { get; private set; }
        public Vector3 BlastAt { get; private set; }

        private readonly IShotHost _host;
        private readonly long _hunter;
        private readonly double _firedAt;
        private double _frameAt, _inFlight;              // seconds since the shot, without the time the game hung
        private readonly Flight _path;
        private Vector3 _direction;
        private double _seenAt;                          // when the shot was read last
        private float _flown = -1f;
        private bool _seen, _ended;
        private int _how;                                // how the shot ended, for FuseNote
        private string _endText;
        private Vector3 _end;
        private int _frames;                             // OnUpdate calls in this step
        private double _stepAt, _turning;
        private bool _secondWay;
        private float _nearest = float.MaxValue;         // the smallest distance between the shot and the barrel, for the log

        public BarrelShot(int number, IShotHost host, long hunter, long stone, Vector3 start, Vector3 direction, double firedAt)
        {
            Number = number;
            _host = host;
            _hunter = hunter;
            Stone = stone;
            _path = new Flight(start);
            _direction = direction;
            _firedAt = _seenAt = _stepAt = _frameAt = firedAt;
        }

        // once per frame
        public void Frame(double now, Vector3 hunterAt)
        {
            if (Step == Step.Done) return;
            _inFlight += Math.Clamp(now - _frameAt, 0.0, LongestFrame);
            _turning += Math.Clamp(now - _frameAt, 0.0, LongestTurn);
            _frameAt = now;
            Follow(now);
            _frames++;
            switch (Step)
            {
                case Step.Wait: Wait(now, hunterAt); break;
                case Step.Setup: Setup(now); break;
                case Step.Fly: Fly(now, hunterAt); break;
                case Step.Land: Land(now); break;
                case Step.Blast: Watch(now); break;
            }
        }

        // The hunter is gone or an area is being loaded: nothing is read or written any more.
        public void Forget(string why) => Finish(Outcome.Lost, why);

        // The mod stops: the game takes the barrel away without a blast.
        public void TakeAway(string why)
        {
            if (Step == Step.Done) return;
            var look = Barrel != 0 ? Game.Look(Barrel) : BarrelLook.Gone;
            if (look is BarrelLook.Ready or BarrelLook.NotReady or BarrelLook.Odd) Game.Remove(Barrel);
            Finish(Outcome.Removed, why);
        }

        private bool TooLong(double now) => _inFlight > LongestFlight || now - _firedAt > LongestWait;

        // ---------- the shot ----------
        // Reads where the shot is, until it ended. The game may free it and use its memory again, for example for the next shot; then its
        // distance counter falls or its place jumps, and it counts as ended at its last place.
        private void Follow(double now)
        {
            if (_ended) return;
            if (TooLong(now)) { End(Barrel != 0 ? _path.BarrelMiddle(_direction) : _path.Last, FuseNote.RanOut, "it flew too long"); return; }
            double passed = Math.Max(0.0, now - _seenAt);
            bool there = Game.ReadStone(Stone, _hunter, out var s);
            if (there && (s.Flown < _flown - 1f || Vector3.Distance(s.At, _path.Last) > passed * FastestShot + 500.0))
            {
                if (!_seen && !s.Ended && s.Flown <= 0f && now - _firedAt < 0.3) return;   // the game has not put it at the muzzle yet
                there = false;
            }
            if (!there)
            {
                // half a frame further than it was seen last
                float further = _seen ? (float)Math.Min(50.0, passed * 1500.0) : 0f;
                End(_path.Last + _path.Heading(_direction) * further, _flown < Range - 300f ? FuseNote.HitSomething : FuseNote.RanOut, _seen ? "it is gone" : "it was gone at the first look");
                return;
            }
            _path.Add(s.At);
            if (Game.Finite(s.Direction) && s.Direction.LengthSquared() is > 0.5f and < 2f) _direction = Vector3.Normalize(s.Direction);
            if (!_seen) _host.Log($"#{Number} first look {Ms(now - _firedAt)} after the shot: at {Text(s.At)}, flown {s.Flown:0} (path {_path.Length:0})");
            _seen = true;
            _seenAt = now;
            _flown = s.Flown;
            if (!s.Ended) return;
            if (Math.Max(s.Flown, _path.Length) >= Range - 30f) End(s.At, FuseNote.RanOut, "it reached the end of its range");
            else if (s.HitMonster) End(s.At, FuseNote.HitSomething, "it hit a monster");
            else End(s.At, FuseNote.HitNoMonster, "it hit something, no monster");
        }

        private void End(Vector3 at, int end, string how)
        {
            _ended = true;
            _how = end;
            _end = at;
            _endText = how;
            _host.Log($"#{Number} shot ended {_seenAt - _firedAt:0.000} s after the start (last seen), path {_path.Length:0}, at {Text(at)}: {how}; barrel step {Step}");
        }

        // ---------- the steps ----------
        // where the barrel blows up when the shot ends where it is now
        private Vector3 BlastHere => Flight.BlastPoint(_ended ? _end : _path.Last, _path.Heading(_direction));

        private void Wait(double now, Vector3 hunterAt)
        {
            float far = Flight.ToBody(BlastHere, hunterAt);
            if (_ended)
            {
                if (far < _host.MinDistance) { Finish(Outcome.TooClose, $"the blast would be {far:0} from the hunter"); return; }
            }
            else if (_path.Length < Flight.SafeStart || (far < _host.MinDistance && now - _firedAt < LatestStart)) return;
            if (!_host.HasBomb(out string none)) { Finish(Outcome.NoBomb, none); return; }
            if (Game.WhyNotNow() is { } busy)
            {
                if (TooLong(now)) Fail(busy);
                return;
            }
            long b = Game.Create(_hunter, hunterAt, _direction, out string why);
            if (b == 0) { Fail(why); return; }
            Barrel = b;
            Next(Step.Setup, now);
            _host.Log($"#{Number} barrel made at the hunter's feet {Text(hunterAt)}, shot {(_ended ? "already ended" : $"{_path.Length:0} away")}: {Game.BarrelText(b)}");
        }

        private void Setup(double now)
        {
            switch (Game.Look(Barrel, fresh: true))
            {
                case BarrelLook.Ready: break;
                case BarrelLook.NotReady:
                    if (_frames >= SetupFrames && now - _stepAt > LongestSetup) { Game.Remove(Barrel); Fail("the barrel did not get ready: " + Game.BarrelText(Barrel)); }
                    return;
                case BarrelLook.Removed: Finish(Outcome.NoGround, "the game found no ground under it"); return;
                case BarrelLook.Blown: Finish(Outcome.BlownEarly, "at the hunter's feet"); return;
                case BarrelLook.Gone: Finish(Outcome.Lost, "the barrel is gone before it was ready"); return;
                default: Game.Remove(Barrel); Fail("the barrel looks odd: " + Game.BarrelText(Barrel)); return;
            }
            if (!Game.Protect(Barrel)) { Game.Remove(Barrel); Fail("the barrel could not be protected"); return; }
            _host.Log($"#{Number} barrel ready after {_frames} frames, {Ms(now - _stepAt)}");
            _turning = 0;
            Next(Step.Fly, now);                         // the first move is in the next frame
        }

        // false: this shot has no barrel any more
        private bool PayWhenFar(Vector3 hunterAt)
        {
            if (Paid) return true;
            float far = Flight.ToBody(BlastHere, hunterAt);
            if (far < _host.MinDistance)
            {
                if (!_ended) return true;                // not decided yet
                Game.Remove(Barrel);
                Finish(Outcome.TooClose, $"the blast would be {far:0} from the hunter");
                return false;
            }
            Paid = _host.Pay(out string text, out bool empty);
            _host.Log($"#{Number} a blast would be {far:0} from the hunter: {text}");
            if (Paid) return true;
            Game.Remove(Barrel);
            if (empty) Finish(Outcome.NoBomb, text); else Fail(text);
            return false;
        }

        private void Fly(double now, Vector3 hunterAt)
        {
            if (!StillThere("in the air") || !PayWhenFar(hunterAt)) return;
            if (_ended) { MoveToEnd(now); return; }
            var middle = _path.BarrelMiddle(_path.Heading(_direction));
            var turn = Flight.Tumble(_direction, _turning);
            if (!Game.Move(Barrel, Flight.FootOf(middle, turn), turn)) { Fail("the barrel could not be moved"); return; }
            float gap = Vector3.Distance(middle, _path.Last);
            _nearest = Math.Min(_nearest, gap);
            if (_frames <= 3 || _frames % 16 == 0) _host.Log($"#{Number} fly {_frames}: shot at {Text(_path.Last)} path {_path.Length:0} counter {_flown:0}, barrel {gap:0} behind at {Text(middle)}");
        }

        private void MoveToEnd(double now)
        {
            var foot = BlastHere;
            if (!Game.Move(Barrel, foot, Flight.Upright(_direction))) { Fail("the barrel could not be moved"); return; }
            BlastAt = foot;
            Next(Step.Land, now);
        }

        private void Land(double now)
        {
            if (!StillThere("where the shot ended")) return;
            FuseNote.Add(Barrel, _how);                  // before the fuse: the blast may come at once on another thread
            if (!Game.LightFuse(Barrel)) { Fail("the fuse could not be lit"); return; }
            Next(Step.Blast, now);
            _host.Log($"#{Number} fuse lit {now - _firedAt:0.000} s after the shot, {_frames} frames: {Game.BarrelText(Barrel)}");
        }

        private void Watch(double now)
        {
            var look = Game.Look(Barrel);
            if (look is BarrelLook.Blown or BarrelLook.Gone or BarrelLook.Removed)
            {
                Finish(look == BarrelLook.Blown ? Outcome.Blew : Outcome.Lost,
                       $"{(look == BarrelLook.Blown ? "blew up" : "barrel gone without a blast that was seen")} {(_secondWay ? "the second way " : "")}{_frames} frames after the fuse, " +
                       $"nearest to the shot {(_nearest < float.MaxValue ? $"{_nearest:0}" : "-")}: {Game.BarrelText(Barrel)}");
                return;
            }
            if (_frames < WatchFrames) return;
            if (!_secondWay)
            {
                _secondWay = true;
                _host.Log($"#{Number} the fuse did nothing in {_frames} frames: {Game.BarrelText(Barrel)}");
                if (Game.BlowUp(Barrel) || Game.Look(Barrel) == BarrelLook.Blown) { _frames = 0; return; }
            }
            string text = Game.BarrelText(Barrel);
            Game.Remove(Barrel);
            Fail("the barrel did not blow up: " + text);
        }

        // ---------- helpers ----------
        private bool StillThere(string where)
        {
            switch (Game.Look(Barrel))
            {
                case BarrelLook.Ready: return true;
                case BarrelLook.Blown: PositionForLog(); Finish(Outcome.BlownEarly, $"{where}, by something else, nearest to the shot {(_nearest < float.MaxValue ? $"{_nearest:0}" : "-")}"); return false;
                case BarrelLook.Gone: Finish(Outcome.Lost, $"the barrel is gone {where}"); return false;
                case BarrelLook.Removed: Finish(Outcome.Lost, $"the game took the barrel away {where}"); return false;
                default:
                    string text = Game.BarrelText(Barrel);
                    Game.Remove(Barrel);
                    Fail($"the barrel looks odd {where}: {text}");
                    return false;
            }
        }

        private void PositionForLog() { if (Game.PositionOf(Barrel, out var p)) BlastAt = p; }

        private void Next(Step step, double now)
        {
            Step = step;
            _stepAt = now;
            _frames = 0;
        }

        private void Fail(string why)
        {
            Problem = why;
            Finish(Outcome.Problem, why);
        }

        private void Finish(Outcome o, string why)
        {
            if (Step == Step.Done) return;
            _host.Log($"#{Number} DONE {o} in step {Step}{(Paid ? ", paid" : "")}: {why}{(_endText != null ? "" : "; the shot was still flying")}");
            Step = Step.Done;
            Outcome = o;
        }

        private static string Ms(double seconds) => (seconds * 1000).ToString("0", CultureInfo.InvariantCulture) + " ms";
        private static string Text(Vector3 v) => $"({v.X:0},{v.Y:0},{v.Z:0})";
    }
}
