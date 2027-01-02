# System: Labor (Umgebung)

- Status: Implemented (Umgebung, Wind, Gras und Grafikqualität, noch keine Spiellogik)
- Owner: TBD
- Szene: `Assets/_Project/Scenes/Laboratory.unity`
- Bauteile: `Assets/_Project/Prefabs/Laboratory/`
- Code: `Assets/_Project/Scripts/Features/Laboratory/`

## Purpose

Die Spielwelt der Demo: ein verlassenes Labor. Der Startbereich ist offen, der Rest ist hinter verschlossenen Toren zu erahnen. Der eigene Code kümmert sich nur um Wind, Gras und Grafikqualität. Den Spieler beschreibt [PLAYER.md](PLAYER.md). Schüssel, Verkauf und Upgrades kommen aus anderen Branches dazu.

## Räume

| Bereich | Inhalt | Begehbar |
|---|---|---|
| Werkstatt | Arbeitstisch, Upgrade-Tafel, leere Werkzeugwand, Oberlicht | ja |
| Lager | Große Behälter für Stärke und Rasierschaum | ja |
| Forschung | Schreibtisch mit Terminal, Tafel und zerbrochener Tank des früheren Forschers | ja |
| Verkauf | Ablage mit Absaugrohr nach draußen | ja |
| Sektor 02 | Fabrikhalle, 52 × 56 m, 4 m tiefer als der Startbereich. Oben eine Galerie mit zwei Treppen, unten freie Baufläche, alte Maschinen nur am Rand | erst, wenn Tor 02 oder ein Warentor offen ist |
| Sektor 03 und 04 | Nur die verschlossenen Türen, dahinter ist noch nichts gebaut | nein |
| Draußen | Fertiges Gelände: Fassade, große Halle, Kuppel, Turm, Vorplatz, Wald und ein Weg zur Höhle, ringsum Felsen. Dazu gepflasterte Höfe und eine Straße für die Automatisierung | erst, wenn die Außentür offen ist |

**Zum Anschauen** lassen sich Außentür, Tor 02 und die Warentore zurzeit einfach mit E öffnen. Für die Demo an der Komponente `Door` „Locked“ einschalten und erst freigeben, wenn es so weit ist.

Was in Sektor 03 und 04 liegt, ist TBD. Kuppel und Turm sind von außen fertig, innen leer und noch keinem Sektor zugeordnet. Hinter Tür 04 liegt die Ecke von Sektor 02, dort passt zum Beispiel ein Aufzug nach unten.

## Public entry points

Unter `Laboratory/Places` liegen leere Objekte an den Stellen, an die Spielfunktionen gehören. Ihre blaue Achse zeigt in den Gegenstand hinein, bei `PlayerSpawn` in Blickrichtung.

`PlayerSpawn`, `MixingBowl`, `CornStarchDispenser`, `ShavingFoamDispenser`, `SellZone`, `UpgradeBoard`, `ResearchTerminal`, `ToolRack`

Das eigene Prefab an diese Stelle setzen. Die Namen nicht ändern, der Test sucht danach.

## Reparieren, das Ziel der Demo

Am Ende der Demo ist der Startbereich wieder sauber und ganz. Beide Zustände sind vorbereitet, die Spiellogik fehlt noch.

Unter `Laboratory/Repairs` liegt je Reparatur ein Objekt mit zwei Kindern. Zum Reparieren `Broken` ausschalten und `Repaired` einschalten.

| Reparatur | Was sich ändert |
|---|---|
| `Windows` | Zerbrochene und trübe Fenster werden ganz und klar |
| `Skylight` | Dasselbe für das Oberlicht |
| `Lamp` | Die dunkle Lampe leuchtet |
| `Plants` | Ranken, Moos und das Beet im Boden verschwinden, dafür kommen Topfpflanzen |
| `Rubbish` | Schutt, Papier und alte Kisten sind weg |
| `Tank` | Der zerbrochene Tank im Forschungsraum ist heil und die Schleimspur weg |
| `Cobwebs` | Spinnweben und Spinnen sind weg |
| `Dust` | Staubschicht und Staubflusen sind weg |

