# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).
Versions `0.x` were public betas; 1.0.0 is the first stable release.

## [Unreleased]

## [1.3.0] - 2026-12-21

### Added

- `lib_type_write` and `plc_write_document` read the documents from files with the new `documentPath` and
  `resourcesPath` parameters (for example the files saved by `plc_read_block` with `outputDirectory`), so large
  blocks no longer have to be copied into the call.
- Opt-in end-to-end test of SCL network round trips and block groups (`SclNetworkRoundTripTests`).

### Fixed

- Writing a SIMATIC SD document moved the lines of SCL networks after the first 8 spaces to the right, at every
  write: TIA Portal removes the document indentation only from documents with Windows (CRLF) line ends, and MCP
  clients pass the text with LF line ends. `plc_write_document`, `lib_type_write`, `plc_write_type`, `lib_import_type`
  and `lib_create_type_from_block` now write the documents with CRLF line ends, so export -> write -> export gives the
  same document. If you compensated the shift before writing (removing 8 spaces from those lines), stop doing it
  from this version: it would now move the lines to the left.
- `lib_type_write` (and `lib_import_type` with `asVersionOf`) moved the test instance from its block group to the
  root of the program blocks, or failed with "already exists" when the type had no in-work version: the instance
  is now updated in its own group.
- `plc_write_document` with `overwrite=true` and no `group` replaces the block in its own group instead of the root.
- `docs/tools.md` had a broken title.

## [1.2.0] - 2026-12-11

### Added

- `lib_type_write`: changes the code of a project library type (block or PLC data type) from an edited SIMATIC SD
  document without losing the connection of its instances. The document becomes a new in-work version of the type,
  the instance used as test instance stays connected, and the call can also release the version and update the
  instances in all PLCs (`release`, `updateProject`). Returns the diff like the other write tools.
- Opt-in end-to-end test of library type editing against a real TIA Portal (`TALK2TIA_E2E_DIR`, see
  `LibraryTypeWriteTests`).

### Changed

- `plc_write_scl`, `plc_write_document`, `plc_write_xml` and `plc_write_type` refuse to overwrite a block or PLC data
  type that is a library type instance: the import replaced it with a plain object disconnected from the library (on
  a released instance) or failed (on an instance in test). They point to `lib_type_write`; `allowLibraryDetach=true`
  still disconnects the object on purpose.
- The server instructions and the `talk2tia` skill describe the new flow for library types (`lib_type_write` ->
  `plc_compile` -> `lib_type_release` -> `lib_update_project`) and warn that `lib_update_project` removes type
  instances that nothing references.

### Fixed

- `lib_create_type_from_block` and `lib_import_type` failed with "The selected target is invalid": they now pass the
  program block folder (or the PLC data type folder) as test environment, as TIA Portal expects.
- `lib_create_type_from_block` takes the new `typeName` parameter: Openness cannot turn the source block itself into a
  type instance (its test instance would clash with the source name), so the type and its instance get a new name and
  the source stays a plain block. Without `typeName` the tool explains this instead of failing in TIA Portal.
- `plc_write_document` reported `replaced: true` when the import failed.

## [1.1.1] - 2026-12-01

### Changed

- The documentation (README, getting started guide, website FAQ) now states that only an administrator can add a user
  to the "Siemens TIA Openness" group, with the `net localgroup` command and the Computer Management steps.
- `talk2tia --doctor` and the "Openness access denied" error explain that an administrator must add the user to the
  group and print the command to run. The `talk2tia` skill tells the assistant to explain this setup step instead of
  reporting it as a bug.

## [1.1.0] - 2026-11-27

### Added

- One-click Claude Desktop extension: every release ships `talk2tia-<version>.mcpb` (MCP Bundle) with read-only mode
  and toolsets as settings. The download section of the website links it.
- Talk2Tia is published to the official MCP Registry as `io.github.insideapp-srl/talk2tia` by the release workflow.

### Changed

- Updated social preview image (v1.0, 124 tools).

## [1.0.0] - 2026-11-27

First stable release. The tool names and parameters, the configuration file and the SIMATIC SD formats are now covered
by Semantic Versioning: breaking changes only in a new major version.

### Added

- Notification-area icon while Talk2Tia runs (one for all sessions): version, active sessions, links to the
  documentation, website, GitHub, InsideApp and Ko-fi, work folder and *Install update*. Disable it with
  `"trayIcon": false` or `TALK2TIA_TRAY=0`.
