using UnityEngine;

namespace Laboratory
{
    /// <summary>A door with two leaves that swing or slide. The player opens and closes it with E, unless it is locked.</summary>
    public sealed class Door : MonoBehaviour, IInteractable
    {
        private const float MoveTime = 0.9f;

        [SerializeField] private bool _locked;
        [SerializeField] private Transform _left;
        [SerializeField] private Transform _right;
        [Tooltip("Optional. Disappears when the door opens, for example planks.")]
        [SerializeField] private GameObject _barrier;
        [Tooltip("Degrees the leaves swing open. Their origins have to be the hinges.")]
        [SerializeField] private float _swing;
        [Tooltip("Metres the leaves slide apart.")]
        [SerializeField] private float _slide;

        private Pose _leftClosed;
        private Pose _rightClosed;
        private Collider[] _leaves;
        private float _openness;

        /// <summary>Whether the door is open or opening.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>A locked door stays as it is. Unlocking does not open it yet.</summary>
        public bool Locked
        {
            get => _locked;
            set => _locked = value;
        }

        public string Prompt => _locked ? "Verschlossen" : IsOpen ? "Tür schließen" : "Tür öffnen";

        /// <summary>Remembers the closed door.</summary>
        private void Awake()
        {
            _leftClosed = new Pose(_left.localPosition, _left.localRotation);
            _rightClosed = new Pose(_right.localPosition, _right.localRotation);
            _leaves = new[] { _left.GetComponent<Collider>(), _right.GetComponent<Collider>() };
            enabled = false;
        }

        /// <summary>Opens the door or closes it again.</summary>
        public void Interact()
        {
            if (_locked)
            {
                return;
            }

            IsOpen = !IsOpen;
            if (_barrier != null)
            {
                _barrier.SetActive(false);
            }

            // Moving leaves would push through the player.
            SetSolid(false);
            enabled = true;
        }

        /// <summary>Only runs while the leaves move.</summary>
        private void Update()
        {
            _openness = Mathf.MoveTowards(_openness, IsOpen ? 1f : 0f, Time.deltaTime / MoveTime);
            float way = Mathf.SmoothStep(0f, 1f, _openness);
            Place(_left, _leftClosed, -way);
            Place(_right, _rightClosed, way);
            if (_openness == (IsOpen ? 1f : 0f))
            {
                SetSolid(true);
                enabled = false;
            }
        }

        /// <summary>Puts one leaf between closed and fully open.</summary>
        /// <param name="way">0 is closed. The sign is the side it opens to.</param>
        private void Place(Transform leaf, Pose closed, float way)
        {
            leaf.SetLocalPositionAndRotation(closed.position + Vector3.right * (_slide * way), closed.rotation * Quaternion.Euler(0f, _swing * way, 0f));
        }

        /// <summary>Switches the colliders of both leaves.</summary>
        private void SetSolid(bool solid)
        {
            foreach (Collider leaf in _leaves)
            {
                leaf.enabled = solid;
            }
        }
    }
}
