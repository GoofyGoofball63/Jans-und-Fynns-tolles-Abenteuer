---
name: update-documentation
description: Update project documentation after a code or architecture change. Use when asked to maintain docs or after a task changes system contracts, ownership, dependencies, or repository structure.
---

# Update Documentation

1. Inspect the actual code diff and relevant existing docs.
2. Update only documents affected by the change.
3. Update a system document when purpose, ownership, public entry points, lifecycle, dependencies, invariants, or tests changed.
4. Update `REPOSITORY_MAP.md` only when folder responsibilities or important entry points changed.
5. Create an ADR only for a meaningful decision with lasting architectural consequences.
6. Keep text concise; link to source rather than copying code.
7. Mark unknown information as TBD instead of guessing.
8. Report which documents changed and why.
