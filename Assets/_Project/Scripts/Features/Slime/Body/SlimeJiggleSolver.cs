using UnityEngine;

namespace Slimes
{
    /// <summary>
    /// Fixed-step spring simulation behind the jiggle. Has no Unity lifecycle, so the same input always
    /// gives the same motion. Works in world axes and in units of a slime of scale 1. A plain struct,
    /// so thousands of them run in Burst jobs.
    /// </summary>
    public struct SlimeJiggleSolver
    {
        // Springs may swing past the visible limit by this factor; Shape() then eases them into it.
        private const float OvershootRoom = 1.8f;

        private SlimeSpring2 _body;
        private SlimeSpring2 _tip;
        private SlimeSpring2 _stretch;
        private SlimeSpring _squash;
        private SlimeSpring _tipSquash;
        private SlimeSpring _twist;
        private SlimeSpring _dent;
        private float _ripple;
        private float _rippleAge;
        private float _accumulator;

        /// <summary>Offset at half height, world X and Z.</summary>
        public Vector2 BodySway { get; private set; }

        /// <summary>Offset at the tip, world X and Z.</summary>
        public Vector2 TipSway { get; private set; }

        /// <summary>Stretch along a world XZ direction; the length is the amount.</summary>
        public Vector2 Stretch { get; private set; }

        /// <summary>Negative is squashed, positive is stretched.</summary>
        public float Squash { get; private set; }

        public float TipSquash { get; private set; }
        public float Twist { get; private set; }
        public float Dent { get; private set; }
        public float Ripple { get; private set; }
        public float RippleAge => _rippleAge;

        /// <summary>Stops all motion.</summary>
        /// <param name="squash">Pose to start from.</param>
        public void Reset(float squash = 0f)
        {
            this = default;
            _squash.Value = _tipSquash.Value = squash;
            Squash = TipSquash = squash;
        }

        /// <summary>True once all springs have settled, so further steps would not change anything visible.</summary>
        public bool IsCalm(float squashTarget)
        {
            const float still = 0.0006f;
            const float slow = 0.006f;
            return Mathf.Abs(_squash.Value - squashTarget) < still && Mathf.Abs(_squash.Velocity) < slow
                && Mathf.Abs(_tipSquash.Value - squashTarget) < still && Mathf.Abs(_tipSquash.Velocity) < slow
                && _body.Value.sqrMagnitude < still * still && _body.Velocity.sqrMagnitude < slow * slow
                && _tip.Value.sqrMagnitude < still * still && _tip.Velocity.sqrMagnitude < slow * slow
                && _stretch.Value.sqrMagnitude < still * still && _stretch.Velocity.sqrMagnitude < slow * slow
                && Mathf.Abs(_twist.Value) < still && Mathf.Abs(_twist.Velocity) < slow
                && Mathf.Abs(_dent.Value) < still && Mathf.Abs(_dent.Velocity) < slow
                && _ripple < 0.0001f;
        }

        /// <summary>Feeds the inertia of a velocity change into the springs.</summary>
        public void AddVelocityChange(Vector3 before, Vector3 after, in SlimeJiggleParams settings)
        {
            var horizontalBefore = new Vector2(before.x, before.z);
            var horizontalAfter = new Vector2(after.x, after.z);
            Vector2 change = horizontalAfter - horizontalBefore;
            _body.Velocity -= change * settings.BodyInertia;
            _tip.Velocity -= change * settings.TipInertia;

            // Gaining speed stretches along the movement, braking compresses.
            float speedGain = horizontalAfter.magnitude - horizontalBefore.magnitude;
            Vector2 direction = speedGain >= 0f ? horizontalAfter.normalized : horizontalBefore.normalized;
            _stretch.Velocity += direction * (speedGain * settings.HorizontalInertia);

            float verticalGain = Mathf.Abs(after.y) - Mathf.Abs(before.y);
            _squash.Velocity += verticalGain * settings.VerticalInertia;
        }

        /// <summary>Twists the gel against a change of the turning speed, because it lags behind the body.</summary>
        public void AddTurn(float yawRateChange, in SlimeJiggleParams settings)
        {
            _twist.Velocity -= yawRateChange * settings.TwistInertia;
        }

        /// <summary>Positive stretches, negative squashes.</summary>
        public void AddSquashImpulse(float velocity)
        {
            _squash.Velocity += velocity;
        }

        /// <summary>Reacts to a hit from outside: sways away from it, flattens, dents and ripples.</summary>
        /// <param name="push">Push direction in world axes; its length is the strength, about 1 for a firm poke.</param>
        /// <param name="height">Height of the hit, 0 at the base and 1 at the tip.</param>
        public void AddImpact(Vector3 push, float height, in SlimeJiggleParams settings)
        {
            float strength = push.magnitude;
            var horizontal = new Vector2(push.x, push.z);
            _body.Velocity += horizontal * Mathf.Lerp(1.6f, 1.1f, height);
            _tip.Velocity += horizontal * Mathf.Lerp(0.8f, 3.2f, height);
            _squash.Velocity += push.y * 2.6f - strength * 0.7f;
            _dent.Velocity += strength * 4.2f;
            _ripple = Mathf.Min(_ripple + strength * settings.MaxRipple, settings.MaxRipple);
            _rippleAge = 0f;
        }

