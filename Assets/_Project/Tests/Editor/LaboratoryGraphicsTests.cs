using System.IO;
using System.Linq;
using NUnit.Framework;
using Slimes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Laboratory.Tests
{
    /// <summary>Checks that one setting controls the quality of slimes and map.</summary>
    public sealed class LaboratoryGraphicsTests
    {
        private static readonly int WindReachId = Shader.PropertyToID("_MapWindReach");
        private static readonly int GrassReachId = Shader.PropertyToID("_MapGrassReach");

        private Scene _scene;
        private GraphicsQuality _graphics;

        /// <summary>Opens the laboratory next to the scene of the test runner.</summary>
        [SetUp]
        public void OpenScene()
        {
            _scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Laboratory.unity", OpenSceneMode.Additive);
            _graphics = Find<GraphicsQuality>();
        }

        /// <summary>Closes the laboratory without saving.</summary>
        [TearDown]
        public void CloseScene()
        {
            EditorSceneManager.CloseScene(_scene, true);
        }

        /// <summary>Every mode reaches the slimes as well as grass, wind, textures and models.</summary>
        [Test]
        public void OneSettingControlsSlimesAndMap([Values] SlimeQualityMode mode)
        {
            MapQualityProfile.Tier tier = Profile().Get(mode);
            float lodBias = QualitySettings.lodBias;
            int mipmapLimit = QualitySettings.globalTextureMipmapLimit;

            _graphics.Quality = mode;

            Assert.That(Find<SlimeWorld>().Quality, Is.EqualTo(mode));
            Assert.That(Shader.GetGlobalFloat(WindReachId), Is.EqualTo(tier.WindDistance));
            Assert.That(Shader.GetGlobalFloat(GrassReachId), Is.EqualTo(tier.GrassDistance));
            Assert.That(Find<GrassPresser>().Limit, Is.EqualTo(tier.PressedSpots));
            Assert.That(QualitySettings.globalTextureMipmapLimit, Is.EqualTo(mipmapLimit + tier.TextureReduction));
            Assert.That(QualitySettings.lodBias, Is.EqualTo(lodBias * tier.ModelDistance).Within(0.001f));

            // Switching several times must not add up.
            _graphics.Quality = mode;
            Assert.That(QualitySettings.globalTextureMipmapLimit, Is.EqualTo(mipmapLimit + tier.TextureReduction));

            _graphics.enabled = false;
            Assert.That(QualitySettings.globalTextureMipmapLimit, Is.EqualTo(mipmapLimit), "the project setting stays changed");
            Assert.That(QualitySettings.lodBias, Is.EqualTo(lodBias).Within(0.001f), "the project setting stays changed");
        }

        /// <summary>A lower quality never shows more. Low has no animations at all.</summary>
        [Test]
        public void LowerQualityCostsLess()
        {
            MapQualityProfile profile = Profile();
            MapQualityProfile.Tier high = profile.Get(SlimeQualityMode.High), medium = profile.Get(SlimeQualityMode.Medium), low = profile.Get(SlimeQualityMode.Low);
            foreach ((MapQualityProfile.Tier better, MapQualityProfile.Tier worse) in new[] { (high, medium), (medium, low) })
            {
                Assert.That(worse.GrassDensity, Is.LessThan(better.GrassDensity));
                Assert.That(worse.GrassDistance, Is.LessThan(better.GrassDistance));
                Assert.That(worse.WindDistance, Is.LessThan(better.WindDistance));
                Assert.That(worse.ModelDistance, Is.LessThan(better.ModelDistance));
                Assert.That(worse.PressedSpots, Is.LessThan(better.PressedSpots));
                Assert.That(worse.TextureReduction, Is.GreaterThan(better.TextureReduction));
            }

            Assert.That(low.WindDistance, Is.Zero);
        }

        /// <summary>No grass grows on paths, yards or buildings. At the foot of a rock it may.</summary>
        [Test]
        public void GrassGrowsOnlyOnTheMeadow()
        {
            Physics.SyncTransforms();
            string[] sealedGround = { "Yard_", "Floor_", "Exterior_", "Sector02" };
            var ground = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Laboratory/Lab_Ground.mat");
            Vector4 area = ground.GetVector("_PathArea");
            var paths = new Texture2D(2, 2);
            paths.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(ground.GetTexture("_PathMap"))));
            string[] guids = AssetDatabase.FindAssets("t:GrassSpots", new[] { "Assets/_Project/Settings/Laboratory" });
            Assert.That(guids, Is.Not.Empty);
            foreach (string guid in guids)
            {
                Vector4[] spots = AssetDatabase.LoadAssetAtPath<GrassSpots>(AssetDatabase.GUIDToAssetPath(guid)).Spots;
                Assert.That(spots, Is.Not.Empty);
                foreach (Vector4 spot in spots)
                {
                    Assert.That(Physics.Raycast((Vector3)spot + Vector3.up * 0.9f, Vector3.down, out RaycastHit hit, 2f, ~0, QueryTriggerInteraction.Ignore), Is.True, spot.ToString());
                    Assert.That(sealedGround.Any(hit.collider.name.StartsWith), Is.False, $"{hit.collider.name} at {spot}");
                    var onMap = new Vector2((spot.x - area.x) / area.z, (spot.z - area.y) / area.w);
                    if (onMap.x > 0f && onMap.x < 1f && onMap.y > 0f && onMap.y < 1f)
                    {
                        // More than one half means: on a path.
                        Assert.That(paths.GetPixelBilinear(onMap.x, onMap.y).r, Is.LessThan(0.5f), $"path at {spot}");
                    }
                }
            }

            Object.DestroyImmediate(paths);
        }

        /// <summary>The settings the game uses.</summary>
        private static MapQualityProfile Profile()
        {
            return AssetDatabase.LoadAssetAtPath<MapQualityProfile>("Assets/_Project/Settings/Laboratory/MapQualityProfile.asset");
        }

        /// <summary>The only component of a kind in the laboratory.</summary>
        private T Find<T>() where T : Component
        {
            return _scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();
        }
    }
}
