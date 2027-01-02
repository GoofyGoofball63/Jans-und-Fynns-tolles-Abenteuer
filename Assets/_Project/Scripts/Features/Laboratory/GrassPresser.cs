using System.Collections.Generic;
using Slimes;
using UnityEngine;

namespace Laboratory
{
    /// <summary>
    /// Lays down the grass under slimes and players for as long as they stand on it. Afterwards it rises again, so a moving
    /// slime draws a short trail. Only the spots nearest to the camera are shown; the plant shader bends the blades.
    /// </summary>
    public sealed class GrassPresser : MonoBehaviour
    {
        /// <summary>Has to match GRASS_SPOTS in Foliage.shader.</summary>
        public const int MaxSpots = 32;

        private const float PressTime = 0.12f;
        private const float RiseTime = 1.1f;
        private const float Reach = 35f;
        // A slime covers a bit more ground than the radius in which it pushes others away.
        private const float SlimeWidth = 1.12f;
        private const float PlayerWidth = 1.2f;
        // A new spot of the trail starts after this share of the radius.
        private const float TrailStep = 0.5f;
        private static readonly int SpotsId = Shader.PropertyToID("_GrassSpots");
        private static readonly int StrengthsId = Shader.PropertyToID("_GrassSpotStrengths");
        private static readonly int CountId = Shader.PropertyToID("_GrassSpotCount");

        [SerializeField] private SlimeWorld _slimes;

        private readonly List<Spot> _spots = new List<Spot>(MaxSpots);
        private readonly Vector4[] _places = new Vector4[MaxSpots];
        private readonly float[] _strengths = new float[MaxSpots];
        private Camera _viewer;
        private int _limit = MaxSpots;

        private struct Spot
        {
            // Null once nothing stands here any more and the grass rises.
            public Component Source;
            public Vector3 Position;
            public Vector3 TrailStart;
            public float Radius;
            public float Strength;
            public bool Pressed;
        }

        /// <summary>How many spots are shown at most. 0 leaves all grass standing.</summary>
        public int Limit
        {
            get => _limit;
            set => _limit = Mathf.Clamp(value, 0, MaxSpots);
        }

        /// <summary>Lets all grass stand again.</summary>
        private void OnDisable()
        {
            _spots.Clear();
            Shader.SetGlobalInteger(CountId, 0);
        }

        /// <summary>Collects everything that stands on the ground, after slimes and players have moved.</summary>
        private void LateUpdate()
        {
            if (_viewer == null)
            {
                _viewer = Camera.main;
            }

            if (_viewer == null || _slimes == null)
            {
                return;
            }

            Vector3 eye = _viewer.transform.position;
            IReadOnlyList<SlimeBody> bodies = _slimes.Bodies;
            for (var i = 0; i < bodies.Count; i++)
            {
                SlimeBody slime = bodies[i];
                if (slime.IsGrounded && !slime.IsHeld)
                {
                    Press(slime, slime.transform.position, SlimeBody.SoftRadius * slime.Scale * SlimeWidth * (1f + slime.Pressure * 0.5f), eye);
                }
            }

            IReadOnlyList<Collider> players = _slimes.Players;
            for (var i = 0; i < players.Count; i++)
            {
                if (players[i] is CharacterController player && player.enabled && player.isGrounded)
                {
                    Press(player, player.transform.position, player.radius * PlayerWidth, eye);
                }
            }

            Advance(Time.deltaTime);
        }

        /// <summary>Moves the spot of a slime or player along, or starts one.</summary>
        private void Press(Component source, Vector3 position, float radius, Vector3 eye)
        {
            float distance = (position - eye).sqrMagnitude;
            if (distance > Reach * Reach)
            {
                return;
            }

            int index = -1;
            for (var i = 0; i < _spots.Count && index < 0; i++)
            {
                index = ReferenceEquals(_spots[i].Source, source) ? i : -1;
            }

            if (index < 0)
            {
                index = FindRoom(distance, eye);
                if (index >= 0)
                {
                    _spots[index] = new Spot { Source = source, Position = position, TrailStart = position, Radius = radius, Pressed = true };
                }

                return;
            }

            Spot spot = _spots[index];
            float step = radius * TrailStep;
            if ((position - spot.TrailStart).sqrMagnitude > step * step)
            {
                // The grass left behind rises from here on.
                int trail = FindRoom(float.PositiveInfinity, eye);
                if (trail >= 0 && trail != index)
                {
                    _spots[trail] = new Spot { Position = spot.TrailStart, Radius = spot.Radius, Strength = spot.Strength };
                }

                spot.TrailStart = position;
            }

            spot.Position = position;
            spot.Radius = radius;
            spot.Pressed = true;
            _spots[index] = spot;
        }

        /// <summary>A free place in the list. If it is full, the weakest rising spot or one further away than this has to go.</summary>
        /// <returns>The place, or -1 if everything shown is more important.</returns>
        private int FindRoom(float distance, Vector3 eye)
        {
            if (_spots.Count < _limit)
            {
                _spots.Add(default);
                return _spots.Count - 1;
            }

            int weakest = -1, furthest = -1;
            for (var i = 0; i < _spots.Count; i++)
            {
                if (_spots[i].Source == null)
                {
                    weakest = weakest < 0 || _spots[i].Strength < _spots[weakest].Strength ? i : weakest;
                    continue;
                }

                float away = (_spots[i].Position - eye).sqrMagnitude;
                if (away > distance)
                {
                    distance = away;
                    furthest = i;
                }
            }

            return weakest >= 0 ? weakest : furthest;
        }

        /// <summary>Presses or raises every spot a little further and passes all of them to the shader.</summary>
        private void Advance(float seconds)
        {
            for (int i = _spots.Count - 1; i >= 0; i--)
            {
                Spot spot = _spots[i];
                spot.Strength = Mathf.MoveTowards(spot.Strength, spot.Pressed ? 1f : 0f, seconds / (spot.Pressed ? PressTime : RiseTime));
                if (!spot.Pressed)
                {
                    spot.Source = null;
                }

                if (i >= _limit || (!spot.Pressed && spot.Strength <= 0f))
                {
                    _spots.RemoveAt(i);
                    continue;
                }

                spot.Pressed = false;
                _spots[i] = spot;
            }

            for (var i = 0; i < _spots.Count; i++)
            {
                Spot spot = _spots[i];
                _places[i] = new Vector4(spot.Position.x, spot.Position.y, spot.Position.z, spot.Radius);
                _strengths[i] = Mathf.SmoothStep(0f, 1f, spot.Strength);
            }

            Shader.SetGlobalInteger(CountId, _spots.Count);
            if (_spots.Count > 0)
            {
                Shader.SetGlobalVectorArray(SpotsId, _places);
                Shader.SetGlobalFloatArray(StrengthsId, _strengths);
            }
        }
    }
}
