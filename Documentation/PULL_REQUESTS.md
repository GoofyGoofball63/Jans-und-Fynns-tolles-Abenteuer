# Pull Requests

Gilt für jeden Pull Request (PR), egal ob von Hand oder mit `/create-pull-request` erstellt. Die Vorlage liegt in `.github/pull_request_template.md`; GitHub fügt sie bei neuen PRs automatisch ein.

## Titel

Der Titel soll nach dem Mergen als Commit in `main` stehen. Deshalb gilt der Conventional-Commit-Stil: `type(scope): description`

- Englisch, klein geschrieben, ohne Punkt am Ende, höchstens etwa 70 Zeichen.
- Als Befehl formuliert: „add slime sounds“, nicht „added“ oder „adds“.
- `scope` ist der betroffene Bereich, zum Beispiel `slime`. Er kann entfallen.
- Bricht die Änderung bestehenden Code oder gespeicherte Daten, steht ein `!` vor dem Doppelpunkt: `feat(slime)!: …`

| Typ | Wofür | Beispiel |
|---|---|---|
| `feat` | Neue Funktion | `feat(slime): add slime sounds` |
| `fix` | Fehler behoben | `fix(slime): keep volume when a merge is interrupted` |
| `refactor` | Code umgebaut, Verhalten bleibt gleich | `refactor(slime): split up slime world` |
| `perf` | Schneller, Verhalten bleibt gleich | `perf(slime): skip hidden slimes` |
| `test` | Nur Tests | `test(slime): cover slimes with automated tests` |
| `docs` | Nur Dokumentation | `docs(slime): describe the slime system` |
| `chore` | Aufräumen, Packages, Werkzeuge | `chore(packages): remove unused packages` |

Der Branch heißt mit demselben Typ: `feat/slime-sounds`, `test/slime`. Tests, die zu einer neuen Funktion gehören, kommen in denselben PR wie die Funktion. `test` ist für PRs, die nur Tests enthalten.

## Beschreibung

Auf Deutsch und so, dass sie auch jemand versteht, der gerade erst mit dem Programmieren angefangen hat: kurze Sätze, Fachbegriffe beim ersten Mal erklären, zuerst sagen, *wofür* etwas da ist.

| Abschnitt | Inhalt |
|---|---|
| Was wurde gemacht? | Ergebnis und Grund |
| Neue Klassen und geänderte Grundlagen | Jede wichtige neue Klasse mit ihrer Aufgabe; Änderungen, von denen vieles andere abhängt |
| Abhängigkeiten | PRs, die vorher gemergt sein müssen; Packages, ProjectSettings, gemeinsam benutzte Szenen und Prefabs |
| Wie wurde es getestet? | Unity-Version, Tests mit Ergebnis, Anleitung zum Ausprobieren, was offen ist |
| Checkliste | KI benutzt, `/polish-code` gelaufen, Tests grün |

Gibt es zu einem Abschnitt nichts zu sagen, steht dort „Keine“. Haken nur setzen, wenn es für den aktuellen Stand stimmt. Ein leerer Haken ist kein Fehler, ein falscher schon.

## Größe

Ein PR macht genau eine Sache. Wird er zu groß für ein Review am Stück, in mehrere aufeinander aufbauende PRs aufteilen.

## Mergen

1. Die andere Person hat den PR angesehen und freigegeben.
2. **Create a merge commit** benutzen.
3. Als Commit-Titel den PR-Titel mit Nummer eintragen, zum Beispiel `feat(slime): add slime sounds (#6)`. GitHub schlägt sonst „Merge pull request #6 from …“ vor. Dauerhaft umstellen: **Settings > General > Pull Requests > Allow merge commits > Default commit message: Pull request title**.
4. Den Branch danach löschen. Ausnahme: `demo/`-Branches bleiben für immer und bekommen keinen PR nach `main`.
