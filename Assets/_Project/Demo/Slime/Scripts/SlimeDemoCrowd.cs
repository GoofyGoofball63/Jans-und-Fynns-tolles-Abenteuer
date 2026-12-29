using System.Collections.Generic;
using UnityEngine;

namespace Slimes.Demo
{
    /// <summary>Fills the floor with any number of slimes, ordinary or living.</summary>
    public sealed class SlimeDemoCrowd : MonoBehaviour
    {
        private const int SpawnsPerFrame = 150;
        private const float MagnetAcceleration = 22f;
        private const float PressAcceleration = 30f;
        // Squash per second. The springs of the gel push back, so it settles well flattened.
        private const float PressSquash = 160f;

        [SerializeField] private SlimeWorld _world;
        [SerializeField] private SlimeBody _prefab;
        [SerializeField] private SlimeShape[] _shapes;
        [SerializeField] private SlimeBody _livingPrefab;
        [SerializeField] private SlimeShape[] _livingShapes;
        [SerializeField] private SlimePersonality[] _personalities;
        [SerializeField] private SlimePalette[] _palettes;
        [SerializeField] private Vector2 _scale = new Vector2(0.32f, 0.55f);
        [SerializeField, Min(0.3f)] private float _spacing = 1.2f;
        [Tooltip("Radius of the floor. Large crowds move closer together to fit.")]
        [SerializeField, Min(1f)] private float _radius = 23f;

        private readonly List<SlimeBody> _slimes = new List<SlimeBody>();
        private int _wanted;
        private int _spawned;
        private bool _living;

        public int Count => _world.Count;

        public bool Living
        {
            get => _living;
            set
            {
                if (_living != value)
                {
                    _living = value;
                    Clear();
                }
            }
        }

        /// <summary>What living slimes spawned from now on pay attention to.</summary>
        public Transform Attention { get; set; }

        /// <summary>Pulls everything towards it, to test how slimes behave when crowded.</summary>
        public Transform Magnet { get; set; }

        /// <summary>Presses everything onto the floor like much stronger gravity, to test the physics.</summary>
        public bool PressDown { get; set; }

        /// <summary>Creates the missing slimes over several frames, so large crowds do not freeze the game.</summary>
        private void Update()
        {
            for (var i = 0; i < SpawnsPerFrame && _spawned < _wanted; i++)
            {
                _slimes.Add(Spawn(_spawned++));
            }
        }

        /// <summary>Presses the slimes down and pulls them towards the magnet while there is one.</summary>
        private void FixedUpdate()
        {
            for (var i = 0; PressDown && i < _world.Count; i++)
            {
                SlimeBody slime = _world.Bodies[i];
                if (!slime.IsHeld)
                {
                    slime.Rigidbody.AddForce(Vector3.down * PressAcceleration, ForceMode.Acceleration);
                    slime.AddSquash(-PressSquash * Time.fixedDeltaTime);
                }
            }

            if (Magnet == null)
            {
                return;
            }

            for (var i = 0; i < _slimes.Count; i++)
            {
                if (_slimes[i] == null)
                {
                    continue;
                }

                Vector3 way = Magnet.position - _slimes[i].Rigidbody.position;
                way.y = 0f;
                if (way.sqrMagnitude > 0.25f)
                {
                    _slimes[i].Rigidbody.AddForce(way.normalized * MagnetAcceleration, ForceMode.Acceleration);
                }
            }
        }

        /// <summary>Replaces the whole crowd by a new one of the given size.</summary>
        public void SetCount(int count)
        {
            // Everyone moves up when the density changes.
            Clear();
            _wanted = count;
        }

        /// <summary>Removes all slimes of the world.</summary>
        private void Clear()
        {
            // Everything in the world, including pieces torn off by the player.
            for (int i = _world.Count - 1; i >= 0; i--)
            {
                Destroy(_world.Bodies[i].gameObject);
            }

            _slimes.Clear();
            _spawned = 0;
        }

        /// <summary>Creates one slime with random properties. Its place depends on its index.</summary>
        private SlimeBody Spawn(int index)
        {
            // Sunflower pattern: even spacing for any count.
            const float goldenAngle = 137.508f;
            float spacing = Mathf.Min(_spacing * 0.75f, _radius / Mathf.Sqrt(_wanted));
            Vector3 offset = Quaternion.Euler(0f, index * goldenAngle, 0f) * Vector3.forward * (spacing * Mathf.Sqrt(index + 0.5f));
            Quaternion facing = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            SlimeBody slime = Instantiate(_living ? _livingPrefab : _prefab, transform.position + offset, facing, _world.transform);

            SlimePalette palette = _palettes[index % _palettes.Length];
            SlimeProperties properties = slime.Properties;
            properties.Volume = SlimeProperties.VolumeForScale(Random.Range(_scale.x, _scale.y));
            if (_living)
            {
                slime.SetShape(_livingShapes[index % _livingShapes.Length]);
                slime.Configure(properties);
                slime.SetPalette(palette);
                var brain = slime.GetComponent<SlimeBrain>();
                brain.Personality = _personalities[index % _personalities.Length];
                brain.Attention = Attention;
                return slime;
            }

            properties.Firmness = Random.Range(0.1f, 0.9f);
            properties.Stickiness = Random.Range(0.1f, 0.9f);
            properties.Clarity = Random.value;
            properties.Color = palette.Body;
            slime.SetShape(_shapes[index % _shapes.Length]);
            slime.Configure(properties);
            return slime;
        }
    }
}
