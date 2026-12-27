---
name: review-code
description: Review the current Git diff for correctness, regressions, Unity lifecycle issues, performance, readability, and serialized asset risks. Use when asked to review changes.
---

# Review Code

Review the current diff; do not modify files unless explicitly asked.

Prioritize findings in this order:
1. Bugs, incorrect behavior, data loss, broken references.
2. Unity lifecycle, serialization, null handling, and resource leaks.
3. Performance issues in frequently executed paths, supported by concrete reasoning.
4. Architecture, coupling, readability, and maintainability.
5. Missing tests or documentation.

For each finding provide:
- Severity: Critical / High / Medium / Low
- File and line (when available)
- Why it is a problem
- A concise suggested fix

Do not report stylistic preferences as bugs. If no findings are identified, say so and mention what was not verified.
