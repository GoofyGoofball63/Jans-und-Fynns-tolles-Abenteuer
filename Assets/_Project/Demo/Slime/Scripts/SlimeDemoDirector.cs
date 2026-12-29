using UnityEngine;
using UnityEngine.InputSystem;

namespace Slimes.Demo
{
    /// <summary>Switches of the performance scene: crowd size, kind, quality and lighting.</summary>
    public sealed class SlimeDemoDirector : MonoBehaviour
    {
        private static readonly int[] CrowdSizes = { 20, 100, 300, 1000, 3000 };

        [SerializeField] private SlimeWorld _world;
        [SerializeField] private Transform _player;
        [SerializeField] private Transform _playerHead;
        [SerializeField] private SlimeLightingRig _lighting;
        [SerializeField] private SlimeDemoCrowd _crowd;

        // Dense crowds touch everywhere and would soon be a few large slimes instead of the wanted number.
        private const int MostMerging = 300;

        // Thousands of slimes in one heap can take longer to calculate than they may. Then the demo runs in slow
        // motion instead of piling up more and more physics steps per frame.
        private const float LongestFrame = 0.04f;

        private float _frameTime;
        private float _longestFrameBefore;
        private int _crowdIndex = 1;
        private bool _showHelp = true;

        /// <summary>Limits how much time a slow frame may catch up, and creates the first crowd.</summary>
        private void Start()
        {
            _longestFrameBefore = Time.maximumDeltaTime;
            Time.maximumDeltaTime = LongestFrame;
            _crowd.Attention = _playerHead;
            Fill();
        }

        /// <summary>Restores the global time setting for other scenes.</summary>
        private void OnDestroy()
        {
            if (_longestFrameBefore > 0f)
            {
                Time.maximumDeltaTime = _longestFrameBefore;
            }
        }

        /// <summary>Creates the crowd of the chosen size. Very large ones start without merging.</summary>
        private void Fill()
        {
            _world.Merging = CrowdSizes[_crowdIndex] <= MostMerging;
            _crowd.SetCount(CrowdSizes[_crowdIndex]);
        }

        /// <summary>Measures the frame time and handles the keys.</summary>
        private void Update()
        {
            _frameTime = Mathf.Lerp(_frameTime, Time.unscaledDeltaTime, 0.05f);
            HandleKeyboard(Keyboard.current);
        }

        /// <summary>Handles the keys that are listed in the help panel.</summary>
        private void HandleKeyboard(Keyboard keyboard)
        {
            if (keyboard == null)
            {
                return;
            }

            for (var i = 0; i < _lighting.Count && i < 9; i++)
            {
                if (keyboard[Key.Digit1 + i].wasPressedThisFrame)
                {
                    _lighting.Select(i);
                }
            }

            if (keyboard.gKey.wasPressedThisFrame)
            {
                _world.Quality = (SlimeQualityMode)(((int)_world.Quality + 1) % 4);
            }

            if (keyboard.cKey.wasPressedThisFrame)
            {
                _crowdIndex = (_crowdIndex + 1) % CrowdSizes.Length;
                Fill();
            }

            if (keyboard.mKey.wasPressedThisFrame)
            {
                _world.Merging = !_world.Merging;
            }

            if (keyboard.lKey.wasPressedThisFrame)
            {
                _crowd.Living = !_crowd.Living;
            }

            if (keyboard.hKey.wasPressedThisFrame)
            {
                _showHelp = !_showHelp;
            }

            _crowd.Magnet = keyboard.fKey.isPressed ? _player : null;
            _crowd.PressDown = keyboard.xKey.isPressed;
        }

        /// <summary>Draws the help panel with the current settings.</summary>
        private void OnGUI()
        {
            if (!_showHelp)
            {
                return;
            }

            GUI.matrix = Matrix4x4.Scale(Vector3.one * Mathf.Max(Screen.height / 900f, 0.75f));
            GUILayout.BeginArea(new Rect(16f, 16f, 390f, 272f), GUI.skin.box);
            GUILayout.Label($"{_crowd.Count} {(_crowd.Living ? "living" : "ordinary")} slimes    {_frameTime * 1000f:0.0} ms");
            GUILayout.Label($"Quality: {_world.Quality}    Light: {_lighting.NameOf(_lighting.Current)}");
            GUILayout.Space(6f);
            GUILayout.Label("Click: capture mouse, tap: poke, hold: grab and pull    Esc: release");
            GUILayout.Label("E: take up / throw    Q: put down");
            GUILayout.Label("In the hand: left button + mouse kneads, right button + mouse pulls apart");
            GUILayout.Label("WASD walk, Shift run, Space jump (also onto slimes)");
            GUILayout.Label("C: 20 / 100 / 300 / 1000 / 3000    L: ordinary / living");
            GUILayout.Label($"M: ordinary slimes merge ({(_world.Merging ? "on" : "off")})");
            GUILayout.Label($"Hold F: magnet    Hold X: press down    G: quality    1-{_lighting.Count}: lighting");
            GUILayout.Label("H: hide this panel");
            GUILayout.EndArea();
        }
    }
}
