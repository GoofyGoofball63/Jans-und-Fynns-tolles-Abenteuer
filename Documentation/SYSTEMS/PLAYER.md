# System: Spieler

- Status: Implemented (laufen, umsehen, Türen öffnen, Slimes anfassen)
- Owner: TBD
- Prefab: `Assets/_Project/Prefabs/Player/Player.prefab`
- Code: `Assets/_Project/Scripts/Features/Player/`, Schnittstelle `IInteractable` in `Scripts/Core/`

## Purpose

Der Spieler in der Ich-Perspektive. Er entstand aus `SlimeDemoPlayer` vom Branch `demo/slimes`. Ein sichtbarer Körper und Koop fehlen noch.

## Steuerung

| Taste | Wirkung |
|---|---|
| WASD, Umschalt, Leertaste | Laufen, rennen, springen |
| Maus | Umsehen |
| Linke Maustaste | Slime anstupsen oder festhalten, in der Hand kneten |
| Rechte Maustaste | Slime in der Hand auseinanderziehen |
| E | Was man trägt, werfen. Sonst benutzen, was man ansieht, zum Beispiel eine Tür. Sonst einen Slime aufheben |
| Q | Slime ablegen |
| Esc | Maus freigeben, ein Klick fängt sie wieder ein |
| H | Tastenhilfe aus- und einblenden |
| F | Nur zum Testen: durch Wände fliegen. Leertaste hoch, C runter, Umschalt schneller, F landet |

Fliegen geht nur im Editor und in Development Builds. Steckt man in einer Wand, landet F nicht.

## Etwas mit E benutzbar machen

`IInteractable` umsetzen: `Prompt` ist der Text im Bild, `Interact` passiert bei E. Die Komponente gehört auf das Objekt mit dem Collider oder auf eines darüber. Beispiel: `Door`.

## In eine Szene setzen

Das Prefab hineinziehen und im Feld „World“ die `SlimeWorld` der Szene eintragen. Die Hauptkamera steckt im Prefab, eine zweite wird nicht gebraucht. Das Prefab muss auf der Ebene „Ignore Raycast“ bleiben. Sonst trifft der Zielstrahl beim Blick nach unten den eigenen Körper, und man kann keinen Slime mehr aufheben.

## Dependencies

Benutzt `SlimeWorld`, `SlimeHand` und `SlimePicker`. Das Slime-System kennt den Spieler nur als Collider, angemeldet über `SlimeWorld.AddPlayer`.

## Tests and verification

`Tests/Editor/LaboratoryPlayTests.cs`: Der Spieler läuft, kommt nicht durch geschlossene Türen und öffnet sie mit E. Er hebt Slimes auf, knetet, teilt und wirft sie. Fliegen führt durch Wände. Das Gefühl der Steuerung muss ein Mensch beurteilen.

## Known limitations

- Die Tasten stehen fest im Code. Umbelegen und Gamepad fehlen.
- `PlayerHints` (Zielpunkt und Hinweise) ist ein Platzhalter für eine richtige Anzeige. Die Texte stehen auf Deutsch im Code.
