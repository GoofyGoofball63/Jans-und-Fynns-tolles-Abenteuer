using UnityEngine;

namespace Slimes.Demo
{
    /// <summary>Two slimes that stick to each other, flow into one and can be torn into pieces again.</summary>
    public sealed class SlimeMergeStation : SlimeShowcaseStation
    {
        private const float Acceleration = 9f;

        [SerializeField] private SlimeBody _left;
        [SerializeField] private SlimeBody _right;

        private SlimeBody[] _slimes;
        private SlimeStock _stock;
        private int _direction;
        private float _remaining;
        private float _stickiness;

        private bool Apart => _slimes[0] != null && _slimes[1] != null;

        /// <summary>Remembers the original slimes.</summary>
        private void Start()
        {
            _slimes = new[] { _left, _right };
            _stock = new SlimeStock(_slimes);
            _stickiness = _left.Properties.Stickiness;
        }

        /// <summary>Pushes the slimes together or apart for a moment, as long as both still exist.</summary>
        private void FixedUpdate()
        {
            _remaining -= Time.fixedDeltaTime;
            if (_remaining <= 0f || _direction == 0 || !Apart)
            {
                return;
            }

            Vector3 way = _slimes[1].Rigidbody.position - _slimes[0].Rigidbody.position;
            way.y = 0f;
            Vector3 push = way.normalized * (_direction * Acceleration);
            _slimes[0].Rigidbody.AddForce(push, ForceMode.Acceleration);
            _slimes[1].Rigidbody.AddForce(-push, ForceMode.Acceleration);
        }

        /// <summary>Presses two new slimes together until they stick.</summary>
        public void PressTogether()
        {
            StartOver();
            _direction = 1;
            _remaining = 1.5f;
        }

        /// <summary>Pulls the slimes apart. Works until they have become one.</summary>
        public void PullApart()
        {
            _direction = -1;
            _remaining = 1.2f;
        }

        /// <summary>Throws two new slimes at each other.</summary>
        public void Collide()
        {
            StartOver();
            Vector3 way = (_slimes[1].transform.position - _slimes[0].transform.position).normalized;
            _slimes[0].Launch(way * 3.5f + Vector3.up * 1.5f);
            _slimes[1].Launch(-way * 3.5f + Vector3.up * 1.5f);
        }

        /// <summary>Replaces both slimes with new ones at their starting places.</summary>
        public void StartOver()
        {
            for (var i = 0; i < 2; i++)
            {
                _stock.Replace(i);
                SetStickiness(_slimes[i], _stickiness);
            }
        }

        /// <inheritdoc/>
        public override void DrawControls()
        {
            GUILayout.Label("Sticky slimes grow together and become one. Hold the result with the mouse and pull to tear off a piece.");
            float stickiness = Slider("Stickiness", _stickiness, 0f, 1f);
            if (!Mathf.Approximately(stickiness, _stickiness))
            {
                _stickiness = stickiness;
                for (var i = 0; i < 2; i++)
                {
                    if (_slimes[i] != null)
                    {
                        SetStickiness(_slimes[i], stickiness);
                    }
                }
            }

            if (GUILayout.Button("Press together"))
            {
                PressTogether();
            }

            if (Apart && GUILayout.Button("Pull apart"))
            {
                PullApart();
            }

            if (GUILayout.Button("Throw at each other"))
            {
                Collide();
            }

            if (GUILayout.Button("Two new slimes"))
            {
                StartOver();
            }
        }

        /// <summary>Changes only the stickiness of a slime.</summary>
        private static void SetStickiness(SlimeBody slime, float stickiness)
        {
            SlimeProperties properties = slime.Properties;
            properties.Stickiness = stickiness;
            slime.Configure(properties);
        }
    }
}
