---
name: implement-feature
description: Implement a scoped Unity gameplay or application feature using the existing project patterns. Use for feature work, not broad speculative architecture design.
---

# Implement Feature

1. Read the feature brief or restate the acceptance criteria.
2. Inspect Git status and relevant source, scenes, prefabs, and system docs.
3. Identify existing owners, entry points, and reusable behavior.
4. If the task is non-trivial, propose a short plan and wait for approval before broad changes.
5. Implement the smallest complete change. Avoid unrelated refactoring.
6. Consider Unity lifecycle, serialized fields, asset references, and runtime allocations.
7. Add or update tests when practical.
8. Update system documentation only if ownership, public behavior, dependencies, or invariants changed.
9. Verify what can be verified; never claim an unrun test passed.
10. Summarize changed files, behavior, verification, and remaining risks.

Ask before adding packages, broad architecture, new global services, or destructive asset changes.
