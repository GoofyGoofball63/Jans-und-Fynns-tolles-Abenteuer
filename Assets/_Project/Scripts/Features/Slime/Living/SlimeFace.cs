using UnityEngine;

namespace Slimes
{
    public enum SlimeExpression
    {
        Neutral,
        Happy,
        Sad,
        Angry,
        Surprised,
        Sleepy,
        Scared
    }

    /// <summary>
    /// Eyes and mouth of a living slime. Shows a lasting mood and short expressions on top of it, blinks,
    /// looks around and now and then yawns or winks.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SlimeBody))]
    public sealed class SlimeFace : MonoBehaviour
    {
        private const float CuddlePressure = 0.24f;
        private const float YawnDuration = 1.6f;
        private const float WinkDuration = 0.45f;

        // In the order of SlimeExpression.
        private static readonly Look[] Looks =
        {
            new Look { Smile = 1f, EyeSize = 1f, Blush = 1f },
            new Look { Smile = 1f, EyeSize = 1f, Blush = 1f, Happy = 1f, MouthOpen = 0.7f },
            new Look { Smile = -0.9f, EyeSize = 0.96f, Blush = 0.3f, LidTilt = -1.25f },
            new Look { Smile = -0.8f, EyeSize = 0.98f, Blush = 0.8f, LidTilt = 0.9f },
            new Look { Smile = 0.4f, EyeSize = 1.2f, Blush = 0.5f, MouthOpen = 0.85f },
            new Look { Smile = 0.5f, EyeSize = 0.98f, Blush = 0.6f, LidDrop = 0.8f },
            new Look { Smile = -0.6f, EyeSize = 1.12f, Blush = 0.15f, LidTilt = -0.5f, MouthOpen = 0.3f, Tremble = 1f }
        };

        [Tooltip("Lasting mood. A personality may set it.")]
        [SerializeField] private SlimeExpression _mood = SlimeExpression.Neutral;
        [SerializeField] private Vector2 _blinkInterval = new Vector2(1.8f, 4.6f);
        [Tooltip("Seconds between rare extras such as yawning or winking.")]
        [SerializeField] private Vector2 _extraInterval = new Vector2(9f, 24f);
        [Tooltip("Optional. Without a target the slime looks around on its own.")]
        [SerializeField] private Transform _lookTarget;

        private SlimeBody _body;
        private SlimeExpression _shown;
        private float _shownTime;
        private float _nextBlink;
        private float _blinkTime = 1f;
        private float _nextExtra;
        private float _yawnTime;
        private float _winkTime;
        private float _nextGlance;
        private Vector2 _glance;
        private float _squint;

        public SlimeExpression Mood
        {
            get => _mood;
            set => _mood = value;
        }

        /// <summary>What can be seen at the moment.</summary>
        public SlimeExpression Current => _shownTime > 0f ? _shown : _mood;

        public Transform LookTarget
        {
            get => _lookTarget;
            set => _lookTarget = value;
        }

        private struct Look
        {
            public float Smile;
            public float EyeSize;
            public float Blush;
            public float Happy;
            public float MouthOpen;
            public float LidTilt;
            public float LidDrop;
            public float Tremble;
        }

        /// <summary>Picks random times for the first blink, so slimes do not blink in step.</summary>
        private void Awake()
        {
            _body = GetComponent<SlimeBody>();
            _nextBlink = Random.Range(0.4f, _blinkInterval.y);
            _nextExtra = Random.Range(_extraInterval.x * 0.3f, _extraInterval.y);
        }

        /// <summary>Starts listening to the events of its slime.</summary>
        private void OnEnable()
        {
            _body.Impact += OnImpact;
        }

        /// <summary>Stops listening and hides the face.</summary>
        private void OnDisable()
        {
            _body.Impact -= OnImpact;
            SlimeFacePose pose = _body.Face;
            pose.Visible = 0f;
            _body.Face = pose;
        }

        /// <summary>Shows an expression for a while, then the mood returns.</summary>
        public void Show(SlimeExpression expression, float duration)
        {
            _shown = expression;
            _shownTime = duration;
            _yawnTime = 0f;
            _winkTime = 0f;
        }

        /// <summary>Yawns once.</summary>
        public void Yawn()
        {
            _yawnTime = YawnDuration;
        }

        /// <summary>Winks once with one eye.</summary>
        public void Wink()
        {
            _winkTime = WinkDuration;
        }

