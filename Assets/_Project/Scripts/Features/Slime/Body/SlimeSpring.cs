using UnityEngine;

namespace Slimes
{
    /// <summary>Damped spring for one value, integrated semi-implicitly. Stable for frequency * deltaTime well below 0.3.</summary>
    public struct SlimeSpring
    {
        public float Value;
        public float Velocity;

        /// <summary>Moves the spring towards its target. Only stable for short, fixed time steps.</summary>
        /// <param name="frequency">Oscillations per second.</param>
        /// <param name="damping">0 swings forever, 1 returns without overshoot.</param>
        public void Step(float target, float frequency, float damping, float deltaTime)
        {
            float omega = frequency * 2f * Mathf.PI;
            Velocity += ((target - Value) * omega * omega - Velocity * 2f * damping * omega) * deltaTime;
            Value += Velocity * deltaTime;
        }
    }

    /// <summary>Damped spring for a horizontal offset (x = world X, y = world Z).</summary>
    public struct SlimeSpring2
    {
        public Vector2 Value;
        public Vector2 Velocity;

        /// <inheritdoc cref="SlimeSpring.Step"/>
        public void Step(Vector2 target, float frequency, float damping, float deltaTime)
        {
            float omega = frequency * 2f * Mathf.PI;
            Velocity += ((target - Value) * (omega * omega) - Velocity * (2f * damping * omega)) * deltaTime;
            Value += Velocity * deltaTime;
        }
    }
}
