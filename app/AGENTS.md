# Cega Company release maintenance

- Keep user-facing filenames stable: START.cmd, README.md, Build.ps1, MODS-LOCK.txt and the other unversioned scripts. Version only through version.json and matching GitHub tag v<version>.
- Keep Lethal_Company_Mods.md current and at the root of every release ZIP. Use mods.txt, the resolved MODS-LOCK.txt and bundled local plugins as sources of truth. Update source/mod-descriptions.json and run source/Update-ModList.ps1.
- Build the ZIP and SHA256 with source/New-Release.ps1. Do not manually omit Update.ps1, Common.ps1 or Compatibility.ps1. Keep package caches, working files and downloaded music out of Lite archives.
- Preserve CEGA COMPANY branding and the independent Minecraft background player and boombox controller.
- Do not install, remove mods from, or launch the real game as part of tests. Run tests/Console.Tests.ps1 on fixtures; use Build.ps1 -BuildOnly for authoring validation.
- Keep update integrity checks, per-release staging, activation only after successful installation, save backups and rollback behavior. Never ship GitHub credentials.
- Publish the reviewed commit and matching Lite assets to Gladn/Cega-Company. Do not claim in-game compatibility or measured FPS from static checks.
- Write commit messages as descriptions of the changes, without release/version numbers. Keep version numbers in version.json, Git tags and GitHub release titles.
- End completion replies with ГОТОВО. only when the requested deliverable is actually ready.
- Keep only START.cmd, README.md and Lethal_Company_Mods.md visible in Windows release folders. Maintain the Hidden allowlist and explicit ZIP packing so hidden service files remain included. Preserve flat paths for legacy updaters; run tests/Visibility.Tests.ps1 for packaging/startup changes.
- Repository layout: keep only START.cmd, README.md, Lethal_Company_Mods.md, .gitignore and app/ at the Git root. Runtime files, source, extras, tests and these instructions live under app/. The .source-layout marker is source-only. Package via app/source/New-Release.ps1, staging a flat backwards-compatible ZIP in root dist/. Never publish the source layout as a runtime ZIP.
