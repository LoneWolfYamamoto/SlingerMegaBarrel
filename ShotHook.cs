// ShotHook.cs - Slinger Mega Barrel Bomb: the hook on the game's "shoot the slinger" function.
//
// It only notes which shot the function made. The function also runs for the other hunters in the room and it may run on another
// thread than OnUpdate, so nothing else is done here: no allocation, no lock, no call into the game besides the original.
using System;
using System.Diagnostics;
using System.Numerics;
using System.Threading;

namespace SlingerMegaBarrel
{
    internal delegate long ShootFn(long hunter);

    internal struct NewShot
    {
        public long Stone, Ticks;
        public Vector3 Start;                            // where it started, as far as it is known in the hook
        public int Thread;
    }

    internal sealed class ShotHook
    {
        private const int Size = 8;
        private readonly NewShot[] _shots = new NewShot[Size];
        private int _write, _read;
        private ShootFn _original;

        public long Hunter;                              // the main player, 0 = note nothing
        public volatile bool Armed;                      // a barrel is loaded
        public int Calls, Noted, Lost, Faults;           // for the log

        public void SetOriginal(ShootFn f) => Volatile.Write(ref _original, f);

        public long OnShoot(long hunter)
        {
            var original = Volatile.Read(ref _original) ?? WaitForOriginal();
            long stone = original != null ? original(hunter) : 0;
            try
            {
                if (hunter == 0 || hunter != Volatile.Read(ref Hunter)) return stone;
                Interlocked.Increment(ref Calls);
                if (stone != 0 && Armed) Note(stone);
            }
            catch { Interlocked.Increment(ref Faults); }
            return stone;
        }

        // Only the main player's shots come here, one after the other, so there is one writer and one reader.
        private void Note(long stone)
        {
            int at = _write;
            if (at - Volatile.Read(ref _read) >= Size) { Interlocked.Increment(ref Lost); return; }
            ref var s = ref _shots[at & (Size - 1)];
            s.Stone = stone;
            s.Ticks = Stopwatch.GetTimestamp();
            s.Thread = Environment.CurrentManagedThreadId;
            Mem.TryRead(stone + Game.Position, out s.Start);
            Volatile.Write(ref _write, at + 1);
            Interlocked.Increment(ref Noted);
        }

        // OnUpdate only
        public bool Take(out NewShot shot)
        {
            shot = default;
            if (_read == Volatile.Read(ref _write)) return false;
            shot = _shots[_read & (Size - 1)];
            Volatile.Write(ref _read, _read + 1);
            return true;
        }

        public void Clear() { while (Take(out _)) { } }

        // the hook can fire before Hook.Create has returned: wait for the original (never expected to take long)
        private ShootFn WaitForOriginal()
        {
            var sw = Stopwatch.StartNew();
            ShootFn f;
            while ((f = Volatile.Read(ref _original)) == null && sw.ElapsedMilliseconds < 1000) Thread.Sleep(1);
            return f;
        }
    }
}
