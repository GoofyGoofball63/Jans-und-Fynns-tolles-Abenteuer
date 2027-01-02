using UnityEngine;

namespace Laboratory
{
    /// <summary>
    /// The wind outside: calm most of the time, with a gust now and then. Tells the plant shader how to sway, lets the clouds
    /// drift and sends streaks and leaves through the air near the camera.
    /// </summary>
    public sealed class Wind : MonoBehaviour
    {
        private const float SkyHeight = 80f;
        private const float EffectSpeed = 7f;
        private const float EffectFlight = 14f;
        private static readonly int WindId = Shader.PropertyToID("_MapWind");
        private static readonly int ReachId = Shader.PropertyToID("_MapWindReach");

        [Tooltip("Where the wind blows to, in degrees around the vertical axis.")]
        [SerializeField, Range(0f, 360f)] private float _direction = 65f;
        [SerializeField, Range(0f, 1f)] private float _calm = 0.3f;
        [SerializeField, Range(0f, 1f)] private float _gust = 1f;
        [Tooltip("Average seconds from one gust to the next.")]
        [SerializeField, Min(1f)] private float _gustInterval = 14f;
        [Tooltip("Seconds between two streaks, in calm air and in a gust.")]
        [SerializeField] private Vector2 _streakInterval = new Vector2(7f, 0.9f);
        [SerializeField] private ParticleSystem _streaks;
        [SerializeField] private ParticleSystem _leaves;
        [Tooltip("Turns slowly around the valley.")]
        [SerializeField] private Transform _clouds;
        [SerializeField] private float _cloudSpeed = 0.25f;

        private Camera _viewer;
        private float _reach;
        private float _clock;
        private float _untilStreak;

        /// <summary>Metres around the camera in which plants move and effects appear. 0 stops everything.</summary>
        public float Reach
        {
            get => _reach;
            set
            {
                _reach = Mathf.Max(0f, value);
                Shader.SetGlobalFloat(ReachId, _reach);
            }
        }

        /// <summary>Strength of the wind right now, from 0 to 1.</summary>
        public float Strength { get; private set; }

        private Vector3 Heading => Quaternion.Euler(0f, _direction, 0f) * Vector3.forward;

        /// <summary>Stops all plants, so nothing keeps leaning in the next scene.</summary>
        private void OnDisable()
        {
            Shader.SetGlobalVector(WindId, Vector4.zero);
        }

        /// <summary>Lets the wind rise and fall and passes it on.</summary>
        private void Update()
        {
            if (_reach <= 0f)
            {
                return;
            }

            Advance(Time.deltaTime);
            if (_clouds != null)
            {
                _clouds.Rotate(0f, _cloudSpeed * Time.deltaTime, 0f);
            }

            _untilStreak -= Time.deltaTime;
            if (_untilStreak <= 0f)
            {
                _untilStreak = Mathf.Lerp(_streakInterval.x, _streakInterval.y, Strength) * Random.Range(0.6f, 1.4f);
                SendStreak();
            }
        }

        /// <summary>Moves the wind on by some seconds. The plants move faster in a gust, without jumping.</summary>
        private void Advance(float seconds)
        {
            float gust = Mathf.PerlinNoise(Time.time * 2f / _gustInterval, 0.5f);
            Strength = Mathf.Lerp(_calm, _gust, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.75f, gust)));
            _clock += seconds * Mathf.Lerp(0.7f, 1.6f, Strength);
            Vector3 heading = Heading;
            Shader.SetGlobalVector(WindId, new Vector4(heading.x, heading.z, Strength, _clock));
        }

        /// <summary>One streak with a few leaves, somewhere near the camera but never through a wall or inside a building.</summary>
        private void SendStreak()
        {
            if (_viewer == null)
            {
                _viewer = Camera.main;
            }

            if (_viewer == null || _streaks == null || _leaves == null)
            {
                return;
            }

            Transform eye = _viewer.transform;
            Vector3 ahead = Quaternion.Euler(0f, eye.eulerAngles.y + Random.Range(-50f, 50f), 0f) * Vector3.forward;
            Vector3 start = eye.position + ahead * Random.Range(6f, Mathf.Clamp(_reach, 8f, 30f)) - Heading * (EffectFlight * 0.5f);
            // From the sky downwards this finds the ground or a roof, but never the inside of a building.
            if (!Physics.Raycast(new Vector3(start.x, SkyHeight, start.z), Vector3.down, out RaycastHit ground, SkyHeight * 2f, ~0, QueryTriggerInteraction.Ignore))
            {
                return;
            }

            start.y = ground.point.y + Random.Range(1f, 4f);
            if (Physics.Linecast(start, start + Heading * EffectFlight, ~0, QueryTriggerInteraction.Ignore))
            {
                return;
            }

            _streaks.Emit(new ParticleSystem.EmitParams { position = start, velocity = Heading * EffectSpeed }, 1);
            int leaves = Random.Range(0, 4);
            for (var i = 0; i < leaves; i++)
            {
                Vector3 offset = Random.insideUnitSphere;
                _leaves.Emit(new ParticleSystem.EmitParams { position = start + offset, velocity = Heading * (EffectSpeed * Random.Range(0.4f, 0.7f)) + offset }, 1);
            }
        }
    }
}
