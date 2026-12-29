using System;
using UnityEngine;

namespace Slimes
{
    /// <summary>Shared, read-only description of what each quality tier costs and looks like.</summary>
    [CreateAssetMenu(menuName = "Slime/Quality Profile", fileName = "SlimeQualityProfile")]
    public sealed class SlimeQualityProfile : ScriptableObject
    {
        [Serializable]
        public sealed class Tier
        {
            [SerializeField] private Material _material;
            [Tooltip("Spring simulation steps per second.")]
            [SerializeField, Range(30, 240)] private int _simulationRate = 120;
            [Tooltip("1 updates every frame, 3 every third frame.")]
            [SerializeField, Range(1, 6)] private int _frameInterval = 1;
            [Tooltip("Idle wobble, impact ripples and dents. The Low shader ignores them.")]
            [SerializeField] private bool _surfaceDetail = true;
            [SerializeField] private bool _castShadows = true;
            [Tooltip("Camera distance, in slime heights, up to which this tier is used. The last tier has no limit.")]
            [SerializeField, Min(0f)] private float _maxDistance = 10f;
            [Tooltip("Most slimes on screen in this tier. The closest ones win, the others use the next tier.")]
            [SerializeField, Min(0)] private int _maxCount = 200;

            public Material Material => _material;
            public int SimulationRate => _simulationRate;
            public int FrameInterval => _frameInterval;
            public bool SurfaceDetail => _surfaceDetail;
            public bool CastShadows => _castShadows;
            public float MaxDistance => _maxDistance;
            public int MaxCount => _maxCount;
        }

        [SerializeField] private Tier _high;
        [SerializeField] private Tier _medium;
        [SerializeField] private Tier _low;
        [SerializeField] private Tier _minimal;

        /// <summary>Settings of a tier.</summary>
        public Tier Get(SlimeQuality quality)
        {
            switch (quality)
            {
                case SlimeQuality.High: return _high;
                case SlimeQuality.Medium: return _medium;
                case SlimeQuality.Minimal: return _minimal;
                default: return _low;
            }
        }
    }
}
