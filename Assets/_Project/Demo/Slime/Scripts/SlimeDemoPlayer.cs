using UnityEngine;
using UnityEngine.InputSystem;

namespace Slimes.Demo
{
    /// <summary>Minimal first-person visitor: walk, look around, shove slimes aside, poke, carry, knead and throw them and jump on them.</summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class SlimeDemoPlayer : MonoBehaviour
    {
        private const float MaxPitch = 85f;
        private const float PokeRange = 9f;
        private const float CarryDistance = 2f;
        private const float TakeUpRange = 3f;
        // Way of the hands per unit of mouse movement while kneading and pulling apart.
        private const float HandSpeed = 0.0018f;
        // Misses by up to 4 degrees still count.
        private const float AimTolerance = 0.07f;
        private const float AimInterval = 0.08f;
        private const float Gravity = 14f;
        private const float GroundingSpeed = 2f;
        private const float MinStompSpeed = 1.5f;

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
        private bool _onTarget;

        /// <summary>Prepares hand and view. The view starts where the camera points in the scene.</summary>
        private void Awake()
        {
            _body = GetComponent<CharacterController>();
            _hand.Tolerance = AimTolerance;
            _hand.CarryDistance = CarryDistance;
            _pitch = Mathf.DeltaAngle(0f, _head.localEulerAngles.x);
        }

        /// <summary>Registers with the world, so slimes can let the player pass.</summary>
        private void OnEnable()
        {
            _world.AddPlayer(_body);
        }

        /// <summary>Releases mouse and slime and unregisters. The world may already be gone when the scene closes.</summary>
        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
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
            _hand.Carry(new Pose(_head.position, _head.rotation), _body.velocity, Time.deltaTime);
        }

        /// <summary>A small dot to aim with. It grows when a slime is within reach.</summary>
        private void OnGUI()
        {
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                return;
            }

            float size = (_onTarget || _hand.Held != null ? 9f : 4f) * Mathf.Max(Screen.height / 900f, 0.75f);
            GUI.DrawTexture(new Rect((Screen.width - size) * 0.5f, (Screen.height - size) * 0.5f, size, size), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, true, 0f, _onTarget ? Color.white : new Color(1f, 1f, 1f, 0.6f), 0f, size * 0.5f);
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

        /// <summary>Looks around, aims and controls the hand. The first click only captures the mouse.</summary>
        private void HandleMouse(Mouse mouse)
        {
            if (mouse == null)
            {
                return;
            }

            bool clicked = mouse.leftButton.wasPressedThisFrame;
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                _hand.StopWork();
                if (clicked)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                }

                return;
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
            if (Time.unscaledTime >= _nextAim)
            {
                _nextAim = Time.unscaledTime + AimInterval;
                _onTarget = SlimePicker.TryPick(_world, ray, PokeRange, AimTolerance, out _);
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

        /// <summary>E takes a slime up and throws it again, Q puts it down.</summary>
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
                    Cursor.lockState = CursorLockMode.None;
                }

                wish = new Vector3(
                    (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f),
                    0f,
                    (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f));
                speed = keyboard.leftShiftKey.isPressed ? _runSpeed : _walkSpeed;
                jump = keyboard.spaceKey.isPressed;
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
    }
}
