---
paths:
  - "Assets/_Project/**/*.cs"
---

# C# Rules

- Follow `Documentation/CODE_STANDARDS.md`.
- Match nearby code style; do not reformat unrelated files.
- Keep dependencies explicit and narrow.
- Avoid allocations in hot paths; do not optimize without evidence.
- Do not introduce new packages or architectural patterns without approval.
- Preserve public and serialized contracts unless the task explicitly changes them.
