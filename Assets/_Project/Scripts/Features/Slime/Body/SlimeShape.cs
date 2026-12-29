using UnityEngine;

namespace Slimes
{
    /// <summary>One slime model with its four levels of detail.</summary>
    [CreateAssetMenu(menuName = "Slime/Shape", fileName = "SlimeShape")]
    public sealed class SlimeShape : ScriptableObject
    {
        /// <summary>Must match the tips in SlimeDeformation.hlsl.</summary>
        public const int MaxTips = 2;

        [SerializeField] private Mesh _high;
        [SerializeField] private Mesh _medium;
        [SerializeField] private Mesh _low;
        [SerializeField] private Mesh _minimal;
        [Tooltip("Ends of curl, ears or bobble on the undeformed mesh. With two tips, the first is the one on the +X side.")]
        [SerializeField] private Vector3[] _tips = System.Array.Empty<Vector3>();
        [SerializeField, Min(0.01f)] private float _tipRadius = 0.09f;
        [Tooltip("Height where the tips begin to bend. Just above the head, so the head itself stays put.")]
        [SerializeField, Range(0.6f, 1.05f)] private float _tipBase = 0.85f;

        [Tooltip("Height of the body without curl, ears or bobble. Other slimes rest on it there.")]
        [SerializeField, Range(0.5f, 1.05f)] private float _bodyTop = 0.9f;
        [Tooltip("How far from the middle the top is level. Whatever rests on it within this radius does not slide off.")]
        [SerializeField, Range(0f, 0.5f)] private float _levelTop = 0.15f;

        public float BodyTop => _bodyTop;
        public float LevelTop => _levelTop;
        public int TipCount => Mathf.Min(_tips.Length, MaxTips);
        public float TipRadius => _tipRadius;
        public float TipBase => _tipBase;

        /// <summary>Rest position of a tip in object space at scale 1. Valid below <see cref="TipCount"/>.</summary>
        public Vector3 GetTip(int index)
        {
            return _tips[index];
        }

        /// <summary>Mesh for a quality tier. Without a minimal mesh the low one is used.</summary>
        public Mesh GetMesh(SlimeQuality quality)
        {
            switch (quality)
            {
                case SlimeQuality.High: return _high;
                case SlimeQuality.Medium: return _medium;
                case SlimeQuality.Minimal: return _minimal != null ? _minimal : _low;
                default: return _low;
            }
        }
    }
}