- **Raum für Raum putzen:** Unter `Broken` haben `Cobwebs` und `Dust` je ein Kind pro Raum: `Workshop`, `Supplies`, `Research` und `Sales`. Jedes Netz und jeder Staubfleck ist ein eigenes Objekt. So kann der Spieler sie später einzeln entfernen, und ein Raum wird erst nutzbar, wenn beide Kinder leer sind. Collider und Spiellogik dafür fehlen noch.

- **Schmutz:** Flecken und Risse auf Böden, Wänden und Decken liegen als eigene Schicht im Material. Der Wert `_DetailAlbedoMapScale` blendet sie stufenlos aus, von 0,99 (verfallen) bis 0 (sauber). Er gilt für `Lab_Floor`, `Lab_WallUpper`, `Lab_WallLower`, `Lab_Trim` und `Lab_Ceiling`. Mit jeder Reparatur ein Stück senken, dann sieht man den Fortschritt. Im Asset nicht auf genau 1 stellen, sonst lässt sich der Schmutz im fertigen Spiel nicht mehr ausblenden.
- **Ende:** Sind alle Reparaturen fertig, `Door.Locked` an der Eingangstür ausschalten. Die Bretter verschwinden beim Öffnen von selbst; sollen sie schon vorher weg sein, `Planks` ausblenden. Öffnet der Spieler dann die Tür, ist die Demo vorbei, siehe „Nach draußen“.

## Bauflächen für die Automatisierung
Der Platz ist jetzt schon eingeplant, damit später kein Gebäude und kein Hügel im Weg steht. Maschinen, Förderbänder und Lager gibt es noch nicht.

| Fläche unter `Laboratory/BuildAreas` | Größe | Gedacht für |
|---|---|---|
| `MineYard` | 14 × 14 m, 16 m hoch | Lager direkt an der Mine, hier legen Slimes ihr Material ab |
| `FreightYard` | 26 × 22 m, 24 m hoch | Lager vor dem westlichen Warentor |
| `FactoryWest`, `FactoryEast` | je 17 × 34 m, 12 m hoch | Förderbänder und Maschinen, auch in mehreren Ebenen |
| `EastYard` | 26 × 46 m, 24 m hoch | Ausbau: weitere Maschinen, Versand oder ein Anbau |

- **Weg des Materials:** `MineYard` → Straße (etwa 7 m breit, gleichmäßiges Gefälle) → `FreightYard` → Warentor West → Rampe → Halle → Rampe → Warentor Ost → `EastYard`. Die Tore und Rampen sind 5 m breit, da passen ein Band und ein Fahrzeug nebeneinander.
- **In die Höhe und Tiefe bauen:** Unter den drei Höfen liegt je eine weitere Fläche, 12 m tief: `MineYard_Below`, `FreightYard_Below` und `EastYard_Below`. Das Gelände ist dort ausgespart, die Bodenplatte des Hofs ist also nur ein Deckel. Blendet man sie aus, ist der Weg nach unten offen. Wände, Böden, Treppen und Aufzüge für unten und oben fehlen noch. Ohne sie schaut man durch das Loch ins Leere.
- **Größe auslesen:** Jede Fläche hat einen ausgeschalteten Box Collider, der nur die Maße speichert. Ausgeschaltet bleibt er, damit Slimes und Spieler nicht daran hängen bleiben.
- **Raster:** Der Boden in Halle und Höfen zeigt Platten von 4 m und feine Linien im Abstand von 1 m. Ob später genau in diesem Raster gebaut wird, ist TBD.
- **Freihalten:** Auf diese Flächen keine feste Dekoration stellen, der Test meldet sie sonst.

## Grafikqualität

`Laboratory/GraphicsQuality` ist der eine Schalter für Slimes und Map. Ein Einstellungsmenü setzt nur `GraphicsQuality.Quality`, den Rest erledigt die Komponente. Die Stufen sind dieselben wie bei den Slimes (`SlimeQualityMode`).

