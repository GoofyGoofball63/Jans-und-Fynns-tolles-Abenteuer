using System.Collections;
using NUnit.Framework;
using Slimes;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Laboratory.Tests
{
    /// <summary>Starts the real scene and lets the wind blow.</summary>
    public sealed class WindTests
    {
        private const float Frame = 0.05f;
        private static readonly int WindId = Shader.PropertyToID("_MapWind");

        private Wind _wind;

        /// <summary>Starts play mode with the laboratory and puts the camera in front of the door.</summary>
        [UnitySetUp]
        public IEnumerator EnterLaboratory()
        {
            yield return new EnterPlayMode();
            Time.captureDeltaTime = Frame;
            Random.InitState(1);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/Laboratory.unity", new LoadSceneParameters(LoadSceneMode.Single));
            _wind = Object.FindAnyObjectByType<Wind>();
            Camera.main.transform.SetPositionAndRotation(new Vector3(0f, 1.7f, -18f), Quaternion.Euler(0f, 180f, 0f));
        }

        /// <summary>Leaves play mode.</summary>
        [UnityTearDown]
        public IEnumerator LeaveLaboratory()
        {
            Time.captureDeltaTime = 0f;
            yield return new ExitPlayMode();
        }

        /// <summary>The wind changes, moves the plants and carries streaks. With low quality everything stands still.</summary>
        [UnityTest]
        public IEnumerator WindBlowsUnlessTheQualityIsLow()
        {
            ParticleSystem streaks = _wind.transform.Find("Streaks").GetComponent<ParticleSystem>();
            float weakest = 1f, strongest = 0f, clock = -1f;
            var mostStreaks = 0;
            float end = Time.time + 60f;
            while (Time.time < end)
            {
                yield return null;
                weakest = Mathf.Min(weakest, _wind.Strength);
                strongest = Mathf.Max(strongest, _wind.Strength);
                mostStreaks = Mathf.Max(mostStreaks, streaks.particleCount);
                float now = Shader.GetGlobalVector(WindId).w;
                Assert.That(now, Is.GreaterThanOrEqualTo(clock), "the wind jumps back");
                clock = now;
            }

            Assert.That(weakest, Is.LessThan(0.5f), "never calm");
            Assert.That(strongest, Is.GreaterThan(0.8f), "no gust within a minute");
            Assert.That(mostStreaks, Is.Positive, "no streaks");
            Assert.That(clock, Is.Positive);

            Object.FindAnyObjectByType<GraphicsQuality>().Quality = SlimeQualityMode.Low;
            clock = Shader.GetGlobalVector(WindId).w;
            for (var i = 0; i < 5; i++)
            {
                yield return null;
            }

            Assert.That(_wind.Reach, Is.Zero);
            Assert.That(Shader.GetGlobalVector(WindId).w, Is.EqualTo(clock));
        }
    }
}
