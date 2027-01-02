# Plan: Spielbare Slime-Demo

- Status: **Vorschlag**, noch nicht von beiden bestätigt
- Stand: 02.01.2027
- Team: Jan und Fynn

## Ziel

Man startet das Spiel, steht in einer kleinen Werkstatt und kann ohne Erklärung von außen:

1. Stärke und Rasierschaum in eine Schüssel geben,
2. die Masse herausnehmen und kneten, bis daraus fertiger Slime wird,
3. den Slime verkaufen,
4. vom Geld ein Upgrade kaufen und merken, dass der nächste Slime schneller geht oder mehr bringt.

**Das große Ziel:** Mit dem Verdienst richtet man das verfallene Labor wieder her. Ist alles sauber und repariert, verschwinden die Bretter vor der Außentür. Wer sie öffnet, hat die Demo geschafft. Danach beginnt das eigentliche Spiel.

Später kommen Erfahrung, erste Forschung für Slimes und Fähigkeiten, Farben und vielleicht erste Werkzeuge dazu (Schritt 5).

**Nicht dabei:** Automatisierung, Fahrzeuge, Story, Prestige, lebende Slimes, Koop. Speichern kommt erst nach der Demo.

## Was es schon gibt

| Vorhanden auf `main` | Nutzen für die Demo |
|---|---|
| `SlimeMixture.TryMix` mit `CornStarch` und `ShavingFoam` | Berechnet aus Zutaten den Slime |
| `SlimeHand` | Aufheben, tragen, kneten, auseinanderziehen, werfen |
| Event `SlimeBody.Impact` mit `Kneaded` | Meldet jeden Druck beim Kneten, damit lässt sich Fortschritt zählen |
| `SlimeBody.Configure` | Ändert Farbe und Festigkeit im laufenden Spiel |

Die Umgebung entsteht auf `feat/scenery`: Szene `Laboratory` mit vorbereiteten Plätzen für alle Stationen, siehe [LABORATORY.md](../SYSTEMS/LABORATORY.md).

Ein Spieler liegt ebenfalls auf `feat/scenery`, siehe [PLAYER.md](../SYSTEMS/PLAYER.md).

**Es fehlt noch überall:** Zutaten zum Anfassen, Knetfortschritt, Geld, Verkauf, Upgrades und eine Anzeige.

Den Spieler gab es vorher zweimal: `SlimeDemoPlayer` auf `demo/slimes` und `MoveCam`/`MouseLook` auf `feature/slime-prototyp-fynn`. Vorlage war `SlimeDemoPlayer`, weil er `SlimeHand` schon benutzt. Fynns Branch mergen wir nicht: Er enthält eine eigene, ältere Slime-Fassung im selben Ordner und eine geänderte `SampleScene`.

## Aufteilung auf einen Blick

| Schritt | Jan: Herstellen | Fynn: Verkaufen und Verbessern |
|---|---|---|
| **0. Grundlage** | gemeinsam, Fynn tippt | gemeinsam |
| **1. Parallel** | Zutaten und Schüssel, dann Kneten | Geld und Verkauf, dann Upgrades |
| **2. Zusammenbau** | Szene bauen, Upgrades anschließen | Hinweise für den Spieler (Tutorial) |
| **3. Labor herrichten** | Reparaturen im Raum sichtbar machen | Reparaturen kaufen, Ende der Demo |
| **4. Feinschliff** | gemeinsam spielen und Werte einstellen | gemeinsam |

Warum dieser Schnitt? Die beiden Hälften treffen sich nur an einer Stelle: am fertigen Slime. Jan erzeugt ihn, Fynn nimmt ihn entgegen. Fynn kann mit dem vorhandenen `Slime.prefab` sofort testen und muss nicht auf Jan warten.

## Schritt 0: Gemeinsame Grundlage

Branch `feat/player`. Erst wenn er gemergt ist, starten beide Hälften. Er soll klein bleiben.

- [x] Spieler nach `Scripts/Features/Player/` übernehmen: laufen, umsehen, `SlimeHand` bedienen. Dazu `Prefabs/Player/Player.prefab`.
- [x] Gemeinsame Schnittstelle `IInteractable` in `Scripts/Core/` (siehe unten).
- [ ] Leere Klasse `SlimeDough` in `Scripts/Features/Production/` (siehe unten).
- [ ] Zuerst `feat/scenery` mergen. Der Spieler steht dort schon auf `PlayerSpawn`. Dann die Szene in die Build-Liste eintragen.

**Fertig, wenn** man im Labor herumlaufen und einen abgelegten Slime aufheben, kneten und werfen kann.

### Was beide Hälften verbindet

Diese drei Absprachen gelten für beide. Änderungen daran nur gemeinsam.

1. **Benutzen mit E.** Alles, was man mit E bedient (Zutat, Schüssel, Upgrade-Tafel), setzt `IInteractable` um. Der Spieler muss dadurch nicht wissen, was er vor sich hat.

   ```csharp
   public interface IInteractable
   {
       string Prompt { get; }   // zum Beispiel "Stärke einfüllen"
       void Interact();
   }
   ```

   E hebt auch Slimes auf und wirft sie. Reihenfolge: Hat man Slime in der Hand, wirft E ihn. Sonst benutzt E das angezielte Objekt. Ist dort keins, hebt E den Slime auf.