| Stufe | Gras | Gras sichtbar bis | Wind bis | Texturen | Abdrücke im Gras |
|---|---|---|---|---|---|
| Automatic | 75 % | 55 m | 40 m | voll | 24 |
| High | 100 % | 90 m | 80 m | voll | 32 |
| Medium | 50 % | 40 m | 22 m | halbe Größe | 16 |
| Low | 20 % | 22 m | aus, kein Wind | viertel Größe | 8 |

- Die Werte stehen in `Settings/Laboratory/MapQualityProfile.asset` und lassen sich dort ändern. Zusätzlich legt „Model Distance“ fest, ab wann Bäume und Büsche zum einfachen Modell wechseln.
- **Automatic** richtet sich nach der Entfernung, wie bei den Slimes: nah ausführlich, fern einfach. Es misst nicht, wie schnell der Computer ist.
- Texturgröße und Modellabstand sind globale Unity-Einstellungen und gelten deshalb auch für andere Objekte. Die Komponente stellt beim Ausschalten die alten Werte wieder her.
- Zum Ausprobieren im Play Mode die Stufe an der Komponente umstellen.

## Wind

- `Wind` bestimmt Richtung, Stärke und Böen, lässt die Wolken ziehen und schickt ab und zu Windstreifen und Blätter durch die Luft. Die Effekte entstehen nur draußen und fliegen nicht durch Wände.
- Der Shader `Laboratory/Foliage` bewegt Gras, Blumen, Büsche, Baumkronen und den Efeu an der Fassade. Je weiter ein Punkt vom Ursprung des Modells entfernt ist, desto stärker schwankt er. Neue Pflanzen brauchen ihren Ursprung deshalb am Boden.
- `GrassField` zeichnet Gras und Blumen ohne einzelne Objekte in der Szene. Die Positionen stehen in `Settings/Laboratory/GrassSpots_*.asset`. Auf neuen Wegen oder Gebäuden müssen die Positionen dort entfernt werden.
- Außerhalb des Play Mode stehen alle Pflanzen still.

## Plattgedrücktes Gras

- `GrassPresser` legt Gras und Blumen unter Slimes und Spielern um, solange sie darauf stehen. Danach richten sie sich in gut einer Sekunde wieder auf. Wer sich bewegt, zieht deshalb eine kurze Spur.
- Neue Slimes brauchen dafür nichts: Die Komponente fragt `SlimeWorld` nach allen Slimes und Spielern. Andere Gegenstände drücken noch kein Gras platt.
- Es zählen die Abdrücke, die der Kamera am nächsten sind, höchstens 35 m entfernt. So kostet es auch bei Hunderten Slimes kaum mehr.

## Schleimspuren draußen

- Der `SlimeFilm` der Szene folgt dem Spieler („Follows Viewer“), deshalb gibt es Spuren auch auf Wiese, Wegen, Höfen und in der Halle. Er reicht rund 16 m weit. Slimes, die weiter weg sind, hinterlassen keine Spur, und Spuren verschwinden, wenn man sich so weit entfernt.
- Gras in einer Pfütze nimmt die Farbe des Schleims an, glänzt und bleibt flach, bis die Pfütze fast getrocknet ist. Das macht der Shader `Laboratory/Foliage`.
- Zäune, Bänke, Laternen, Bäume, Felsen und Wände werden ebenfalls schleimig, siehe `SlimeSmears` in `SLIME.md`. Neue Gegenstände brauchen dafür nur Mesh und Collider.

## Wege und Boden

