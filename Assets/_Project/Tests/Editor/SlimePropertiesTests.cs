using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Slimes.Tests
{
    /// <summary>Properties, colours, springs and the ingredient mixture. No scene needed.</summary>
    public sealed class SlimePropertiesTests
    {
        private const float Tolerance = 1e-4f;

        /// <summary>Eight times the volume is twice as wide.</summary>
        [Test]
        public void ScaleGrowsWithTheCubeRootOfTheVolume()
        {
            SlimeProperties small = SlimeProperties.Default;
            small.Volume = 1f;
            SlimeProperties large = small;
            large.Volume = 8f;

            Assert.That(large.Scale, Is.EqualTo(small.Scale * 2f).Within(Tolerance));
        }

        /// <summary>A slime without volume must not get scale 0, which would divide by zero everywhere.</summary>
        [TestCase(0f)]
        [TestCase(-5f)]
        public void ScaleStaysPositiveWithoutVolume(float volume)
        {
            SlimeProperties properties = SlimeProperties.Default;
            properties.Volume = volume;

            Assert.That(properties.Scale, Is.GreaterThan(0f));
        }

        /// <summary>The ends of a blend are exactly the two slimes, apart from the volume.</summary>
        [Test]
        public void BlendReachesBothEnds()
        {
            var first = new SlimeProperties { Firmness = 0.1f, Stickiness = 0.2f, Clarity = 0.3f, Volume = 1f, Color = Color.red };
            var second = new SlimeProperties { Firmness = 0.9f, Stickiness = 0.8f, Clarity = 0.7f, Volume = 4f, Color = Color.blue };

            SlimeProperties start = SlimeProperties.Blend(first, second, 0f);
            SlimeProperties end = SlimeProperties.Blend(first, second, 1f);

            Assert.That(start, Is.EqualTo(first));
            Assert.That(end.Firmness, Is.EqualTo(0.9f).Within(Tolerance));
            Assert.That(end.Stickiness, Is.EqualTo(0.8f).Within(Tolerance));
            Assert.That(end.Clarity, Is.EqualTo(0.7f).Within(Tolerance));
            Assert.That(end.Color, Is.EqualTo(Color.blue));
            Assert.That(end.Volume, Is.EqualTo(1f), "the caller decides about the volume");
        }

        /// <summary>Palettes blend all three shades.</summary>
        [Test]
        public void PaletteBlendMixesAllShades()
        {
            var dark = new SlimePalette { Body = Color.black, Deep = Color.black, Glow = Color.black };
            var bright = new SlimePalette { Body = Color.white, Deep = Color.white, Glow = Color.white };

            SlimePalette mixed = SlimePalette.Blend(dark, bright, 0.5f);

            Assert.That(mixed.Body.r, Is.EqualTo(0.5f).Within(Tolerance));
            Assert.That(mixed.Deep.g, Is.EqualTo(0.5f).Within(Tolerance));
            Assert.That(mixed.Glow.b, Is.EqualTo(0.5f).Within(Tolerance));
        }

        /// <summary>The derived palette keeps the body colour, darkens the foot and brightens the glow.</summary>
        [TestCase(0.55f, 0.92f, 0.80f)]
        [TestCase(0.9f, 0.2f, 0.2f)]
        [TestCase(0.3f, 0.3f, 0.3f)]
        public void PaletteFromColorHasADarkerFootAndABrighterGlow(float r, float g, float b)
        {
            var body = new Color(r, g, b);

            SlimePalette palette = SlimePalette.FromColor(body);

            Assert.That(palette.Body, Is.EqualTo(body));
            Assert.That(palette.Deep.maxColorComponent, Is.LessThan(body.maxColorComponent));
            Assert.That(palette.Glow.maxColorComponent, Is.GreaterThan(body.maxColorComponent));
        }

        /// <summary>Influence decides how much an ingredient counts, independent of its volume.</summary>
        [Test]
        public void InfluenceWeighsTheProperties()
        {
            SlimeIngredient strong = Ingredient(0.1f, 3f, 1f, 1f, 0f, Color.red, 1f);
            SlimeIngredient weak = Ingredient(0.1f, 1f, 0f, 0f, 1f, Color.red, 1f);

            Assert.That(SlimeMixture.TryMix(Portions((strong, 1f), (weak, 1f)), out SlimeProperties result), Is.True);

            Assert.That(result.Firmness, Is.EqualTo(0.75f).Within(Tolerance));
            Assert.That(result.Stickiness, Is.EqualTo(0.75f).Within(Tolerance));
            Assert.That(result.Clarity, Is.EqualTo(0.25f).Within(Tolerance));
        }

        /// <summary>Colourless ingredients leave the colour to the others, and the result is always opaque.</summary>
        [Test]
        public void ColorStrengthDecidesAboutTheColor()
        {
            SlimeIngredient dye = Ingredient(0.1f, 1f, 0f, 0f, 0f, new Color(1f, 0f, 0f, 0f), 1f);
            SlimeIngredient colorless = Ingredient(1f, 1f, 0f, 0f, 0f, Color.blue, 0f);

            SlimeMixture.TryMix(Portions((dye, 1f), (colorless, 5f)), out SlimeProperties result);

            Assert.That(result.Color, Is.EqualTo(new Color(1f, 0f, 0f, 1f)));
        }

        /// <summary>Without any dye the usual slime colour remains.</summary>
        [Test]
        public void MixtureWithoutDyeKeepsTheDefaultColor()
        {
            SlimeIngredient colorless = Ingredient(1f, 1f, 0f, 0f, 0f, Color.blue, 0f);

            SlimeMixture.TryMix(Portions((colorless, 1f)), out SlimeProperties result);

            Assert.That(result.Color, Is.EqualTo(SlimeProperties.Default.Color));
        }

        /// <summary>Negative amounts are ignored instead of taking slime away.</summary>
        [Test]
        public void NegativeAmountsDoNotCount()
        {
            SlimeIngredient any = Ingredient(1f, 1f, 1f, 1f, 1f, Color.red, 1f);

            Assert.That(SlimeMixture.TryMix(Portions((any, 2f), (any, -1f)), out SlimeProperties result), Is.True);

            Assert.That(result.Volume, Is.EqualTo(2f).Within(Tolerance));
        }

        /// <summary>Ingredients without volume or without influence cannot form a slime.</summary>
        [TestCase(0f, 1f)]
        [TestCase(1f, 0f)]
        public void NoSlimeWithoutVolumeOrInfluence(float volume, float influence)
        {
            SlimeIngredient empty = Ingredient(volume, influence, 0.5f, 0.5f, 0.5f, Color.red, 1f);

            Assert.That(SlimeMixture.TryMix(Portions((empty, 1f)), out _), Is.False);
        }

        /// <summary>Both spring types settle at their target.</summary>
        [Test]
        public void SpringsSettleAtTheirTarget()
        {
            var single = new SlimeSpring();
            var pair = new SlimeSpring2();
            var target = new Vector2(-1f, 2f);
            for (var i = 0; i < 600; i++)
            {
                single.Step(1f, 2f, 0.4f, 1f / 120f);
                pair.Step(target, 2f, 0.4f, 1f / 120f);
            }

            Assert.That(single.Value, Is.EqualTo(1f).Within(0.001f));
            Assert.That(single.Velocity, Is.EqualTo(0f).Within(0.001f));
            Assert.That(Vector2.Distance(pair.Value, target), Is.LessThan(0.001f));
        }

        /// <summary>Little damping swings past the target, full damping does not.</summary>
        [Test]
        public void DampingDecidesAboutOvershoot()
        {
            Assert.That(HighestValue(0.1f), Is.GreaterThan(1.3f));
            Assert.That(HighestValue(1f), Is.LessThan(1.01f));
        }

        /// <summary>Medium firmness gives the values of the Inspector, soft slime is slower and moves further.</summary>
        [Test]
        public void FirmnessScalesTheJiggle()
        {
            var settings = new SlimeJiggleSettings();
            SlimeJiggleParams soft = settings.ToParams(0f);
            SlimeJiggleParams medium = settings.ToParams(0.5f);
            SlimeJiggleParams firm = settings.ToParams(1f);

            Assert.That(medium.BodyFrequency, Is.EqualTo(2.9f).Within(Tolerance));
            Assert.That(medium.MaxSquash, Is.EqualTo(0.42f).Within(Tolerance));
            Assert.That(soft.SquashFrequency, Is.LessThan(medium.SquashFrequency));
            Assert.That(firm.SquashFrequency, Is.GreaterThan(medium.SquashFrequency));
            Assert.That(soft.MaxSquash, Is.GreaterThan(medium.MaxSquash));
            Assert.That(firm.MaxSquash, Is.LessThan(medium.MaxSquash));
        }

        /// <summary>Highest value a spring reaches on its way to 1.</summary>
        private static float HighestValue(float damping)
        {
            var spring = new SlimeSpring();
            var highest = 0f;
            for (var i = 0; i < 480; i++)
            {
                spring.Step(1f, 2f, damping, 1f / 240f);
                highest = Mathf.Max(highest, spring.Value);
            }

            return highest;
        }

        /// <summary>Shorter way to write a list of portions.</summary>
        private static SlimePortion[] Portions(params (SlimeIngredient ingredient, float amount)[] parts)
        {
            return System.Array.ConvertAll(parts, part => new SlimePortion { Ingredient = part.ingredient, Amount = part.amount });
        }

        /// <summary>Creates an ingredient in memory. Its fields are private, so they are set through serialization.</summary>
        private static SlimeIngredient Ingredient(float volume, float influence, float firmness, float stickiness, float clarity, Color color, float colorStrength)
        {
            var ingredient = ScriptableObject.CreateInstance<SlimeIngredient>();
            var serialized = new SerializedObject(ingredient);
            serialized.FindProperty("_volume").floatValue = volume;
            serialized.FindProperty("_influence").floatValue = influence;
            serialized.FindProperty("_firmness").floatValue = firmness;
            serialized.FindProperty("_stickiness").floatValue = stickiness;
            serialized.FindProperty("_clarity").floatValue = clarity;
            serialized.FindProperty("_color").colorValue = color;
            serialized.FindProperty("_colorStrength").floatValue = colorStrength;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return ingredient;
        }
    }
}
