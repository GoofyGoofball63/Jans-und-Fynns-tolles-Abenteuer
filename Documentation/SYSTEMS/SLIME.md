# System: Slime

- Status: Implemented (Prototyp)
- Owner: TBD
- Code location: `Assets/_Project/Scripts/Features/Slime/`

## Purpose

Es gibt zwei Arten von Slimes auf derselben Grundlage:

- **Normaler Schleim** (`Slime.prefab`): eine zähe Masse aus Zutaten. Kein Gesicht, keine Idle-Animation, keine eigene Bewegung. Er reagiert nur auf Schwerkraft, Böden, Förderbänder, Spieler und andere Slimes.
- **Lebender Slime** (`LivingSlime.prefab`): derselbe Körper, dazu Gesicht, Zipfel, eigene Bewegung und Persönlichkeit. Alles davon steckt in zusätzlichen Komponenten.

## Schnellstart

1. `Prefabs/Slime/SlimeWorld.prefab` in die Szene ziehen. Pro Szene genau eine.
2. Slimes **unterhalb** der `SlimeWorld` ablegen oder dort mit `Instantiate(prefab, position, rotation, world.transform)` erzeugen.
3. Am Kind `SlimeFilm` unter „Surfaces“ die Bodenmeshes eintragen, die schmutzig werden sollen. Mesh und Collider müssen auf demselben Objekt liegen oder der Collider auf einem Kind davon.
4. Eigenschaften am `SlimeBody` einstellen. Die Größe folgt aus dem Volumen, nicht aus der Skalierung des Transforms.

Demoszenen (`Assets/_Project/Demo/Slime/`, nur auf dem Branch `demo/slimes`):

| Szene | Zweck |
|---|---|
| `SlimeShowcase` | Slimes ansehen: Festigkeit, Mischen, Zusammenkleben, Förderband, Untergründe, lebende Slimes |
| `SlimePerformance` | Ego-Perspektive mit 20, 100, 300, 1000 oder 3000 Slimes. Ab 1000 ist Verschmelzen dort anfangs aus (Taste M), sonst bliebe die Anzahl nicht erhalten |

## Aufbau

| Ordner | Inhalt |
|---|---|
| `Body/` | Gemeinsame Basis: Körper, Physik, Verformung, Verschmelzen, Qualität, Zutaten |
| `Effects/` | Schleimfilm am Boden, Spuren an Gegenständen, Tropfen, Geräusche |
| `Interaction/` | Anvisieren, Anstupsen, Greifen, Tragen, Kneten, Auseinanderziehen |
| `Living/` | Nur lebende Slimes. Die übrigen Ordner benutzen nichts daraus, außer dass `SlimePicker` die Zipfel findet |
| `Editor/` | Erzeugt die Meshes |

## Public entry points

| Typ | Aufgabe | Wichtigste Aufrufe |
|---|---|---|
| `SlimeWorld` | Rechnet alle Slimes unter sich | `Quality`, `Merging`, Event `Impact` |
| `SlimeBody` | Ein Stück Schleim | `Configure`, `SetShape`, `SetPalette`, `SetSounds`, `ApplyImpact`, `Launch`, `Teleport`, `Grab`/`DragTo`/`TryTearOff`/`Release`, `CarryTo`, `Work`/`StopWork`, `TrySplit`, `Join`, `TakeHandful`, `CanSplit`, `Merges`, `IsMass`, `IsGrounded`, `Pressure`, Event `Impact` |
| `SlimeMixture` | Berechnet aus Zutaten die Eigenschaften | `TryMix` |
| `SlimeIngredient` | Zutat als Asset | – |
| `SlimeSurface` | Optional am Boden: Griffigkeit, Rückprall, Förderband | `TargetSpeed` (0 hält an) |
| `SlimeHand` | Antippen und Ziehen für jeden, der einen Zeigestrahl hat | `Press`, `Drag`, `Lift`, `Drop`, `Tolerance`, `CarryDistance` |
| `SlimeHand` (in der Hand) | Aufheben, tragen, bearbeiten, werfen | `TakeUp`, `Carry`, `Knead`, `PullApart`, `StopWork`, `Throw`, `Drop`, `IsCarrying`, `IsWorking` |
| `SlimeFilm`, `SlimeSmears`, `SlimeEffects`, `SlimeAudio` | Pfützen, Spuren an Gegenständen, Spritzer, Geräusche; Teil des `SlimeWorld`-Prefabs | – |
| `LivingSlime` | Laufen und Springen | `SetMove`, `Jump` |
| `SlimeFace` | Ausdruck, Blinzeln, Blick | `Mood`, `Show`, `Yawn`, `Wink`, `LookTarget` |
| `SlimeBrain` | Verhalten nach Persönlichkeit | `Personality`, `Attention` (meist der Spieler; wird in Reichweite angesehen), `Target` |