- **Wege** sind keine eigenen Modelle, sondern in den Boden gemalt. `Art/Laboratory/Textures/Paths.png` speichert für jeden Punkt den Abstand zum nächsten Weg (Rot) und die Fahrspuren (Grün). So gehen alle Wege weich ineinander über und haben auch aus der Nähe einen klaren Rand. Der Shader `Laboratory/Ground` macht daraus Gras und Sand.
- **Licht im Schatten:** Eigene Shader für draußen benutzen `AmbientLight` aus `AmbientLight.hlsl`, nicht `SampleSH`. Mit dem GPU Resident Drawer, der Objekte gesammelt zeichnet, liefert `SampleSH` ihnen im Play Mode kein Licht, und alle Schatten werden schwarz. `AmbientLight` liest die drei Umgebungsfarben der Szene (Sky, Equator, Ground).
- **Hänge:** Gras und Felsen (`Laboratory/Rock`) bekommen ihre Textur von drei Seiten statt nur von oben. Sonst würde sie an steilen Stellen in die Länge gezogen.
- **Neue Wege:** Die Karte muss dazu neu erzeugt werden, von Hand lässt sie sich kaum sauber malen. Auf dem neuen Weg auch die Graspositionen entfernen, siehe „Wind“.

## Grenze der Welt

`WorldBorder` ist ein unsichtbarer, rundum geschlossener Kasten: vier Wände, ein Deckel in 55 m Höhe und ein Boden in 30 m Tiefe. Die Wände stehen vor den Bergen, deshalb kann man sie nicht hochklettern. Sie sind 12 m dick, damit auch schnelle Objekte nicht hindurchrutschen. Wer später höher oder tiefer baut, muss den Kasten mitwachsen lassen.

## Erweitern
- **Räume bauen:** Die Wandteile sind 2, 4 oder 8 m breit und 4,5 m hoch, die Decken 4 × 4 m. Die Vorderseite zeigt entlang der negativen z-Achse. Eine Nordwand steht also ungedreht, eine Ostwand mit 90°, eine Südwand mit 180° und eine Westwand mit 270°.
- **Neue Böden:** Mesh und Collider müssen auf demselben Objekt liegen, und das Objekt gehört in die Liste „Surfaces“ am `SlimeFilm`. Kinder eines eingetragenen Objekts zählen mit.
- **Sektor öffnen:** `Door` bewegt die beiden Flügel `Leaf_Left` und `Leaf_Right`. Die Türen 03 und 04 haben die Komponente noch nicht, weil dahinter nichts ist. Die Halle hinter Tor 02 ist fertig begehbar. Ihre Warentore heißen `Freight_Gate_West` und `Freight_Gate_East`, die Flügel verschwinden beim Aufschieben in der Wand.
- **Nach draußen:** führt die Tür `Wall_Entrance_Barred`. Mehr ist nicht nötig: Gelände, Bäume und Gebäude haben Collider, und `WorldBorder` hält den Spieler im Tal. Der Höhleneingang ist noch mit Brettern versperrt.
- **Farben ändern:** Das Gebäude hat eigene Materialien, getrennt von Möbeln, Maschinen und Toren. Innen: `Lab_WallUpper`, `Lab_WallLower`, `Lab_Trim`, `Lab_Ceiling`, `Lab_Floor`. Außen: `Lab_Facade`, `Lab_FacadeAccent`, `Lab_FacadeTrim`, `Lab_Roof`. Eine andere Grundfarbe färbt alles auf einmal um. Zur Laufzeit dafür und für den Schmutz Kopien der Materialien benutzen, sonst bleibt die Änderung im Editor im Asset gespeichert.
- **Räume verbessern:** Wände, Böden, Lampen und Möbel sind einzelne Prefabs mit festen Maßen. Eine bessere Ausführung mit denselben Maßen kann sie direkt ersetzen.
- **Modelle austauschen:** Das Prefab ersetzen oder darin das Mesh tauschen. Alle Stellen in der Szene übernehmen die Änderung.

## Dependencies

`SlimeWorld.prefab` liegt in der Szene. `GraphicsQuality` benutzt `SlimeWorld.Quality` und `SlimeQualityMode`. Das Slime-System kennt das Labor nicht.

## Data

