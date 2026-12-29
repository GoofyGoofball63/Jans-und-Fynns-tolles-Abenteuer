using System;
using System.Collections.Generic;
using UnityEngine;

namespace Slimes
{
    /// <summary>Something slime is mixed from, for example corn starch or shaving foam.</summary>
    [CreateAssetMenu(menuName = "Slime/Ingredient", fileName = "SlimeIngredient")]
    public sealed class SlimeIngredient : ScriptableObject
    {
        [Tooltip("Slime gained per portion. Volume 1 is a slime about 60 cm wide.")]
        [SerializeField, Min(0f)] private float _volume = 0.25f;
        [Tooltip("How strongly a portion decides about the properties below, compared to other ingredients.")]
        [SerializeField, Min(0f)] private float _influence = 1f;
        [SerializeField, Range(0f, 1f)] private float _firmness = 0.5f;
        [SerializeField, Range(0f, 1f)] private float _stickiness = 0.5f;
        [SerializeField, Range(0f, 1f)] private float _clarity = 0.5f;
        [SerializeField] private Color _color = Color.white;
        [Tooltip("0 leaves the colour to the other ingredients.")]
        [SerializeField, Min(0f)] private float _colorStrength = 1f;

        public float Volume => _volume;
        public float Influence => _influence;
        public float Firmness => _firmness;
        public float Stickiness => _stickiness;
        public float Clarity => _clarity;
        public Color Color => _color;
        public float ColorStrength => _colorStrength;
    }

    [Serializable]
    public struct SlimePortion
    {
        public SlimeIngredient Ingredient;
        [Min(0f)] public float Amount;
    }

    /// <summary>Turns ingredients into the properties of the finished slime.</summary>
    public static class SlimeMixture
    {
        /// <summary>Weighted average of all ingredients; the volume adds up.</summary>
        /// <returns>False if there is nothing to mix.</returns>
        public static bool TryMix(IReadOnlyList<SlimePortion> portions, out SlimeProperties result)
        {
            result = SlimeProperties.Default;
            float weight = 0f, colorWeight = 0f, volume = 0f, firmness = 0f, stickiness = 0f, clarity = 0f;
            Color color = Color.clear;
            for (var i = 0; i < portions.Count; i++)
            {
                SlimeIngredient ingredient = portions[i].Ingredient;
                float amount = portions[i].Amount;
                if (ingredient == null || amount <= 0f)
                {
                    continue;
                }

                float share = amount * ingredient.Influence;
                weight += share;
                volume += amount * ingredient.Volume;
                firmness += share * ingredient.Firmness;
                stickiness += share * ingredient.Stickiness;
                clarity += share * ingredient.Clarity;
                float tint = amount * ingredient.ColorStrength;
                colorWeight += tint;
                color += ingredient.Color * tint;
            }

            if (weight <= 0f || volume <= 0f)
            {
                return false;
            }

            result.Firmness = firmness / weight;
            result.Stickiness = stickiness / weight;
            result.Clarity = clarity / weight;
            result.Volume = volume;
            if (colorWeight > 0f)
            {
                result.Color = color / colorWeight;
                result.Color.a = 1f;
            }

            return true;
        }
    }
}