- Automatic updates: once a day Talk2Tia checks GitHub for a newer release, downloads the MSI, verifies its SHA-256
  checksum and InsideApp signature, notifies from the icon and in `portal_status`, and installs it on request when every
  Talk2Tia session has ended. Disable with `"updates": "off"` or `TALK2TIA_UPDATES=off`.
- The MSI installs *Just for me* (`%LOCALAPPDATA%\Programs\Talk2Tia`, no administrator rights, silent updates) or for
  *All users* (Program Files). Silent installs stay per machine unless `ALLUSERS=2 MSIINSTALLPERUSER=1` is passed.
- winget package `InsideApp.Talk2Tia` (user and machine scope), submitted by the release workflow.
- Talk2Tia icon for the executable, the installer and *Installed apps*.

### Changed

- The feedback guidance is a topic of the `talk2tia` skill instead of a separate `talk2tia-feedback` skill: one skill
  to install (`talk2tia-skill.zip`, or the Claude Code plugin).
- The Claude Code plugin and the documentation start the server as `talk2tia` from the PATH instead of the
  Program Files path, so both installation scopes work.
- The release workflow tests a real signature before building, so an expired SimplySign session fails in seconds.

## [0.13.0] - 2026-11-26

### Added

- `talk2tia-feedback` skill and `portal_feedback_report` tool: when a tool fails, needs a workaround or lacks a feature,
  the assistant offers once to report it and prepares a report with the environment (and no project content unless the
  user approves). The user sends it as a GitHub issue or by e-mail to support@insideapp.help. The skill is in the Claude
  Code plugin and attached to releases as `talk2tia-feedback-skill.zip`.
- Configurable work directory for the files exchanged with TIA Portal: `workDirectory` in the configuration or
  `TALK2TIA_WORKDIR`; `talk2tia --doctor` shows the folder in use.
- `plc_compare_online` and `diag_db_snapshot` go online automatically when the PLC is offline and back offline afterwards
  (`autoOnline=false` to disable).

### Fixed

- Exports and imports failed with "The specified directory does not exist" when the MCP client is an MSIX app (Claude
  desktop app): Windows redirected the AppData work folder to a copy TIA Portal cannot see. Talk2Tia now detects MSIX
  clients and uses `%USERPROFILE%\Talk2Tia\work`.
- Blocks, types, tag tables, library types, master copies and device items whose name contains `/` (e.g.
  `_MachineAlarms_IR/HP`, `Standard I/O`) were read as group paths and not found. Names are now matched as a whole
  first, and the `path` returned by the list tools is accepted as is.
- `obj_invoke` creates the missing destination folders for file and directory parameters (e.g. `ExportAsDocuments`).
- `obj_create` refuses to create blocks, which crashed TIA Portal, and points to `plc_create_instance_db`,
  `plc_create_fb` and the `plc_write_*` tools.
- `diag_db_snapshot` reported that data blocks do not support snapshots when the PLC was offline.
- `hmi_list`, `hmi_list_screens` and `hmi_list_tags` failed on PCs without the WinCC Unified option (missing assembly).

### Changed

- Website download buttons start the download of the latest signed MSI directly instead of opening the GitHub
  releases page; the download section shows version, size, release date, portable zip and checksums. The release
  workflow redeploys the website after publishing.

## [0.12.0] - 2026-11-25

### Added

- Setup wizard in the MSI installer: the legal notice (disclaimer of warranty and limitation of liability, English and
  Italian) and the MIT licence must be accepted before installing; InsideApp branding; the finish page links to the
  guide and has a "Donate on Ko-fi" button.
- Claude Code plugin marketplace in the repository: `/plugin marketplace add insideapp-srl/talk2tia` and
  `/plugin install talk2tia@talk2tia` install the `talk2tia` skill and register the Talk2Tia MCP server.

### Changed

- The skill moved to `plugins/talk2tia/skills/talk2tia` (the release zip is unchanged).

## [0.11.0] - 2026-11-23

### Added

- Visual diffs: the write tools return what changed in TIA Portal (`diff`, Markdown): a unified diff for SCL/DB/UDT
  sources and, for LAD/FBD blocks, the changed networks drawn as text before and after, with added and removed elements
  marked. New `plc_diff_block` (preview a change without writing it) and `plc_render_block` (draw LAD/FBD networks).
- `talk2tia` Agent Skill (`skills/talk2tia`, attached to releases as `talk2tia-skill.zip`) with guidance for the
  assistant; its first topic shows the diffs in chat and explains them. More topics will be added to the same skill.

## [0.10.0] - 2026-11-23

### Added

