using UnityEngine;

namespace Slimes
{
    /// <summary>
    /// Turns a <see cref="SlimeBody"/> into a creature: it walks, jumps, breathes and wobbles. All physics
    /// stay in the body; this only says where the slime wants to go. Commands come from
    /// <see cref="SlimeBrain"/> or from game code.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(10)]
    [RequireComponent(typeof(SlimeBody))]
    public sealed class LivingSlime : MonoBehaviour
    {
        // All idle motion repeats after this phase, which keeps the float precise on long sessions.
        private const float PhaseLength = 200f * Mathf.PI;
        private const float StretchShareOfWindup = 0.36f;
        private const float WobbleDepth = 0.0055f;
        private const float AirGravityFactor = 1.6f;

        [Header("Movement")]
        [SerializeField, Min(0f)] private float _walkSpeed = 1.7f;
        [SerializeField, Min(0f)] private float _runSpeed = 4.2f;
        [SerializeField, Min(0f)] private float _turnSpeed = 420f;
        [Tooltip("Slimes pull themselves forward in surges. 0 glides evenly.")]
        [SerializeField, Range(0f, 0.9f)] private float _surge = 0.5f;
        [Tooltip("Surges per second at walking speed.")]
        [SerializeField, Min(0f)] private float _surgeRate = 1.7f;
        [Tooltip("Squash and stretch in rhythm with each surge.")]
        [SerializeField, Range(0f, 0.2f)] private float _surgeSquash = 0.085f;

        [Header("Jump")]
        [SerializeField, Min(0f)] private float _jumpHeight = 1f;
        [Tooltip("Crouching and stretching before leaving the floor, in seconds.")]
        [SerializeField, Range(0f, 0.4f)] private float _jumpWindup = 0.2f;
        [SerializeField, Range(0f, 0.4f)] private float _crouch = 0.22f;

        [Header("Idle")]
        [SerializeField, Range(0f, 0.08f)] private float _breathDepth = 0.026f;
        [SerializeField, Range(0.2f, 4f)] private float _idleSpeed = 1f;

        private SlimeFace _face;
        private SlimeTips _tips;
        private Vector3 _move;
        private bool _run;
        private float _windup = -1f;
        private float _surgePhase;
        private float _phase;
        private bool _stretched;

        public SlimeBody Body { get; private set; }
        public bool IsWindingUp => _windup >= 0f;

        /// <summary>Speed along the floor in relation to walking speed.</summary>
        public float Pace
        {
            get
            {
                Vector3 velocity = Body.Velocity;
                velocity.y = 0f;
                return velocity.magnitude / Mathf.Max(_walkSpeed, 0.01f);
            }
        }

        /// <summary>Finds the optional parts, gives each slime its own breathing rhythm and excludes it from merging.</summary>
        private void Awake()
        {
            Body = GetComponent<SlimeBody>();
            TryGetComponent(out _face);
            TryGetComponent(out _tips);
            _phase = Random.Range(0f, PhaseLength);
            // Creatures stay themselves: they press against each other like balloons.
            Body.Merges = false;
        }

        /// <summary>Stops walking and jumping, and hides the face.</summary>
        private void OnDisable()
        {
            _windup = -1f;
            _move = Vector3.zero;
            Body.Drive = Vector3.zero;
            Body.Face = default;
        }

        /// <summary>Prepares jumps, and pushes the slime forward in waves while turning it towards its goal.</summary>
        private void FixedUpdate()
        {
            float deltaTime = Time.fixedDeltaTime;
            if (IsWindingUp)
            {
                PrepareTakeOff(deltaTime);
            }

            Vector3 drive = Vector3.zero;
            float effort = _move.magnitude;
            if (effort > 0.01f && !Body.IsHeld)
            {
                float speed = _run ? _runSpeed : _walkSpeed;
                _surgePhase = Mathf.Repeat(_surgePhase + deltaTime * _surgeRate * (_run ? 1.5f : 1f) * 2f * Mathf.PI, 2f * Mathf.PI);
                speed *= 1f + Mathf.Sin(_surgePhase) * _surge * (_run ? 0.45f : 1f);
                drive = _move * (IsWindingUp ? speed * 0.6f : speed);

                Quaternion heading = Quaternion.LookRotation(_move, Vector3.up);
                Body.Rigidbody.MoveRotation(Quaternion.RotateTowards(Body.Rigidbody.rotation, heading, _turnSpeed * deltaTime));
            }

            if (drive != Body.Drive)
            {
                Body.Drive = drive;
            }
        }

        /// <summary>Animates breathing, face and tips. The world poses the slime afterwards.</summary>
        private void LateUpdate()
        {
            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
            {
                return;
            }

            _phase = Mathf.Repeat(_phase + deltaTime * _idleSpeed, PhaseLength);
            float moving = Mathf.Clamp01(Body.IsGrounded ? Pace : 0f);
            SlimeFacePose pose = Body.Face;
            pose.Phase = _phase;
            pose.Wobble = WobbleDepth * (1f + moving * 0.5f);
            pose.Squash = PickSquash(moving);
            if (_face != null && _face.isActiveAndEnabled)
            {
                _face.Advance(ref pose, deltaTime);
            }

            if (_tips != null && _tips.isActiveAndEnabled)
            {
                _tips.Advance(ref pose, deltaTime);
            }

            Body.Face = pose;
        }

        /// <summary>Lets the slime walk.</summary>
        /// <param name="worldDirection">Desired direction; its length up to 1 scales the speed. Stays active until changed.</param>
        public void SetMove(Vector3 worldDirection, bool run = false)
        {
            worldDirection.y = 0f;
            _move = Vector3.ClampMagnitude(worldDirection, 1f);
            _run = run;
        }

        /// <summary>Crouches and then jumps. Take-off follows after a short windup.</summary>
        /// <returns>False in the air, in someone's hand or while already jumping.</returns>
        public bool Jump()
        {
            if (!Body.IsGrounded || Body.IsHeld || IsWindingUp)
            {
                return false;
            }

            _windup = _jumpWindup;
            _stretched = false;
            Body.AddSquash(-2.6f);
            return true;
        }

        /// <summary>First gather, then shoot up shortly before the foot leaves the floor.</summary>
        private void PrepareTakeOff(float deltaTime)
        {
            _windup -= deltaTime;
            if (!_stretched && _windup < _jumpWindup * StretchShareOfWindup)
            {
                _stretched = true;
                Body.AddSquash(2.4f);
            }

            if (_windup >= 0f || !Body.IsGrounded || Body.IsHeld)
            {
                return;
            }

            Vector3 velocity = Body.Velocity;
            velocity.y = Mathf.Sqrt(2f * -Physics.gravity.y * AirGravityFactor * _jumpHeight);
            Body.Launch(velocity);
        }

        /// <summary>Additional squash from the current movement: crouching for a jump, or breathing and surging forward.</summary>
        private float PickSquash(float moving)
        {
            if (IsWindingUp)
            {
                return _stretched ? _crouch : -_crouch;
            }

            float breath = (Mathf.Sin(_phase * 2.10f) + Mathf.Sin(_phase * 1.30f + 1f) * 0.35f) * _breathDepth;
            return breath + Mathf.Sin(_surgePhase) * _surgeSquash * moving;
        }
    }
}
