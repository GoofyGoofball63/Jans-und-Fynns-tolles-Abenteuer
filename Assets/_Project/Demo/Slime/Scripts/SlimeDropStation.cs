using UnityEngine;

namespace Slimes.Demo
{
    /// <summary>A row of slimes to compare, by dropping or shoving all of them in the same way.</summary>
    public sealed class SlimeDropStation : SlimeShowcaseStation
    {
        [SerializeField] private SlimeBody[] _slimes;
        [SerializeField, TextArea] private string _description;

        private SlimeStock _stock;
        private float _height = 1.6f;

        /// <summary>Remembers the original slimes.</summary>
        private void Start()
        {
            _stock = new SlimeStock(_slimes);
        }

        /// <summary>Drops all slimes from the chosen height.</summary>
        public void Drop()
        {
            for (var i = 0; i < _slimes.Length; i++)
            {
                _stock.Restore(i).Teleport(_stock.StartOf(i) + Vector3.up * _height);
            }
        }

        /// <summary>Pushes all slimes from behind.</summary>
        public void Shove()
        {
            for (var i = 0; i < _slimes.Length; i++)
            {
                SlimeBody slime = _stock.Restore(i);
                slime.ApplyImpact(slime.Center + Vector3.back * 0.3f, Vector3.forward * 1.5f);
            }
        }

        /// <inheritdoc/>
        public override void DrawControls()
        {
            GUILayout.Label(_description);
            _height = Slider("Height", _height, 0.3f, 4f);
            if (GUILayout.Button("Drop"))
            {
                Drop();
            }

            if (GUILayout.Button("Shove"))
            {
                Shove();
            }
        }
    }
}