        /// <summary>Advances by whole fixed steps and keeps the remainder for the next call.</summary>
        /// <param name="velocity">Current velocity, for lean and stretch while travelling.</param>
        /// <param name="squashTarget">Pose requested by the animation.</param>
        /// <param name="frequencyScale">Slows large slimes down and speeds small ones up.</param>
        public void Advance(float deltaTime, float step, int maxSteps, Vector3 velocity, float squashTarget,
            float frequencyScale, in SlimeJiggleParams settings)
        {
            _accumulator = Mathf.Min(_accumulator + deltaTime, step * maxSteps);
            var horizontal = new Vector2(velocity.x, velocity.z);
            float squashRest = squashTarget + Mathf.Abs(velocity.y) * settings.VerticalSpeedStretch;
            while (_accumulator >= step)
            {
                _accumulator -= step;
                Step(step, horizontal, squashRest, frequencyScale, settings);
            }

            Shape(settings);
        }

        /// <summary>Advances all springs by one fixed step.</summary>
        private void Step(float step, Vector2 horizontal, float squashRest, float frequencyScale, in SlimeJiggleParams settings)
        {
            Vector2 lean = horizontal * -settings.SpeedLean;
            _body.Step(lean * 0.4f, settings.BodyFrequency * frequencyScale, settings.BodyDamping, step);
            // The tip hangs on the body, which passes every movement on with a delay.
            _tip.Step(lean + _body.Value * 1.5f, settings.TipFrequency * frequencyScale, settings.TipDamping, step);
            _stretch.Step(horizontal * settings.SpeedStretch, settings.BodyFrequency * frequencyScale, settings.BodyDamping, step);
            _squash.Step(squashRest, settings.SquashFrequency * frequencyScale, settings.SquashDamping, step);
            _tipSquash.Step(_squash.Value, settings.TipSquashFrequency * frequencyScale, settings.SquashDamping * 1.6f, step);
            _twist.Step(0f, settings.TipFrequency * frequencyScale, settings.TipDamping * 1.3f, step);
            _dent.Step(0f, settings.DentFrequency * frequencyScale, settings.DentDamping, step);

            Contain(ref _body, settings.MaxBodySway);
            Contain(ref _tip, settings.MaxTipSway);
            Contain(ref _stretch, settings.MaxStretch);
            Contain(ref _squash, Mathf.Max(settings.MaxSquash, settings.MaxStretch));
            Contain(ref _twist, settings.MaxTwist);
            Contain(ref _dent, settings.MaxDent);

            _rippleAge += step;
            _ripple *= Mathf.Exp(-settings.RippleDecay * step);
        }

        /// <summary>Turns the raw spring values into the limited values that are shown.</summary>
        private void Shape(in SlimeJiggleParams settings)
        {
            BodySway = SoftLimit(_body.Value, settings.MaxBodySway);
            TipSway = SoftLimit(_tip.Value, settings.MaxTipSway);
            Stretch = SoftLimit(_stretch.Value, settings.MaxStretch);
            Squash = SoftLimit(_squash.Value, _squash.Value < 0f ? settings.MaxSquash : settings.MaxStretch);
            TipSquash = SoftLimit(_tipSquash.Value, _tipSquash.Value < 0f ? settings.MaxSquash : settings.MaxStretch);
            Twist = SoftLimit(_twist.Value, settings.MaxTwist);
            Dent = SoftLimit(_dent.Value, settings.MaxDent);
            Ripple = _ripple;
        }

        /// <summary>Limits a value smoothly: small ones stay nearly unchanged, large ones approach the limit without a hard stop.</summary>
        private static float SoftLimit(float value, float limit)
        {
            return limit <= 0f ? 0f : limit * (float)System.Math.Tanh(value / limit);
        }

        /// <summary>Limits the length of a vector smoothly and keeps its direction.</summary>
        private static Vector2 SoftLimit(Vector2 value, float limit)
        {
            float length = value.magnitude;
            return length < 1e-5f ? Vector2.zero : value * (SoftLimit(length, limit) / length);
        }

        /// <summary>Keeps a spring near its visible range. Otherwise it would seem stuck at the limit after an extreme hit.</summary>
        private static void Contain(ref SlimeSpring spring, float limit)
        {
            float room = limit * OvershootRoom;
            if (Mathf.Abs(spring.Value) <= room)
            {
                return;
            }

            spring.Value = Mathf.Clamp(spring.Value, -room, room);
            if (spring.Velocity * spring.Value > 0f)
            {
                spring.Velocity = 0f;
            }
        }

        /// <summary>Keeps a two-dimensional spring near its visible range. Only the outward speed is removed.</summary>
        private static void Contain(ref SlimeSpring2 spring, float limit)
        {
            float room = limit * OvershootRoom;
            float length = spring.Value.magnitude;
            if (length <= room)
            {
                return;
            }

            Vector2 direction = spring.Value / length;
            spring.Value = direction * room;
            spring.Velocity -= direction * Mathf.Max(Vector2.Dot(spring.Velocity, direction), 0f);
        }
    }
}
