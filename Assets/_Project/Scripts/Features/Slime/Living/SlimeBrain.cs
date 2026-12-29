using UnityEngine;

namespace Slimes
{
    /// <summary>
    /// Decides what a living slime does: stroll around its home, rest, come closer or keep away, react to
    /// being touched. The personality sets the odds. Without this component the slime waits for commands.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LivingSlime))]
    public sealed class SlimeBrain : MonoBehaviour
    {
        private const float ArriveDistance = 0.25f;
        private const float FollowDistance = 0.6f;
        private const float MaxWalkTime = 4f;
        private const float ReactionTime = 1.6f;
        // Ends earlier when it is let go.
        private const float HeldExpressionTime = 30f;
        private const float NoticedBump = 1f;
        private const float BumpReactionTime = 0.6f;

        [SerializeField] private SlimePersonality _personality;
        [Tooltip("Radius around its first position in which it strolls.")]
        [SerializeField, Min(0f)] private float _homeRadius = 3f;

        private SlimeBody _body;
        private LivingSlime _slime;
        private SlimeFace _face;
        private Vector3 _home;
        private Vector3 _destination;
        private Vector3 _reactionSource;
        private float _timer;
        private float _reaction;
        private bool _walking;
        private Transform _attention;

        /// <summary>Usually the player. The slime notices it, looks at it and reacts to its touch.</summary>
        public Transform Attention
        {
            get => _attention;
            set
            {
                LookAtAttention(false);
                _attention = value;
            }
        }

        /// <summary>Slimes gather around this while it is set, whatever their personality.</summary>
        public Transform Target { get; set; }

        public SlimePersonality Personality
        {
            get => _personality;
            set
            {
                _personality = value;
                ApplyMood();
            }
        }

        /// <summary>Finds the parts it controls. A face is optional.</summary>
        private void Awake()
        {
            _body = GetComponent<SlimeBody>();
            _slime = GetComponent<LivingSlime>();
            TryGetComponent(out _face);
        }

        /// <summary>Starts around the current position. The random delay keeps several slimes from moving in step.</summary>
        private void OnEnable()
        {
            _body.Impact += OnImpact;
            _home = transform.position;
            _walking = false;
            _timer = Random.Range(0f, 3f);
            ApplyMood();
        }

        /// <summary>Stops listening and stands still.</summary>
        private void OnDisable()
        {
            _body.Impact -= OnImpact;
            _slime.SetMove(Vector3.zero);
            LookAtAttention(false);
        }

        /// <summary>Decides what to do. Order: follow the target, finish a reaction, turn to somebody, stroll.</summary>
        private void Update()
        {
            if (_personality == null || _body.IsHeld)
            {
                return;
            }

            if (Target != null)
            {
                Follow(Target.position);
                return;
            }

            _reaction -= Time.deltaTime;
            if (_reaction > 0f)
            {
                return;
            }

            if (!Socialize())
            {
                Stroll();
            }
        }

        /// <summary>Shows the mood of the personality in the face.</summary>
        private void ApplyMood()
        {
            if (_face != null && _personality != null)
            {
                _face.Mood = _personality.Mood;
            }
        }

        /// <summary>Reacts to being grabbed, released, touched and bumped into.</summary>
        private void OnImpact(SlimeImpact impact)
        {
            if (_personality == null)
            {
                return;
            }

            if (impact.Kind == SlimeImpactKind.Grabbed)
            {
                Show(_personality.GrabExpression, HeldExpressionTime);
                _slime.SetMove(Vector3.zero);
            }
            else if (impact.Kind == SlimeImpactKind.Released)
            {
                Show(_personality.TouchExpression, ReactionTime);
                _home = transform.position;
            }
            else if (impact.Kind == SlimeImpactKind.Kneaded)
            {
                Show(_personality.TouchExpression, ReactionTime);
            }
            else if (impact.Kind == SlimeImpactKind.Poked || impact.Kind == SlimeImpactKind.TipFlicked)
            {
                Show(_personality.TouchExpression, ReactionTime);
                _reactionSource = Attention != null ? Attention.position : impact.Point;
                Respond();
            }
            else if (impact.Kind == SlimeImpactKind.Bumped && impact.Strength > NoticedBump && !_body.IsHeld)
            {
                Show(_personality.TouchExpression, BumpReactionTime);
                GiveWay();
            }
        }

