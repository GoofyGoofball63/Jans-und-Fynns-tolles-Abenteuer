using Slimes;
using UnityEngine;

namespace Laboratory
{
    /// <summary>
    /// The one switch for the quality of slimes and map. A settings menu only has to set <see cref="Quality"/>.
    /// Changes of the global Unity settings are taken back when the component is switched off.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class GraphicsQuality : MonoBehaviour
    {
        [SerializeField] private SlimeQualityMode _quality;
        [SerializeField] private MapQualityProfile _profile;
        [SerializeField] private SlimeWorld _slimes;
        [SerializeField] private Wind _wind;
        [SerializeField] private GrassField[] _grass;
        [SerializeField] private GrassPresser _presser;

        private bool _changedSettings;
        private float _originalLodBias;
        private int _originalMipmapLimit;

        /// <summary>Quality of slimes and map. Takes effect at once.</summary>
        public SlimeQualityMode Quality
        {
            get => _quality;
            set
            {
                _quality = value;
                ApplyAll();
            }
        }

        /// <summary>In the editor only the scene itself is adjusted, so that no project settings change.</summary>
        private void OnEnable()
        {
            if (Application.isPlaying)
            {
                ApplyAll();
            }
            else
            {
                ApplyToScene();
            }
        }

        /// <summary>Gives back the texture size and model distance from before.</summary>
        private void OnDisable()
        {
            if (!_changedSettings)
            {
                return;
            }

            _changedSettings = false;
            QualitySettings.lodBias = _originalLodBias;
            QualitySettings.globalTextureMipmapLimit = _originalMipmapLimit;
        }

        /// <summary>Lets the quality be switched in the Inspector while the game is running.</summary>
        private void OnValidate()
        {
            if (Application.isPlaying && isActiveAndEnabled)
            {
                ApplyAll();
            }
        }

        /// <summary>Passes the quality on to slimes, map and the global settings of Unity.</summary>
        private void ApplyAll()
        {
            if (_profile == null)
            {
                Debug.LogError("GraphicsQuality needs a MapQualityProfile.", this);
                return;
            }

            if (_slimes != null)
            {
                _slimes.Quality = _quality;
            }

            if (!_changedSettings)
            {
                _changedSettings = true;
                _originalLodBias = QualitySettings.lodBias;
                _originalMipmapLimit = QualitySettings.globalTextureMipmapLimit;
            }

            MapQualityProfile.Tier tier = _profile.Get(_quality);
            QualitySettings.lodBias = _originalLodBias * tier.ModelDistance;
            QualitySettings.globalTextureMipmapLimit = _originalMipmapLimit + tier.TextureReduction;
            ApplyToScene();
        }

        /// <summary>Adjusts grass and wind, which belong to the scene.</summary>
        private void ApplyToScene()
        {
            if (_profile == null)
            {
                return;
            }

            MapQualityProfile.Tier tier = _profile.Get(_quality);
            foreach (GrassField field in _grass)
            {
                field.Show(tier.GrassDensity, tier.GrassDistance);
            }

            if (_presser != null)
            {
                _presser.Limit = tier.PressedSpots;
            }

            if (_wind != null)
            {
                _wind.Reach = tier.WindDistance;
            }
        }
    }
}
