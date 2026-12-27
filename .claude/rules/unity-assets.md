---
paths:
  - "Assets/**/*.unity"
  - "Assets/**/*.prefab"
  - "Assets/**/*.asset"
  - "ProjectSettings/**"
  - "Packages/manifest.json"
  - "Packages/packages-lock.json"
---

# Unity Asset and Project Configuration Rules

- Inspect references and dependent assets before modifying or renaming serialized assets.
- Never delete or regenerate `.meta` files for existing assets.
- Do not hand-edit Unity-generated YAML unless necessary and explicitly understood.
- Treat ProjectSettings and package changes as team-wide changes; explain their impact.
- Do not add or upgrade packages without approval.
