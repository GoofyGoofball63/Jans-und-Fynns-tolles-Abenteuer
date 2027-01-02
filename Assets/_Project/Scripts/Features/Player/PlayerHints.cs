using UnityEngine;

namespace Players
{
    /// <summary>
    /// Shows the aiming dot and which keys do something right now. A placeholder until the game has a real display.
    /// H hides the list of keys.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public sealed class PlayerHints : MonoBehaviour
    {
        private const string Keys = "WASD  Laufen     Umschalt  Rennen     Leertaste  Springen     Esc  Maus freigeben     H  Hilfe ausblenden";
        private const string TestKeys = "F  Fliegen (nur zum Testen): Leertaste hoch, C runter, Umschalt schneller, F landen";

        private PlayerController _player;
        private GUIStyle _text;

        /// <summary>Whether the list of keys is shown. What can be done right now is always shown.</summary>
        public bool ShowKeys { get; set; } = true;

        /// <summary>Finds the player next to it.</summary>
        private void Awake()
        {
            _player = GetComponent<PlayerController>();
        }

        /// <summary>Draws dot and texts.</summary>
        private void OnGUI()
        {
            float unit = Mathf.Max(Screen.height / 900f, 0.75f);
            _text ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
            if (!_player.IsAiming)
            {
                Write("In das Bild klicken, um weiterzuspielen", 0.5f, 24f, unit);
                return;
            }

            float size = (_player.HasTarget ? 9f : 4f) * unit;
            GUI.DrawTexture(new Rect((Screen.width - size) * 0.5f, (Screen.height - size) * 0.5f, size, size), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, true, 0f, _player.HasTarget ? Color.white : new Color(1f, 1f, 1f, 0.6f), 0f, size * 0.5f);
            Write(_player.Hint, 0.8f, 24f, unit);
            if (ShowKeys)
            {
                Write(Debug.isDebugBuild ? Keys + "\n" + TestKeys : Keys, 0.95f, 17f, unit);
            }
        }

        /// <summary>Writes centred text with a shadow, so it can be read in front of everything.</summary>
        /// <param name="height">0 is the top of the screen, 1 the bottom.</param>
        private void Write(string text, float height, float size, float unit)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            _text.fontSize = Mathf.RoundToInt(size * unit);
            var area = new Rect(0f, Screen.height * height - 40f * unit, Screen.width, 80f * unit);
            _text.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(area.x + 1.5f * unit, area.y + 1.5f * unit, area.width, area.height), text, _text);
            _text.normal.textColor = Color.white;
            GUI.Label(area, text, _text);
        }
    }
}