`Impact` meldet `Landed`, `Launched`, `Bumped`, `Poked`, `TipFlicked`, `Squeezed`, `Torn`, `Grabbed`, `Released`, `Merged` und `Kneaded`. Spielregeln, die auf Slimes reagieren, hängen sich hier an.

## Eigenschaften

| Eigenschaft | Wirkung |
|---|---|
| Firmness (Festigkeit) | weich: läuft breit, schwingt träge, spritzt mehr; fest: federt schnell und springt zurück |
| Stickiness (Klebrigkeit) | klebt an anderen Slimes und Wänden; bestimmt, wie schnell normale Slimes verschmelzen (unter 0,05 gar nicht) |
| Volume (Volumen) | Größe und Masse; 1 ist etwa 60 cm breit |
| Clarity (Klarheit) | schaumig-trüb bis klares Gel |

`SlimeMixture` bildet den gewichteten Mittelwert der Zutaten, nur das Volumen wird addiert. Die Werte von `CornStarch` und `ShavingFoam` sind Platzhalter, die Balance ist TBD.

## In der Hand

Bedienung in der Demo (`SlimeDemoPlayer`): **E** hebt auf und wirft, **Q** legt ab. Mit Slime in der Hand kneten linke Maustaste und Mausbewegung, rechte Maustaste und Mausbewegung ziehen ihn auseinander. Der Blick steht dabei still.

- Nach `TakeUp` ruft der Spieler jeden Frame `Carry` auf, auch während des Knetens.
- Schleim bis Volumen 1,75 (`Max Lifted Volume` in `SlimeTuning.asset`) lässt sich ganz aufheben, egal ob er verschmolzen ist. Klebt er gerade an anderem oder fließt hinein, kommt alles zusammen mit, solange die Summe unter der Grenze bleibt. Von mehr kommt nur eine Handvoll mit.
- Voll gedehnt hält der Schleim und schnappt beim Loslassen zurück. Weiter gezogen fließt die Mitte zu einem durchhängenden, tropfenden Faden aus. Ganz ausgezogen reißt normaler Schleim in zwei gleich große Hälften, lebende Slimes nie.
- Nach dem Reißen hält jede Hand eine Hälfte, die Fadenenden ziehen sich zurück. Führt man die Hände zusammen, strecken sich die Hälften einander entgegen und werden wieder eins (`Join`). Beim Loslassen der Taste fällt die zweite Hälfte.
- Kneten ändert keine Eigenschaften. Jeder Druck meldet `Kneaded`; ob das Kneten im Spiel etwas bewirkt, ist TBD.
- Bleibt der Slime hinter einer Wand zurück, rutscht er aus der Hand.

## Verschmelzen und Abreißen

