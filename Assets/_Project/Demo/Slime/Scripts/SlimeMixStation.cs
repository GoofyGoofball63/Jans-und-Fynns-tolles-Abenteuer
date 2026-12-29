using UnityEngine;

namespace Slimes.Demo
{
    /// <summary>Mixes a slime from ingredients or sets its properties directly.</summary>
    public sealed class SlimeMixStation : SlimeShowcaseStation
    {
        private const float MaxAmount = 6f;

        [SerializeField] private SlimeBody _slime;
        [SerializeField] private SlimePortion[] _portions;

        private SlimeStock _stock;
        private readonly SlimeBody[] _slimes = new SlimeBody[1];

        /// <summary>Remembers the original slime and mixes the first one.</summary>
        private void Start()
        {
            _slimes[0] = _slime;
            _stock = new SlimeStock(_slimes);
            Mix();
        }

        /// <summary>Gives the slime the properties of the current ingredients. Without any it stays as it is.</summary>
        public void Mix()
        {
            _slime = _stock.Restore(0);
            if (SlimeMixture.TryMix(_portions, out SlimeProperties properties))
            {
                _slime.Configure(properties);
            }
        }

        /// <inheritdoc/>
        public override void DrawControls()
        {
            if (_slime == null)
            {
                Mix();
            }

            GUILayout.Label("Ingredients (portions)");
            GUI.changed = false;
            for (var i = 0; i < _portions.Length; i++)
            {
                _portions[i].Amount = Slider(_portions[i].Ingredient.name, _portions[i].Amount, 0f, MaxAmount);
            }

            if (GUI.changed)
            {
                Mix();
            }

            GUILayout.Space(8f);
            GUILayout.Label("Result (can be changed directly)");
            GUI.changed = false;
            SlimeProperties properties = _slime.Properties;
            properties.Firmness = Slider("Firmness", properties.Firmness, 0f, 1f);
            properties.Stickiness = Slider("Stickiness", properties.Stickiness, 0f, 1f);
            properties.Clarity = Slider("Clarity", properties.Clarity, 0f, 1f);
            properties.Volume = Slider("Volume", properties.Volume, 0.1f, 6f);
            Color.RGBToHSV(properties.Color, out float hue, out float saturation, out float value);
            hue = Slider("Hue", hue, 0f, 0.999f);
            saturation = Slider("Saturation", saturation, 0.02f, 1f);
            if (GUI.changed)
            {
                properties.Color = Color.HSVToRGB(hue, saturation, value);
                _slime.Configure(properties);
            }

            if (GUILayout.Button("Drop"))
            {
                _slime.Teleport(_stock.StartOf(0) + Vector3.up * 1.6f);
            }
        }
    }
}
