using UnityEngine;
using UnityEngine.InputSystem;

namespace Slimes.Demo
{
    /// <summary>
    /// Viewer for looking at slimes up close: right mouse button turns the camera, wheel zooms, left mouse
    /// button pokes and pulls. Each station shows one aspect of the slimes.
    /// </summary>
    public sealed class SlimeShowcase : MonoBehaviour
    {
        private const float PanelWidth = 300f;
        private const float PickRange = 30f;

        [SerializeField] private SlimeWorld _world;
        [SerializeField] private Camera _camera;
        [SerializeField] private SlimeLightingRig _lighting;
        [Tooltip("Moves along with the view, so every station gets the same light.")]
        [SerializeField] private Transform _rims;
        [SerializeField] private SlimeShowcaseStation[] _stations;
        [SerializeField, Min(0f)] private float _turnSpeed = 0.25f;
        [SerializeField, Min(0f)] private float _pokeStrength = 1f;

        private readonly SlimeHand _hand = new SlimeHand();
        private Vector3 _focus;
        private float _yaw = 180f;
        private float _pitch = 14f;
        private float _distance;
        private float _wantedDistance;
        private int _current;

        public int Current => _current;

        /// <summary>Shows the first station and lets the living slimes look at the camera.</summary>
        private void Start()
        {
            Select(0);
            _focus = _stations[0].Focus;
            _distance = _wantedDistance;
            for (var i = 0; i < _stations.Length; i++)
            {
                if (_stations[i] is SlimeLivingStation living)
                {
                    living.SetAttention(_camera.transform);
                }
            }
        }

        /// <summary>Lets go of a held slime.</summary>
        private void OnDisable()
        {
            _hand.Drop();
        }

        /// <summary>Handles the input and moves the camera smoothly to the chosen station.</summary>
        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            for (var i = 0; keyboard != null && i < _stations.Length && i < 9; i++)
            {
                if (keyboard[Key.Digit1 + i].wasPressedThisFrame)
                {
                    Select(i);
                }
            }

            if (Mouse.current != null)
            {
                HandleMouse(Mouse.current);
            }

            float blend = 1f - Mathf.Exp(-7f * Time.unscaledDeltaTime);
            _focus = Vector3.Lerp(_focus, _stations[_current].Focus, blend);
            _distance = Mathf.Lerp(_distance, _wantedDistance, blend);
            _rims.position = _focus;
            Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            _camera.transform.SetPositionAndRotation(_focus - rotation * Vector3.forward * _distance, rotation);
        }

        /// <summary>Moves on to another station.</summary>
        public void Select(int station)
        {
            _current = station;
            _wantedDistance = _stations[station].ViewDistance;
        }

        /// <summary>Turns and zooms the camera and controls the hand. Clicks on the panel do not reach the slimes.</summary>
        private void HandleMouse(Mouse mouse)
        {
            Vector2 position = mouse.position.ReadValue();
            bool overPanel = position.x < PanelWidth * GuiScale + 32f;
            float wheel = mouse.scroll.ReadValue().y;
            if (mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue() * _turnSpeed;
                _yaw += delta.x;
                _pitch = Mathf.Clamp(_pitch - delta.y, 2f, 85f);
            }

            Ray ray = _camera.ScreenPointToRay(position);
            if (mouse.leftButton.wasPressedThisFrame && !overPanel)
            {
                _hand.Press(_world, ray, PickRange);
            }
            else if (mouse.leftButton.isPressed)
            {
                _hand.Drag(ray, wheel * 0.12f, Time.deltaTime);
            }
            else if (mouse.leftButton.wasReleasedThisFrame)
            {
                _hand.Lift(ray.direction * _pokeStrength);
            }

            if (_hand.Held == null && !overPanel)
            {
                _wantedDistance = Mathf.Clamp(_wantedDistance * Mathf.Exp(-wheel * 0.12f), 0.9f, 14f);
            }
        }

        private static float GuiScale => Mathf.Max(Screen.height / 900f, 0.75f);

        /// <summary>Draws the station list, the controls of the current station and the general settings.</summary>
        private void OnGUI()
        {
            GUI.matrix = Matrix4x4.Scale(Vector3.one * GuiScale);
            GUILayout.BeginArea(new Rect(16f, 16f, PanelWidth, 860f));
            GUILayout.BeginVertical(GUI.skin.box);
            for (var i = 0; i < _stations.Length; i++)
            {
                if (GUILayout.Toggle(i == _current, $"{i + 1}  {_stations[i].Title}", GUI.skin.button) && i != _current)
                {
                    Select(i);
                }
            }

            GUILayout.EndVertical();
            GUILayout.BeginVertical(GUI.skin.box);
            _stations[_current].DrawControls();
            GUILayout.EndVertical();
            GUILayout.BeginVertical(GUI.skin.box);
            if (GUILayout.Button($"Light: {_lighting.NameOf(_lighting.Current)}"))
            {
                _lighting.Select((_lighting.Current + 1) % _lighting.Count);
            }

            if (GUILayout.Button($"Quality: {_world.Quality}"))
            {
                _world.Quality = (SlimeQualityMode)(((int)_world.Quality + 1) % 4);
            }

            GUILayout.Label("Left: tap pokes, hold pulls    Right: turn    Wheel: zoom");
            GUILayout.EndVertical();
            GUILayout.EndArea();
        }
    }
}