- Meshes und Texturen: `Art/Laboratory/`, Materialien: `Materials/Laboratory/`
- Bildeffekte und Spiegelungen: `Settings/Laboratory/`. Die Spiegelungen sind fest aufgenommen und ändern sich nicht, wenn Möbel verschoben oder Wände umgefärbt werden.
- Alle Modelle, Texturen und Schilder sind selbst erzeugt, es gibt keine fremden Lizenzen. Schilder zeigen nur Zahlen und Symbole, weil die Sprache des Spiels noch nicht feststeht.

## Invariants and edge cases

- Jeder Punkt eines Meshes braucht eine gültige Normale. Eine Normale der Länge null ergibt ein ungültiges Pixel, das der Leuchteffekt zu einem weißen Ball aufbläst. Ein Test prüft alle Meshes der Szene.
- Auch zerbrochene Fenster haben Collider, damit weder Spieler noch Slimes hinausfallen.
- **Muster der Wände:** Der Schmutz wiederholt sich alle 4 m. Damit er an der Naht zweier Wandteile weiterläuft, gibt es die Wandmaterialien auch um 1, 2 und 3 m verschoben (`Lab_WallUpper_1` bis `_3`, ebenso `WallLower` und `Trim`). Wer eine Wand verschiebt, muss die passende Variante zuweisen. Ein Test meldet, wenn sie nicht passt.
- **Spinnweben:** Jedes Netz hat ein eigenes Mesh, das genau zwischen seine Haltepunkte passt. Man kann es entfernen, aber nicht sinnvoll an eine andere Stelle schieben.
- **Körper wie im Bild:** Felsen, Bäume, Zäune, Möbel und Maschinen benutzen ihr sichtbares Mesh als Mesh Collider. Bei großen glatten Teilen wie Wänden, Böden und Gebäuden reichen Box Collider. Blätter und Büsche haben absichtlich keinen Körper, damit man hindurchgehen kann.

## Tests and verification

`Tests/Editor/LaboratorySceneTests.cs` prüft, dass nichts fehlt, Slimes auf jedem Boden Spuren hinterlassen und jede Reparatur beide Zustände hat. Alle Plätze müssen zu Fuß erreichbar sein, ohne dass man den Startbereich verlassen kann, vor und nach den Reparaturen. Ein weiterer Test öffnet die Außentür und prüft, dass man bis zur Höhle laufen kann und nirgends aus der Welt fällt. Ein eigener Test sucht von mehreren Punkten aus in alle Richtungen nach Lücken in `WorldBorder`. Zwei weitere prüfen, dass die Bauflächen leer sind, auch über und unter den Höfen, und man sie bei offenen Toren zu Fuß erreicht.

`LaboratoryGraphicsTests.cs` prüft, dass jede Stufe bei Slimes und Map ankommt, niedrigere Stufen weniger zeigen und kein Gras auf Wegen, Pflaster oder Gebäuden wächst. `WindTests.cs` startet die Szene und lässt den Wind eine Minute Spielzeit wehen. `LaboratoryPlayTests.cs` startet sie ebenfalls, läuft und fliegt mit einer simulierten Tastatur und prüft, dass Gras unter Slimes liegt und danach wieder aufsteht, Slimes draußen Spuren am Boden und an Gegenständen hinterlassen und Schatten draußen nicht schwarz sind.

## Known limitations

- `SlimeWorld/SampleSlimes` enthält fünf Slimes zum Ausprobieren, zwei im Labor und drei auf der Wiese. Im fertigen Spiel gibt es nur selbst hergestellte Slimes. Sobald man sie mischen kann, das Objekt löschen.
- Die Bildrate im Spiel ist nicht gemessen. Eine Ansicht über die Wiese brauchte im Editor bei 1920 × 1080 grob 10 ms auf Low, 13 auf Medium, 15 auf Automatic und 23 auf High, mit 32 Abdrücken im Gras, aber ohne Slimes im Bild und während ein zweites Unity lief.
- Das Innere der Mine ist noch nicht gebaut.
- Das Licht wird in Echtzeit berechnet. Lampen werfen keine Schatten und scheinen deshalb schwach durch Wände.
- Die Szene steht noch nicht in der Build-Liste.
