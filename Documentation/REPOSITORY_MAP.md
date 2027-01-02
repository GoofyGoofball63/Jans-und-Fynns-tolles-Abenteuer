# Repository Map

This is a map of responsibilities, not a file-by-file inventory. Update it when folders or ownership change materially.

Folders marked *(when needed)* do not exist yet. Create them together with their first file; do not commit empty folders or `.gitkeep` placeholders.

## Unity project

### `Assets/_Project/`
All first-party game assets and scripts.

- `Scripts/Core/`: small shared primitives used by multiple features.
- `Scripts/Features/`: gameplay systems grouped by feature.
- `Scripts/UI/` *(when needed)*: presentation and UI-specific behavior.
- `Scripts/Shared/` *(when needed)*: only genuinely cross-feature shared code; avoid using this as a dumping ground.
- `Art/`, `Audio/`, `Materials/`, `Prefabs/`, `Scenes/`: project assets.
- `Settings/`: project-owned configuration assets.
- `Demo/`: demo scenes with their own scripts and assets. Exists only on `demo/` branches, see `TEAM_WORKFLOW.md`. The game must not depend on it.
- `Tests/`: test assets and test-related code if not separated into assemblies.

### `Assets/ThirdParty/` *(when needed)*
Third-party assets. Do not modify vendor files unless explicitly required.

### `Packages/`
Unity package manifest and lock file. Treat package versions as team-wide decisions.

### `ProjectSettings/`
Unity-generated project configuration. Changes can affect every developer; review them carefully.

## Documentation

- `PROJECT.md`: confirmed game/product facts.
- `ARCHITECTURE.md`: current technical boundaries and principles.
- `CODE_STANDARDS.md`: coding conventions and review expectations.
- `PULL_REQUESTS.md`: title, description and merging of pull requests. The template is `.github/pull_request_template.md`.
- `SYSTEMS/`: details for individual implemented systems.
- `DECISIONS/`: accepted/rejected architecture decisions.
- `TEMPLATES/`: reusable documentation templates.

## Claude configuration

- `CLAUDE.md`: short always-relevant project instructions.
- `.claude/rules/`: scoped rules.
- `.claude/skills/`: on-demand workflows.

## Known important entry points
- Bootstrap/startup: TBD
- Main gameplay scene: `Assets/_Project/Scenes/Laboratory.unity` (environment, player, wind and graphics quality so far)
- Test entry points: `Assets/_Project/Tests/Editor/`, run with **Window > General > Test Runner > EditMode**
