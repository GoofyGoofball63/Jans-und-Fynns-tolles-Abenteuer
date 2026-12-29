using UnityEngine;

namespace Slimes
{
    public enum SlimeTouchResponse
    {
        /// <summary>Only shows its reaction.</summary>
        Stay,
        HopOnTheSpot,
        RunAway,
        /// <summary>Turns around and shoves back.</summary>
        ShoveBack
    }

    /// <summary>Character of a living slime: how it looks, how active it is and how it treats others.</summary>
    [CreateAssetMenu(menuName = "Slime/Personality", fileName = "SlimePersonality")]
    public sealed class SlimePersonality : ScriptableObject
    {
        [Tooltip("Face it shows when nothing happens.")]
        [SerializeField] private SlimeExpression _mood = SlimeExpression.Neutral;

        [Header("Activity")]
        [Tooltip("Share of the walking speed used for strolling.")]
        [SerializeField, Range(0.1f, 1f)] private float _effort = 0.6f;
        [Tooltip("Seconds of rest between two strolls.")]
        [SerializeField] private Vector2 _rest = new Vector2(1f, 4.5f);
        [Tooltip("Chance to hop when a rest ends.")]
        [SerializeField, Range(0f, 1f)] private float _hopChance = 0.25f;

        [Header("Others")]
        [Tooltip("Distance at which it notices the player. 0 never cares.")]
        [SerializeField, Min(0f)] private float _noticeDistance = 3.5f;
        [Tooltip("Above 0 comes closer, below 0 keeps away.")]
        [SerializeField, Range(-1f, 1f)] private float _sociability = 0.3f;

        [Header("When touched")]
        [SerializeField] private SlimeExpression _touchExpression = SlimeExpression.Surprised;
        [SerializeField] private SlimeTouchResponse _touchResponse = SlimeTouchResponse.HopOnTheSpot;
        [SerializeField] private SlimeExpression _grabExpression = SlimeExpression.Surprised;

        public SlimeExpression Mood => _mood;
        public float Effort => _effort;
        public Vector2 Rest => _rest;
        public float HopChance => _hopChance;
        public float NoticeDistance => _noticeDistance;
        public float Sociability => _sociability;
        public SlimeExpression TouchExpression => _touchExpression;
        public SlimeTouchResponse TouchResponse => _touchResponse;
        public SlimeExpression GrabExpression => _grabExpression;
    }
}
