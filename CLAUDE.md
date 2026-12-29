# Project Instructions

## Project
- Read `Documentation/PROJECT.md` for confirmed project facts.
- Read `Documentation/REPOSITORY_MAP.md` when locating code.
- Read `Documentation/ARCHITECTURE.md` before changing shared architecture.
- Read only the relevant file(s) in `Documentation/SYSTEMS/` for the task.
- Treat `TBD` and `TODO` as unknown; never invent project decisions.

## Working rules
- Inspect existing code and Git changes before editing.
- Prefer the simplest solution consistent with existing patterns.
- Reuse existing functionality; avoid duplicate systems and speculative abstractions.
- Keep changes focused. Do not refactor unrelated code.
- Do not add packages, frameworks, assemblies, global singletons, or service locators without explaining the need and getting approval.
- Never overwrite or discard user changes.
- Preserve Unity asset references and `.meta` files. Do not manually edit generated Unity files.
- Do not rename serialized fields, types, assets, scenes, or folders without checking serialized-reference impact.

## C# and Unity
- Follow `.editorconfig` and the path-scoped rules in `.claude/rules/`.
- Avoid allocations and expensive searches in hot paths; optimize based on measured evidence.
- Cache component references when appropriate; do not add pooling or abstractions without a demonstrated use case.
- Keep gameplay logic testable where practical.
- Use Unity lifecycle methods only where their semantics are needed.
- Do not assume a Unity API or package is available; verify the installed Unity version and packages.

## Verification
- Run available tests/build checks when practical.
- If Unity Editor or test execution is unavailable, state that clearly; do not claim tests passed.
- Report changed files, behavior, checks performed, and known risks concisely.

## Documentation
- Update system documentation when externally visible behavior, ownership, dependencies, or public APIs change.
- Update `REPOSITORY_MAP.md` only when structure or responsibilities materially change.
- Record significant shared architecture decisions as ADRs.
- Keep docs concise and factual; do not duplicate source code.

## Task discipline
- For non-trivial work, inspect first and provide a short plan before editing.
- Create every pull request according to `Documentation/PULL_REQUESTS.md`.
- Ask before destructive changes, broad refactors, dependency additions, or architectural decisions.
- If a requirement is ambiguous but low-risk, state a reasonable assumption; otherwise ask one focused question.
