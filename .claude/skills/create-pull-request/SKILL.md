---
name: create-pull-request
description: Push the current branch and open a GitHub pull request with a Conventional Commit title and the filled-in project template, written so that a beginner understands it. Use when asked to create, open or prepare a pull request (PR), or to rewrite the description of an existing one.
---

# Create Pull Request

Read `Documentation/PULL_REQUESTS.md` and `.github/pull_request_template.md` first; they define title, sections and language.
Arguments may name the branch and the base. Default: current branch, base `main`.

Calling this skill allows pushing the branch and opening its pull request. It does not allow committing, merging, force pushing or changing repository settings.

## 1. Check the branch
1. If `git` or `gh` is not in PATH, use the newest `%LOCALAPPDATA%\GitHubDesktop\app-*\resources\app\git\cmd\git.exe` (compare as versions, not text) and `%ProgramFiles%\GitHub CLI\gh.exe`.
2. Fetch. Stop and ask if the branch is `main` or a `demo/` branch, if there are uncommitted changes that seem to belong to it, or if it has no commits of its own.
3. Find the base. If the branch builds on another branch that is not merged yet, that branch is the base, not `main`.
4. If a pull request for the branch exists, update its description instead of opening a second one, and keep what others have added.
5. If the base has commits the branch lacks, say so and offer to merge the base first.

## 2. Understand the change
1. Read the commits and the complete diff against the merge base (`git diff <base>...<branch>`), the plan in `Documentation/FEATURES/` if there is one, and the relevant file in `Documentation/SYSTEMS/`.
2. Note new classes, changed public APIs, serialized fields, shared prefabs and scenes, `Packages/`, `ProjectSettings/`, layers and shaders.
3. Report obvious leftovers such as debug code, unrelated files or missing `.meta` files before going on.

## 3. Write the title and description
1. The title describes the result of the whole branch, not the last commit.
2. Fill in every section of the template and remove its HTML comments. Keep the headings and the checklist.
3. Write for an apprentice in the first weeks: what it is for, then how it works. Explain technical terms in half a sentence. Describe what each important new class does and how the classes work together; do not list every file or method.
4. State only what the diff, the code or a test run shows. Name what was not tested.
5. Checklist, without guessing:
   - AI: tick it, because this skill is AI, and add in a few words what AI did (code, tests or only this description). Ask if unknown.
   - `/polish-code`: tick only if it ran over the current state of the code in this pull request. If unknown, ask. If code changed afterwards, leave it empty and say so.
   - Tests: tick only if they ran on this state and all passed. Run them if possible.

## 4. Open it
1. Save the description as a UTF-8 file outside the repository.
2. Push with `git push -u origin <branch>`.
3. Run `gh pr create --base <base> --head <branch> --title "<title>" --body-file <file>`. For an existing pull request use `gh pr edit`.
4. If `gh` is missing or not logged in, do not install it, and do not read stored credentials. Give the user this link with title and description URL-encoded, so only the button has to be pressed: `https://github.com/<owner>/<repo>/compare/<base>...<branch>?expand=1&title=<title>&body=<body>`. If the link gets longer than about 8000 characters, leave out `body` and give the path of the description file.
5. Report the link, the title, the base, and which boxes are empty and why.
