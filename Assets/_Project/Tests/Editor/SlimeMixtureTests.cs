using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Slimes.Tests
{
    public sealed class SlimeMixtureTests
    {
        /// <summary>Missing ingredients and empty portions must not create a slime.</summary>
        [Test]
        public void NothingToMixGivesNoSlime()
        {
            Assert.That(SlimeMixture.TryMix(Array.Empty<SlimePortion>(), out _), Is.False);

            var empty = new[] { new SlimePortion { Ingredient = null, Amount = 1f }, new SlimePortion { Ingredient = Create(1f, 0.5f), Amount = 0f } };
            Assert.That(SlimeMixture.TryMix(empty, out _), Is.False);
        }

        /// <summary>Portions weigh the properties, while the volume is the sum of all portions.</summary>
        [Test]
        public void PropertiesAreAveragedAndVolumeAddsUp()
        {
            var portions = new[]
            {
                new SlimePortion { Ingredient = Create(0.5f, 1f), Amount = 3f },
                new SlimePortion { Ingredient = Create(0.25f, 0f), Amount = 1f }
            };

            Assert.That(SlimeMixture.TryMix(portions, out SlimeProperties result), Is.True);
            Assert.That(result.Firmness, Is.EqualTo(0.75f).Within(1e-4f));
            Assert.That(result.Volume, Is.EqualTo(1.75f).Within(1e-4f));
        }

        /// <summary>Converting a scale to volume and back must not change it.</summary>
        [Test]
        public void ScaleAndVolumeConvertBothWays()
        {
            SlimeProperties properties = SlimeProperties.Default;
            properties.Volume = SlimeProperties.VolumeForScale(0.8f);

            Assert.That(properties.Scale, Is.EqualTo(0.8f).Within(1e-4f));
        }

        /// <summary>Creates an ingredient in memory. Its fields are private, so they are set through serialization.</summary>
        private static SlimeIngredient Create(float volume, float firmness)
        {
            var ingredient = ScriptableObject.CreateInstance<SlimeIngredient>();
            var serialized = new SerializedObject(ingredient);
            serialized.FindProperty("_volume").floatValue = volume;
            serialized.FindProperty("_firmness").floatValue = firmness;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return ingredient;
        }

        /// <summary>Blending mixes the properties by share and leaves the volume to the caller.</summary>
        [Test]
        public void BlendingTakesOverTheShareOfTheOtherSlime()
        {
            SlimeProperties soft = SlimeProperties.Default;
            soft.Firmness = 0f;
            soft.Volume = 2f;
            soft.Color = Color.black;
            SlimeProperties firm = soft;
            firm.Firmness = 1f;
            firm.Volume = 5f;
            firm.Color = Color.white;

            SlimeProperties mixed = SlimeProperties.Blend(soft, firm, 0.25f);

            Assert.AreEqual(0.25f, mixed.Firmness, 1e-4f);
            Assert.AreEqual(0.25f, mixed.Color.r, 1e-4f);
            Assert.AreEqual(2f, mixed.Volume, 1e-4f);
        }
    }
}