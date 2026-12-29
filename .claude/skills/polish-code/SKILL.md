---
name: polish-code
description: Review, fix, clean up and document first-party C# code in one go. Finds and fixes bugs, simplifies the code without changing behavior, and puts an XML summary on every method. Use when asked to polish, clean up and comment code, or to review code and apply the fixes. For a review without changes use review-code.
---

# Polish Code

Scope: the paths given as arguments, otherwise the C# and shader files changed in Git (including untracked files). Never touch `Assets/ThirdParty/` or generated files.

Depth:
- Paths given as arguments and new files: the whole file.
- Files that were only changed: the changed lines from `git diff`, the complete methods around them, and the fields, callers and callees they affect. Find those with a search and read only these parts. Read the whole file only if the change cannot be judged otherwise, for example when it affects shared state, call order or job data throughout the file.
- Steps 2 to 4 apply to the code read this way. Do not clean up or document untouched parts of a changed file; report a bug noticed there as an open finding.

## 1. Prepare
1. Check Git status. If the scope contains uncommitted work, make a backup copy outside the repository first and say where it is.
2. Read `Documentation/CODE_STANDARDS.md`, the relevant file in `Documentation/SYSTEMS/`, and the code in scope to the depth above.
3. Run the available tests once, so existing failures are known.

## 2. Find and fix bugs
1. Review with the priorities of the `review-code` skill.
2. Confirm every finding by tracing the code or with a test before changing anything. Drop what cannot be confirmed, or report it as open.
3. Fix the cause with the smallest change. Add a regression test when practical.

## 3. Clean up
Behavior, public APIs and serialized names stay the same.
- Remove dead code, unused usings, duplicated logic and needless indirection.
- Split methods that do several things, name magic numbers, improve unclear names of private members.
- Do not add abstractions, packages or patterns, and do not reformat untouched code.

## 4. Document
1. Every method gets an English `/// <summary>`, including private methods, Unity messages, constructors and tests. Overrides and interface implementations may use `/// <inheritdoc/>`.
2. Say what the method is for, and why or when it matters: units, side effects, call order, edge cases. Do not just repeat the name.
3. Add `<param>` and `<returns>` where name and type are not enough. Correct comments that are no longer true.
4. Check completeness: `powershell -ExecutionPolicy Bypass -File .claude/skills/polish-code/find-missing-summaries.ps1 <paths>`. It must report 0 for the code in scope.

## 5. Verify and report
1. Compile and run the tests again. If that is not possible, say so clearly.
2. Update system documentation only if public behavior, ownership or dependencies changed.
3. Report: bugs fixed (file, cause, effect), cleanups, open findings with severity, checks performed, and what was not verified.

Ask before changing public APIs, serialized fields, assets, packages or shared architecture. Do not commit or push unless asked.