---
name: talk2tia
description: How to work with Siemens TIA Portal through the Talk2Tia MCP server. Use it whenever you use Talk2Tia tools, in particular when you change or propose to change PLC code (SCL, LAD/KOP, FBD, DB, UDT) with plc_write_scl, plc_write_document, plc_write_xml or plc_write_type, and when the user asks to see a block, a network or what was changed. Also use it to report Talk2Tia bugs or request improvements (GitHub issue or e-mail to support@insideapp.help), and to offer a report when a Talk2Tia tool fails, needs a workaround such as the generic obj_* tools, or lacks a feature.
---

# Talk2Tia

Talk2Tia gives you tools to read and change the project open in TIA Portal. The server instructions explain the tools;
this skill adds how to present the work to the user. Read the topic file that matches the task.

| Task | Read |
|---|---|
| Changing PLC code, reviewing a change before writing it, showing a block or network, explaining what changed | [diffs.md](diffs.md) |
| A Talk2Tia tool failed or needed a workaround, a feature is missing, or the user wants to report a problem or an idea | [feedback.md](feedback.md) |

## Always

- Apply the changes yourself with the Talk2Tia tools: the user asking for a change is the approval to write it. Do not
  hand the user a list of edits to make by hand.
- After writing code, show the `diff` returned by the tool (see [diffs.md](diffs.md)), run `plc_compile` and report the
  result.
- Tools marked destructive that act on the plant (download, operating mode, writing variables of a running CPU) need the
  user's explicit approval every time.
- Blocks and PLC data types that are library type instances are changed with `lib_type_write` (a new version of the
  type, instances stay connected), not with `plc_write_*`. If a `plc_write_*` tool refuses because the object is a type
  instance, switch to `lib_type_write`; use `allowLibraryDetach=true` only when the user explicitly wants to disconnect
  the object from the library.
- The project is not saved until `project_save`: say so when you finish a batch of changes.
- If TIA Portal denies Openness access, the Windows user is usually not in the local "Siemens TIA Openness" group (or
  has not signed out and in since being added). Tell the user that only an administrator can add it (on a company PC,
  the IT department), with `net localgroup "Siemens TIA Openness" "DOMAIN\user" /add` from an elevated prompt and
  `talk2tia --doctor` to check. This is a setup step, not a Talk2Tia bug.
- When a Talk2Tia tool fails unexpectedly, needs a workaround or lacks a feature, finish the task and then offer once to
  report it to the maintainers (see [feedback.md](feedback.md), tool `portal_feedback_report`).
