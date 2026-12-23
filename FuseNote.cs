// FuseNote.cs - Slinger Mega Barrel Bomb: tells MultiplyingMegaBarrels which barrels this mod blows up.
//
// That mod starts its chain when a Mega Barrel Bomb of the hunter blows up. Nothing in the game says that one of ours is such a barrel:
// it has no number in the room (see Game.Create), and its fuse sets it off. So every fuse is noted in the process's own data table
// (AppDomain data), which all plugins share. Neither mod needs the other, and nothing is written to the game.
using System;
using System.Diagnostics;

namespace SlingerMegaBarrel
{
    internal static class FuseNote
    {
        // Three numbers per barrel, the newest last: its address, the time its fuse was lit (Stopwatch ticks), and how its shot ended.
        // MultiplyingMegaBarrels reads exactly this; keep the name, the order and the values.
        internal const string Key = "SlingerMegaBarrel.FuseLit";
        internal const int RanOut = 0;                   // the end of its range, in the air
        internal const int HitSomething = 1;             // a monster, or it is not known what
        internal const int HitNoMonster = 2;             // the ground, a wall or a thing: the ground is probably at this height
        private const int Numbers = 3, Most = 8;         // barrels; more than can be on their way at once

        // Call right before the fuse is lit. The array is replaced as a whole, so a reader never sees half of a note.
        public static void Add(long barrel, int end)
        {
            var old = AppDomain.CurrentDomain.GetData(Key) as long[] ?? Array.Empty<long>();
            int keep = Math.Min(old.Length / Numbers, Most - 1) * Numbers;
            var now = new long[keep + Numbers];
            Array.Copy(old, old.Length - keep, now, 0, keep);
            now[keep] = barrel;
            now[keep + 1] = Stopwatch.GetTimestamp();
            now[keep + 2] = end;
            AppDomain.CurrentDomain.SetData(Key, now);
        }

        public static void Clear() => AppDomain.CurrentDomain.SetData(Key, null);
    }
}
