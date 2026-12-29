using UnityEngine;

namespace Slimes.Demo
{
    /// <summary>A belt that starts, stops and reverses. Slimes that fall off the end begin again.</summary>
    public sealed class SlimeConveyorStation : SlimeShowcaseStation
    {
        private static readonly int BaseMapScaleId = Shader.PropertyToID("_BaseMap_ST");

        [SerializeField] private SlimeSurface _belt;
        [SerializeField] private SlimeBody[] _slimes;
        [Tooltip("Slimes beyond this distance along the belt are put back.")]
        [SerializeField] private float _halfLength = 3.2f;

        private const float StripesPerMetre = 2f;

        private SlimeStock _stock;
        private Renderer _beltRenderer;
        private MaterialPropertyBlock _stripes;
        private float _textureOffset;
        private float _speed = 1.2f;
        private bool _running = true;

        /// <summary>Remembers the original slimes and starts the belt.</summary>
        private void Start()
        {
            _stock = new SlimeStock(_slimes);
            _beltRenderer = _belt.GetComponent<Renderer>();
            _stripes = new MaterialPropertyBlock();
            Apply();
        }

        /// <summary>Moves the stripes with the belt and puts slimes back at its start once they leave it.</summary>
        private void Update()
        {
            Transform belt = _belt.transform;
            _textureOffset = Mathf.Repeat(_textureOffset + _belt.CurrentSpeed * StripesPerMetre * Time.deltaTime, 1f);
            _stripes.SetVector(BaseMapScaleId, new Vector4(1f, belt.localScale.z * StripesPerMetre, 0f, _textureOffset));
            _beltRenderer.SetPropertyBlock(_stripes);

            for (var i = 0; i < _slimes.Length; i++)
            {
                if (_slimes[i] == null)
                {
                    // Flowed into another one; a new slime follows at the start of the belt.
                    PutOnBelt(i, belt.position - belt.forward * (Mathf.Sign(_speed) * (_halfLength - 0.5f)));
                    continue;
                }

                Vector3 offset = _slimes[i].transform.position - belt.position;
                float along = Vector3.Dot(offset, belt.forward);
                if (Mathf.Abs(along) > _halfLength)
                {
                    float side = Vector3.Dot(offset, belt.right);
                    PutOnBelt(i, belt.position - belt.forward * (Mathf.Sign(along) * (_halfLength - 0.5f)) + belt.right * Mathf.Clamp(side, -0.3f, 0.3f));
                }
            }
        }

        /// <summary>Drops a slime onto the belt from above, a new one if the old one is gone.</summary>
        private void PutOnBelt(int index, Vector3 position)
        {
            _stock.Restore(index).Teleport(position + Vector3.up * 1.1f);
        }

        /// <summary>Starts or stops the belt.</summary>
        public void SetRunning(bool running)
        {
            _running = running;
            Apply();
        }

        /// <inheritdoc/>
        public override void DrawControls()
        {
            GUILayout.Label("The foot is dragged along, the body follows. The film sticks to the belt.");
            if (GUILayout.Button(_running ? "Stop" : "Start"))
            {
                SetRunning(!_running);
            }

            if (GUILayout.Button("Reverse"))
            {
                _speed = -_speed;
                Apply();
            }

            float speed = Slider("Speed", _speed, -3f, 3f);
            if (!Mathf.Approximately(speed, _speed))
            {
                _speed = speed;
                Apply();
            }
        }

        /// <summary>Passes speed and direction on to the belt, which adapts gradually.</summary>
        private void Apply()
        {
            _belt.TargetSpeed = _running ? _speed : 0f;
        }
    }
}
