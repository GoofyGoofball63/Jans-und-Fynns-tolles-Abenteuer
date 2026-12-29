# Team Workflow

## Branching
- `main` should remain in a working, reviewable state.
- Use short-lived branches named with Conventional Commit types: `feat/<short-name>`, `fix/<short-name>`, `chore/<short-name>`.
- Start new branches from the latest `origin/main` unless agreed otherwise.
- Avoid two people editing the same scene, prefab, or serialized asset simultaneously.
- Commit Unity `.meta` files together with their assets.

## Demo branches
- Demo scenes live on permanent branches named `demo/<topic>`, for example `demo/slimes`, later `demo/conveyors` or `demo/factory`.
- A demo branch contains the game plus `Assets/_Project/Demo/<Topic>/`. It is never merged into `main` and never deleted.
- After a feature was merged, merge `main` into its demo branch and extend the demo there.
- Fix bugs found in a demo on a `fix/` branch from `main`, not on the demo branch. Otherwise the fix never reaches the game.

## Stacked pull requests
Large features are split into pull requests that build on each other, so each can be reviewed on its own.
- Every branch starts from the previous one, and its pull request targets the previous branch, not `main`.
- Review and merge from the bottom up. Use **Create a merge commit**: squash or rebase would create conflicts in the branches above.
- Delete a branch after merging it. GitHub then points the next pull request to `main`.
- Fixes from a review go into the branch they belong to. Merge it into the branches above afterwards.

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
