using UnityEngine;

namespace Slimes.Demo
{
    /// <summary>One exhibit of the showcase scene: a spot for the camera and its own controls.</summary>
    public abstract class SlimeShowcaseStation : MonoBehaviour
    {
        [SerializeField] private string _title;
        [SerializeField, Min(0.5f)] private float _viewDistance = 4f;
        [SerializeField] private float _viewHeight = 0.45f;

        public string Title => _title;
        public float ViewDistance => _viewDistance;
        public Vector3 Focus => transform.position + Vector3.up * _viewHeight;

        /// <summary>Draws the controls with GUILayout.</summary>
        public abstract void DrawControls();

        /// <summary>Draws a slider with label and value and returns the new value.</summary>
        protected static float Slider(string label, float value, float min, float max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{label}  {value:0.00}", GUILayout.Width(150f));
            float changed = GUILayout.HorizontalSlider(value, min, max);
            GUILayout.EndHorizontal();
            return changed;
        }
    }
}
