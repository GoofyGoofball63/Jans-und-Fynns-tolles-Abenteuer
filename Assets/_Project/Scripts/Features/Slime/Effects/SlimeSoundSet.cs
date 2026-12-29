using System;
using UnityEngine;

namespace Slimes
{
    /// <summary>
    /// Sounds of one kind of slime. Every list may be empty or have gaps; what is missing simply stays silent.
    /// </summary>
    [CreateAssetMenu(menuName = "Slime/Sound Set", fileName = "SlimeSoundSet")]
    public sealed class SlimeSoundSet : ScriptableObject
    {
        [Tooltip("1 is normal. Lower sounds heavier, higher sounds lighter.")]
        [SerializeField, Range(0.5f, 2f)] private float _pitch = 1f;
        [SerializeField, Range(0f, 2f)] private float _volume = 1f;

        [Header("Physics")]
        [SerializeField] private AudioClip[] _land = Array.Empty<AudioClip>();
        [Tooltip("Slimes bouncing against each other.")]
        [SerializeField] private AudioClip[] _bump = Array.Empty<AudioClip>();
        [Tooltip("Takes off or is thrown.")]
        [SerializeField] private AudioClip[] _jump = Array.Empty<AudioClip>();
        [SerializeField] private AudioClip[] _squeeze = Array.Empty<AudioClip>();
        [Tooltip("Stuck slimes coming apart.")]
        [SerializeField] private AudioClip[] _tear = Array.Empty<AudioClip>();

        [Header("Touch")]
        [SerializeField] private AudioClip[] _poke = Array.Empty<AudioClip>();
        [Tooltip("Curl, ears and bobble of living slimes.")]
        [SerializeField] private AudioClip[] _tip = Array.Empty<AudioClip>();
        [SerializeField] private AudioClip[] _grab = Array.Empty<AudioClip>();
        [Tooltip("Snapping back after being pulled.")]
        [SerializeField] private AudioClip[] _release = Array.Empty<AudioClip>();

        public float Pitch => _pitch;
        public float Volume => _volume;

        /// <summary>Picks a sound for an event.</summary>
        /// <returns>A random clip, or null if there is none for this.</returns>
        public AudioClip Pick(SlimeImpactKind kind)
        {
            AudioClip[] clips = ClipsFor(kind);
            if (clips == null || clips.Length == 0)
            {
                return null;
            }

            // Steps over empty slots instead of giving up on them.
            int start = UnityEngine.Random.Range(0, clips.Length);
            for (var i = 0; i < clips.Length; i++)
            {
                AudioClip clip = clips[(start + i) % clips.Length];
                if (clip != null)
                {
                    return clip;
                }
            }

            return null;
        }

        /// <summary>Sounds assigned to an event. Some events share theirs.</summary>
        private AudioClip[] ClipsFor(SlimeImpactKind kind)
        {
            switch (kind)
            {
                case SlimeImpactKind.Landed: return _land;
                case SlimeImpactKind.Bumped: return _bump;
                case SlimeImpactKind.Launched: return _jump;
                case SlimeImpactKind.Squeezed:
                case SlimeImpactKind.Kneaded:
                case SlimeImpactKind.Merged: return _squeeze;
                case SlimeImpactKind.Torn: return _tear;
                case SlimeImpactKind.Poked: return _poke;
                case SlimeImpactKind.TipFlicked: return _tip;
                case SlimeImpactKind.Grabbed: return _grab;
                case SlimeImpactKind.Released: return _release;
                default: return null;
            }
        }
    }
}
