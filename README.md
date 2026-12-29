# Unity + Claude Code Starter

Ein schlankes, genre-neutrales Grundgerüst für ein neues Unity-Projekt mit zwei Entwicklern und Claude Code.

## Enthalten

- kurze, teamweit versionierbare `CLAUDE.md`
- pfadbezogene Claude-Regeln unter `.claude/rules/`
- Skills für Feature-Implementierung, Code-Review und Dokumentationspflege
- Projekt-, Architektur-, Repository- und Systemdokumentation
- ADR- und Feature-Vorlagen
- `.gitignore` für Unity und `.editorconfig` für C#

## Arbeitsweise mit Claude Code

- Startet Claude Code im Repository-Root.
- Haltet Aufgaben klein und benennt das betroffene System.
- Für neue Features: `/implement-feature <Beschreibung>` (prüft den Code, legt den Branch an und schreibt den Umsetzungsplan nach `Documentation/FEATURES/`; umgesetzt wird nach Freigabe)
- Für Reviews: `/review-code`
- Für Review mit Fehlerbehebung, Aufräumen und Kommentieren: `/polish-code [Pfade]`
- Für Pull Requests: `/create-pull-request` (pusht den Branch und füllt Titel und Vorlage nach `Documentation/PULL_REQUESTS.md` aus)
- Nach strukturellen Änderungen: `/update-documentation`
- Nutzt `/context` zur Kontrolle der Kontextbelegung und `/compact` mit einem konkreten Fokus, wenn eine Session lang wird.
- Verwendet neue Sessions für klar getrennte Aufgaben; nutzt Git Branches/Worktrees für parallele Arbeit.

## Architekturprinzip

Startet als einfacher modularer Monolith. Trennt Code nach fachlichen Features, nicht nach abstrakten Layern um ihrer selbst willen. Führt zusätzliche Assemblies, Interfaces, Events oder Frameworks erst ein, wenn ein konkreter Bedarf besteht.

## Vor dem ersten echten Feature festlegen

- Unity Editor-Version (vorzugsweise eine aktuelle LTS-Version)
- Render Pipeline
- Input System
- Zielplattformen
- Namespace-/Assembly-Namen
- Teststrategie
- Git-Branch- und Review-Konventionen
