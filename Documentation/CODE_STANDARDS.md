# Code Standards

## General
- Optimize for clarity and the simplest correct design.
- One class should have one clear reason to change.
- Prefer composition over inheritance when it makes ownership clearer.
- Keep methods focused; extract helpers when they improve understanding, not merely to reduce line count.
- Use meaningful names. Avoid unexplained abbreviations and boolean names that obscure intent.
- Avoid magic numbers; name values when they represent tunable design decisions.
- Do not add comments that simply restate the code.

## C#
- Follow `.editorconfig`.
- Types, methods and public properties: `PascalCase`.
- Parameters and local variables: `camelCase`.
- Private fields: `_camelCase`.
- Use explicit access modifiers.
- Prefer `readonly` where appropriate.
- Avoid unnecessary LINQ, closures, boxing, and temporary allocations in frequently executed gameplay paths.
- Use `async` only with a clear Unity-compatible lifecycle/cancellation strategy.
- Do not swallow exceptions or use empty catch blocks.

## Unity
- Serialize only fields that need Inspector configuration or persistence.
- Prefer `[SerializeField] private` over public mutable fields for Inspector data.
- Treat serialized field/type renames as migrations: inspect prefab, scene and asset impact first.
- Do not rely on `FindObjectOfType`, `GameObject.Find`, or repeated `GetComponent` calls in hot paths.
- Cache references when ownership/lifecycle makes that safe.
- Avoid expensive work in `Update`; use events, explicit state changes, or lower-frequency logic when appropriate.
- Do not use ScriptableObjects as mutable per-instance runtime state.
- Pool objects only when profiling or a clear high-frequency use case justifies it.

## Documentation
- Every method in first-party C# code has an English XML `<summary>`, including private methods, Unity messages, and tests. Overrides may use `<inheritdoc/>`. It explains purpose, side effects, or edge cases instead of repeating the name.
- Explain non-obvious invariants, lifecycle assumptions, and side effects.
- System docs describe purpose, ownership, public entry points, dependencies, lifecycle, and tests.

## Quality gate
Before marking a task complete, check:
- Does the change solve the requested behavior?
- Does it duplicate existing functionality?
- Are lifecycle and serialized-reference implications understood?
- Are errors and edge cases handled?
- Were relevant tests/checks run, or limitations reported?
- Is documentation genuinely affected?