- Normale Slimes, die sich berühren, verbinden sich und fließen dann ineinander: Der kleinere gibt sein Volumen nach und nach an den größeren ab, danach wird sein GameObject **zerstört**. Farbe und Eigenschaften mischen sich nach Volumen. Wer Slimes referenziert, muss damit rechnen oder auf `Merged` hören.
- Schleim über der Tragegrenze (`Max Lifted Volume`) ist eine Masse (`IsMass`). Dabei zählt mit, was gerade noch hineinfließt. Eine Masse lässt sich nicht hochheben; wer daran zieht, reißt eine Handvoll ab. Das Volumen bleibt insgesamt gleich.
- Lebende Slimes verschmelzen nie. Sie drücken sich aneinander platt und prallen wie Ballons voneinander und von normalen Slimes ab. Nach einem kräftigen Stoß zeigen sie kurz eine Reaktion und geben ihren Weg auf (`SlimeBrain`). Für einzelne normale Slimes schaltet `Merges` es ab, für alle `SlimeWorld.Merging`.
- Slimes lassen sich stapeln. Wie hoch der obere sitzt und ob er liegen bleibt, bestimmen `Body Top` und `Level Top` am `SlimeShape`; neue Formen brauchen dort passende Werte. Auf dem Cube liegt es sich am sichersten.
- Solange Slimes verbunden sind, wird das Gel undurchsichtig, damit man ihre ineinander steckenden Teile nicht sieht.
- Dauer, größtes Volumen, Größe einer Handvoll und Tragegrenze stehen in `SlimeTuning.asset`.
- Spieler gehen durch gehaltenen Schleim hindurch, auch durch alles, was er mitträgt, bis es wieder gelandet ist. Sonst könnte man darauf nach oben klettern. Dafür muss jeder Spieler mit `SlimeWorld.AddPlayer` angemeldet und mit `RemovePlayer` abgemeldet werden. `SlimeWorld.Players` listet alle Angemeldeten auf. Ein geworfener Slime trifft deshalb bis zur Landung keine Spieler.

## Lebende Slimes erweitern

- **Persönlichkeit:** neues `SlimePersonality`-Asset anlegen. Vorhanden sind Cheerful, Shy, Grumpy und Sleepy.
- **Eigene Geräusche pro Slime-Typ:** neues `SlimeSoundSet` anlegen und am `SlimeBody` eintragen. Leere Listen und fehlende Clips bleiben still.
- **Spezialfähigkeiten:** noch nicht entschieden (TBD). Vorgesehen ist eine eigene Komponente je Fähigkeit am Prefab, die `SlimeBody` und `LivingSlime` benutzt.

## Technischer Ansatz

Entscheidung und Alternativen: `DECISIONS/ADR-001-slime-world.md`.

- **Physik:** Jeder Slime hat einen Rigidbody mit kleinem hartem Kern. Weiche Berührung, Haftung, Kleben und Rückprall rechnet `SlimeWorld` pro FixedUpdate gebündelt in Burst-Jobs. Ein Raster findet die Nachbarn.
- **Schlaf:** Ruhende Slimes schlafen und wachen auf, wenn sich etwas ändert, zum Beispiel ein Band anläuft.
- **Verformung:** Die CPU rechnet pro Slime nur wenige Federn, das Mesh verbiegt der Vertex-Shader. Alle Posen liegen in einem gemeinsamen Puffer, dadurch zeichnet Unity viele Slimes in einem Aufruf.
- **Brücken:** Klebende Slimes ziehen sich an der gemeinsamen Ebene zu einer Verbindung mit gleichem Radius und mischen dort die Farbe. Die gemeinsame Ebene liegt dort, wo sich beide Oberflächen schneiden, und das verdeckte Innere wird ausgeschnitten. Deshalb ist keine Trennwand zu sehen.
- **Ineinanderfließen:** Slimes, die gleich verschmelzen, nehmen an der Berührung eine einfache runde Form an, die beide Seiten ausrechnen können (`RoundSlime`, `MeltSlime`). So füllt der Shader den Winkel dazwischen auf beiden gleich auf. Brücken bleiben für alles, was nur klebt oder auseinandergezogen wird.
- **Schleimfilm:** Eine Höhenkarte von oben, in die Slimes hineinstempeln. Sie verläuft und trocknet. Ein Förderband braucht einen eigenen `SlimeFilm` (Feld „Belt“) und verweist in seiner `SlimeSurface` darauf; dieser Film wandert mit dem Band mit. In großen Szenen „Follows Viewer“ einschalten: Dann deckt die Karte immer die Umgebung des Betrachters ab, und was herausfällt, ist gelöscht. Andere Shader können diesen Film über `_SlimeFilmMap` und `_SlimeFilmWindow` lesen, zum Beispiel Gras.
- **Spuren an Gegenständen:** `SlimeSmears` überzieht alles, was ein Slime berührt, an dieser Stelle mit Schleim: Wände, Zäune, Möbel und Böden, die nicht zum Schleimfilm gehören. Dafür wird das Objekt ein zweites Mal gezeichnet, der Shader zeigt nur den Bereich um die Treffer. So passen die Spuren auf jede Form und bewegen sich mit dem Objekt mit. Harte Treffer hinterlassen größere Flecken, an senkrechten Flächen läuft der Schleim herunter. Es gibt höchstens 192 Spuren, 48 je Objekt; die ältesten verschwinden zuerst. Objekte ohne Mesh und Förderbänder bleiben sauber.

