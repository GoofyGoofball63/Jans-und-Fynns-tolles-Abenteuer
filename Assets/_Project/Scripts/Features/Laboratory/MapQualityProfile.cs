using System;
using Slimes;
using UnityEngine;

namespace Laboratory
{
    /// <summary>Shared, read-only description of what each quality mode shows of the surroundings.</summary>
    [CreateAssetMenu(menuName = "Laboratory/Map Quality Profile", fileName = "MapQualityProfile")]
    public sealed class MapQualityProfile : ScriptableObject
    {
        [Serializable]
        public sealed class Tier
        {
            [Tooltip("Share of all grass and flowers that is drawn.")]
            [SerializeField, Range(0f, 1f)] private float _grassDensity = 1f;
            [Tooltip("Metres up to which grass is drawn.")]
            [SerializeField, Min(0f)] private float _grassDistance = 45f;
            [Tooltip("Metres up to which plants move in the wind. 0 turns off all animations of the map.")]
            [SerializeField, Min(0f)] private float _windDistance = 35f;
            [Tooltip("How much further or closer trees switch to their simple model. 1 is the project default.")]
            [SerializeField, Range(0.1f, 4f)] private float _modelDistance = 1f;
            [Tooltip("0 shows textures in full size, 1 in half and 2 in a quarter of it.")]
            [SerializeField, Range(0, 3)] private int _textureReduction;

            [Tooltip("How many spots of grass can be pressed down by slimes and players at the same time.")]
            [SerializeField, Range(0, GrassPresser.MaxSpots)] private int _pressedSpots = GrassPresser.MaxSpots;

            public float GrassDensity => _grassDensity;
            public float GrassDistance => _grassDistance;
            public float WindDistance => _windDistance;
            public float ModelDistance => _modelDistance;
            public int TextureReduction => _textureReduction;
            public int PressedSpots => _pressedSpots;
        }

        [SerializeField] private Tier _automatic;
        [SerializeField] private Tier _high;
        [SerializeField] private Tier _medium;
        [SerializeField] private Tier _low;

        /// <summary>Settings of a mode. The modes are the same as those of the slimes.</summary>
        public Tier Get(SlimeQualityMode mode)
        {
            switch (mode)
            {
                case SlimeQualityMode.High: return _high;
                case SlimeQualityMode.Medium: return _medium;
                case SlimeQualityMode.Low: return _low;
                default: return _automatic;
            }
        }
    }
}
