using UnityEngine;

namespace Slimes.Editor
{
    /// <summary>
    /// The slime shapes as blended distance fields. All share the same rules, because shader and
    /// collision rely on them: base on y = 0, face along +Z at a height of about 0.45, roughly
    /// 1.25 units wide and at most 1.2 units tall.
    /// </summary>
    public static class SlimeSculpts
    {
        private const int CurlSamples = 14;

        // Soft folds around the foot: angle in degrees, distance, radius, height. Deliberately uneven.
        private static readonly Vector4[] FootFolds =
        {
            new Vector4(66f, 0.420f, 0.230f, 0.130f),
            new Vector4(121f, 0.435f, 0.215f, 0.115f),
            new Vector4(178f, 0.455f, 0.225f, 0.140f),
            new Vector4(240f, 0.420f, 0.235f, 0.125f),
            new Vector4(303f, 0.430f, 0.220f, 0.115f),
            new Vector4(6f, 0.470f, 0.220f, 0.125f)
        };

        // Position and radius along the drooping swirl on top of the head.
        private static readonly Vector4[] CurlPath =
        {
            new Vector4(0.000f, 0.840f, -0.010f, 0.215f),
            new Vector4(-0.030f, 0.985f, -0.020f, 0.125f),
            new Vector4(0.005f, 1.085f, -0.020f, 0.086f),
            new Vector4(0.085f, 1.140f, -0.005f, 0.068f),
            new Vector4(0.180f, 1.128f, 0.018f, 0.056f)
        };

        /// <summary>Ordinary slime: a dollop as it slides out of a bowl.</summary>
        public static float Dollop(Vector3 p)
        {
            float d = Ellipsoid(p, new Vector3(0.01f, 0.300f, 0f), new Vector3(0.600f, 0.330f, 0.575f));
            d = SmoothUnion(d, Ellipsoid(p, new Vector3(-0.07f, 0.520f, 0.03f), new Vector3(0.400f, 0.320f, 0.390f)), 0.28f);
            d = SmoothUnion(d, Ellipsoid(p, new Vector3(-0.02f, 0.740f, -0.01f), new Vector3(0.170f, 0.160f, 0.170f)), 0.26f);
            return AddFoot(p, d);
        }

        /// <summary>Ordinary slime: uneven lumps that have flowed into each other.</summary>
        public static float Lumps(Vector3 p)
        {
            float d = Ellipsoid(p, new Vector3(0f, 0.260f, 0f), new Vector3(0.590f, 0.300f, 0.560f));
            d = SmoothUnion(d, Ellipsoid(p, new Vector3(0.190f, 0.460f, 0.080f), new Vector3(0.330f, 0.310f, 0.320f)), 0.20f);
            d = SmoothUnion(d, Ellipsoid(p, new Vector3(-0.230f, 0.420f, -0.070f), new Vector3(0.310f, 0.290f, 0.310f)), 0.20f);
            d = SmoothUnion(d, Ellipsoid(p, new Vector3(-0.030f, 0.380f, 0.280f), new Vector3(0.270f, 0.220f, 0.230f)), 0.18f);
            return AddFoot(p, d);
        }

        /// <summary>Ordinary slime: a wide, flat mound.</summary>
        public static float Mound(Vector3 p)
        {
            float d = Ellipsoid(p, new Vector3(0f, 0.220f, 0f), new Vector3(0.620f, 0.300f, 0.600f));
            d = SmoothUnion(d, Ellipsoid(p, new Vector3(0.060f, 0.400f, -0.020f), new Vector3(0.440f, 0.290f, 0.420f)), 0.30f);
            return AddFoot(p, d);
        }

        /// <summary>Pear-shaped body with a drooping curl.</summary>
        public static float Curl(Vector3 p)
        {
            float d = Ellipsoid(p, new Vector3(0f, 0.375f, 0f), new Vector3(0.600f, 0.415f, 0.560f));
            d = SmoothUnion(d, Ellipsoid(p, new Vector3(-0.012f, 0.590f, -0.015f), new Vector3(0.490f, 0.370f, 0.465f)), 0.20f);
            d = AddArms(p, AddFoot(p, d));

            float curl = float.MaxValue;
            Vector4 previous = CurlPath[0];
            for (var i = 1; i <= CurlSamples; i++)
            {
                Vector4 next = CurlPoint(i / (float)CurlSamples);
                curl = SmoothUnion(curl, TaperedCapsule(p, previous, next), 0.02f);
                previous = next;
            }

            // A wider blend would grow a bridge between the drooping end and the head.
            return SmoothUnion(d, curl, 0.125f);
        }

        /// <summary>Plain round dumpling.</summary>
        public static float Round(Vector3 p)
        {
            float d = Ellipsoid(p, new Vector3(0f, 0.450f, 0f), new Vector3(0.615f, 0.490f, 0.580f));
            return SmoothUnion(d, Ellipsoid(p, new Vector3(0.01f, 0.09f, 0f), new Vector3(0.560f, 0.130f, 0.530f)), 0.22f);
        }

        /// <summary>Wide head with two soft ears, one slightly lower than the other.</summary>
        public static float Ears(Vector3 p)
        {
            float d = Ellipsoid(p, new Vector3(0f, 0.400f, 0f), new Vector3(0.590f, 0.420f, 0.550f));
            d = SmoothUnion(d, Ellipsoid(p, new Vector3(0f, 0.580f, -0.01f), new Vector3(0.520f, 0.350f, 0.460f)), 0.18f);
            d = AddArms(p, AddFoot(p, d));
            d = SmoothUnion(d, TaperedCapsule(p, new Vector4(0.255f, 0.780f, -0.02f, 0.165f), new Vector4(0.385f, 1.060f, -0.03f, 0.060f)), 0.12f);
            return SmoothUnion(d, TaperedCapsule(p, new Vector4(-0.255f, 0.780f, -0.02f, 0.165f), new Vector4(-0.400f, 1.030f, -0.03f, 0.064f)), 0.12f);
        }

