using System;
using UnityEngine;

namespace Slimes
{
    /// <summary>Tuning for the jiggle springs. Lengths are relative to a slime of scale 1.</summary>
    [Serializable]
    public sealed class SlimeJiggleSettings
    {
        [Header("Sway: how the body trails behind its own movement")]
        [Tooltip("Oscillations per second at half height.")]
        [SerializeField, Range(1f, 6f)] private float _bodyFrequency = 2.9f;
        [SerializeField, Range(0.05f, 1f)] private float _bodyDamping = 0.27f;
        [Tooltip("Lower than the body frequency, so the tip arrives late.")]
        [SerializeField, Range(0.5f, 6f)] private float _tipFrequency = 2.1f;
        [SerializeField, Range(0.05f, 1f)] private float _tipDamping = 0.2f;
        [SerializeField, Range(0f, 2f)] private float _bodyInertia = 0.42f;
        [SerializeField, Range(0f, 2f)] private float _tipInertia = 0.95f;
        [Tooltip("How far the slime leans back per m/s of steady speed.")]
        [SerializeField, Range(0f, 0.1f)] private float _speedLean = 0.022f;
        [SerializeField, Range(0.05f, 0.5f)] private float _maxBodySway = 0.17f;
        [SerializeField, Range(0.05f, 0.8f)] private float _maxTipSway = 0.40f;

        [Header("Squash & Stretch")]
        [SerializeField, Range(1f, 8f)] private float _squashFrequency = 2.8f;
        [SerializeField, Range(0.05f, 1f)] private float _squashDamping = 0.23f;
        [Tooltip("The tip follows the squash of the base with this slower spring.")]
        [SerializeField, Range(1f, 8f)] private float _tipSquashFrequency = 2.3f;
        [Tooltip("Squash speed per m/s of vertical speed lost, for example on landing.")]
        [SerializeField, Range(0f, 3f)] private float _verticalInertia = 1.2f;
        [Tooltip("Stretch per m/s of steady vertical speed.")]
        [SerializeField, Range(0f, 0.1f)] private float _verticalSpeedStretch = 0.032f;
        [Tooltip("Stretch per m/s of steady horizontal speed.")]
        [SerializeField, Range(0f, 0.1f)] private float _speedStretch = 0.034f;
        [SerializeField, Range(0f, 2f)] private float _horizontalInertia = 0.35f;
        [SerializeField, Range(0.05f, 0.6f)] private float _maxSquash = 0.42f;
        [SerializeField, Range(0.05f, 0.6f)] private float _maxStretch = 0.34f;

        [Header("Twist")]
        [SerializeField, Range(0f, 1f)] private float _twistInertia = 0.45f;
        [SerializeField, Range(0f, 1.2f)] private float _maxTwist = 0.55f;

        [Header("Impacts")]
        [SerializeField, Range(1f, 10f)] private float _dentFrequency = 3.6f;
        [SerializeField, Range(0.05f, 1f)] private float _dentDamping = 0.24f;
        [SerializeField, Range(0f, 0.4f)] private float _maxDent = 0.2f;
        [SerializeField, Range(0f, 0.05f)] private float _maxRipple = 0.016f;
        [SerializeField, Range(0.5f, 8f)] private float _rippleDecay = 2.6f;

        /// <summary>Values for a slime of the given firmness. 0.5 gives exactly what is set here.</summary>
        public SlimeJiggleParams ToParams(float firmness)
        {
            float pace = Scale(firmness, 0.75f, 1.5f);
            float room = Scale(firmness, 1.25f, 0.65f);
            // Soft slime is a viscous mass: it moves far, but soon loses its swing.
            float loss = Scale(firmness, 1.8f, 0.85f);
            return new SlimeJiggleParams
            {
                BodyFrequency = _bodyFrequency * pace,
                BodyDamping = _bodyDamping * loss,
                TipFrequency = _tipFrequency * pace,
                TipDamping = _tipDamping * loss,
                BodyInertia = _bodyInertia,
                TipInertia = _tipInertia,
                SpeedLean = _speedLean,
                MaxBodySway = _maxBodySway * room,
                MaxTipSway = _maxTipSway * room,
                SquashFrequency = _squashFrequency * pace,
                SquashDamping = _squashDamping * loss,
                TipSquashFrequency = _tipSquashFrequency * pace,
                VerticalInertia = _verticalInertia,
                VerticalSpeedStretch = _verticalSpeedStretch,
                SpeedStretch = _speedStretch,
                HorizontalInertia = _horizontalInertia,
                MaxSquash = _maxSquash * room,
                MaxStretch = _maxStretch * room,
                TwistInertia = _twistInertia,
                MaxTwist = _maxTwist * room,
                DentFrequency = _dentFrequency * pace,
                DentDamping = _dentDamping * loss,
                MaxDent = _maxDent * room,
                MaxRipple = _maxRipple * room,
                RippleDecay = _rippleDecay
            };
        }

        /// <summary>Factor for a firmness: <paramref name="soft"/> at 0, exactly 1 at 0.5 and <paramref name="firm"/> at 1.</summary>
        private static float Scale(float firmness, float soft, float firm)
        {
            return firmness < 0.5f ? Mathf.Lerp(soft, 1f, firmness * 2f) : Mathf.Lerp(1f, firm, firmness * 2f - 1f);
        }
    }

    /// <summary>The settings as plain data for the jobs. Meaning of the values: see <see cref="SlimeJiggleSettings"/>.</summary>
    public struct SlimeJiggleParams
    {
        public float BodyFrequency;
        public float BodyDamping;
        public float TipFrequency;
        public float TipDamping;
        public float BodyInertia;
        public float TipInertia;
        public float SpeedLean;
        public float MaxBodySway;
        public float MaxTipSway;
        public float SquashFrequency;
        public float SquashDamping;
        public float TipSquashFrequency;
        public float VerticalInertia;
        public float VerticalSpeedStretch;
        public float SpeedStretch;
        public float HorizontalInertia;
        public float MaxSquash;
        public float MaxStretch;
        public float TwistInertia;
        public float MaxTwist;
        public float DentFrequency;
        public float DentDamping;
        public float MaxDent;
        public float MaxRipple;
        public float RippleDecay;
    }
}
