using UnityEngine;

namespace Slimes
{
    /// <summary>
    /// How slimes behave on this collider. Optional: a floor without it is ordinary ground. A conveyor
    /// sets <see cref="TargetSpeed"/>; slimes are dragged along by their foot and lag behind when it starts or stops.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SlimeSurface : MonoBehaviour
    {
        [Tooltip("1 is ordinary floor, 0 is ice, 2 holds slimes tight.")]
        [SerializeField, Range(0f, 3f)] private float _grip = 1f;
        [Tooltip("1 is ordinary floor. Higher throws slimes back up.")]
        [SerializeField, Range(0f, 3f)] private float _bounce = 1f;
        [Tooltip("Off for surfaces that cannot get dirty.")]
        [SerializeField] private bool _keepsFilm = true;

        [Header("Conveyor")]
        [Tooltip("Along the blue Z axis, in m/s.")]
        [SerializeField] private float _speed;
        [Tooltip("How fast the belt starts and stops, in m/s per second.")]
        [SerializeField, Min(0.1f)] private float _acceleration = 4f;
        [Tooltip("Optional. A film of its own that this belt carries along. The belt has to be set there, too.")]
        [SerializeField] private SlimeFilm _film;

        public float Grip => _grip;
        public float Bounce => _bounce;
        public bool KeepsFilm => _keepsFilm;
        public SlimeFilm Film => _film;

        /// <summary>Speed the belt is heading for. 0 stops it.</summary>
        public float TargetSpeed
        {
            get => _speed;
            set => _speed = value;
        }

        public float CurrentSpeed { get; private set; }

        /// <summary>World velocity of the surface.</summary>
        public Vector3 Velocity { get; private set; }

        /// <summary>Starts at full speed, so a belt does not have to run up first.</summary>
        private void OnEnable()
        {
            CurrentSpeed = _speed;
            Velocity = transform.forward * CurrentSpeed;
        }

        /// <summary>A belt that is switched off no longer carries anything.</summary>
        private void OnDisable()
        {
            CurrentSpeed = 0f;
            Velocity = Vector3.zero;
        }

        /// <summary>Approaches the target speed and updates the velocity that slimes on it are carried with.</summary>
        private void FixedUpdate()
        {
            CurrentSpeed = Mathf.MoveTowards(CurrentSpeed, _speed, _acceleration * Time.fixedDeltaTime);
            Velocity = transform.forward * CurrentSpeed;
        }
    }
}