        /// <summary>Animates the face by one frame and writes it into the pose.</summary>
        internal void Advance(ref SlimeFacePose pose, float deltaTime)
        {
            _shownTime -= deltaTime;
            _yawnTime -= deltaTime;
            _winkTime -= deltaTime;
            _squint = Mathf.MoveTowards(_squint, 0f, deltaTime * 4.5f);
            if (_body.Pressure > CuddlePressure && _shownTime <= 0f && _mood != SlimeExpression.Angry)
            {
                // Slimes enjoy being squeezed.
                Show(SlimeExpression.Happy, 0.5f);
            }

            AdvanceExtras(deltaTime);
            Look look = Looks[(int)Current];
            bool airborne = !_body.IsGrounded && _body.Pressure <= 0f;
            float mouth = airborne ? Mathf.Max(look.MouthOpen, 0.9f) : look.MouthOpen;
            float yawn = _yawnTime > 0f ? Mathf.Sin(_yawnTime / YawnDuration * Mathf.PI) : 0f;
            float blink = Mathf.Max(AdvanceBlink(deltaTime), Mathf.Clamp01(Mathf.Max(_squint, yawn) * 1.6f));

            pose.Visible = 1f;
            pose.Wink = _winkTime > 0f;
            pose.Blink = Damp(pose.Blink, blink, 45f, deltaTime);
            pose.Happy = Damp(pose.Happy, look.Happy, 16f, deltaTime);
            pose.MouthOpen = Damp(pose.MouthOpen, Mathf.Max(mouth, yawn), 14f, deltaTime);
            pose.Smile = Damp(pose.Smile, Mathf.Lerp(look.Smile, 0f, yawn), 12f, deltaTime);
            pose.LidTilt = Damp(pose.LidTilt, look.LidTilt, 12f, deltaTime);
            pose.LidDrop = Damp(pose.LidDrop, look.LidDrop, 6f, deltaTime);
            pose.EyeSize = pose.EyeSize <= 0f ? look.EyeSize : Damp(pose.EyeSize, look.EyeSize, 14f, deltaTime);
            pose.Blush = Damp(pose.Blush, look.Blush, 5f, deltaTime);
            pose.Look = Vector2.Lerp(pose.Look, PickLook(airborne, deltaTime), 1f - Mathf.Exp(-9f * deltaTime));
            pose.Wobble += look.Tremble * 0.004f;
            pose.Look.x += look.Tremble * Mathf.Sin(Time.time * 38f) * 0.12f;
        }

        /// <summary>Squints when poked and at hard landings and bumps.</summary>
        private void OnImpact(SlimeImpact impact)
        {
            switch (impact.Kind)
            {
                case SlimeImpactKind.Poked:
                case SlimeImpactKind.Kneaded:
                    _squint = 1f;
                    break;
                case SlimeImpactKind.Landed:
                    _squint = Mathf.Max(_squint, Mathf.Clamp01(impact.Strength / 5f));
                    break;
                case SlimeImpactKind.Bumped:
                    _squint = Mathf.Max(_squint, Mathf.Clamp01(impact.Strength / 4f));
                    break;
            }
        }

        /// <summary>Counts down to the next blink. Returns 1 while the eyes should be closed, otherwise 0.</summary>
        private float AdvanceBlink(float deltaTime)
        {
            const float duration = 0.13f;
            _nextBlink -= deltaTime;
            if (_nextBlink <= 0f)
            {
                // Every now and then a quick double blink.
                _nextBlink = Random.value < 0.2f ? 0.24f : Random.Range(_blinkInterval.x, _blinkInterval.y);
                _blinkTime = 0f;
            }

            _blinkTime += deltaTime;
            return _blinkTime < duration ? 1f : 0f;
        }

        /// <summary>Shows a small extra from time to time that suits the mood, such as yawning or winking.</summary>
        private void AdvanceExtras(float deltaTime)
        {
            _nextExtra -= deltaTime;
            if (_nextExtra > 0f)
            {
                return;
            }

            _nextExtra = Random.Range(_extraInterval.x, _extraInterval.y);
            if (_shownTime > 0f || !_body.IsGrounded)
            {
                return;
            }

            switch (_mood)
            {
                case SlimeExpression.Sleepy:
                    Yawn();
                    break;
                case SlimeExpression.Neutral:
                case SlimeExpression.Happy:
                    if (Random.value < 0.5f)
                    {
                        Wink();
                    }
                    else
                    {
                        Show(SlimeExpression.Happy, 1.3f);
                    }

                    break;
            }
        }

        /// <summary>Direction of the eyes from -1 to 1: in the direction of flight, at the target, or somewhere at random.</summary>
        private Vector2 PickLook(bool airborne, float deltaTime)
        {
            if (airborne)
            {
                return new Vector2(0f, Mathf.Clamp(_body.Velocity.y * 0.2f, -1f, 0.8f));
            }

            if (_lookTarget != null)
            {
                Vector3 eyes = transform.TransformPoint(new Vector3(0f, 0.5f, 0.5f));
                Vector3 direction = transform.InverseTransformDirection(_lookTarget.position - eyes).normalized;
                if (direction.z > 0.1f)
                {
                    return new Vector2(Mathf.Clamp(-direction.x * 1.4f, -1f, 1f), Mathf.Clamp(direction.y * 1.4f, -1f, 1f));
                }
            }

            _nextGlance -= deltaTime;
            if (_nextGlance <= 0f)
            {
                _nextGlance = Random.Range(0.9f, 3f);
                bool ahead = Random.value < 0.4f;
                _glance = ahead ? Vector2.zero : new Vector2(Random.Range(-0.9f, 0.9f), Random.Range(-0.4f, 0.6f));
            }

            return _glance;
        }

        /// <summary>Approaches a target at the same pace for every frame rate.</summary>
        private static float Damp(float current, float target, float speed, float deltaTime)
        {
            return Mathf.Lerp(current, target, 1f - Mathf.Exp(-speed * deltaTime));
        }
    }
}
