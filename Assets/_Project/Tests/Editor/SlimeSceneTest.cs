using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Slimes.Tests
{
    /// <summary>
    /// Base for tests with real physics: enters play mode with a floor, a camera and the SlimeWorld prefab. Every frame
    /// lasts exactly one physics step, so the tests run faster than real time and independent of the computer.
    /// </summary>
    public abstract class SlimeSceneTest
    {
        protected const float Frame = 0.02f;

        private const string PrefabFolder = "Assets/_Project/Prefabs/Slime/";

        protected SlimeWorld World { get; private set; }
        protected Camera Viewer { get; private set; }
        protected GameObject Floor { get; private set; }

        /// <summary>Everything that happened to any slime since the start or the last Clear.</summary>
        protected List<SlimeImpact> Impacts { get; } = new List<SlimeImpact>();

        /// <summary>Starts play mode and builds the scene. The seed makes random behaviour repeatable.</summary>
        [UnitySetUp]
        public IEnumerator EnterScene()
        {
            yield return new EnterPlayMode();
            Time.captureDeltaTime = Frame;
            UnityEngine.Random.InitState(1);
            Impacts.Clear();

            Floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Floor.name = "Floor";
            Floor.transform.position = Vector3.down * 0.5f;
            Floor.transform.localScale = new Vector3(40f, 1f, 40f);

            // The empty scene of the test runner may bring its own camera, which Camera.main would find.
            foreach (Camera other in Camera.allCameras)
            {
                other.gameObject.SetActive(false);
            }

            Viewer = new GameObject("Viewer") { tag = "MainCamera" }.AddComponent<Camera>();
            Viewer.transform.SetPositionAndRotation(new Vector3(0f, 2f, -5f), Quaternion.Euler(15f, 0f, 0f));

            World = Object.Instantiate(Prefab("SlimeWorld")).GetComponent<SlimeWorld>();
            World.Impact += Impacts.Add;
            yield return null;
        }

        /// <summary>Leaves play mode, which also removes everything a test has created.</summary>
        [UnityTearDown]
        public IEnumerator LeaveScene()
        {
            Time.captureDeltaTime = 0f;
            yield return new ExitPlayMode();
        }

        /// <summary>Creates an ordinary slime.</summary>
        protected SlimeBody Spawn(Vector3 position, float volume = 1f, float firmness = 0.5f, float stickiness = 0.4f)
        {
            var slime = Object.Instantiate(Prefab("Slime"), position, Quaternion.identity, World.transform).GetComponent<SlimeBody>();
            SlimeProperties properties = SlimeProperties.Default;
            properties.Volume = volume;
            properties.Firmness = firmness;
            properties.Stickiness = stickiness;
            slime.Configure(properties);
            return slime;
        }

        /// <summary>Creates a living slime. Without a brain it only does what the test says.</summary>
        protected LivingSlime SpawnLiving(Vector3 position, string personality = null)
        {
            var slime = Object.Instantiate(Prefab("LivingSlime"), position, Quaternion.identity, World.transform).GetComponent<LivingSlime>();
            var brain = slime.GetComponent<SlimeBrain>();
            brain.enabled = personality != null;
            if (personality != null)
            {
                brain.Personality = AssetDatabase.LoadAssetAtPath<SlimePersonality>($"Assets/_Project/Settings/Slime/Personalities/{personality}.asset");
            }

            return slime;
        }

        /// <summary>Creates a box that slimes collide with.</summary>
        protected static GameObject Box(Vector3 center, Vector3 size)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.transform.position = center;
            box.transform.localScale = size;
            return box;
        }

        /// <summary>Lets the game run for some seconds of game time.</summary>
        protected static IEnumerator Run(float seconds)
        {
            return Run(seconds, () => { });
        }

        /// <summary>Lets the game run and does something every frame, for example move a hand.</summary>
        protected static IEnumerator Run(float seconds, Action everyFrame)
        {
            float end = Time.time + seconds - Frame * 0.5f;
            while (Time.time < end)
            {
                everyFrame();
                yield return NextFrame();
            }
        }

        /// <summary>Waits until something happens and fails if it takes too long.</summary>
        protected static IEnumerator Until(Func<bool> condition, float timeout, string what, Action everyFrame = null)
        {
            float end = Time.time + timeout;
            while (!condition())
            {
                Assert.That(Time.time, Is.LessThan(end), $"took too long: {what}");
                everyFrame?.Invoke();
                yield return NextFrame();
            }
        }

        /// <summary>Waits for a real frame of the game. The test runner also updates in between.</summary>
        protected static IEnumerator NextFrame()
        {
            int frame = Time.frameCount;
            while (Time.frameCount == frame)
            {
                yield return null;
            }
        }

        /// <summary>Number of events of a kind, optionally only of one slime.</summary>
        protected int CountOf(SlimeImpactKind kind, SlimeBody slime = null)
        {
            return Impacts.Count(impact => impact.Kind == kind && (slime == null || impact.Body == slime));
        }

        /// <summary>Volume of all slimes together. Merging and tearing must never change it.</summary>
        protected float TotalVolume()
        {
            return World.Bodies.Sum(body => body.Properties.Volume);
        }

        /// <summary>Loads a slime prefab.</summary>
        protected static GameObject Prefab(string name)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}{name}.prefab");
        }

        /// <summary>Loads a shape by the last part of its name.</summary>
        protected static SlimeShape Shape(string name)
        {
            return AssetDatabase.LoadAssetAtPath<SlimeShape>($"Assets/_Project/Settings/Slime/SlimeShape_{name}.asset");
        }

        /// <summary>Reads a private field. Only for states that cannot be seen from outside.</summary>
        protected static T Peek<T>(object target, string field)
        {
            FieldInfo info = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.That(info, Is.Not.Null, $"{target.GetType().Name}.{field}");
            return (T)info.GetValue(target);
        }

        /// <summary>Sets a private Inspector value at runtime.</summary>
        protected static void Set(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
