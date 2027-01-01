using NUnit.Framework;
using UnityEngine;

namespace Slimes.Tests
{
    public sealed class SlimeJiggleSolverTests
    {
        private const float Step = 1f / 120f;
        private const int MaxSteps = 12;

        private readonly SlimeJiggleParams _settings = new SlimeJiggleSettings().ToParams(0.5f);

        /// <summary>All movement has to fade completely, otherwise slimes would never fall asleep.</summary>
        [Test]
        public void ComesBackToRestAfterHardLandingAndImpact()
        {
            var solver = new SlimeJiggleSolver();
            solver.AddVelocityChange(new Vector3(5f, -12f, 0f), Vector3.zero, _settings);
            solver.AddImpact(new Vector3(0f, 0f, 3f), 0.6f, _settings);

            Simulate(ref solver, 6f, 1f / 60f, Vector3.zero);

            Assert.That(solver.Squash, Is.EqualTo(0f).Within(0.002f));
            Assert.That(solver.TipSway.magnitude, Is.EqualTo(0f).Within(0.002f));
            Assert.That(solver.Dent, Is.EqualTo(0f).Within(0.002f));
            Assert.That(solver.Ripple, Is.EqualTo(0f).Within(0.0001f));
        }

        /// <summary>Even absurd input must not tear the mesh apart.</summary>
        [Test]
        public void StaysInsideLimitsUnderExtremeInput()
        {
            var solver = new SlimeJiggleSolver();
            for (var i = 0; i < 600; i++)
            {
                float side = i % 14 < 7 ? 40f : -40f;
                solver.AddVelocityChange(new Vector3(-side, side, 0f), new Vector3(side, 0f, -side), _settings);
                solver.AddImpact(new Vector3(20f, -20f, 5f), 1f, _settings);
                solver.AddTurn(side, _settings);
                solver.Advance(1f / 60f, Step, MaxSteps, new Vector3(side, 0f, 0f), 0f, 2f, _settings);

                Assert.That(Mathf.Abs(solver.Squash), Is.LessThanOrEqualTo(_settings.MaxSquash));
                Assert.That(solver.TipSway.magnitude, Is.LessThanOrEqualTo(_settings.MaxTipSway + 1e-4f));
                Assert.That(solver.BodySway.magnitude, Is.LessThanOrEqualTo(_settings.MaxBodySway + 1e-4f));
                Assert.That(Mathf.Abs(solver.Twist), Is.LessThanOrEqualTo(_settings.MaxTwist));
            }
        }

        /// <summary>The gel must look the same at 24 and 120 FPS.</summary>
        [Test]
        public void MovesTheSameAtDifferentFrameRates()
        {
            var slow = new SlimeJiggleSolver();
            var fast = new SlimeJiggleSolver();
            slow.AddVelocityChange(new Vector3(3f, -5f, 0f), Vector3.zero, _settings);
            fast.AddVelocityChange(new Vector3(3f, -5f, 0f), Vector3.zero, _settings);

            Simulate(ref slow, 0.5f, 1f / 24f, Vector3.zero);
            Simulate(ref fast, 0.5f, 1f / 120f, Vector3.zero);

            // One simulation step of tolerance: both run the same steps, but may stop one step apart.
            Assert.That(slow.Squash, Is.EqualTo(fast.Squash).Within(0.05f));
            Assert.That(slow.TipSway.x, Is.EqualTo(fast.TipSway.x).Within(0.05f));
        }

        /// <summary>A landing flattens the slime first, then it stretches slightly beyond its rest height.</summary>
        [Test]
        public void LandingSquashesFirstAndThenOvershootsSoftly()
        {
            var solver = new SlimeJiggleSolver();
            solver.AddVelocityChange(new Vector3(0f, -6f, 0f), Vector3.zero, _settings);

            var lowest = 0f;
            var highestAfterwards = 0f;
            for (var i = 0; i < 120; i++)
            {
                solver.Advance(1f / 60f, Step, MaxSteps, Vector3.zero, 0f, 1f, _settings);
                if (solver.Squash < lowest)
                {
                    lowest = solver.Squash;
                    highestAfterwards = 0f;
                }

                highestAfterwards = Mathf.Max(highestAfterwards, solver.Squash);
            }

            Assert.That(lowest, Is.LessThan(-0.2f));
            Assert.That(highestAfterwards, Is.GreaterThan(0.03f).And.LessThan(-lowest));
        }

        /// <summary>When starting to move, the tip lags behind further than the body.</summary>
        [Test]
        public void TipTrailsBehindTheBodyWhenStarting()
        {
            var solver = new SlimeJiggleSolver();
            var velocity = new Vector3(4f, 0f, 0f);
            solver.AddVelocityChange(Vector3.zero, velocity, _settings);

            Simulate(ref solver, 0.1f, 1f / 60f, velocity);

            Assert.That(solver.TipSway.x, Is.LessThan(solver.BodySway.x));
            Assert.That(solver.BodySway.x, Is.LessThan(0f));
        }

        /// <summary>Firmness has to be visible in how far a slime flattens.</summary>
        [Test]
        public void SoftSlimeSquashesFurtherThanFirmSlime()
        {
            Assert.That(DeepestSquash(0f), Is.LessThan(DeepestSquash(1f) - 0.05f));
        }

        /// <summary>Calm slimes skip their animation, so calm may only be reported at rest.</summary>
        [Test]
        public void ReportsCalmOnlyAtRest()
        {
            var solver = new SlimeJiggleSolver();
            Assert.That(solver.IsCalm(0f), Is.True);

            solver.AddImpact(Vector3.forward, 0.5f, _settings);
            solver.Advance(1f / 60f, Step, MaxSteps, Vector3.zero, 0f, 1f, _settings);
            Assert.That(solver.IsCalm(0f), Is.False);

            Simulate(ref solver, 8f, 1f / 60f, Vector3.zero);
            Assert.That(solver.IsCalm(0f), Is.True);
        }

        /// <summary>Lowest squash after the same landing for a given firmness.</summary>
        private static float DeepestSquash(float firmness)
        {
            SlimeJiggleParams settings = new SlimeJiggleSettings().ToParams(firmness);
            var solver = new SlimeJiggleSolver();
            solver.AddVelocityChange(new Vector3(0f, -6f, 0f), Vector3.zero, settings);
            var lowest = 0f;
            for (var i = 0; i < 60; i++)
            {
                solver.Advance(1f / 60f, Step, MaxSteps, Vector3.zero, 0f, 1f, settings);
                lowest = Mathf.Min(lowest, solver.Squash);
            }

            return lowest;
        }

        /// <summary>Advances the solver over a duration in seconds with constant speed.</summary>
        private void Simulate(ref SlimeJiggleSolver solver, float duration, float frameTime, Vector3 velocity)
        {
            int frames = Mathf.RoundToInt(duration / frameTime);
            for (var i = 0; i < frames; i++)
            {
                solver.Advance(frameTime, Step, MaxSteps, velocity, 0f, 1f, _settings);
            }
        }
    }
}
