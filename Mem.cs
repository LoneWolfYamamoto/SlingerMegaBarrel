// Mem.cs - Slinger Mega Barrel Bomb: safe access to the game's memory.
//
// Every read goes through ReadProcessMemory on the own process: a wrong address gives false instead of a crash.
using System;
using System.Runtime.InteropServices;
using System.Text;

namespace SlingerMegaBarrel
{
    internal static unsafe class Mem
    {
        [DllImport("kernel32.dll", SetLastError = false)]
        private static extern bool ReadProcessMemory(IntPtr process, IntPtr address, void* buffer, nint size, out nint done);
        [DllImport("kernel32.dll", SetLastError = false)]
        private static extern bool WriteProcessMemory(IntPtr process, IntPtr address, void* buffer, nint size, out nint done);
        private static readonly IntPtr Self = new(-1);   // GetCurrentProcess() pseudo handle

        private static bool InRange(long address) => address >= 0x10000 && address < 0x7FFF_FFFF_0000;
        public static bool Plausible(long p) => InRange(p) && (p & 7) == 0;

        public static bool TryRead<T>(long address, out T value) where T : unmanaged
        {
            value = default;
            if (!InRange(address)) return false;
            T v;
            if (!ReadProcessMemory(Self, new IntPtr(address), &v, sizeof(T), out var n) || n != sizeof(T)) return false;
            value = v;
            return true;
        }

        public static bool TryReadBytes(long address, byte[] buffer, int length)
        {
            if (!InRange(address) || length <= 0 || length > buffer.Length) return false;
            fixed (byte* p = buffer) return ReadProcessMemory(Self, new IntPtr(address), p, length, out var n) && n == length;
        }

        // Never writes into the exe image (WriteProcessMemory would silently change a read-only page there).
        public static long ExeLo, ExeHi;
        public static bool TryWrite<T>(long address, T value) where T : unmanaged
        {
            if (!InRange(address) || (address + sizeof(T) > ExeLo && address < ExeHi)) return false;
            return WriteProcessMemory(Self, new IntPtr(address), &value, sizeof(T), out var n) && n == sizeof(T);
        }

        // a pointer stored at the address, 0 when it cannot be read or does not look like a pointer
        public static long Ptr(long address) => TryRead(address, out long v) && Plausible(v) ? v : 0;

        // a short ASCII text (the game's internal names); null when it cannot be read or is not such a text
        public static string TryReadName(long address)
        {
            const int Step = 16, Max = 96;
            var sb = new StringBuilder();
            var part = new byte[Step];
            for (int at = 0; at < Max; at += Step)
            {
                int got = Step;
                // near the end of a readable region the full step fails: go on byte by byte
                if (!TryReadBytes(address + at, part, Step))
                    for (got = 0; got < Step; got++)
                    {
                        if (!TryRead(address + at + got, out byte one)) return null;
                        part[got] = one;
                        if (one == 0) { got++; break; }
                    }
                for (int i = 0; i < got; i++)
                {
                    if (part[i] == 0) return sb.Length > 0 ? sb.ToString() : null;
                    if (part[i] < 0x20 || part[i] > 0x7E) return null;
                    sb.Append((char)part[i]);
                }
            }
            return null;
        }
    }
}
