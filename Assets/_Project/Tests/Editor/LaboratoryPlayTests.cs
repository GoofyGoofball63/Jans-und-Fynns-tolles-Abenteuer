using System.Collections;
using System.Linq;
using NUnit.Framework;
using Players;
using Slimes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Laboratory.Tests
{
    /// <summary>Starts the real scene, walks around in it and puts slimes on the meadow.</summary>
    public sealed class LaboratoryPlayTests
    {
        private const float Frame = 0.02f;
        private static readonly Vector3 Meadow = new Vector3(-20f, 0f, -24f);
        private static readonly int SpotsId = Shader.PropertyToID("_GrassSpots");
        private static readonly int StrengthsId = Shader.PropertyToID("_GrassSpotStrengths");
        private static readonly int CountId = Shader.PropertyToID("_GrassSpotCount");

        private PlayerController _player;
        private Keyboard _keyboard;
        private Mouse _mouse;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;

        /// <summary>Starts play mode with the laboratory and a keyboard.</summary>
        [UnitySetUp]
        public IEnumerator EnterLaboratory()
        {
            yield return new EnterPlayMode();
            Time.captureDeltaTime = Frame;
            Random.InitState(1);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/Laboratory.unity", new LoadSceneParameters(LoadSceneMode.Single));
            _player = Object.FindAnyObjectByType<PlayerController>();
            // Without this, keys only count while the Game view has the focus.
            _background = InputSystem.settings.backgroundBehavior;
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _keyboard.MakeCurrent();
            _mouse = InputSystem.AddDevice<Mouse>();
            _mouse.MakeCurrent();
            yield return Wait(0.5f);
        }

        /// <summary>Leaves play mode.</summary>
        [UnityTearDown]
        public IEnumerator LeaveLaboratory()
        {
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.RemoveDevice(_mouse);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
            Time.captureDeltaTime = 0f;
            yield return new ExitPlayMode();
        }

        /// <summary>The player stands on the floor, walks with W and stays inside as long as the door is locked.</summary>
        [UnityTest]
        public IEnumerator PlayerWalksButNotThroughWalls()
        {
            Vector3 start = _player.transform.position;
            Assert.That(start.y, Is.EqualTo(0f).Within(0.15f), "does not stand on the floor");

            yield return Hold(1f, Key.W);
            Vector3 way = _player.transform.position - start;
            Assert.That(Vector3.Dot(way, _player.transform.forward), Is.GreaterThan(1.5f), "does not walk");

            // The locked door is right behind the spawn.
            _player.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            yield return Hold(5f, Key.W, Key.LeftShift);
            Assert.That(_player.transform.position.z, Is.GreaterThan(-6.5f), "walked through the locked door");
        }

        /// <summary>F flies through walls and F again lands, but never inside a wall.</summary>
        [UnityTest]
        public IEnumerator FlyingLeadsThroughTheLockedDoor()
        {
            yield return Hold(0.1f, Key.F);
            Assert.That(_player.IsFlying, Is.True);
            _player.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            yield return Hold(0.6f, Key.Space);
            yield return Hold(2f, Key.W);
            Assert.That(_player.transform.position.z, Is.LessThan(-10f));

            yield return Hold(0.1f, Key.F);
            Assert.That(_player.IsFlying, Is.False);
            yield return Wait(2f);
            Assert.That(_player.GetComponent<CharacterController>().isGrounded, Is.True);
        }

        /// <summary>E opens the entrance, so the meadow can be reached on foot. E closes it again.</summary>
        [UnityTest]
        public IEnumerator TheEntranceOpensWithE()
        {
            Door door = Object.FindObjectsByType<Door>().Single(part => part.name == "Wall_Entrance_Barred");
            var capsule = _player.GetComponent<CharacterController>();
            capsule.enabled = false;
            _player.transform.SetPositionAndRotation(new Vector3(-2f, 0.05f, -4.4f), Quaternion.Euler(0f, 180f, 0f));
            capsule.enabled = true;
            yield return Wait(0.3f);
            Assert.That(_player.Hint, Does.Contain(door.Prompt));

            door.Locked = true;
            yield return Hold(0.1f, Key.E);
            Assert.That(door.IsOpen, Is.False, "a locked door opens");

            door.Locked = false;
            yield return Hold(0.1f, Key.E);
            Assert.That(door.IsOpen, Is.True);
            yield return Wait(1.2f);
            yield return Hold(4f, Key.W);
            Assert.That(_player.transform.position.z, Is.LessThan(-9f), "does not get outside");

            door.Interact();
            yield return Wait(1.2f);
            Assert.That(door.transform.Find("Leaf_Left").localRotation, Is.EqualTo(Quaternion.identity));
        }

        /// <summary>E takes the slime up, kneading and pulling apart work with the mouse, E throws and Q puts it down.</summary>
        [UnityTest]
        public IEnumerator SlimesCanBeCarriedKneadedTornAndThrown()
        {
            var world = Object.FindAnyObjectByType<SlimeWorld>();
            SlimeBody slime = world.GetComponentsInChildren<SlimeBody>().Where(body => body.CanSplit).OrderBy(body => (body.Center - _player.transform.position).sqrMagnitude).First();
            Vector3 side = (_player.transform.position - slime.transform.position).normalized;
            var capsule = _player.GetComponent<CharacterController>();
            capsule.enabled = false;
            _player.transform.position = slime.transform.position + new Vector3(side.x, 0.05f, side.z) * 2f;
            capsule.enabled = true;
            yield return Wait(0.3f);

            yield return LookAt(slime);
            yield return Hold(0.1f, Key.E);
            yield return Wait(0.6f);
            Assert.That(slime.IsHeld, Is.True, "E does not take it up");

            int count = world.Count;
            yield return Drag(new MouseState().WithButton(MouseButton.Left), 20, 6f);
            Assert.That(slime.IsHeld, Is.True, "lost while kneading");

            yield return Drag(new MouseState().WithButton(MouseButton.Right), 90, 25f);
            Assert.That(world.Count, Is.EqualTo(count + 1), "was not torn in two");

            yield return Hold(0.1f, Key.E);
            yield return null;
            Assert.That(slime.IsHeld, Is.False, "E does not throw it");
            yield return Wait(2f);

            SlimeBody near = world.GetComponentsInChildren<SlimeBody>().OrderBy(body => (body.Center - _player.transform.position).sqrMagnitude).First();
            yield return LookAt(near);
            InputSystem.QueueStateEvent(_mouse, new MouseState().WithButton(MouseButton.Left));
            yield return Wait(0.5f);
            Assert.That(near.IsHeld, Is.True, "the left button does not hold it");
            InputSystem.QueueStateEvent(_mouse, new MouseState());
            yield return Wait(0.1f);
            Assert.That(near.IsHeld, Is.False, "the left button does not let go");
        }

        /// <summary>Turns the player and the head towards a slime with the mouse.</summary>
        private IEnumerator LookAt(SlimeBody slime)
        {
            for (var i = 0; i < 40; i++)
            {
                Transform head = Camera.main.transform;
                Vector3 angles = Quaternion.LookRotation(slime.Center - head.position).eulerAngles;
                var turn = new Vector2(Mathf.DeltaAngle(head.eulerAngles.y, angles.y), Mathf.DeltaAngle(angles.x, head.eulerAngles.x));
                InputSystem.QueueStateEvent(_mouse, new MouseState { delta = turn * 4f });
                yield return null;
            }

            InputSystem.QueueStateEvent(_mouse, new MouseState());
            yield return null;
        }

        /// <summary>Moves the mouse to the right with a button held down, and lets go.</summary>
        private IEnumerator Drag(MouseState state, int frames, float speed)
        {
            state.delta = Vector2.right * speed;
            for (var i = 0; i < frames; i++)
            {
                InputSystem.QueueStateEvent(_mouse, state);
                yield return null;
            }

            InputSystem.QueueStateEvent(_mouse, new MouseState());
            yield return Wait(0.2f);
        }

        /// <summary>Grass lies down under a slime, stays down and rises again once the slime is gone.</summary>
        [UnityTest]
        public IEnumerator GrassLiesDownOnlyWhileASlimeIsOnIt()
        {
            PutPlayerOnMeadow();
            SlimeBody slime = DropSlime(Meadow + Vector3.forward * 4f);
            yield return Wait(3f);
            Assert.That(slime.IsGrounded, Is.True);
            Assert.That(PressedAt(slime.transform.position), Is.GreaterThan(0.95f));
            Assert.That(PressedAt(_player.transform.position), Is.GreaterThan(0.95f), "the player leaves no mark");
            Assert.That(PressedAt(slime.transform.position + Vector3.right * 4f), Is.Zero);

            Vector3 place = slime.transform.position;
            Object.Destroy(slime.gameObject);
            yield return Wait(0.3f);
            Assert.That(PressedAt(place), Is.InRange(0.05f, 0.98f), "rises at once or not at all");
            yield return Wait(1.5f);
            Assert.That(PressedAt(place), Is.Zero);
        }

        /// <summary>Slimes leave slime on the meadow. The film comes along with the player and never shows up in a wrong place.</summary>
        [UnityTest]
        public IEnumerator SlimesLeaveATrailOutside()
        {
            PutPlayerAt(Meadow);
            SlimeBody slime = DropSlime(Meadow + Vector3.forward * 4f);
            yield return Wait(2f);
            Vector3 place = slime.transform.position;
            Assert.That(SlimeOnGround(place), Is.GreaterThan(0.3f), "no slime on the meadow");
            Assert.That(SlimeOnGround(place + Vector3.right * 5f), Is.LessThan(0.01f));

            // A few steps on, the trail is still where it was.
            PutPlayerAt(Meadow + Vector3.left * 9f);
            yield return Wait(0.3f);
            Assert.That(SlimeOnGround(place), Is.GreaterThan(0.3f), "the trail moved along");

            // One length of the map further the same pixels stand for another place, which has to be clean.
            Object.Destroy(slime.gameObject);
            PutPlayerAt(Meadow + Vector3.left * 36f);
            yield return Wait(0.3f);
            Assert.That(SlimeOnGround(place + Vector3.left * 36f), Is.LessThan(0.01f), "old slime in a new place");
        }

        /// <summary>Everything outside gets dirty when a slime is thrown against it.</summary>
        [UnityTest]
        public IEnumerator ThrownSlimesDirtyObjects([Values("Fence", "Bench", "Lamp_Post", "Workbench")] string kind)
        {
            Vector3 player = _player.transform.position;
            Collider thing = Object.FindObjectsByType<Collider>().Where(part => part.name.StartsWith(kind)).OrderBy(part => (part.bounds.center - player).sqrMagnitude).First();
            Vector3 middle = thing.bounds.center;
            if (kind == "Lamp_Post")
            {
                // The arm reaches far out to one side, the post stands below the origin.
                middle = new Vector3(thing.transform.position.x, middle.y, thing.transform.position.z);
            }

            Vector3 side = thing.bounds.size.x < thing.bounds.size.z ? Vector3.right : Vector3.forward;
            SlimeBody slime = DropSlime(middle + side * 1.5f);
            slime.Teleport(middle + side * 1.5f);
            yield return null;
            slime.Launch(-side * 7f + Vector3.up);
            yield return Wait(0.6f);
            Assert.That(Object.FindAnyObjectByType<SlimeSmears>().Count, Is.GreaterThan(0));
        }

        /// <summary>Height of the film at a place, from 0 to 1, read back from the graphics card.</summary>
        private static float SlimeOnGround(Vector3 place)
        {
            Vector4 window = Shader.GetGlobalVector("_SlimeFilmWindow");
            if (window.w <= 0f || Mathf.Max(Mathf.Abs(place.x - window.x), Mathf.Abs(place.z - window.y)) > window.z)
            {
                return 0f;
            }

            var map = (RenderTexture)Shader.GetGlobalTexture("_SlimeFilmMap");
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = map;
            var copy = new Texture2D(map.width, map.height, TextureFormat.RGBAHalf, false, true);
            copy.ReadPixels(new Rect(0f, 0f, map.width, map.height), 0, 0);
            RenderTexture.active = before;
            float height = copy.GetPixelBilinear(Mathf.Repeat(place.x * window.w, 1f), Mathf.Repeat(place.z * window.w, 1f)).a;
            Object.Destroy(copy);
            return height;
        }

        /// <summary>More slimes than spots is fine: the nearest ones win and the limit of the quality holds.</summary>
        [UnityTest]
        public IEnumerator ManySlimesKeepToTheLimit()
        {
            Object.FindAnyObjectByType<GraphicsQuality>().Quality = SlimeQualityMode.Low;
            int limit = Object.FindAnyObjectByType<GrassPresser>().Limit;
            PutPlayerOnMeadow();
            SlimeBody nearest = DropSlime(Meadow + Vector3.forward * 2.5f);
            for (var i = 0; i < limit * 2; i++)
            {
                DropSlime(Meadow + new Vector3((i % 4) * 3f - 4.5f, 0f, 6f + i / 4 * 3f));
            }

            yield return Wait(4f);
            Assert.That(Shader.GetGlobalInteger(CountId), Is.LessThanOrEqualTo(limit));
            Assert.That(PressedAt(nearest.transform.position), Is.GreaterThan(0.9f));
        }

        /// <summary>Shaded sides and shadows outside keep the light of the surroundings. They were black as soon as the game ran.</summary>
        [UnityTest]
        public IEnumerator ShadowsOutsideAreNotBlack()
        {
            _player.enabled = false;
            Camera view = Camera.main;
            view.transform.position = new Vector3(-10f, 1.1f, -18.5f);
            view.transform.LookAt(new Vector3(-7.5f, 0f, -20.5f));
            var target = new RenderTexture(320, 180, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            view.targetTexture = target;
            yield return Wait(0.2f);

            RenderTexture before = RenderTexture.active;
            RenderTexture.active = target;
            var picture = new Texture2D(320, 180, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0f, 0f, 320f, 180f), 0, 0);
            RenderTexture.active = before;
            view.targetTexture = null;
            Color32[] pixels = picture.GetPixels32();
            Object.Destroy(picture);
            Object.Destroy(target);
            Assert.That(pixels.Count(pixel => pixel.g > 100), Is.GreaterThan(pixels.Length / 4), "the picture is empty");
            Assert.That(pixels.Count(pixel => pixel.r + pixel.g + pixel.b < 24), Is.LessThan(pixels.Length / 2000), "black places");
        }
        /// <summary>Stands the player at the edge of the meadow.</summary>
        private void PutPlayerOnMeadow()
        {
            PutPlayerAt(Meadow);
        }

        /// <summary>Stands the player on the ground at a place outside.</summary>
        private void PutPlayerAt(Vector3 place)
        {
            var body = _player.GetComponent<CharacterController>();
            body.enabled = false;
            _player.transform.SetPositionAndRotation(OnGround(place) + Vector3.up * 0.1f, Quaternion.identity);
            body.enabled = true;
        }

        /// <summary>Creates a slime that never merges, a little above the ground.</summary>
        private static SlimeBody DropSlime(Vector3 place)
        {
            var world = Object.FindAnyObjectByType<SlimeWorld>();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Slime/Slime.prefab");
            var slime = Object.Instantiate(prefab, OnGround(place) + Vector3.up * 0.3f, Quaternion.identity, world.transform).GetComponent<SlimeBody>();
            slime.Merges = false;
            return slime;
        }

        /// <summary>The point of the landscape at this place.</summary>
        private static Vector3 OnGround(Vector3 place)
        {
            Assert.That(Physics.Raycast(new Vector3(place.x, 40f, place.z), Vector3.down, out RaycastHit hit, 80f), Is.True);
            return hit.point;
        }

        /// <summary>How strongly the shader lays down the grass at this place, from 0 to 1.</summary>
        private static float PressedAt(Vector3 place)
        {
            var strongest = 0f;
            int count = Shader.GetGlobalInteger(CountId);
            for (var i = 0; i < count; i++)
            {
                Vector4 spot = Shader.GetGlobalVectorArray(SpotsId)[i];
                if (new Vector2(spot.x - place.x, spot.z - place.z).magnitude < spot.w * 0.75f)
                {
                    strongest = Mathf.Max(strongest, Shader.GetGlobalFloatArray(StrengthsId)[i]);
                }
            }

            return strongest;
        }

        /// <summary>Holds some keys for a while and lets go of them.</summary>
        private IEnumerator Hold(float seconds, params Key[] keys)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
            yield return Wait(seconds);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return Wait(0.1f);
        }

        /// <summary>Lets game time pass.</summary>
        private static IEnumerator Wait(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                yield return null;
            }
        }
    }
}
