using Slimes;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Players
{
    /// <summary>
    /// The player in first person: walks, jumps and looks around, uses things, and pokes, carries, kneads, tears and throws
    /// slimes. In the editor and in development builds F switches to flying through walls.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        private const float MaxPitch = 85f;
        private const float PokeRange = 9f;
        private const float CarryDistance = 2f;
        private const float TakeUpRange = 4f;
        private const float UseRange = 3f;
        // Way of the hands per unit of mouse movement while kneading and pulling apart.
        private const float HandSpeed = 0.0018f;
        // Misses by up to 4 degrees still count.
        private const float AimTolerance = 0.07f;
        private const float AimInterval = 0.08f;
        private const float Gravity = 14f;
        private const float GroundingSpeed = 2f;
        private const float MinStompSpeed = 1.5f;
        private const float FlySpeed = 8f;
        private const float FastFlySpeed = 22f;

        [SerializeField] private SlimeWorld _world;
        [SerializeField] private Transform _head;
        [SerializeField] private float _walkSpeed = 3f;
        [SerializeField] private float _runSpeed = 5.5f;
        [SerializeField] private float _acceleration = 22f;
        [SerializeField] private float _lookSpeed = 0.09f;
        [SerializeField] private float _pokeStrength = 1.1f;
        [SerializeField] private float _throwSpeed = 8f;
        [SerializeField] private float _throwLift = 2f;
        [SerializeField] private float _jumpHeight = 1.1f;
        [Tooltip("Push on a slime per m/s of falling speed.")]
        [SerializeField] private float _stompStrength = 0.45f;
        [Tooltip("Share of the falling speed a slime gives back.")]
        [SerializeField, Range(0f, 0.9f)] private float _slimeBounce = 0.45f;

        private readonly SlimeHand _hand = new SlimeHand();
        private CharacterController _body;
        private Vector3 _velocity;
        private float _verticalVelocity;
        private float _pitch;
        private float _nextAim;
        private PlayerHints _hints;
        private bool _slimeInReach;
        private string _usePrompt;

        /// <summary>True while the mouse moves the view. Escape ends it, a click starts it again.</summary>
        public bool IsAiming { get; private set; }

        /// <summary>Whether there is a slime in the hand or anything to touch in front of the player.</summary>
        public bool HasTarget { get; private set; }

        /// <summary>What can be done right now and with which key. Empty if there is nothing.</summary>
        public string Hint
        {
            get
            {
                if (_hand.IsCarrying)
                {
                    return "Linke Maustaste  Kneten     Rechte Maustaste  Auseinanderziehen     E  Werfen     Q  Ablegen";
                }

                if (_usePrompt != null)
                {
                    return "E  " + _usePrompt;
                }

                return _slimeInReach ? "E  Aufheben     Linke Maustaste  Anstupsen, gedrückt: festhalten und ziehen" : string.Empty;
            }
        }

        /// <summary>True while flying through walls for testing.</summary>
        public bool IsFlying { get; private set; }

        /// <summary>Prepares hand and view. The view starts where the camera points in the scene.</summary>
        private void Awake()
        {
            _body = GetComponent<CharacterController>();
            _hints = GetComponent<PlayerHints>();
            _hand.Tolerance = AimTolerance;
            _hand.CarryDistance = CarryDistance;
            _pitch = Mathf.DeltaAngle(0f, _head.localEulerAngles.x);
        }

        /// <summary>Registers with the world, so slimes can let the player pass, and captures the mouse.</summary>
        private void OnEnable()
        {
            _world.AddPlayer(_body);
            Aim(true);
        }

        /// <summary>Releases mouse and slime and unregisters. The world may already be gone when the scene closes.</summary>
        private void OnDisable()
        {
            Aim(false);
            _hand.Drop();
            if (_world != null)
            {
                _world.RemovePlayer(_body);
            }
        }

        /// <summary>Handles mouse and keyboard. The slime in the hand follows last, once the new view is known.</summary>
        private void Update()
        {
            HandleMouse(Mouse.current);
            HandleCarrying(Keyboard.current);
            Move(Keyboard.current);
            _hand.Carry(new Pose(_head.position, _head.rotation), IsFlying ? _velocity : _body.velocity, Time.deltaTime);
        }

        /// <summary>Squashes a slime when jumping onto it. The slime throws the player back a little.</summary>
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            bool stomped = hit.normal.y > 0.5f && _verticalVelocity < -MinStompSpeed && !_body.isGrounded;
            if (!stomped || !hit.collider.TryGetComponent(out SlimeBody slime))
            {
                return;
            }

            float fallSpeed = -_verticalVelocity;
            slime.ApplyImpact(hit.point, Vector3.down * (fallSpeed * _stompStrength));
            _verticalVelocity = fallSpeed > MinStompSpeed * 2f ? fallSpeed * _slimeBounce : 0f;
        }

        /// <summary>Looks around, aims and controls the hand. After Escape the next click only returns to the game.</summary>
        private void HandleMouse(Mouse mouse)
        {
            if (mouse == null)
            {
                return;
            }

            bool clicked = mouse.leftButton.wasPressedThisFrame;
            if (!IsAiming)
            {
                _hand.StopWork();
                if (clicked)
                {
                    Aim(true);
                }

                return;
            }

            // Unity refuses to lock the cursor while the window has no focus, so every click tries again.
            if (clicked && Cursor.lockState != CursorLockMode.Locked)
            {
                Aim(true);
            }

            if (_hand.IsCarrying && WorkWithMouse(mouse))
            {
                return;
            }

            Vector2 look = mouse.delta.ReadValue() * _lookSpeed;
            _pitch = Mathf.Clamp(_pitch - look.y, -MaxPitch, MaxPitch);
            _head.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            transform.Rotate(0f, look.x, 0f);
            var ray = new Ray(_head.position, _head.forward);
            if (Time.time >= _nextAim)
            {
                _nextAim = Time.time + AimInterval;
                LookForTargets(ray);
            }

            if (_hand.IsCarrying)
            {
                return;
            }

            if (clicked)
            {
                _hand.Press(_world, ray, PokeRange);
            }
            else if (mouse.leftButton.isPressed)
            {
                _hand.Drag(ray, mouse.scroll.ReadValue().y * 0.12f, Time.deltaTime);
            }
            else if (mouse.leftButton.wasReleasedThisFrame)
            {
                _hand.Lift(_head.forward * _pokeStrength);
            }
        }

        /// <summary>Kneads the carried slime with the left button and pulls it apart with the right one.</summary>
        /// <returns>True while a button is down. The mouse moves the hands then, not the view.</returns>
        private bool WorkWithMouse(Mouse mouse)
        {
            Vector2 move = mouse.delta.ReadValue() * HandSpeed;
            if (mouse.rightButton.isPressed)
            {
                _hand.PullApart(move);
                return true;
            }

            if (mouse.leftButton.isPressed)
            {
                _hand.Knead(move);
                return true;
            }

            if (_hand.IsWorking)
            {
                _hand.StopWork();
            }

            return false;
        }

        /// <summary>Starts or ends aiming with the mouse. Meanwhile the cursor is hidden.</summary>
        private void Aim(bool aiming)
        {
            IsAiming = aiming;
            Cursor.lockState = aiming ? CursorLockMode.Locked : CursorLockMode.None;
        }

        /// <summary>Notes what is in front of the player, for dot and hints.</summary>
        private void LookForTargets(Ray ray)
        {
            bool slime = SlimePicker.TryPick(_world, ray, PokeRange, AimTolerance, out SlimeHit hit);
            _slimeInReach = slime && hit.Distance <= TakeUpRange;
            _usePrompt = TryFindUsable(ray, out IInteractable usable) ? usable.Prompt : null;
            HasTarget = slime || usable != null || _hand.Held != null;
        }

        /// <summary>Finds something to use with E. A slime in front of it comes first.</summary>
        private bool TryFindUsable(Ray ray, out IInteractable usable)
        {
            usable = null;
            return Physics.Raycast(ray, out RaycastHit hit, UseRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !SlimePicker.TryPick(_world, ray, hit.distance, out _)
                && (usable = hit.collider.GetComponentInParent<IInteractable>()) != null;
        }

        /// <summary>E throws the slime in the hand, uses what is in front of the player or takes a slime up. Q puts it down.</summary>
        private void HandleCarrying(Keyboard keyboard)
        {
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.eKey.wasPressedThisFrame)
            {
                if (_hand.IsCarrying)
                {
                    _hand.Throw(_head.forward * _throwSpeed + Vector3.up * _throwLift);
                }
                else if (TryFindUsable(new Ray(_head.position, _head.forward), out IInteractable usable))
                {
                    usable.Interact();
                }
                else
                {
                    _hand.TakeUp(_world, new Ray(_head.position, _head.forward), TakeUpRange);
                }
            }

            if (keyboard.qKey.wasPressedThisFrame && _hand.IsCarrying)
            {
                _hand.Drop();
            }
        }

        /// <summary>Walks and jumps. Gravity also applies without a keyboard.</summary>
        private void Move(Keyboard keyboard)
        {
            Vector3 wish = Vector3.zero;
            var speed = 0f;
            var jump = false;
            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    Aim(false);
                }

                if (_hints != null && keyboard.hKey.wasPressedThisFrame)
                {
                    _hints.ShowKeys = !_hints.ShowKeys;
                }

                wish = new Vector3(
                    (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f),
                    0f,
                    (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f));
                speed = keyboard.leftShiftKey.isPressed ? _runSpeed : _walkSpeed;
                jump = keyboard.spaceKey.isPressed;
                if (Debug.isDebugBuild && keyboard.fKey.wasPressedThisFrame)
                {
                    SwitchFlying();
                }

                if (IsFlying)
                {
                    wish.y = (jump ? 1f : 0f) - (keyboard.cKey.isPressed ? 1f : 0f);
                    Fly(wish, keyboard.leftShiftKey.isPressed ? FastFlySpeed : FlySpeed);
                    return;
                }
            }

            if (_body.isGrounded && _verticalVelocity <= 0f)
            {
                _verticalVelocity = jump ? Mathf.Sqrt(2f * Gravity * _jumpHeight) : -GroundingSpeed;
            }
            else
            {
                _verticalVelocity -= Gravity * Time.deltaTime;
            }

            Vector3 target = transform.rotation * Vector3.ClampMagnitude(wish, 1f) * speed;
            _velocity = Vector3.MoveTowards(_velocity, target, _acceleration * Time.deltaTime);
            _body.Move((_velocity + Vector3.up * _verticalVelocity) * Time.deltaTime);
        }

        /// <summary>Starts or ends flying. Inside a wall the player keeps flying, otherwise they would get stuck.</summary>
        private void SwitchFlying()
        {
            if (IsFlying)
            {
                // The feet are left out, so landing right on the ground works.
                Vector3 up = transform.up, feet = transform.position;
                if (Physics.CheckCapsule(feet + up * (_body.stepOffset + _body.radius), feet + up * (_body.height - _body.radius), _body.radius, ~0, QueryTriggerInteraction.Ignore))
                {
                    return;
                }
            }

            IsFlying = !IsFlying;
            _body.enabled = !IsFlying;
            _velocity = Vector3.zero;
            _verticalVelocity = 0f;
        }

        /// <summary>Moves freely into the direction of the view, without collisions.</summary>
        /// <param name="wish">Right, up and forward, each from -1 to 1.</param>
        private void Fly(Vector3 wish, float speed)
        {
            Vector3 direction = _head.rotation * new Vector3(wish.x, 0f, wish.z) + Vector3.up * wish.y;
            _velocity = Vector3.MoveTowards(_velocity, Vector3.ClampMagnitude(direction, 1f) * speed, speed * 5f * Time.deltaTime);
            transform.position += _velocity * Time.deltaTime;
        }
    }
}
