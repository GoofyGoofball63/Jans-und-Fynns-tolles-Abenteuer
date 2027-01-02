using UnityEngine;

namespace Slimes
{
    /// <summary>What a pointer ray touches on a slime.</summary>
    public struct SlimeHit
    {
        public SlimeBody Slime;
        public Vector3 Point;
        public float Distance;

        /// <summary>Index of the tip that was hit, or -1 for the body.</summary>
        public int Tip;

        /// <summary>Set if a tip was hit.</summary>
        public SlimeTips Tips;

        /// <summary>Pokes what was hit: a tip swings on its own and only tugs at the body.</summary>
        public void Poke(Vector3 push)
        {
            if (Tip < 0)
            {
                Slime.ApplyImpact(Point, push);
                return;
            }

            Tips.Flick(Tip, push);
        }
    }

    /// <summary>
    /// Finds the visible surface of slimes under a ray, including curl, ears and bobble. The physics
    /// colliders are only the hard cores and much smaller than what the player sees.
    /// </summary>
    public static class SlimePicker
    {
        private const float BodyRadius = 0.56f;
        // Reaches the end of every tip, even a bent one.
        private const float OuterRadius = 1.15f;
        // Tips are thin; a little tolerance makes them easy to hit.
        private const float TipTolerance = 1.6f;

        /// <summary>Like the exact version, but a ray that narrowly misses still finds the slime closest to it.</summary>
        /// <param name="tolerance">Allowed miss per metre of distance. 0.05 is about 3 degrees.</param>
        public static bool TryPick(SlimeWorld world, Ray ray, float range, float tolerance, out SlimeHit best)
        {
            if (TryPick(world, ray, range, out best) || tolerance <= 0f)
            {
                return best.Slime != null;
            }

            // Aiming at the floor right in front of a slime counts as well.
            float limit = best.Distance + 0.3f;
            var smallestMiss = 1f;
            for (var i = 0; i < world.Count; i++)
            {
                SlimeCore core = world.GetCore(i);
                Vector3 toCenter = (Vector3)core.Center - ray.origin;
                float along = Vector3.Dot(toCenter, ray.direction);
                float radius = BodyRadius * core.Scale;
                if (along <= 0f || along - radius > limit)
                {
                    continue;
                }

                Vector3 closest = ray.GetPoint(along);
                float miss = (Vector3.Distance(closest, core.Center) - radius) / (tolerance * along + 0.04f);
                if (miss < smallestMiss)
                {
                    smallestMiss = miss;
                    best.Slime = world.Bodies[i];
                    best.Distance = along;
                    best.Point = (Vector3)core.Center + (closest - (Vector3)core.Center).normalized * radius;
                    best.Tip = -1;
                }
            }

            return best.Slime != null;
        }

        /// <summary>Finds the closest slime under a ray, including single tips. The tolerance makes thin tips easier to hit.</summary>
        public static bool TryPick(SlimeWorld world, Ray ray, float range, out SlimeHit best)
        {
            best = default;
            best.Distance = range;
            // Walls hide slimes. Players are on the layer Ignore Raycast, or looking down would hit the own body.
            if (Physics.Raycast(ray, out RaycastHit blocker, range, world.Obstacles & Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                best.Distance = blocker.distance;
            }

            // Only runs for clicks and a few times per second for aiming, so a simple loop over all slimes is enough.
            for (var i = 0; i < world.Count; i++)
            {
                SlimeBody slime = world.Bodies[i];
                float reach = OuterRadius * slime.Scale;
                // Up close the ray starts inside the outer sphere.
                if ((slime.Center - ray.origin).sqrMagnitude < reach * reach || Intersect(ray, slime.Center, reach, out _))
                {
                    TestSlime(ray, slime, ref best);
                }
            }

            return best.Slime != null;
        }

        /// <summary>Compares body and tips of one slime with the best hit so far.</summary>
        private static void TestSlime(Ray ray, SlimeBody slime, ref SlimeHit best)
        {
            if (Intersect(ray, slime.Center, BodyRadius * slime.Scale, out float distance) && distance < best.Distance)
            {
                Set(ref best, ray, distance, slime, null, -1);
            }

            if (!slime.TryGetComponent(out SlimeTips tips))
            {
                return;
            }

            for (var i = 0; i < tips.Count; i++)
            {
                tips.GetTip(i, out Vector3 position, out float radius);
                if (Intersect(ray, position, radius * TipTolerance, out distance) && distance < best.Distance)
                {
                    Set(ref best, ray, distance, slime, tips, i);
                }
            }
        }

        /// <summary>Stores a new best hit. Without a tip the index is -1.</summary>
        private static void Set(ref SlimeHit hit, Ray ray, float distance, SlimeBody slime, SlimeTips tips, int tip)
        {
            hit.Slime = slime;
            hit.Distance = distance;
            hit.Point = ray.GetPoint(distance);
            hit.Tips = tips;
            hit.Tip = tip;
        }

        /// <summary>Distance to the point where a ray enters a sphere. False if it misses or starts inside.</summary>
        private static bool Intersect(Ray ray, Vector3 center, float radius, out float distance)
        {
            Vector3 toCenter = center - ray.origin;
            float along = Vector3.Dot(toCenter, ray.direction);
            float missSqr = toCenter.sqrMagnitude - along * along;
            float halfChordSqr = radius * radius - missSqr;
            distance = halfChordSqr > 0f ? along - Mathf.Sqrt(halfChordSqr) : 0f;
            return distance > 0f;
        }
    }
}
