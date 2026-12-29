# Team Workflow

## Branching
- `main` should remain in a working, reviewable state.
- Use short-lived branches named with Conventional Commit types: `feat/<short-name>`, `fix/<short-name>`, `chore/<short-name>`.
- Start new branches from the latest `origin/main` unless agreed otherwise.
- Avoid two people editing the same scene, prefab, or serialized asset simultaneously.
- Commit Unity `.meta` files together with their assets.

## Task handoff
Every task should state:
1. Desired behavior / bug.
2. Relevant feature or system.
3. Acceptance criteria.
4. Constraints and files/assets known to be involved.

## Pull requests
- Explain behavior and why the change is needed.
- Include screenshots/video for visible changes where useful.
- State Unity version and tests/checks performed.
- Review serialized asset and ProjectSettings changes carefully.

## Unity collaboration
Use the same Unity Editor version and package lock file. Use a text-based serialization mode where suitable for your workflow, and configure Git/LFS intentionally for large binary assets. Do not change these settings casually mid-project.
