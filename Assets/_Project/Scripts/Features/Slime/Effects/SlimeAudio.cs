using UnityEngine;

namespace Slimes
{
    /// <summary>
    /// Plays the sounds of all slimes of a world with a few shared audio sources, so a thousand slimes
    /// do not need a thousand sources. Large slimes sound lower, hard impacts louder.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SlimeWorld))]
    public sealed class SlimeAudio : MonoBehaviour
    {
        private const int KindCount = (int)SlimeImpactKind.Kneaded + 1;
        // Many slimes landing at once should sound like many, not like one loud click.
        private const float MinInterval = 0.035f;
        private const float SqueezeInterval = 0.45f;
        private const float KneadInterval = 0.22f;
        private const float StompStrength = 1.6f;
        private const float QuietestAudible = 0.03f;

        [Tooltip("For all slimes that have no own set. Empty is allowed and silent.")]
        [SerializeField] private SlimeSoundSet _sounds;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.7f;
        [Tooltip("Random pitch change in both directions.")]
        [SerializeField, Range(0f, 0.3f)] private float _pitchVariation = 0.08f;
        [Tooltip("Sounds that can overlap.")]
        [SerializeField, Range(1, 32)] private int _voices = 12;
        [SerializeField, Min(1f)] private float _range = 14f;

        private readonly float[] _nextTime = new float[KindCount];
        private SlimeWorld _world;
        private AudioSource[] _sources;
        private int _next;

        /// <summary>Creates a fixed set of voices, so playing a sound does not create objects.</summary>
        private void Awake()
        {
            _world = GetComponent<SlimeWorld>();
            _sources = new AudioSource[_voices];
            for (var i = 0; i < _voices; i++)
            {
                var voice = new GameObject("Slime Voice");
                voice.transform.SetParent(transform, false);
                AudioSource source = voice.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.dopplerLevel = 0f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 1.5f;
                source.maxDistance = _range;
                source.priority = 160;
                _sources[i] = source;
            }
        }

        /// <summary>Starts listening to the events of all slimes.</summary>
        private void OnEnable()
        {
            _world.Impact += OnImpact;
        }

        /// <summary>Stops listening. Sounds that are already playing end normally.</summary>
        private void OnDisable()
        {
            _world.Impact -= OnImpact;
        }

        /// <summary>Plays the matching sound. Quiet, distant and too frequent events are skipped.</summary>
        private void OnImpact(SlimeImpact impact)
        {
            SlimeImpactKind kind = impact.Kind;
            float loudness = LoudnessOf(impact);
            if (kind == SlimeImpactKind.Poked && impact.Strength > StompStrength)
            {
                kind = SlimeImpactKind.Landed;
            }

            Camera viewer = _world.Viewer;
            if (loudness < QuietestAudible || Time.time < _nextTime[(int)kind]
                || (viewer != null && (viewer.transform.position - impact.Point).sqrMagnitude > _range * _range))
            {
                return;
            }

            SlimeSoundSet sounds = impact.Body.Sounds != null ? impact.Body.Sounds : _sounds;
            AudioClip clip = sounds != null ? sounds.Pick(kind) : null;
            if (clip == null)
            {
                return;
            }

            _nextTime[(int)kind] = Time.time + IntervalOf(kind);
            float size = Mathf.Clamp(impact.Body.Scale, 0.2f, 3f);
            // Firm slime rings a little higher than runny slime.
            float firmness = Mathf.Lerp(0.88f, 1.12f, impact.Body.Properties.Firmness);
            AudioSource source = _sources[_next];
            _next = (_next + 1) % _sources.Length;
            source.transform.position = impact.Point;
            source.pitch = Mathf.Pow(size, -0.35f) * firmness * sounds.Pitch * Random.Range(1f - _pitchVariation, 1f + _pitchVariation);
            source.volume = Mathf.Clamp01(loudness * _volume * sounds.Volume);
            source.clip = clip;
            source.Play();
        }

        /// <summary>Shortest time between two sounds of the same kind. Long squelches must not pile up.</summary>
        private static float IntervalOf(SlimeImpactKind kind)
        {
            switch (kind)
            {
                case SlimeImpactKind.Squeezed: return SqueezeInterval;
                case SlimeImpactKind.Kneaded: return KneadInterval;
                default: return MinInterval;
            }
        }

        /// <summary>Loudness of an event from 0 to 1. The strength has a different meaning for each kind.</summary>
        private static float LoudnessOf(in SlimeImpact impact)
        {
            switch (impact.Kind)
            {
                case SlimeImpactKind.Landed: return Mathf.InverseLerp(0.8f, 6f, impact.Strength);
                case SlimeImpactKind.Bumped: return Mathf.InverseLerp(0.7f, 4.5f, impact.Strength) * 0.8f;
                case SlimeImpactKind.Launched: return 0.55f;
                case SlimeImpactKind.Squeezed: return 0.45f;
                case SlimeImpactKind.Torn: return 0.6f;
                case SlimeImpactKind.Merged: return 0.5f;
                case SlimeImpactKind.Grabbed: return 0.45f;
                case SlimeImpactKind.Released: return Mathf.Clamp01(impact.Strength) * 0.9f;
                default: return Mathf.Clamp(impact.Strength * 0.6f, 0.3f, 1f);
            }
        }
    }
}
