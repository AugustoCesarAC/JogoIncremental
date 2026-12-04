using System;

namespace JogoIncremental.Core
{
    /// <summary>
    /// Vetor 2D leve no plano horizontal isométrico XZ (zero UnityEngine, zero alocação).
    /// </summary>
    public readonly struct Vec2 : IEquatable<Vec2>
    {
        public readonly float X;
        public readonly float Z;

        public static readonly Vec2 Zero = new Vec2(0f, 0f);
        public static readonly Vec2 UnitX = new Vec2(1f, 0f);
        public static readonly Vec2 UnitZ = new Vec2(0f, 1f);

        public Vec2(float x, float z)
        {
            X = x;
            Z = z;
        }

        public float LengthSq => X * X + Z * Z;
        public float Length => MathF.Sqrt(X * X + Z * Z);
        public bool IsFinite => !float.IsNaN(X) && !float.IsInfinity(X) && !float.IsNaN(Z) && !float.IsInfinity(Z);

        public Vec2 Normalized()
        {
            float lenSq = X * X + Z * Z;
            if (lenSq <= 1e-12f || float.IsNaN(lenSq) || float.IsInfinity(lenSq))
                return UnitX;
            float inv = 1f / MathF.Sqrt(lenSq);
            return new Vec2(X * inv, Z * inv);
        }

        public Vec2 NormalizedOrZero()
        {
            float lenSq = X * X + Z * Z;
            if (lenSq <= 1e-12f || float.IsNaN(lenSq) || float.IsInfinity(lenSq))
                return Zero;
            float inv = 1f / MathF.Sqrt(lenSq);
            return new Vec2(X * inv, Z * inv);
        }

        public static Vec2 FromAngleDeg(float angleDegrees)
        {
            float rad = angleDegrees * (MathF.PI / 180f);
            return new Vec2(MathF.Cos(rad), MathF.Sin(rad));
        }

        public static float Dot(Vec2 a, Vec2 b) => a.X * b.X + a.Z * b.Z;
        public static float Cross(Vec2 a, Vec2 b) => a.X * b.Z - a.Z * b.X;

        public static float Distance(Vec2 a, Vec2 b)
        {
            float dx = a.X - b.X;
            float dz = a.Z - b.Z;
            return MathF.Sqrt(dx * dx + dz * dz);
        }

        public static Vec2 Lerp(Vec2 a, Vec2 b, float t)
        {
            float ct = TacticalPrimitives.Clamp01(t);
            return new Vec2(a.X + (b.X - a.X) * ct, a.Z + (b.Z - a.Z) * ct);
        }

        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.X + b.X, a.Z + b.Z);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.X - b.X, a.Z - b.Z);
        public static Vec2 operator -(Vec2 v) => new Vec2(-v.X, -v.Z);
        public static Vec2 operator *(Vec2 v, float s) => new Vec2(v.X * s, v.Z * s);
        public static Vec2 operator *(float s, Vec2 v) => new Vec2(v.X * s, v.Z * s);
        public static Vec2 operator /(Vec2 v, float s) => MathF.Abs(s) > 1e-9f ? new Vec2(v.X / s, v.Z / s) : Zero;

        public static bool operator ==(Vec2 a, Vec2 b) => a.X == b.X && a.Z == b.Z;
        public static bool operator !=(Vec2 a, Vec2 b) => a.X != b.X || a.Z != b.Z;

        public bool Equals(Vec2 other) => X.Equals(other.X) && Z.Equals(other.Z);
        public override bool Equals(object obj) => obj is Vec2 other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Z);
        public override string ToString() => $"({X:0.###}, {Z:0.###})";
    }

    /// <summary>
    /// Primitivas matemáticas puras 2D usadas pela câmera isométrica Cutaway e pela geometria dos cômodos.
    /// </summary>
    public static class TacticalPrimitives
    {
        public static float Clamp(float value, float min, float max) =>
            value < min ? min : (value > max ? max : value);

        public static float Clamp01(float value) =>
            value < 0f ? 0f : (value > 1f ? 1f : value);

        public static float WrapAngleSignedDeg(float angleDegrees)
        {
            if (!float.IsFinite(angleDegrees))
                return 0f;
            float wrapped = angleDegrees % 360f;
            if (wrapped > 180f)
                wrapped -= 360f;
            else if (wrapped <= -180f)
                wrapped += 360f;
            return wrapped;
        }

        public static bool TryIntersectSegments(
            Vec2 p1,
            Vec2 p2,
            Vec2 q1,
            Vec2 q2,
            out float t,
            out float u,
            out Vec2 hitPoint)
        {
            Vec2 r = p2 - p1;
            Vec2 s = q2 - q1;
            float rxs = Vec2.Cross(r, s);
            if (MathF.Abs(rxs) <= 1e-7f)
            {
                t = 0f;
                u = 0f;
                hitPoint = Vec2.Zero;
                return false;
            }

            Vec2 qp = q1 - p1;
            t = Vec2.Cross(qp, s) / rxs;
            u = Vec2.Cross(qp, r) / rxs;
            if (t >= 0f && t <= 1f && u >= 0f && u <= 1f)
            {
                hitPoint = p1 + r * t;
                return true;
            }

            hitPoint = Vec2.Zero;
            return false;
        }
    }
}