2. **Roh oder fertig.** Trägt ein Slime die Komponente `SlimeDough`, ist er noch roh und unverkäuflich. Nach dem Kneten wird sie entfernt. Ein Slime ohne `SlimeDough` ist fertig.

3. **Wert.** Der Preis wird nur aus `SlimeBody.Properties` berechnet, vor allem aus `Volume`. Slimes verschmelzen und lassen sich teilen, dabei gehen zusätzliche Komponenten verloren. Volumen und Eigenschaften rechnet das Slime-System dagegen richtig weiter. So kann niemand durch Teilen oder Verschmelzen Geld erzeugen.

## Schritt 1, Jan: Herstellen

Eigene Ordner: `Scripts/Features/Production/`, `Prefabs/Production/`, `Settings/Production/`. Außerdem gehören Jan alle Änderungen am Slime-System. Testszene: `Scenes/Dev/Production.unity`.

### 1a. `feat/mixing-bowl`
- [ ] Spender für Stärke und Rasierschaum: E gibt eine Portion in die Schüssel.
- [ ] Die Schüssel zeigt den Inhalt und lässt sich leeren.
- [ ] E an der Schüssel vermischt die Zutaten und erzeugt einen rohen Slime unter der `SlimeWorld`.

**Fertig, wenn** unterschiedliche Mengen sichtbar unterschiedlichen Slime ergeben und eine Schüssel mit nur einer Zutat nicht mischt, sondern einen Hinweis zeigt.

### 1b. `feat/kneading`
- [ ] `SlimeDough` zählt `Kneaded` und gleitet dabei von einer matschigen Masse zu den Eigenschaften aus `SlimeMixture`.
- [ ] Der Fortschritt ist am Slime selbst zu sehen, etwa an Farbe und Festigkeit.
- [ ] Ist er fertig, gibt es ein deutliches Zeichen, und `SlimeDough` verschwindet.

**Fertig, wenn** man ohne Zahlenanzeige merkt, wann der Slime fertig ist.

### Worauf Jan achten muss
- Roher Slime bekommt `Merges = false`. Dann verschmilzt er nicht mit fertigem Slime und reißt beim Ziehen nicht. Beim Fertigwerden wieder einschalten.
- Ein fertiger Slime lässt sich nur bis Volumen 1,75 ganz aufheben. Mit den aktuellen Platzhaltern ergeben 3 Portionen Stärke und 3 Portionen Schaum 1,74. Mehr darf auch eine verbesserte Schüssel nicht ergeben, solange diese Grenze bleibt.

## Schritt 1, Fynn: Verkaufen und Verbessern

Eigene Ordner: `Scripts/Features/Economy/`, `Scripts/UI/`, `Prefabs/Economy/`, `Prefabs/UI/`, `Settings/Economy/`. Testszene: `Scenes/Dev/Economy.unity`. Dort einfach ein paar `Slime.prefab` unter die `SlimeWorld` legen, sie gelten als fertig.

### 1a. `feat/selling`
- [ ] `Wallet`: kennt den Kontostand, kann Geld hinzufügen und ausgeben und meldet Änderungen per Event. Ausgeben schlägt fehl, wenn das Geld nicht reicht.
- [ ] `SellZone`: ein Bereich mit Trigger-Collider. Fertiger Slime, der losgelassen oder hineingeworfen wird, verschwindet und bringt Geld.
- [ ] Roher Slime bleibt liegen, und ein Hinweis erklärt warum.
- [ ] Anzeige für Kontostand und den `Prompt` des angezielten Objekts.

**Fertig, wenn** ein großer Slime mehr bringt als ein kleiner und jeder Slime nur einmal bezahlt wird.

### 1b. `feat/upgrades`
- [ ] `UpgradeDefinition` als ScriptableObject: Name, Beschreibung, Preis und Wirkung je Stufe. Das Asset enthält nur feste Daten. Die gekaufte Stufe steht woanders, weil sich Änderungen an Assets im Editor dauerhaft speichern.
- [ ] `UpgradeShop`: merkt sich die Stufen, kauft über das `Wallet` und meldet Käufe per Event.
- [ ] Upgrade-Tafel in der Welt mit E zum Kaufen.

**Fertig, wenn** man kaufen kann, zu teure Upgrades gesperrt sind und die letzte Stufe als „ausgebaut“ angezeigt wird.

### Worauf Fynn achten muss
- `Wallet` und die Preisberechnung sind reine Logik. Dafür zuerst EditMode-Tests schreiben, das geht ohne Szene. Vorbild: `Tests/Editor/SlimeMixtureTests.cs`.
- Die Oberfläche zeigt nur an und leitet Klicks weiter. Ob das Geld reicht, entscheidet das `Wallet`.
- Ein Slime kann schon in der `SellZone` sein, während man ihn noch hält. Dann erst verkaufen, wenn `IsHeld` falsch ist.

## Vorschlag für die ersten Upgrades

