// Flight.cs - Slinger Mega Barrel Bomb: where the barrel is on its way, and how it tumbles.
//
// 100 units are one metre. The shot has a hit sphere of about 0.55 m and would set off our own barrel (a round body of 0.99 m) at the
// first touch, so the barrel's middle always stays Gap behind the shot.
using System;
using System.Numerics;

namespace SlingerMegaBarrel
{
    internal sealed class Flight
    {
        public const float Gap = 250f;                   // how far behind the shot the barrel's middle flies
        public const float LeastGap = 200f;              // never nearer than this in a straight line, also in a curve
        public const float SafeStart = 350f;             // the shot must be this far away before the barrel is made
        public const float Middle = 99f;                 // from the barrel's foot to its middle
        private const float BeforeHit = 60f;             // the barrel blows up this far before the place that was hit
        private const float Body = 170f;                 // how tall a hunter is, for the distance to the blast
        private const double TumblesPerSecond = 2.5, SpinsPerSecond = 1.5;
        private const int Most = 512;

        private readonly Vector3[] _at = new Vector3[Most];
        private readonly float[] _way = new float[Most]; // the length of the path up to that point
        private int _count;

        public Flight(Vector3 start) { _at[0] = start; _count = 1; }

        public float Length => _way[_count - 1];
        public Vector3 Last => _at[_count - 1];

        public void Add(Vector3 p)
        {
            float step = Vector3.Distance(p, Last);
            if (!(step > 0.01f)) return;
            if (_count == Most)
            {
                // drop the older half; the barrel is never that far behind
                int half = Most / 2;
                Array.Copy(_at, half, _at, 0, Most - half);
                Array.Copy(_way, half, _way, 0, Most - half);
                _count = Most - half;
            }
            _at[_count] = p;
            _way[_count] = _way[_count - 1] + step;
            _count++;
        }

        // the direction of the last piece of the path
        public Vector3 Heading(Vector3 otherwise)
        {
            if (_count < 2) return otherwise;
            var d = _at[_count - 1] - _at[_count - 2];
            return d.LengthSquared() > 1e-6f ? Vector3.Normalize(d) : otherwise;
        }

        private Vector3 PointAt(float way)
        {
            if (way <= _way[0]) return _at[0];
            int i = _count - 1;
            while (i > 0 && _way[i - 1] > way) i--;
            if (i == 0) return _at[0];
            float piece = _way[i] - _way[i - 1];
            return piece > 0f ? Vector3.Lerp(_at[i - 1], _at[i], Math.Clamp((way - _way[i - 1]) / piece, 0f, 1f)) : _at[i];
        }

        // the barrel's middle while the shot flies
        public Vector3 BarrelMiddle(Vector3 heading)
        {
            var p = PointAt(Length - Gap);
            return Vector3.Distance(p, Last) >= LeastGap ? p : Last - heading * Gap;
        }

        // Where the barrel's foot goes for the blast. The blast spreads from the foot, not from the middle, so the foot is what has to be
        // at the place that was hit.
        public static Vector3 BlastPoint(Vector3 hit, Vector3 heading) => hit - heading * BeforeHit;

        // how far a place is from a hunter who stands at feet: from the nearest point of his body, not only from his feet
        public static float ToBody(Vector3 p, Vector3 feet) => Vector3.Distance(p, feet with { Y = Math.Clamp(p.Y, feet.Y, feet.Y + Body) });

        // the game places a barrel by its foot
        public static Vector3 FootOf(Vector3 middle, Quaternion turn) => middle - Vector3.Transform(new Vector3(0f, Middle, 0f), turn);

        public static Quaternion Upright(Vector3 direction) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, Yaw(direction));

        private static float Yaw(Vector3 d) => d.X * d.X + d.Z * d.Z > 1e-8f ? MathF.Atan2(d.X, d.Z) : 0f;

        // spins about its long axis and tumbles over its front, like a thrown barrel
        public static Quaternion Tumble(Vector3 direction, double seconds)
        {
            float yaw = Yaw(direction);
            var spin = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw + (float)(seconds * SpinsPerSecond % 1.0 * 2.0 * Math.PI));
            var over = Quaternion.CreateFromAxisAngle(new Vector3(MathF.Cos(yaw), 0f, -MathF.Sin(yaw)), (float)(seconds * TumblesPerSecond % 1.0 * 2.0 * Math.PI));
            return Quaternion.Normalize(Quaternion.Concatenate(spin, over));
        }
    }
}
