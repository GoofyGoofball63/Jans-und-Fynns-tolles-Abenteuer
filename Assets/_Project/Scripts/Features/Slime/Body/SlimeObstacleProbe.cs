using Unity.Mathematics;
using UnityEngine;

namespace Slimes
{
    /// <summary>Reduces a collider next to a slime to the plane the gel is flattened against.</summary>
    internal static class SlimeObstacleProbe
    {
        // Steeper than this counts as floor, which the ground check takes care of.
        private const float FloorDirection = -0.6f;

        /// <summary>Describes the nearest side of a collider as a plane that the slime can press against, and how fast it moves.</summary>
        /// <returns>False for floors and for shapes without a closest point, such as terrain and concave meshes.</returns>
        public static bool TryGetPlane(Collider collider, float3 center, out float4 plane, out float3 velocity)
        {
            plane = default;
            velocity = default;
            float3 point;
            if (collider is CharacterController character)
            {
                point = ClosestPoint(character, center);
                velocity = character.velocity;
            }
            else if (collider is BoxCollider || collider is SphereCollider || collider is CapsuleCollider
                     || (collider is MeshCollider mesh && mesh.convex))
            {
                point = collider.ClosestPoint(center);
                Rigidbody body = collider.attachedRigidbody;
                if (body != null)
                {
                    velocity = body.GetPointVelocity(point);
                }
            }
            else
            {
                return false;
            }

            float3 offset = point - center;
            float distance = math.length(offset);
            float3 direction;
            if (distance > 0.001f)
            {
                direction = offset / distance;
            }
            else
            {
                // The middle of the slime is already inside: leave by the way it probably came.
                float3 inwards = (float3)collider.bounds.center - center;
                inwards.y = 0f;
                direction = math.normalizesafe(inwards, new float3(0f, 0f, 1f));
            }

            if (direction.y < FloorDirection)
            {
                return false;
            }

            plane = new float4(direction, math.dot(direction, point));
            return true;
        }

        /// <summary>Closest point on a player's capsule. Calculated by hand to treat the feet like an upright wall.</summary>
        private static float3 ClosestPoint(CharacterController character, float3 target)
        {
            Transform owner = character.transform;
            float3 middle = owner.TransformPoint(character.center);
            float radius = character.radius * owner.lossyScale.x;
            float half = math.max(character.height * owner.lossyScale.y * 0.5f - radius, 0f);
            // Next to the feet a player counts as upright. The round end of the capsule would press low slimes
            // into the floor instead of shoving them aside.
            float3 aside = new float3(target.x - middle.x, 0f, target.z - middle.z);
            if (target.y > middle.y - half - radius && target.y < middle.y - half)
            {
                float away = math.length(aside);
                return away <= radius ? target : new float3(middle.x, target.y, middle.z) + aside * (radius / away);
            }

            float3 onAxis = middle;
            onAxis.y += math.clamp(target.y - middle.y, -half, half);
            float3 offset = target - onAxis;
            float distance = math.length(offset);
            return distance <= radius ? target : onAxis + offset * (radius / distance);
        }
    }
}