- Configuration file (`--config`, `TALK2TIA_CONFIG` or `%APPDATA%\Talk2Tia\config.json`) to choose toolsets, add or remove
  single tools (`allow`/`deny` with wildcards) and enable a `readonly` profile (`--read-only`, `TALK2TIA_READONLY=1`) that
  exposes only tools that do not change the project or the PLC. `talk2tia --doctor` checks the configuration.
- `diagnostics` toolset: CPU operating mode, diagnostic buffer, alarms, variable read and browse, watch tables with live
  values through the CPU Web API, and data block snapshots through Openness.
- `diagnostics_write` toolset: write variables, change the operating mode, acknowledge alarms and call any Web API method,
  always with `confirm=true`.
- Support the project on Ko-fi: `Sponsor` button on the repository (`.github/FUNDING.yml`), support section,
  navbar and footer links on the website, badge in the README.
- Website scroll animations: fade-up reveals, animated chat demo, count-up statistics, ambient motion
  (disabled with *reduce motion*).
- Website cookie consent banner (vanilla-cookieconsent) with accept/reject/per-category choices, a cookie policy page
  in English and Italian and a "Cookie preferences" footer link. Google Analytics 4 is loaded only after consent.
- Website SEO: `robots.txt`, social preview image with Open Graph and Twitter card tags, schema.org structured data
  (`SoftwareApplication`, `Organization`, `WebSite`), keyword-focused titles and descriptions.

### Changed

- The server instructions and the write tool descriptions tell the assistant to apply code changes itself in the open
  project (read, edit, write back) instead of listing manual edits for the user.
- Website fonts are self-hosted instead of loaded from Google Fonts (faster first paint, no visitor IP sent to Google).
- Each website page has a single `<h1>`; the 404 page is excluded from the sitemap.

- Simplified the branching model to GitHub flow: work happens on feature branches merged into `main`, releases
  are `vX.Y.Z` tags. CI runs on `main` and on pull requests.

### Fixed

- Website no longer scrolls horizontally on phones: compact navbar under 400 px, side slide-in animations replaced by
  fade-ups on small screens, long code, tables and grid cards kept within the viewport.
- Documentation pages on phones: text keeps the side margin instead of touching the screen edges, and tables are shown
  as labelled cards instead of squeezed columns.
- Website and README download links now open the releases page: `/releases/latest` ignores pre-releases and
  returned a 404 while only beta releases exist.

## [0.9.0] - 2026-11-20

First public beta.

### Added

- MCP server for Siemens TIA Portal V21 through the Openness API, with 107 tools in 7 toolsets
  (`portal`, `hardware`, `plc`, `online`, `library`, `hmi`, `object`), selectable with `TALK2TIA_TOOLSETS`.
- PLC code editing: SCL/DB/UDT as source text, LAD/FBD through SIMATIC SD documents, any language via SimaticML.
- Library management: global and project libraries, types and versions, edit/release/discard, master copies,
  update project/library, harmonize, clean-up, update check.
- Tags, constants and PLC data types in bulk; external sources; cross references.
- Compile with located errors and warnings, online/offline compare, connection configuration and download with
  conservative defaults (no CPU stop or data block re-initialization without explicit permission).
- Hardware tree, catalog search, devices, modules, subnets and nodes; WinCC screens and tags.
- Generic object-model tools to browse, read, write and invoke any Openness object.
- Confirmation guards for every destructive operation.
- `talk2tia --doctor` environment check.
- Signed MSI installer and portable zip.
- Website with documentation in English and Italian.

[Unreleased]: https://github.com/insideapp-srl/talk2tia/compare/v1.3.0...HEAD
[1.3.0]: https://github.com/insideapp-srl/talk2tia/compare/v1.2.0...v1.3.0
[1.2.0]: https://github.com/insideapp-srl/talk2tia/compare/v1.1.1...v1.2.0
[1.1.1]: https://github.com/insideapp-srl/talk2tia/compare/v1.1.0...v1.1.1
[1.1.0]: https://github.com/insideapp-srl/talk2tia/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/insideapp-srl/talk2tia/compare/v0.13.0...v1.0.0
[0.13.0]: https://github.com/insideapp-srl/talk2tia/compare/v0.12.0...v0.13.0
[0.12.0]: https://github.com/insideapp-srl/talk2tia/compare/v0.11.0...v0.12.0
[0.11.0]: https://github.com/insideapp-srl/talk2tia/compare/v0.10.0...v0.11.0
[0.10.0]: https://github.com/insideapp-srl/talk2tia/compare/v0.9.0...v0.10.0
[0.9.0]: https://github.com/insideapp-srl/talk2tia/releases/tag/v0.9.0
