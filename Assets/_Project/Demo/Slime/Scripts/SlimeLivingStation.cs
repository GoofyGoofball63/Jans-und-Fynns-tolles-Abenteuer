using System;
using UnityEngine;

namespace Slimes.Demo
{
    /// <summary>Living slimes with their expressions and personalities.</summary>
    public sealed class SlimeLivingStation : SlimeShowcaseStation
    {
        private static readonly string[] ExpressionNames = Enum.GetNames(typeof(SlimeExpression));

        [SerializeField] private SlimeBrain[] _slimes;
        [SerializeField] private SlimePersonality[] _personalities;

        /// <summary>Keeps the slimes in place until walking is switched on.</summary>
        private void Start()
        {
            SetWalking(false);
        }

        /// <summary>Lets all slimes look at a target.</summary>
        public void SetAttention(Transform target)
        {
            for (var i = 0; i < _slimes.Length; i++)
            {
                _slimes[i].GetComponent<SlimeFace>().LookTarget = target;
            }
        }

        /// <summary>Shows an expression on all slimes for a few seconds.</summary>
        public void ShowAll(SlimeExpression expression)
        {
            for (var i = 0; i < _slimes.Length; i++)
            {
                _slimes[i].GetComponent<SlimeFace>().Show(expression, 4f);
            }
        }

        /// <inheritdoc/>
        public override void DrawControls()
        {
            GUILayout.Label("Expression");
            int picked = GUILayout.SelectionGrid(-1, ExpressionNames, 3);
            if (picked >= 0)
            {
                ShowAll((SlimeExpression)picked);
            }

            GUILayout.Label("Personality of all");
            for (var i = 0; i < _personalities.Length; i++)
            {
                if (GUILayout.Button(_personalities[i].name))
                {
                    SetPersonality(_personalities[i]);
                }
            }

            if (GUILayout.Button("Yawn"))
            {
                ForEachFace(face => face.Yawn());
            }

            if (GUILayout.Button("Wink"))
            {
                ForEachFace(face => face.Wink());
            }

            if (GUILayout.Button("Jump"))
            {
                for (var i = 0; i < _slimes.Length; i++)
                {
                    _slimes[i].GetComponent<LivingSlime>().Jump();
                }
            }

            if (GUILayout.Button(_slimes[0].enabled ? "Stay here" : "Walk around"))
            {
                SetWalking(!_slimes[0].enabled);
            }
        }

        /// <summary>Gives all slimes the same personality.</summary>
        private void SetPersonality(SlimePersonality personality)
        {
            for (var i = 0; i < _slimes.Length; i++)
            {
                _slimes[i].Personality = personality;
            }
        }

        /// <summary>Switches the brains on or off. Without one a slime stays where it is.</summary>
        private void SetWalking(bool walking)
        {
            for (var i = 0; i < _slimes.Length; i++)
            {
                _slimes[i].enabled = walking;
            }
        }

        /// <summary>Runs an action for the face of every slime.</summary>
        private void ForEachFace(Action<SlimeFace> action)
        {
            for (var i = 0; i < _slimes.Length; i++)
            {
                action(_slimes[i].GetComponent<SlimeFace>());
            }
        }
    }
}
