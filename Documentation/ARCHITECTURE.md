# Architecture

## Current approach
Start with a **modular monolith**: one Unity project, code grouped by feature and a small shared Core. Avoid creating layers or assemblies without a concrete reason.

## Dependency direction
- Feature code may use shared Core utilities where appropriate.
- Core must not depend on specific gameplay features.
- UI presents state and forwards user intent; it should not become the owner of gameplay rules.
- Avoid feature-to-feature dependencies. If two features need to communicate, first consider a narrow interface or an event only when it reduces real coupling.
- Do not introduce a global event bus, service locator, dependency injection framework, or singleton manager by default.

## Data ownership
- ScriptableObjects may hold authoring/configuration data.
- Runtime mutable state should have a clear owner; do not mutate shared configuration assets as runtime state.
- Persistence format and save ownership: TBD.

## Unity object lifecycle
- Scene/prefab ownership and initialization strategy: TBD.
- Subscribe/unsubscribe to events symmetrically.
- Avoid hidden scene-wide object lookups in frequently executed code.

## Assemblies
No custom assembly definitions are required initially. Add `.asmdef` files only when compile-time boundaries, test isolation, or iteration time justify them. Document references and dependency direction when introduced.

## Testing
- Pure logic: prefer EditMode tests where practical.
- Scene, physics, and lifecycle behavior: PlayMode tests where practical.
- Test framework/package version: TBD.

## Decisions
Significant choices belong in `Documentation/DECISIONS/` using `ADR-TEMPLATE.md`.
