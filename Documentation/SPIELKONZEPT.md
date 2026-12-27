# Spielkonzept

> Arbeitstitel: TBD · Stand: 27.12.2026
>
> Alles ohne Kennzeichnung ist festgelegt. **Vorschlag** heißt: Idee, noch nicht entschieden. Offene Punkte stehen gesammelt am Ende.

## Kurzfassung

Ein Incremental Game in der Ego-Perspektive: Du betreibst eine Slime-Farm, produzierst wabbelige Slimes und verkaufst sie. Mit dem Geld kaufst du Upgrades, die deine Farm nach und nach automatisieren. Durch Forschung produzierst du immer bessere und schlauere Slimes und kommst dabei ihrem absurden Geheimnis auf die Spur.

| | |
|---|---|
| Genre | Incremental / Farm-Simulation |
| Perspektive | First Person |
| Spieler | Vorerst nur Singleplayer |
| Plattform | Windows, möglicher Steam-Release |
| Spielende | Endlos mit Prestige (Details offen) |
| Speichern | Ja, aber kein Fortschritt bei geschlossenem Spiel |
| Stimmung | Niedlich, lustig, absurd |

## Grundpfeiler

Im Zweifel entscheiden wir uns für das, was diese Punkte stärkt.

1. **Physik ist der Star.** Jiggle Physics ist das wichtigste Merkmal. Slimes anzufassen muss schon ohne Belohnung Spaß machen.
2. **Alles fühlt sich weich an.** Spieler und Slimes bewegen sich organisch und befriedigend.
3. **Immer mehr Slime.** Die Farm wächst von wenigen Slimes zu riesigen Mengen und läuft trotzdem flüssig.
4. **Neugier treibt an.** Jedes neue Slime-Level ist schlauer, und die Slimes geben Stück für Stück ihr Geheimnis preis.

## Spielablauf

1. **Produzieren:** Slimes herstellen und dabei EP sammeln.
2. **Interagieren:** Sich direkt mit den Slimes beschäftigen.
3. **Verkaufen:** Slimes gegen Geld abgeben, die Haupteinnahmequelle.
4. **Investieren:** Geld in Upgrades und Automatisierung stecken.
5. **Forschen:** Mit Geld bessere Slimes freischalten und mehr über sie erfahren.
6. **Prestige:** Fortschritt gegen dauerhafte Boni zurücksetzen und mit mehr Wissen neu starten.

## Slimes

- Es gibt viele einzelne Slimes, die alle physikalisch reagieren.
- Slimes haben Level. Bessere Slimes werden durch Forschung freigeschaltet und dann neu produziert.
- Ein Slime behält sein Level: Level 1 bleibt Level 1.
- Je höher das Level, desto schlauer der Slime.
- Slimes sind skalierbar, sowohl in ihrer Größe als auch in ihrer Anzahl.

**Vorschlag für Interaktionen:** hochheben, werfen, drücken, streicheln, füttern, stapeln.

**Vorschlag für Unterschiede zwischen Slimes:** Farbe, Größe, Wabbeligkeit und Verkaufswert.

## Fortschritt

| System | Aufgabe |
|---|---|
| EP | Gibt es für das Produzieren von Slimes, erhöhen das Spielerlevel |
| Spielerlevel | Macht neue Forschung verfügbar |
| Geld | Kauft Upgrades und bezahlt Forschung |
| Upgrades | Verbessern die Farm und automatisieren Arbeitsschritte |
| Forschung | Schaltet bessere Slimes frei, braucht das passende Spielerlevel und kostet Geld |
| Prestige | Setzt zurück und gibt dauerhafte Boni (Details offen) |

**Vorschlag für die Automatisierung:** Der Spieler macht jede Arbeit zuerst selbst und kann sie später automatisieren, etwa mit Fütterungsanlagen, Förderbändern und einer Verkaufsmaschine. Die Maschinen bewegen Slimes sichtbar und physikalisch, damit auch das Zuschauen Spaß macht.

## Geheimnis der Slimes

Mit jedem neuen Slime-Level werden die Slimes schlauer. Der Spieler erfährt dabei nach und nach ihr Geheimnis. Der Ton ist lustig und absurd.

**Vorschlag für die Intelligenz, vom niedrigsten zum höchsten Level:**

1. Slimes wabbeln nur herum.
2. Sie erkennen den Spieler und reagieren auf ihn.
3. Sie lösen kleine Aufgaben und stellen Unsinn an.
4. Sie kommunizieren und haben eine Meinung zu ihrem Verkauf.
5. Das Geheimnis wird gelüftet.

**Vorschlag für die Verbindung mit Prestige:** Jeder Durchlauf enthüllt einen weiteren Teil. Die Slimes erinnern sich an frühere Durchläufe und machen sich darüber lustig.

## Stil

Cute, cartoonig, satisfying, modern, farbenfroh und glänzend (glossy).

3D-Modelle kommen möglichst günstig aus dem Asset Store, zur Not werden sie mit KI generiert. Bei beidem müssen wir vor der Nutzung die Lizenz prüfen und darauf achten, dass die Modelle zum gemeinsamen Stil passen.

## Technische Anforderungen

- Die Physik muss auch bei extrem vielen Slimes funktionieren.
- Das Spiel muss performant bleiben.
- Der Spielstand muss speicherbar sein.
- Zielplattform ist Windows.
- Wie viele Slimes gleichzeitig möglich sind, ermitteln wir durch Tests.

**Größtes Risiko:** Hochwertige Jiggle Physics und sehr viele Slimes gleichzeitig arbeiten gegeneinander. Das sollten wir mit einem Prototyp klären, bevor wir weitere Systeme bauen.

**Vorschlag zum Testen:** Slimes in der Nähe bekommen die volle Wabbel-Simulation, entfernte eine vereinfachte. Sehr große Mengen werden teilweise nur noch berechnet und nicht mehr einzeln simuliert.

## Vorschlag: erste Schritte

1. **Slime-Prototyp:** Ein Slime, der sich beim Anfassen, Werfen und Drücken gut anfühlt.
2. **Belastungstest:** Die Anzahl erhöhen und messen, wie viele Slimes flüssig laufen.
3. **Kleinster Spielablauf:** Produzieren, verkaufen, ein Upgrade kaufen, speichern.
4. **Ausbau:** Automatisierung, Forschung, Intelligenz und Prestige.

Schritt 3 beginnt erst, wenn sich Schritt 1 gut anfühlt und Schritt 2 funktioniert.

## Nicht im ersten Umfang

- Multiplayer

## Offene Fragen

- [ ] Wie heißt das Spiel?
- [ ] Was ist das Geheimnis der Slimes?
- [ ] Wie funktioniert Prestige, und was bleibt dabei erhalten?
- [ ] Wie genau werden Slimes produziert?
- [ ] Auf welcher Hardware soll das Spiel flüssig laufen, und mit wie vielen FPS?
