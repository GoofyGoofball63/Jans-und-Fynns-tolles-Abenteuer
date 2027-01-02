using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Slimes.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Slimes.Tests
{
    /// <summary>Finds broken assets and numbers that have to be the same in several places, before anyone notices them in the game.</summary>
    public sealed class SlimeAssetTests
    {
        private const string Root = "Assets/_Project/";
        private const string ShaderPath = Root + "Art/Slime/Shaders/SlimeDeformation.hlsl";

        private static readonly string[] OrdinaryShapes = { "Dollop", "Lumps", "Mound" };

        private GameObject _preview;

        /// <summary>Paths of all slime prefabs, used as test cases.</summary>
        private static IEnumerable<string> Prefabs() => PathsOf("t:Prefab", "Prefabs/Slime");

        /// <summary>Paths of all shapes, used as test cases.</summary>
        private static IEnumerable<string> Shapes() => PathsOf("t:SlimeShape", "Settings/Slime");

        /// <summary>Paths of all sound sets, used as test cases.</summary>
        private static IEnumerable<string> SoundSets() => PathsOf("t:SlimeSoundSet", "Settings/Slime");

        /// <summary>Paths of all personalities, used as test cases.</summary>
        private static IEnumerable<string> Personalities() => PathsOf("t:SlimePersonality", "Settings/Slime");

        /// <summary>Paths of all ingredients, used as test cases.</summary>
        private static IEnumerable<string> Ingredients() => PathsOf("t:SlimeIngredient", "Settings/Slime");

        /// <summary>Paths of all slime shaders, used as test cases.</summary>
        private static IEnumerable<string> Shaders() => PathsOf("t:Shader", "Art/Slime/Shaders");

        /// <summary>A missing script loses all values of a component without an error message.</summary>
        [TestCaseSource(nameof(Prefabs))]
        public void PrefabHasNoMissingScriptsOrReferences(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            foreach (Transform part in prefab.GetComponentsInChildren<Transform>(true))
            {
                Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(part.gameObject), Is.Zero, part.name);
                foreach (MonoBehaviour script in part.GetComponents<MonoBehaviour>())
                {
                    SerializedProperty property = new SerializedObject(script).GetIterator();
                    while (property.NextVisible(true))
                    {
                        bool broken = property.propertyType == SerializedPropertyType.ObjectReference
                                      && property.objectReferenceValue == null && property.objectReferenceEntityIdValue != default(EntityId);
                        Assert.That(broken, Is.False, $"{script.GetType().Name}.{property.propertyPath}");
                    }
                }
            }
        }

        /// <summary>Slimes and obstacles are told apart by layer 8.</summary>
        [Test]
        public void SlimeLayerIsSetUp()
        {
            Assert.That(LayerMask.LayerToName(8), Is.EqualTo("Slime"));
            Assert.That(Load<GameObject>("Prefabs/Slime/Slime.prefab").layer, Is.EqualTo(8));
            Assert.That(Load<GameObject>("Prefabs/Slime/LivingSlime.prefab").layer, Is.EqualTo(8));
            var world = Load<GameObject>("Prefabs/Slime/SlimeWorld.prefab").GetComponent<SlimeWorld>();
            Assert.That(world.Obstacles.value & (1 << 8), Is.Zero, "slimes must not be obstacles for themselves");
        }

        /// <summary>Every shape needs all four models, and simpler ones really have to be simpler.</summary>
        [TestCaseSource(nameof(Shapes))]
        public void ShapeHasAMeshForEveryQuality(string path)
        {
            var shape = AssetDatabase.LoadAssetAtPath<SlimeShape>(path);
            var last = int.MaxValue;
            foreach (SlimeQuality quality in Enum.GetValues(typeof(SlimeQuality)))
            {
                Mesh mesh = shape.GetMesh(quality);
                Assert.That(mesh, Is.Not.Null, quality.ToString());
                Assert.That(mesh.vertexCount, Is.LessThan(last), quality.ToString());
                last = mesh.vertexCount;
            }
        }

        /// <summary>Collision and shader rely on where the base, the top and the tips of a shape are.</summary>
        [TestCaseSource(nameof(Shapes))]
        public void ShapeValuesFitItsMesh(string path)
        {
            var shape = AssetDatabase.LoadAssetAtPath<SlimeShape>(path);
            Bounds bounds = shape.GetMesh(SlimeQuality.High).bounds;

            Assert.That(bounds.min.y, Is.EqualTo(0f).Within(0.05f), "stands on the ground");
            Assert.That(shape.BodyTop, Is.LessThanOrEqualTo(bounds.max.y + 0.03f));
            Assert.That(shape.TipCount, Is.InRange(0, SlimeShape.MaxTips));
            Assert.That(OrdinaryShapes.Any(path.Contains) && shape.TipCount > 0, Is.False, "only living slimes have tips");
            for (var i = 0; i < shape.TipCount; i++)
            {
                Vector3 tip = shape.GetTip(i);
                Assert.That(tip.y, Is.GreaterThan(shape.TipBase), "tips bend above their base");
                Assert.That(bounds.SqrDistance(tip), Is.LessThan(0.01f));
            }

            Assert.That(shape.TipCount < 2 || shape.GetTip(0).x > shape.GetTip(1).x, Is.True, "the first tip is the one on the +X side");
        }

        /// <summary>Without its own minimal model a shape falls back to the low one.</summary>
        [Test]
        public void ShapeWithoutMinimalMeshUsesTheLowOne()
        {
            var shape = ScriptableObject.CreateInstance<SlimeShape>();
            var low = new Mesh();
            var serialized = new SerializedObject(shape);
            serialized.FindProperty("_low").objectReferenceValue = low;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(shape.GetMesh(SlimeQuality.Minimal), Is.SameAs(low));
        }

        /// <summary>The generator has to produce closed, outward facing meshes for every sculpt.</summary>
        [TestCase(nameof(SlimeSculpts.Dollop))]
        [TestCase(nameof(SlimeSculpts.Lumps))]
        [TestCase(nameof(SlimeSculpts.Mound))]
        [TestCase(nameof(SlimeSculpts.Curl))]
        [TestCase(nameof(SlimeSculpts.Round))]
        [TestCase(nameof(SlimeSculpts.Ears))]
        [TestCase(nameof(SlimeSculpts.Cube))]
        [TestCase(nameof(SlimeSculpts.Bobble))]
        public void SculptBecomesAClosedMesh(string sculpt)
        {
            MethodInfo method = typeof(SlimeSculpts).GetMethod(sculpt);
            var shape = (Func<Vector3, float>)Delegate.CreateDelegate(typeof(Func<Vector3, float>), method);

            Mesh mesh = SlimeMeshBuilder.Build(sculpt, 0.16f, shape);

            int[] triangles = mesh.triangles;
            Vector3[] vertices = mesh.vertices;
            var edges = new Dictionary<(int, int), int>();
            var volume = 0f;
            for (var i = 0; i < triangles.Length; i += 3)
            {
                for (var side = 0; side < 3; side++)
                {
                    int a = triangles[i + side];
                    int b = triangles[i + (side + 1) % 3];
                    var edge = (Mathf.Min(a, b), Mathf.Max(a, b));
                    edges.TryGetValue(edge, out int uses);
                    edges[edge] = uses + 1;
                }

                volume += Vector3.Dot(vertices[triangles[i]], Vector3.Cross(vertices[triangles[i + 1]], vertices[triangles[i + 2]])) / 6f;
            }

            Assert.That(edges.Values.All(uses => uses == 2), Is.True, "every edge belongs to two triangles");
            Assert.That(volume, Is.GreaterThan(0.1f), "triangles face outwards");
            Assert.That(mesh.normals.All(normal => Mathf.Abs(normal.magnitude - 1f) < 0.01f), Is.True);
            Assert.That(mesh.colors.All(color => color.r >= 0f && color.r <= 1f && color.g >= 0f && color.g <= 1f), Is.True);
            Assert.That(mesh.bounds.size.y, Is.InRange(0.5f, 1.25f));
        }

        /// <summary>
        /// Whoever changes a sculpt has to run Tools > Slime > Rebuild Meshes. Compares the coarsest model with a fresh one.
        /// </summary>
        [TestCase(nameof(SlimeSculpts.Dollop), "Slime_Dollop")]
        [TestCase(nameof(SlimeSculpts.Lumps), "Slime_Lumps")]
        [TestCase(nameof(SlimeSculpts.Mound), "Slime_Mound")]
        [TestCase(nameof(SlimeSculpts.Curl), "Slime")]
        [TestCase(nameof(SlimeSculpts.Round), "Slime_Round")]
        [TestCase(nameof(SlimeSculpts.Ears), "Slime_Ears")]
        [TestCase(nameof(SlimeSculpts.Cube), "Slime_Cube")]
        [TestCase(nameof(SlimeSculpts.Bobble), "Slime_Bobble")]
        public void SavedMeshIsUpToDate(string sculpt, string asset)
        {
            var shape = (Func<Vector3, float>)Delegate.CreateDelegate(typeof(Func<Vector3, float>), typeof(SlimeSculpts).GetMethod(sculpt));
            Mesh fresh = SlimeMeshBuilder.Build(sculpt, 0.16f, shape);
            var saved = Load<Mesh>($"Art/Slime/Meshes/{asset}_Minimal.asset");

            Assert.That(saved.vertexCount, Is.EqualTo(fresh.vertexCount));
            Assert.That(Vector3.Distance(saved.bounds.center, fresh.bounds.center), Is.LessThan(0.001f));
            Assert.That(Vector3.Distance(saved.bounds.size, fresh.bounds.size), Is.LessThan(0.001f));
        }

        /// <summary>In the editor, a slime shows its model and size without the game running.</summary>
        [UnityTest]
        public IEnumerator SlimeShowsAPreviewInTheEditor()
        {
            _preview = UnityEngine.Object.Instantiate(Load<GameObject>("Prefabs/Slime/Slime.prefab"));
            var filter = _preview.GetComponent<MeshFilter>();
            var serialized = new SerializedObject(_preview.GetComponent<SlimeBody>());
            serialized.FindProperty("_shape").objectReferenceValue = Load<SlimeShape>("Settings/Slime/SlimeShape_Mound.asset");
            serialized.FindProperty("_properties.Volume").floatValue = 8f;
            serialized.ApplyModifiedProperties();

            // The editor applies the preview delayed, at a time of its own choice.
            double end = EditorApplication.timeSinceStartup + 5.0;
            while (!filter.sharedMesh.name.Contains("Mound") && EditorApplication.timeSinceStartup < end)
            {
                yield return null;
            }

            Assert.That(filter.sharedMesh.name, Does.Contain("Mound"));
            Assert.That(_preview.transform.localScale.x, Is.EqualTo(_preview.GetComponent<SlimeBody>().Properties.Scale).Within(1e-3f));
        }

        /// <summary>Removes the preview even after a failure, a slime left behind would disturb all following tests.</summary>
        [TearDown]
        public void RemovePreview()
        {
            if (_preview != null)
            {
                UnityEngine.Object.DestroyImmediate(_preview);
            }
        }
        /// <summary>Broken shaders show up pink only once somebody looks.</summary>
        [TestCaseSource(nameof(Shaders))]
        public void ShaderHasNoErrors(string path)
        {
            Assert.That(ShaderUtil.ShaderHasError(AssetDatabase.LoadAssetAtPath<Shader>(path)), Is.False);
        }

        /// <summary>One entry of the buffer exists in C# and in the shader. A difference turns all slimes into garbage.</summary>
        [Test]
        public void InstanceLayoutIsTheSameInCSharpAndShader()
        {
            string code = File.ReadAllText(ShaderPath);
            string body = Regex.Match(code, @"struct SlimeInstance\s*\{(.*?)\n\};", RegexOptions.Singleline).Groups[1].Value;
            var inShader = new List<string>();
            foreach (Match field in Regex.Matches(body, @"^\s*float4 (\w+)(?:\[(\d+)\])?;", RegexOptions.Multiline))
            {
                int count = field.Groups[2].Success ? int.Parse(field.Groups[2].Value) : 1;
                inShader.AddRange(Enumerable.Range(0, count).Select(i => (field.Groups[1].Value.Replace("contacts", "contact") + (count > 1 ? i.ToString() : "")).ToLowerInvariant()));
            }

            Type instance = typeof(SlimeBody).Assembly.GetType("Slimes.SlimeInstance");
            List<string> inCSharp = instance.GetFields(BindingFlags.Public | BindingFlags.Instance)
                .OrderBy(field => field.MetadataToken).Select(field => field.Name.ToLowerInvariant()).ToList();
            var size = (int)instance.GetField("Size").GetRawConstantValue();

            Assert.That(inShader, Is.EqualTo(inCSharp));
            Assert.That(size, Is.EqualTo(inCSharp.Count * 16));
        }

        /// <summary>The shader repeats some constants of the body and of the ground samples.</summary>
        [Test]
        public void ShaderConstantsMatchTheBody()
        {
            string code = File.ReadAllText(ShaderPath);

            Assert.That(NumberIn(code, @"SlimeHeight = ([\d.]+)"), Is.EqualTo(SlimeBody.RestHeight).Within(1e-5f));
            Assert.That(NumberIn(code, @"SlimeCenter = float3\(0\.0, ([\d.]+)"), Is.EqualTo(SlimeBody.RestCenterHeight).Within(1e-5f));
            Assert.That(NumberIn(code, @"SlimeSoftRadius = ([\d.]+)"), Is.EqualTo(SlimeBody.SoftRadius).Within(1e-5f));
            Assert.That(NumberIn(code, @"SlimeGroundRing = ([\d.]+)"), Is.EqualTo(GroundRadius("InnerRadius")).Within(1e-5f));
            Assert.That(GroundRadius("OuterRadius"), Is.EqualTo(2f * GroundRadius("InnerRadius")).Within(1e-5f));
        }

        /// <summary>Radius of a ring of ground samples. The type is internal.</summary>
        private static float GroundRadius(string ring)
        {
            return (float)typeof(SlimeBody).Assembly.GetType("Slimes.SlimeGround").GetField(ring).GetRawConstantValue();
        }

        /// <summary>Every tier needs a material and has to cost less than the one before.</summary>
        [Test]
        public void QualityTiersGetCheaper()
        {
            var profile = Load<SlimeQualityProfile>("Settings/Slime/SlimeQualityProfile.asset");
            SlimeQualityProfile.Tier last = null;
            foreach (SlimeQuality quality in Enum.GetValues(typeof(SlimeQuality)))
            {
                SlimeQualityProfile.Tier tier = profile.Get(quality);
                Assert.That(tier.Material, Is.Not.Null, quality.ToString());
                Assert.That(tier.SimulationRate, Is.GreaterThan(0));
                Assert.That(tier.FrameInterval, Is.GreaterThan(0));
                if (last != null)
                {
                    Assert.That(tier.SimulationRate, Is.LessThanOrEqualTo(last.SimulationRate), quality.ToString());
                    Assert.That(tier.FrameInterval, Is.GreaterThanOrEqualTo(last.FrameInterval), quality.ToString());
                    Assert.That(quality == SlimeQuality.Minimal || tier.MaxDistance > last.MaxDistance, Is.True, quality.ToString());
                }

                last = tier;
            }
        }

        /// <summary>The numbers for merging and carrying depend on each other.</summary>
        [Test]
        public void TuningIsConsistent()
        {
            var tuning = Load<SlimeTuning>("Settings/Slime/SlimeTuning.asset");

            Assert.That(tuning.Quality, Is.Not.Null);
            Assert.That(tuning.Handful, Is.LessThan(tuning.MaxLiftedVolume), "a handful must be light enough to carry");
            Assert.That(tuning.MaxLiftedVolume, Is.LessThan(tuning.MaxMergedVolume), "otherwise there would be no mass");
            Assert.That(tuning.MergeTime, Is.GreaterThan(0f));
            Assert.That(tuning.Forces.BondTime, Is.GreaterThan(0f));
        }

        /// <summary>Every event has a sound, and no list has gaps.</summary>
        [TestCaseSource(nameof(SoundSets))]
        public void SoundSetCoversEveryEvent(string path)
        {
            var sounds = AssetDatabase.LoadAssetAtPath<SlimeSoundSet>(path);
            foreach (SlimeImpactKind kind in Enum.GetValues(typeof(SlimeImpactKind)))
            {
                Assert.That(sounds.Pick(kind), Is.Not.Null, kind.ToString());
            }

            Assert.That(sounds.Pick((SlimeImpactKind)999), Is.Null);
            Assert.That(sounds.Pitch, Is.GreaterThan(0f));
            Assert.That(sounds.Volume, Is.GreaterThan(0f));
        }

        /// <summary>Empty lists and gaps stay silent instead of causing errors.</summary>
        [Test]
        public void SoundSetStepsOverGaps()
        {
            var sounds = ScriptableObject.CreateInstance<SlimeSoundSet>();
            Assert.That(sounds.Pick(SlimeImpactKind.Landed), Is.Null);

            AudioClip clip = AudioClip.Create("Test", 100, 1, 44100, false);
            var serialized = new SerializedObject(sounds);
            SerializedProperty list = serialized.FindProperty("_land");
            list.arraySize = 3;
            list.GetArrayElementAtIndex(1).objectReferenceValue = clip;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            for (var i = 0; i < 20; i++)
            {
                Assert.That(sounds.Pick(SlimeImpactKind.Landed), Is.SameAs(clip));
            }
        }

        /// <summary>Values outside these ranges would freeze a slime or make it restless.</summary>
        [TestCaseSource(nameof(Personalities))]
        public void PersonalityHasUsableValues(string path)
        {
            var personality = AssetDatabase.LoadAssetAtPath<SlimePersonality>(path);

            Assert.That(personality.Effort, Is.InRange(0.1f, 1f));
            Assert.That(personality.Rest.x, Is.GreaterThanOrEqualTo(0f));
            Assert.That(personality.Rest.y, Is.GreaterThanOrEqualTo(personality.Rest.x));
            Assert.That(personality.HopChance, Is.InRange(0f, 1f));
            Assert.That(personality.Sociability, Is.InRange(-1f, 1f));
            Assert.That(personality.NoticeDistance, Is.GreaterThanOrEqualTo(0f));
            Assert.That(Enum.IsDefined(typeof(SlimeExpression), personality.Mood), Is.True);
            Assert.That(Enum.IsDefined(typeof(SlimeExpression), personality.TouchExpression), Is.True);
            Assert.That(Enum.IsDefined(typeof(SlimeExpression), personality.GrabExpression), Is.True);
            Assert.That(Enum.IsDefined(typeof(SlimeTouchResponse), personality.TouchResponse), Is.True);
        }

        /// <summary>Every ingredient on its own has to give a slime.</summary>
        [TestCaseSource(nameof(Ingredients))]
        public void IngredientGivesASlime(string path)
        {
            var portion = new SlimePortion { Ingredient = AssetDatabase.LoadAssetAtPath<SlimeIngredient>(path), Amount = 1f };

            Assert.That(SlimeMixture.TryMix(new[] { portion }, out SlimeProperties result), Is.True);
            Assert.That(result.Volume, Is.GreaterThan(0f));
        }

        /// <summary>Reads a number from the shader code. A decimal point is used in every language of the computer.</summary>
        private static float NumberIn(string code, string pattern)
        {
            Match match = Regex.Match(code, pattern);
            Assert.That(match.Success, Is.True, pattern);
            return float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        /// <summary>Loads an asset of the project and fails with its path if it is missing.</summary>
        private static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(Root + path);
            Assert.That(asset, Is.Not.Null, path);
            return asset;
        }

        /// <summary>Finds all assets of a kind, so new ones are tested without changing this file.</summary>
        private static IEnumerable<string> PathsOf(string filter, string folder)
        {
            return AssetDatabase.FindAssets(filter, new[] { Root + folder }).Select(AssetDatabase.GUIDToAssetPath).Distinct();
        }
    }
}