        /// <summary>Whoever runs into somebody gives up on that way, rests briefly and then picks another one.</summary>
        private void GiveWay()
        {
            if (!_walking || Target != null)
            {
                return;
            }

            _walking = false;
            _timer = Random.Range(0.4f, 1.2f);
            _slime.SetMove(Vector3.zero);
        }

        /// <summary>Reacts to a touch in the way of its personality.</summary>
        private void Respond()
        {
            Vector3 away = transform.position - _reactionSource;
            away.y = 0f;
            _reaction = ReactionTime;
            switch (_personality.TouchResponse)
            {
                case SlimeTouchResponse.HopOnTheSpot:
                    _slime.SetMove(Vector3.zero);
                    _slime.Jump();
                    break;
                case SlimeTouchResponse.RunAway:
                    _slime.SetMove(away.normalized, true);
                    break;
                case SlimeTouchResponse.ShoveBack:
                    _slime.SetMove(-away.normalized, true);
                    _reaction = ReactionTime * 0.5f;
                    break;
                default:
                    _slime.SetMove(Vector3.zero);
                    break;
            }
        }

        /// <summary>Approaches the one who has its attention, or avoids them, depending on how sociable it is.</summary>
        /// <returns>True while busy with the one who has its attention.</returns>
        private bool Socialize()
        {
            if (Attention == null)
            {
                return false;
            }

            Vector3 way = Attention.position - transform.position;
            way.y = 0f;
            float distance = way.magnitude;
            bool noticed = distance <= _personality.NoticeDistance;
            LookAtAttention(noticed);
            float sociability = _personality.Sociability;
            if (!noticed || distance < 0.01f || Mathf.Approximately(sociability, 0f))
            {
                return false;
            }

            float comfort = _personality.NoticeDistance * Mathf.Lerp(0.95f, 0.35f, sociability * 0.5f + 0.5f);
            Vector3 direction = way / distance;
            bool closer = sociability > 0f && distance > comfort;
            bool away = sociability < 0f && distance < comfort;
            _slime.SetMove(closer ? direction * (_personality.Effort * sociability) : away ? direction * sociability : Vector3.zero);
            _walking = false;
            _timer = Mathf.Max(_timer, 0.5f);
            return true;
        }

        /// <summary>Follows the one it noticed with its eyes. A look target set by others stays untouched.</summary>
        private void LookAtAttention(bool noticed)
        {
            if (_face == null)
            {
                return;
            }

            if (noticed)
            {
                _face.LookTarget = _attention;
            }
            else if (_face.LookTarget == _attention)
            {
                _face.LookTarget = null;
            }
        }

        /// <summary>Walks after a target and stops shortly before it.</summary>
        private void Follow(Vector3 target)
        {
            Vector3 way = target - transform.position;
            way.y = 0f;
            _slime.SetMove(way.magnitude > FollowDistance ? way.normalized : Vector3.zero);
            // Once the target is gone, stroll from here.
            _home = transform.position;
            _walking = true;
            _timer = 0f;
        }

        /// <summary>Alternates between resting and walking to a random place near its home.</summary>
        private void Stroll()
        {
            _timer -= Time.deltaTime;
            if (!_walking)
            {
                if (_timer > 0f)
                {
                    _slime.SetMove(Vector3.zero);
                    return;
                }

                _walking = true;
                _timer = MaxWalkTime;
                Vector2 offset = Random.insideUnitCircle * _homeRadius;
                _destination = _home + new Vector3(offset.x, 0f, offset.y);
                if (Random.value < _personality.HopChance)
                {
                    _slime.Jump();
                }

                return;
            }

            Vector3 way = _destination - transform.position;
            way.y = 0f;
            if (_timer > 0f && way.magnitude > ArriveDistance)
            {
                _slime.SetMove(way.normalized * _personality.Effort);
                return;
            }

            _walking = false;
            _timer = Random.Range(_personality.Rest.x, _personality.Rest.y);
        }

        /// <summary>Shows an expression for some seconds, if there is a face.</summary>
        private void Show(SlimeExpression expression, float duration)
        {
            if (_face != null)
            {
                _face.Show(expression, duration);
            }
        }
    }
}
