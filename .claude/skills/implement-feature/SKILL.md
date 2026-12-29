---
name: implement-feature
description: Start and implement a scoped Unity feature. Inspects the code, creates a feature branch, defines what belongs to the branch, and writes a step-by-step plan, then implements it after approval. Use for feature work, not broad speculative architecture design.
---

# Implement Feature

Two phases: **prepare** (steps 1-6) and **implement** (steps 7-11).
If the current branch already has a plan in `Documentation/FEATURES/` for the requested feature, continue with its first open step in phase 2.

## Phase 1: Prepare

Run this without intermediate questions unless a stop condition below applies.

1. **Understand.** Restate the desired outcome. Ask one focused question only if the feature cannot be scoped without the answer; otherwise note assumptions in the plan.
2. **Check Git.** Inspect the status, current branch, and existing local and remote branches. If `git` is not in PATH, use the newest `%LOCALAPPDATA%\GitHubDesktop\app-*\resources\app\git\cmd\git.exe` (compare as versions, not text).
3. **Inspect the code.** Read the relevant source, scenes, prefabs, and system docs. Identify existing owners, entry points, reusable behavior, and existing problems that affect this feature. Report those problems; do not fix them yet.
4. **Create the branch.** Fetch, then create `feat/<short-name>` (English, kebab-case) with `git switch --no-track -c`. Always start from the freshly fetched `origin/main` unless the user names another base. If the feature builds on work not yet in `origin/main`, still start there, but name the missing work and its branch in the plan and the handover.
5. **Write the plan** to `Documentation/FEATURES/<short-name>.md`, based on `Documentation/TEMPLATES/FEATURE-BRIEF.md` and in the user's language. Add:
   - **Branch scope:** what belongs in this branch and what does not.
   - **Findings:** relevant existing code, linked, and what will be reused.
   - **Approach:** the chosen solution and why, in a few sentences.
   - **Steps:** a checklist of small, ordered steps. Each names the affected files or assets, whether it needs the Unity Editor, and how to verify it.
   - **Risks:** including scenes or prefabs others may be editing.
6. **Hand over.** Summarize branch, scope, steps, and open questions briefly, link the plan, name the first step, and wait for approval. The user may implement steps themselves or ask Claude to.

Stop and ask before creating the branch when:
- there are uncommitted changes; never stash, commit, or discard them on your own,
- the fetch fails, so the latest `origin/main` is not available,
- a branch for this feature already exists.

## Phase 2: Implement

7. Work through the approved steps in order. Implement the smallest complete change; avoid unrelated refactoring. Tick off a step once it is done and state what still needs checking in the Unity Editor.
8. Consider Unity lifecycle, serialized fields, asset references, and runtime allocations. Add or update tests when practical.
9. If new work falls outside the branch scope, propose a separate branch instead of expanding this one. Update the plan when the approach changes.
10. Update system documentation only if ownership, public behavior, dependencies, or invariants changed.
11. Verify what can be verified; never claim an unrun test passed. Summarize changed files, behavior, verification against the acceptance criteria, and remaining risks.

Commit, push, or open a pull request only when asked.
Ask before adding packages, broad architecture, new global services, or destructive asset changes.
