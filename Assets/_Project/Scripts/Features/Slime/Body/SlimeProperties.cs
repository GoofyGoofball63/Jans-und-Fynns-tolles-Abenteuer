using System;
using UnityEngine;

namespace Slimes
{
    /// <summary>What a slime is made of. The result of a mixture; physics, look and sound follow from it.</summary>
    [Serializable]
    public struct SlimeProperties
    {
        // Edge length factor of a slime with volume 1: about 60 cm wide.
        private const float UnitScale = 0.5f;

        [Tooltip("0 runs like thin gel, 1 is firm rubber.")]
        [Range(0f, 1f)] public float Firmness;
        [Tooltip("How strongly it clings to other slimes and surfaces.")]
        [Range(0f, 1f)] public float Stickiness;
        [Tooltip("0 is cloudy foam, 1 is clear gel.")]
        [Range(0f, 1f)] public float Clarity;
        [Tooltip("Amount of slime. 1 is about 60 cm wide.")]
        [Range(0.1f, 8f)] public float Volume;
        public Color Color;

        public static SlimeProperties Default => new SlimeProperties
        {
            Firmness = 0.5f,
            Stickiness = 0.4f,
            Clarity = 0.5f,
            Volume = 1f,
            Color = new Color(0.55f, 0.92f, 0.80f)
        };

        /// <summary>Uniform transform scale for the volume.</summary>
        public float Scale => UnitScale * Mathf.Pow(Mathf.Max(Volume, 0.01f), 1f / 3f);

        /// <summary>Mixture of two slimes. The volume stays that of the first.</summary>
        /// <param name="share">0 is only the first, 1 only the second.</param>
        public static SlimeProperties Blend(in SlimeProperties first, in SlimeProperties second, float share)
        {
            return new SlimeProperties
            {
                Firmness = Mathf.Lerp(first.Firmness, second.Firmness, share),
                Stickiness = Mathf.Lerp(first.Stickiness, second.Stickiness, share),
                Clarity = Mathf.Lerp(first.Clarity, second.Clarity, share),
                Volume = first.Volume,
                Color = Color.Lerp(first.Color, second.Color, share)
            };
        }

        /// <summary>Volume of a slime with the given scale. Reverse of <see cref="Scale"/>.</summary>
        public static float VolumeForScale(float scale)
        {
            float relative = scale / UnitScale;
            return relative * relative * relative;
        }
    }

    /// <summary>The three shades the gel shader needs.</summary>
    [Serializable]
    public struct SlimePalette
    {
        public Color Body;
        [Tooltip("Foot and core. Works best darker and shifted in hue.")]
        public Color Deep;
        [Tooltip("Tip, rim and light shining through. Works best lighter.")]
        public Color Glow;

        /// <summary>Mixes two palettes. A share of 0 gives the first, 1 the second.</summary>
        public static SlimePalette Blend(in SlimePalette first, in SlimePalette second, float share)
        {
            return new SlimePalette
            {
                Body = Color.Lerp(first.Body, second.Body, share),
                Deep = Color.Lerp(first.Deep, second.Deep, share),
                Glow = Color.Lerp(first.Glow, second.Glow, share)
            };
        }

        /// <summary>Derives matching deep and glow colours from a body colour by shifting its hue slightly.</summary>
        public static SlimePalette FromColor(Color body)
        {
            Color.RGBToHSV(body, out float hue, out float saturation, out float value);
            return new SlimePalette
            {
                Body = body,
                Deep = Color.HSVToRGB(Mathf.Repeat(hue + 0.06f, 1f), Mathf.Clamp01(saturation * 1.25f + 0.08f), value * 0.78f),
                Glow = Color.HSVToRGB(Mathf.Repeat(hue - 0.05f, 1f), saturation * 0.5f, Mathf.Lerp(value, 1f, 0.8f))
            };
        }
    }
}