Burst und Collections kommen als Abhängigkeit von URP mit und stehen nicht selbst im Manifest. `Unity.Mathematics` braucht in Unity 6000.7 kein eigenes Paket.

## Data

- Tuning: `Settings/Slime/SlimeTuning.asset` (Kräfte und Wabbeln für mittlere Festigkeit), `SlimeQualityProfile.asset`.
- Formen: `Settings/Slime/SlimeShape_*.asset`. Normal: Dollop, Lumps, Mound. Lebend: Curl, Round, Ears, Cube, Bobble. Die Formeln stehen in `Editor/SlimeSculpts.cs`; nach Änderungen **Tools > Slime > Rebuild Meshes** ausführen.
- Zutaten, Persönlichkeiten und Sound-Sets: `Settings/Slime/`.
- Layer 8 heißt `Slime`. `SlimeWorld` sucht Hindernisse auf allen anderen Layern.
- Geräusche: `Audio/Slime/`, geschnitten aus echten Aufnahmen von OpenGameArt, alle CC0: [40 CC0 water / splash / slime SFX](https://opengameart.org/content/40-cc0-water-splash-slime-sfx), [Squish Sounds Effects](https://opengameart.org/content/squish-sounds-effects), [8 wet squish, slurp impacts](https://opengameart.org/content/8-wet-squish-slurp-impacts). Landen, Zusammenstoßen und Teile von Springen, Antippen und Quetschen stammen von Freesound, ebenfalls CC0 (geschnitten aus den Vorschau-MP3s): [Slime slapping](https://freesound.org/people/greenlinker/sounds/794272/), [Spaghetti Jello Combo Splats](https://freesound.org/people/saturdaysoundguy/sounds/388033/), [Slime](https://freesound.org/people/IENBA/sounds/848946/).

| Stufe | Simulation | Shader |
|---|---|---|
| High | 120 Hz | Blasen, Lichtfleck, Wellen, Dellen, Reflexionen |
| Medium | 90 Hz | ohne Blasen und Lichtfleck, durchscheinend |
| Low | 60 Hz, jeder zweite Frame | opak, ohne Wellen und Dellen |
| Minimal | 60 Hz, jeder dritte Frame | wie Low, sehr einfaches Mesh, ohne Schatten |

Die Stufe hängt von der Entfernung zur Kamera ab. Zusätzlich begrenzt „Max Count“ im `SlimeQualityProfile`, wie viele sichtbare Slimes eine Stufe benutzen; die nächsten gewinnen. High verdoppelt Reichweite und Anzahl, Medium und Low lassen die besseren Stufen weg.

## Invariants and edge cases

- `SlimeInstance` in `SlimeWorldData.cs` und in `SlimeDeformation.hlsl` müssen Feld für Feld gleich sein.
- `RestHeight`, `RestCenterHeight` und `SoftRadius` in `SlimeBody` müssen zu den Konstanten in `SlimeDeformation.hlsl` passen.
- `SlimeTips.Locate` muss zu `DeformSlime` im Shader passen.
- Slimes nicht als „Static“ markieren.
- `SlimeMerge.RestDistance` gilt für Physik und Bild zugleich.
- Unity findet einen `CharacterController` bei Abfragen erst ab seiner Stufenhöhe. `SlimeWorld.FeetGap` gleicht das für flache Slimes aus und muss mindestens so groß sein.
- Listener von `Impact` dürfen Slimes löschen oder erzeugen.

## Demo und main

Der dauerhafte Branch `demo/slimes` enthält zusätzlich `Assets/_Project/Demo/`: Demo-Spieler, Mengentests, Licht-Rig, Hintergrund, Stationen und Testoberflächen. Er wird nicht nach `main` gemergt, das Spiel benutzt nichts daraus.

## Tests and verification

Alle Tests liegen in `Tests/Editor/` und laufen unter **Window > General > Test Runner > EditMode**, zusammen in unter einer Minute. Vor jedem Pull Request ausführen.

| Datei | Prüft |
|---|---|
| `SlimePropertiesTests`, `SlimeMixtureTests`, `SlimeJiggleSolverTests` | Reine Rechenlogik ohne Szene |
| `SlimeAssetTests` | Prefabs, Shader, Sounds, Formen und gespeicherte Meshes: nichts fehlt, nichts ist veraltet |
| `SlimeBodyTests`, `SlimeWorldTests`, `SlimeEdgeCaseTests` | Fallen, Kleben, Verschmelzen, Reißen, Tragen, Sonderfälle |
| `SlimeHandTests`, `LivingSlimeTests`, `SlimeEffectsTests` | Hand, lebende Slimes, Film, Spuren an Gegenständen, Tropfen und Ton |

Tests mit Physik erben von `SlimeSceneTest`. Die Basisklasse startet den Play Mode und rechnet genau einen Physikschritt pro Bild, damit die Ergebnisse nicht vom Rechner abhängen. Ob etwas gut aussieht, klingt oder sich gut anfühlt, prüfen die Tests nicht; dafür gibt es die Demo.

Gemessen im Windows-Build bei 1920 × 1080 auf Ryzen 5 3600 und RX 5600 XT, normale Slimes, Verschmelzen aus. „Gedrängt“ heißt: alle werden auf einen Punkt gezogen.

| Slimes | High | Automatic |
|---|---|---|
| 1000 ruhend | 166 FPS | 232 FPS |
| 3000 ruhend | 84 FPS | 130 FPS |
| 3000 gedrängt | 27 FPS | 26 FPS |

In WQHD (2560 × 1440) ruhend: 1000 Slimes 124 (High) und 149 FPS (Automatic), 3000 Slimes 70 und 91 FPS; gedrängt 23 FPS (High).

Gedrängt begrenzt die Physik. Die Demo setzt `Time.maximumDeltaTime` auf 0,04 s und läuft dann in Zeitlupe, statt sich mit Physikschritten aufzustauen. Für das Spiel ist dieser Wert noch zu entscheiden (TBD).

## Known limitations

- Pro Szene läuft nur eine `SlimeWorld`, weil alle Slimes aus einem gemeinsamen Puffer gezeichnet werden.
- Eine abgerissene Handvoll hat dieselbe Form wie die Masse, nicht die des ausgezogenen Strangs.
- Der Film eines Förderbands kommt nach einer Runde wieder, wenn er bis dahin nicht getrocknet ist.
- **Untergrund:** Sichtbare Slimes tasten den Boden mit 17 Strahlen ab, und der Shader biegt den Fuß danach. Deshalb liegen sie an Felsen an und hängen über Kanten. Pro Physikschritt sind höchstens 48 Slimes dran, und nur solche, die sich bewegt haben. Das Gel folgt bis zu 0,3 nach oben und 0,35 nach unten, bezogen auf einen Slime der Größe 1. Die Zahlen stehen in `SlimeGround` und `SlimeWorld`.
- **Konkave Mesh-Collider:** Unity kennt dort keinen nächsten Punkt. `SlimeObstacleProbe` sucht ihn mit Strahlen. Sehr dünne Teile, zum Beispiel Tischbeine, können dazwischen liegen. Dann hält erst der harte Kern den Slime auf.
- Der Film kennt nur eine Ebene von oben. Liegen zwei seiner Böden übereinander, erscheint er auf beiden.
- Gesichter lebender Slimes sind erst im Play Mode sichtbar.
