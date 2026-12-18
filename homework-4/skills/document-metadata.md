---
name: document-metadata
description: Manage author attribution, timestamps, and semantic versions in Markdown document frontmatter when creating or editing Markdown files or when asked to update document metadata.
metadata:
  argument-hint: "Optional: major, minor, patch, or update for timestamp only"
---

# Document Metadata Manager

Manage metadata only for Markdown documents within the user's requested scope. Preserve document content and unrelated frontmatter fields.

## Invocation

Accept an optional version operation: `major`, `minor`, `patch`, or `update`. Default to `update` when no operation is supplied. Apply the operation once per document per requested update, not on every intermediate edit. Ask for clarification if an explicit operation is unsupported.

## Author Attribution and Timestamps

- Read the author with `git config user.name` from the target document's repository. Do not change git configuration. If no name is configured, ask for the author's name before writing metadata.
- Set `author` to that name when creating or modifying a document. Preserve separate contributor or attribution fields.
- Use one current UTC timestamp per operation in ISO 8601 format, such as `2026-03-12T14:30:00Z`.
- Set `created` on new documents and preserve it on subsequent edits. Do not invent a creation time for an existing document whose `created` field is missing; ask if a backfill is required.
- Set `last-modified` when creating or editing a document, including an explicit metadata-only update.

## Version Management

Read `version` as `major.minor.patch`, with nonnegative integer components. If absent, initialize it to `0.1.0`, then apply any requested increment. If an existing value is invalid or uses an unsupported version format, ask before replacing it.

| Operation | Behavior | Example |
| --- | --- | --- |
| `major` | Increment major; reset minor and patch to zero. | `1.2.3` → `2.0.0` |
| `minor` | Increment minor; reset patch to zero. | `1.2.3` → `1.3.0` |
| `patch` | Increment patch. | `1.2.3` → `1.2.4` |
| `update` | Keep the existing version; update timestamps. | `1.2.3` → `1.2.3` |

Set `version-updated` when initializing or changing `version`. For `update` with an existing version, preserve `version-updated`, including its absence.

## Frontmatter Handling

- Use a YAML block delimited by `---` at the start of the document. Add one if absent.
- Read existing frontmatter before editing. Preserve unrelated values, comments, and formatting where possible; prefer a targeted edit over rewriting the entire block.
- Quote author names or other scalar values when YAML syntax requires it.
- If frontmatter is malformed, has duplicate keys, or uses another format, resolve the ambiguity before rewriting it.
- After editing, verify that YAML parses, managed fields have the intended values, and unrelated frontmatter and document content are unchanged by the metadata update.
- Report the affected files and version changes briefly.

## Example Frontmatter

```yaml
---
author: John Doe
version: 1.2.0
created: 2026-03-12T10:00:00Z
last-modified: 2026-03-12T14:30:00Z
version-updated: 2026-03-12T14:30:00Z
---
```
