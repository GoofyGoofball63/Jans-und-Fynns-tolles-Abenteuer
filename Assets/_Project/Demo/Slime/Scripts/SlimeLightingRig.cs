using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Slimes.Demo
{
    /// <summary>Blends the demo stage between lighting setups to judge the material under different conditions.</summary>
    public sealed class SlimeLightingRig : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Serializable]
        public struct Preset
        {
            public string Name;
            public Color SunColor;
            public float SunIntensity;
            public Vector3 SunAngles;
            public Color LeftColor;
            public float LeftIntensity;
            public Color RightColor;
            public float RightIntensity;
            public Color AmbientSky;
            public Color AmbientEquator;
            public Color AmbientGround;
            public Color Stage;
        }

        [SerializeField] private Light _sun;
        [SerializeField] private Light _left;
        [SerializeField] private Light _right;
        [SerializeField] private Renderer _stage;
        [SerializeField] private float _blendSpeed = 4f;
        [SerializeField] private Preset[] _presets;

        private MaterialPropertyBlock _stageBlock;
        private Color _stageColor;
        private int _current;

        public int Count => _presets.Length;
        public int Current => _current;

        /// <summary>Shows the first lighting without a transition.</summary>
        private void Start()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            SnapToCurrent();
        }

        /// <summary>Fades to the chosen lighting, also while the game is paused.</summary>
        private void Update()
        {
            Blend(1f - Mathf.Exp(-_blendSpeed * Time.unscaledDeltaTime));
        }

        /// <summary>Display name of a lighting.</summary>
        public string NameOf(int index)
        {
            return _presets[index].Name;
        }

        /// <summary>Chooses a lighting. The change fades in.</summary>
        public void Select(int index)
        {
            _current = Mathf.Clamp(index, 0, _presets.Length - 1);
        }

        /// <summary>Applies the chosen lighting at once.</summary>
        public void SnapToCurrent()
        {
            Blend(1f);
        }

        /// <summary>Moves all lights and colours towards the chosen lighting. 1 takes it over completely.</summary>
        private void Blend(float t)
        {
            Preset preset = _presets[_current];
            _sun.color = Color.Lerp(_sun.color, preset.SunColor, t);
            _sun.intensity = Mathf.Lerp(_sun.intensity, preset.SunIntensity, t);
            _sun.transform.rotation = Quaternion.Slerp(_sun.transform.rotation, Quaternion.Euler(preset.SunAngles), t);
            _left.color = Color.Lerp(_left.color, preset.LeftColor, t);
            _left.intensity = Mathf.Lerp(_left.intensity, preset.LeftIntensity, t);
            _right.color = Color.Lerp(_right.color, preset.RightColor, t);
            _right.intensity = Mathf.Lerp(_right.intensity, preset.RightIntensity, t);
            RenderSettings.ambientSkyColor = Color.Lerp(RenderSettings.ambientSkyColor, preset.AmbientSky, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(RenderSettings.ambientEquatorColor, preset.AmbientEquator, t);
            RenderSettings.ambientGroundColor = Color.Lerp(RenderSettings.ambientGroundColor, preset.AmbientGround, t);

            _stageColor = Color.Lerp(_stageColor, preset.Stage, t);
            _stageBlock ??= new MaterialPropertyBlock();
            _stageBlock.SetColor(BaseColorId, _stageColor);
            _stage.SetPropertyBlock(_stageBlock);
        }
    }
}