        /// <summary>Jelly cube with generously rounded edges.</summary>
        public static float Cube(Vector3 p)
        {
            const float edge = 0.17f;
            var halfSize = new Vector3(0.525f, 0.455f, 0.500f);
            // Slightly wider at the bottom, as if it sagged under its own weight.
            float sag = Mathf.Lerp(1.05f, 0.95f, Mathf.Clamp01(p.y / 0.9f));
            var q = new Vector3(
                Mathf.Abs(p.x) / sag - halfSize.x + edge,
                Mathf.Abs(p.y - 0.455f) - halfSize.y + edge,
                Mathf.Abs(p.z) / sag - halfSize.z + edge);
            float inside = Mathf.Min(Mathf.Max(q.x, Mathf.Max(q.y, q.z)), 0f);
            return Vector3.Max(q, Vector3.zero).magnitude + inside - edge;
        }

        /// <summary>Round body with a bobble on a stalk.</summary>
        public static float Bobble(Vector3 p)
        {
            float d = Ellipsoid(p, new Vector3(0f, 0.405f, 0f), new Vector3(0.600f, 0.430f, 0.565f));
            d = AddFoot(p, d);
            d = SmoothUnion(d, TaperedCapsule(p, new Vector4(0f, 0.780f, 0f, 0.100f), new Vector4(0.035f, 1.020f, 0f, 0.056f)), 0.16f);
            return SmoothUnion(d, (p - new Vector3(0.045f, 1.080f, 0f)).magnitude - 0.112f, 0.05f);
        }

        /// <summary>Common part of two bodies with a rounded edge.</summary>
        public static float SmoothIntersection(float a, float b, float blend)
        {
            return -SmoothUnion(-a, -b, blend);
        }

        /// <summary>Adds the folds with which every slime spreads on the ground.</summary>
        private static float AddFoot(Vector3 p, float d)
        {
            for (var i = 0; i < FootFolds.Length; i++)
            {
                Vector4 fold = FootFolds[i];
                float angle = fold.x * Mathf.Deg2Rad;
                var center = new Vector3(Mathf.Cos(angle) * fold.y, 0.075f, Mathf.Sin(angle) * fold.y * 0.94f);
                d = SmoothUnion(d, Ellipsoid(p, center, new Vector3(fold.z, fold.w, fold.z)), 0.24f);
            }

            return d;
        }

        /// <summary>Stubby arms, not quite level with each other.</summary>
        private static float AddArms(Vector3 p, float d)
        {
            d = SmoothUnion(d, Ellipsoid(p, new Vector3(0.575f, 0.375f, 0.170f), new Vector3(0.100f, 0.080f, 0.088f)), 0.085f);
            return SmoothUnion(d, Ellipsoid(p, new Vector3(-0.580f, 0.350f, 0.185f), new Vector3(0.096f, 0.080f, 0.086f)), 0.085f);
        }

        /// <summary>Catmull-Rom spline through the curl points, so the swirl bends without kinks.</summary>
        private static Vector4 CurlPoint(float t)
        {
            float scaled = t * (CurlPath.Length - 1);
            int segment = Mathf.Min((int)scaled, CurlPath.Length - 2);
            float u = scaled - segment;
            Vector4 a = CurlPath[Mathf.Max(segment - 1, 0)];
            Vector4 b = CurlPath[segment];
            Vector4 c = CurlPath[segment + 1];
            Vector4 d = CurlPath[Mathf.Min(segment + 2, CurlPath.Length - 1)];
            return 0.5f * (2f * b + (c - a) * u + (2f * a - 5f * b + 4f * c - d) * (u * u) + (3f * b - a - 3f * c + d) * (u * u * u));
        }

        /// <summary>Approximate distance to an ellipsoid. Exact enough close to the surface.</summary>
        private static float Ellipsoid(Vector3 p, Vector3 center, Vector3 radius)
        {
            p -= center;
            var a = new Vector3(p.x / radius.x, p.y / radius.y, p.z / radius.z);
            var b = new Vector3(a.x / radius.x, a.y / radius.y, a.z / radius.z);
            float k0 = a.magnitude;
            return k0 * (k0 - 1f) / Mathf.Max(b.magnitude, 1e-4f);
        }

        /// <summary>Distance to a line with round ends and a changing thickness. w is the radius at each end.</summary>
        private static float TaperedCapsule(Vector3 p, Vector4 from, Vector4 to)
        {
            Vector3 start = from;
            Vector3 axis = (Vector3)to - start;
            float t = Mathf.Clamp01(Vector3.Dot(p - start, axis) / axis.sqrMagnitude);
            return (p - start - axis * t).magnitude - Mathf.Lerp(from.w, to.w, t);
        }

        /// <summary>Joins two bodies with a soft transition. A larger blend makes it wider.</summary>
        private static float SmoothUnion(float a, float b, float blend)
        {
            float h = Mathf.Max(blend - Mathf.Abs(a - b), 0f) / blend;
            return Mathf.Min(a, b) - h * h * h * blend / 6f;
        }
    }
}