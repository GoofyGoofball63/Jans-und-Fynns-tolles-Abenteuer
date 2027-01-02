using UnityEngine;

namespace Laboratory
{
    /// <summary>Where the plants of a <see cref="GrassField"/> grow. Kept out of the scene, which stays small that way.</summary>
    public sealed class GrassSpots : ScriptableObject
    {
        [Tooltip("Position in x, y and z, size in w. The order is random, so any first part is spread evenly.")]
        [SerializeField] private Vector4[] _spots = new Vector4[0];

        [Tooltip("Upward direction of the ground at every spot. Only x and z, y follows from them.")]
        [SerializeField] private Vector2[] _slopes = new Vector2[0];

        public Vector4[] Spots => _spots;
        public Vector2[] Slopes => _slopes;

        /// <summary>Replaces all spots. Both lists need the same length.</summary>
        public void Set(Vector4[] spots, Vector2[] slopes)
        {
            _spots = spots;
            _slopes = slopes;
        }
    }
}