| Upgrade | Wirkung | Angeschlossen an |
|---|---|---|
| Starke Hände | Weniger Kneten nötig | `SlimeDough` (Jan) |
| Größere Schüssel | Mehr Portionen pro Mischung, höchstens Volumen 1,75 | Schüssel (Jan) |
| Schöne Verpackung | Höherer Preis | `SellZone` (Fynn) |

Jan stellt dafür einstellbare Werte bereit, zum Beispiel die Kapazität der Schüssel. Jans Code kennt den Shop nicht. Verbunden wird beides erst in Schritt 2.

## Schritt 2: Zusammenbau

- [ ] Jan, `feat/workshop`: alle Prefabs in `Laboratory.unity` auf die Plätze unter `Places` stellen und die Upgrades anschließen.
- [ ] Fynn, `feat/tutorial-hints`: kurze Hinweise nacheinander, von „Nimm Stärke“ bis „Kauf ein Upgrade“. Jeder Hinweis verschwindet, wenn der Schritt erledigt ist. Als Prefab bauen, Jan legt es in die Szene.

## Schritt 3: Labor herrichten

Beide Zustände des Labors gibt es schon in der Szene, siehe „Reparieren“ in [LABORATORY.md](../SYSTEMS/LABORATORY.md). Es fehlt nur die Logik.

**Gemeinsam zuerst absprechen:** Woran erkennt Jans Teil, dass etwas gekauft wurde? Vorschlag: Jede Reparatur ist eine `UpgradeDefinition` mit genau einer Stufe. Dann meldet der `UpgradeShop` den Kauf, und niemand baut ein zweites Kaufsystem.

- [ ] Jan, `feat/lab-repairs`: nach einem Kauf die passende Reparatur von `Broken` auf `Repaired` umschalten und den Schmutz ein Stück ausblenden. Sind alle fertig, verschwinden die Bretter, und die Tür lässt sich mit E öffnen.
- [ ] Fynn, `feat/demo-ending`: die Reparaturen als Assets mit Preisen anlegen und an der Upgrade-Tafel anzeigen, dazu den Fortschritt, zum Beispiel „4 von 6 repariert“. Nach dem Öffnen der Tür einen Schlussbildschirm zeigen.

**Fertig, wenn** man vom ersten Slime bis zur offenen Tür ohne Hilfe durchkommt und das Labor dabei sichtbar schöner wird.

**Worauf achten:** Die Tür darf erst aufgehen, wenn wirklich alle Reparaturen fertig sind, egal in welcher Reihenfolge. Diese Prüfung ist reine Logik und bekommt einen EditMode-Test.

## Schritt 4: Feinschliff

- [ ] Gemeinsam Preise, Knetdauer und Zutatenwerte einstellen.
- [ ] Jemanden spielen lassen, der das Spiel nicht kennt, und nichts erklären.
- [ ] Windows-Build erstellen und einmal komplett durchspielen.

## Schritt 5: Ausbau der Demo

Erst planen, wenn sich die Schritte 0 bis 4 gut anfühlen. Vorschlag für die Aufteilung:

- **Jan:** Farben und Materialien, weitere Slime-Sorten, erste Werkzeuge.
- **Fynn:** Erfahrung und Spielerlevel, Forschung am Terminal für Tempo, Qualität und Glück.

Der Nachschub ist in der Demo unendlich. Der Spender sollte das als Einstellung haben (Vorrat begrenzt oder nicht), damit er sich später leeren kann.

## Regeln, damit wir uns nicht in die Quere kommen

- **Eine Szene, eine Person.** `Laboratory.unity` ändert nach Schritt 0 nur Jan. Zwei Änderungen an derselben Szene lassen sich kaum zusammenführen.
- **Prefabs liefern.** Alles entsteht als Prefab in der eigenen Testszene. In `Laboratory` wird es nur noch hineingezogen.
- **Nur eigene Ordner.** Braucht man etwas aus dem Bereich des anderen: fragen oder einen kleinen eigenen PR stellen.
- **Vorher absprechen:** `ProjectSettings/`, `Packages/`, `Scripts/Core/` und der Spieler.
- **Kleine Branches.** Immer vom neuesten `origin/main` starten und jeden Punkt (1a, 1b …) einzeln mergen.
- **Gegenseitig reviewen.** Jan liest Fynns PRs und umgekehrt. So kennen beide das ganze Spiel.

Jeder Branch startet mit `/implement-feature` und einem Verweis auf den Abschnitt hier, zum Beispiel: `/implement-feature Fynn 1a feat/selling aus Documentation/FEATURES/slime-demo.md`.

## Offene Entscheidungen

| Frage | Empfehlung |
|---|---|
| Kosten Zutaten Geld? | Nein. Sonst kann man pleitegehen und steckt fest |
| Hängt der Preis auch vom Mischverhältnis ab? | In der ersten Fassung nur vom Volumen, danach in Schritt 4 ausprobieren |
| Wie repariert man? | Zuerst alles kaufen. Müll und Pflanzen von Hand wegzuräumen macht wohl mehr Spaß, kann aber später dazukommen |
| Womit bauen wir die Oberfläche? | uGUI, das Package ist schon installiert |
