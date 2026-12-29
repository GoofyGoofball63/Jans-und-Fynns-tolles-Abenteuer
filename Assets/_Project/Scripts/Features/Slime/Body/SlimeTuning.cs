using System;
using UnityEngine;

namespace Slimes
{
    /// <summary>Numbers of the soft body physics that are shared by all slimes. Lengths are relative to a slime of scale 1.</summary>
    [Serializable]
    public struct SlimeForces
    {
        [Tooltip("Push per overlap between slimes, for medium firmness.")]
        [Min(0f)] public float Stiffness;
        [Tooltip("Slows slimes down while they press together. Lower lets them bounce apart.")]
        [Min(0f)] public float Damping;
        [Tooltip("How quickly the foot takes on the speed of the floor.")]
        [Min(0f)] public float Grip;
        [Tooltip("Strongest acceleration the floor can pass on, in m/s per second. Lower makes slimes slip on a starting belt.")]
        [Min(0f)] public float MaxGrip;
        [Tooltip("Extra gravity in the air, as a multiple of normal gravity. Makes falling slime feel heavy.")]
        [Range(0f, 2f)] public float AirWeight;
        [Tooltip("Share of the falling speed a firm slime keeps when it bounces.")]
        [Range(0f, 0.8f)] public float Bounce;
        [Tooltip("Seconds until two fully sticky slimes are firmly connected.")]
        [Min(0.05f)] public float BondTime;
        [Tooltip("Pull of a fully grown bridge between two slimes.")]
        [Min(0f)] public float BondPull;
        [Tooltip("How far a bridge stretches before it tears, relative to the distance at rest.")]
        [Range(0f, 1.5f)] public float BondReach;

        public static SlimeForces Default => new SlimeForces
        {
            Stiffness = 120f,
            Damping = 5f,
            Grip = 9f,
            MaxGrip = 13f,
            AirWeight = 0.6f,
            Bounce = 0.42f,
            BondTime = 1.2f,
            BondPull = 60f,
            BondReach = 0.55f
        };
    }

    /// <summary>Feel and quality settings shared by all slimes of a <see cref="SlimeWorld"/>.</summary>
    [CreateAssetMenu(menuName = "Slime/Tuning", fileName = "SlimeTuning")]
    public sealed class SlimeTuning : ScriptableObject
    {
        [SerializeField] private SlimeQualityProfile _quality;
        [SerializeField] private SlimeForces _forces = SlimeForces.Default;
        [Tooltip("For medium firmness. Softer slimes swing slower and further, firmer ones faster and less.")]
        [SerializeField] private SlimeJiggleSettings _jiggle = new SlimeJiggleSettings();

        [Header("Merging of ordinary slime")]
        [Tooltip("Seconds a connected slime needs to flow into its larger neighbour.")]
        [SerializeField, Min(0.1f)] private float _mergeTime = 1.6f;
        [Tooltip("Slimes only stay stuck together if the result would be larger than this.")]
        [SerializeField, Min(0.1f)] private float _maxMergedVolume = 8f;
        [Tooltip("Volume that comes off when someone pulls at merged slime. 1 is about 60 cm wide.")]
        [SerializeField, Min(0.05f)] private float _handful = 0.4f;
        [Tooltip("Slime up to this volume can be carried as a whole, no matter how it came about. From more only a handful comes off.")]
        [SerializeField, Min(0.1f)] private float _maxLiftedVolume = 1.75f;

        public SlimeQualityProfile Quality => _quality;
        public SlimeForces Forces => _forces;
        public SlimeJiggleSettings Jiggle => _jiggle;
        public float MergeTime => _mergeTime;
        public float MaxMergedVolume => _maxMergedVolume;
        public float Handful => _handful;
        public float MaxLiftedVolume => _maxLiftedVolume;
    }
}
