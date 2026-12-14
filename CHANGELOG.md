# Changelog

## 1.5.0 — in development

- Read and edit real Content Manager preset folders; keep folder names and server display names distinct.
- Edit MAIN and ENTRY LIST, including car, skin, driver, team, GUID, ballast, restrictor, spectator mode and the stored AI flag.
- Search entry rows and filter by drivers discovered across local presets.
- Edit RULES, CONDITIONS, SESSIONS, ADVANCED and DETAILS values with search, descriptions and dropdowns for boolean settings and ABS/TC modes.
- Preserve unknown INI keys, ordering, whitespace and inline comments when editing.
- Edit CSP YAML/INI files as raw text and inspect `cm_content/content.json`.
- Create, duplicate and delete presets; create manual and automatic backups; restore whole presets or individual files.
- Keep the latest 20 automatic preset backups and latest 20 server `cfg` activation backups; manual preset backups are retained.
- Validate ports, player limits, installed tracks/cars and entry-list model consistency before launch.
- Activate selected preset files transactionally and roll back configuration files if activation fails.
- Switch Russian/English interface without restarting.
- Build a self-contained Windows x64 package and SHA256 checksum in CI.
- Run smoke tests for INI parsing, inline comments, backups, restore safety and backup retention.

### Known limitations

- The standard Kunos Dedicated Server does not provide AI opponents in multiplayer races. The launcher preserves the `AI` entry field but does not claim that it enables multiplayer bots.
- CSP extension files are edited in source-text mode; not every CSP extension has a dedicated visual form yet.
- A successful CI build does not replace a real launch test against the user’s installed Assetto Corsa Dedicated Server and Content Manager presets.