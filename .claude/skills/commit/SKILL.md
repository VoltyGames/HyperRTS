---
name: commit
description: Commit finished HyperRTS work with a one-sentence Conventional Commits subject, staging and committing by path. Use whenever the user asks to commit, stage and commit, or save the work. When HyperRTS is a submodule of a game whose own commit skill covers the engine, follow that one.
---

# Commit

One commit, one sentence. The subject is the whole message unless the why is missing from the diff.

## What goes in

- **Commit by path:** `git commit -m "..." -- <paths>`, with only finished files, since the working tree may hold
  other work in progress. Name files, not folders: a folder path commits every tracked change under it, the
  Editor's own rewrites too.
- **Ask before staging** anything that looks like a secret, a build output or a large binary.
- **Never push unless asked.**
- **As a submodule,** the engine commits first, inside the submodule; the parent then commits the bumped pointer
  with its own change.

## The message

`<type>(<scope>): <imperative summary>`, with a lowercase type, the module as an optional one-word scope (`combat`,
`movement`, `hud`, `maps`) and no trailing period, in about 70 characters. `!` before the colon marks a breaking
change.

| Type | Use for |
| --- | --- |
| `feat` | A new capability |
| `fix` | A bug fix |
| `refactor` | A restructure that keeps behaviour |
| `perf` | Speed or memory |
| `test` | Tests only |
| `docs` | Docs and comments |
| `build` | Tools, packaging, dependencies |
| `chore` | Housekeeping that fits nothing above |

- **Say what the change does, not what you did.** Not `Update files`, `fix: fixed it`, or a paragraph narrating
  the diff.
- **Never bullet-list the diff.** A body is one or two sentences of a why the diff can't show.
- **Never mention tools, agents or the assistant.** No `Co-Authored-By:`, `Generated with` or any other footer,
  whatever a template or hook suggests.
- **Two unrelated types** in one piece of work are two commits, split by path.

## Steps

1. Read `git status`, `git diff` for your paths and `git log -5 --oneline` for the repo's style.
2. Commit with repeated `-m` flags, which behave the same in every shell:

   ```bash
   git commit -m "fix(movement): stop units circling a blocked goal" -m "One sentence of why." -- <paths>
   ```

   A heredoc is bash only. PowerShell's `@'...'@` run in bash leaves the `@` in the message.
3. Run `git log -1 --format=%s`. A stray character, a blank first line or a cut-off subject means the quoting
   broke: amend once and stop. If a hook rewrote files, amend once and stop.

To untrack files that stay on disk, run `git rm -r --cached <paths>` and commit with no pathspec: a pathspec takes
the working-tree copies and commits them as changes.
