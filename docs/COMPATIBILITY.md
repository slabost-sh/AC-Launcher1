# Assetto Corsa server preset compatibility notes

This launcher edits the files used by local Assetto Corsa Dedicated Server presets. It does not embed or copy Content Manager's proprietary implementation.

## Sources used

- Kunos Simulazioni forum FAQ: https://www.assettocorsa.net/forum/index.php?faq/general.1/category=
  - Describes the stock dedicated server configuration files: `cfg/server_cfg.ini` and `cfg/entry_list.ini`.
  - Describes the stock server launch and entry-list model.
- AssettoServer documentation: https://assettoserver.org/docs/thebeginnersguide/
  - Documents CSP/AssettoServer-specific `extra_cfg.yml`, WeatherFX and AI traffic configuration.
  - Its AI entry-list extension uses `AI=none` for a human slot and `AI=fixed` for an AI traffic slot.
- AssettoServer FAQ: https://assettoserver.org/docs/faq/
  - Documents `cm_content/content.json`, server details and CSP extra options.

## Compatibility boundaries

### Stock Kunos Dedicated Server

The normal server configuration is stored in `server_cfg.ini` and `entry_list.ini`. The launcher preserves unknown keys and comments instead of rewriting files from a fixed schema. This is intentional: server versions and extensions can add settings.

AI opponents are not provided by the stock Kunos multiplayer server. An `AI` entry-list field does not add bots to a stock Kunos session.

### AssettoServer / CSP extensions

Some options in `extra_cfg.yml`, `csp_extra_options.ini` and the extended entry-list syntax belong to AssettoServer or CSP, not to the stock Kunos server. In particular, `AI=none|auto|fixed` is an AssettoServer AI-traffic convention. The launcher exposes the value without converting it to a made-up boolean. Leave it at `none` for ordinary human slots; `fixed` only has meaning when the server implementation supports that extension.

### Content Manager

Content Manager's server preset editor is a proprietary application. This project uses its on-disk preset folder layout and public configuration formats for interoperability; it does not copy private source code, internal APIs, or licensing logic.

## Editing safety

- The preset folder on disk is the source of truth.
- INI updates are line-based and preserve comments, ordering, unrelated sections and unknown keys.
- Raw YAML/CSP files remain editable as text because their supported keys depend on the installed server/CSP versions.
- Full preset backups are made before writes and restores.
- A successful CI build does not replace testing against the user's installed Assetto Corsa server and actual Content Manager/CSP presets.
