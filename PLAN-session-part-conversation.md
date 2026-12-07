# Plan: render assistant bubbles for OpenCode 2.4 sessions (`session_part` content)

Status: **complete** — shipped as `1.4.5`. Baseline version `1.4.4`, commit `99a2f74`.

## Symptom

Opening some (not all) older conversations shows the user's prompts but no agent
bubbles. Filter toggles, search, and refresh are unrelated.

## Cause (evidence, read-only snapshot)

`src/Features/Sessions/SessionSnapshotRepository.cs` read assistant content only from
`session_message.data.content`. OpenCode 2.4 moved assistant content out of the
message row into a sibling table:

```text
snapshot copy: assistant session_message rows ......... 100,762
  content embedded in the message JSON ................  73,884  -> render today
  content is an empty array [] ........................  26,878  -> dropped today
     stored in session_part ...........................  26,446
     genuinely empty (aborted turns) ...................     432
session_part rows .....................................  67,794
  tool 37,857 · reasoning 23,647 · text 6,290
sessions where no agent bubble can render .............      63
```

Assistant rows by the OpenCode version that wrote the session:

| OpenCode version | rows stored in `session_part` |
| --- | --- |
| 1.18.x – 2.3.1 | ~0–2% |
| 2.3.2 | ~45% (mixed) |
| 2.4.1 – 2.4.5 | 100% |

User text stayed inside the message row, which is why prompts still appear.

## Goal

A conversation renders the same bubbles regardless of which OpenCode version wrote
it: embedded `content` first, `session_part` rows second when the message has no
embedded items.

## Ownership and files

```text
src/Features/Sessions/
  SessionSnapshotRepository.cs   EDIT: read session_part for the session, pass parts
                                        into the assistant parser, reuse the existing
                                        text/reasoning/tool mapping
AGENTS.md                        EDIT: record the two assistant-content layouts
README.md                        EDIT: document that both layouts are shown
version.props                    EDIT: bump 1.4.4 -> 1.4.5
PLAN-session-part-conversation.md  THIS plan
```

`ConversationPanel` and the transcript view are unchanged: the entries they receive
already carry kind and text.

## Contract

- `GetConversation(sessionId)` still returns one ordered `ConversationEntry` list.
- Messages stay in `session_message.seq` order; part items replay by `session_part.ordinal`.
- Embedded `content` items win when present (2.3.2 transitional sessions cannot double-render).
- A missing `session_part` table (database written before that schema) is treated as
  "no parts", not an error.
- Malformed part JSON becomes a system entry, exactly like a malformed message row.
- Blank text/reasoning parts are skipped by the existing `AddTextEntry` rule.
- Read-only: no schema change, no write to the live database or the snapshot.

## Risk register (guardrails)

**R1 — High — double rendering.** Only fall back to parts when the embedded array is
empty, never render both.

**R2 — High — old databases.** Guard the `session_part` query with an
`sqlite_master` check so pre-2.4 snapshots keep working.

**R3 — High — event renaming.** Rename only touches `session_v2.title`; the message
read path must stay independent of that.

**R4 — Medium — ordering.** Parts must come back `ORDER BY message_id, ordinal` and be
grouped per message; bubble order must match what OpenCode shows.

**R5 — Medium — very long sessions.** One parts query per conversation load, grouped
in memory; no per-message query.

## Verification gate

1. Build the application (`build.ps1`) — must succeed.
2. Focused read-path check against a copy of the workspace snapshot with a throwaway
   console harness that compiles the real `SessionSnapshotRepository.cs`:
   - `Execution plan for agents-memory` (2.4.3): 0 agent entries before, 636 parts
     → text/reasoning/tool entries after.
   - A 1.18/2.1 visible session: entry counts unchanged before/after.
3. Runtime UI check: launch `dist\opencode-session.exe`, open a 2.4 session that
   previously showed no bubbles, confirm agent bubbles render; confirm a pre-2.4
   session still renders.
4. Bump to `1.4.5`, rebuild, commit, push to `origin main`.

## Completion criteria

- No session with stored `session_part` rows renders zero agent entries.
- Pre-2.4 sessions keep their current entry counts and order.
- Version `1.4.5` published in `dist\opencode-session.exe`, commit pushed.

## Verification record

Focused read-path check: both the committed (`1.4.4`) repository and the changed one
were compiled into throwaway harnesses and run over all 390 sessions of the workspace
snapshot.

| Check | Result |
| --- | --- |
| Sessions compared | 390 of 390, same ids |
| Sessions with fewer entries after the fix | 0 |
| Sessions unchanged | 331 |
| Sessions that gained agent bubbles | 59 |
| User and system entry deltas | 0 and 0 |
| Recovered entries | 5,384 `text`, 15,325 `reasoning`, 37,857 `tool` |
| Sessions with `session_part` rows that still render nothing | 0 |
| Sessions still without agent bubbles | 19 — all have no `session_part` rows and no embedded content (aborted/errored turns) |

The recovered totals match the stored parts exactly: 6,290 text parts − 906 blank =
5,384; 23,647 reasoning parts − 8,322 blank = 15,325; 37,857 tool parts.

Spot check — *Execution plan for agents-memory* (OpenCode 2.4.3): `42 → 446` entries,
including 44 assistant, 63 reasoning, and 297 tool bubbles.

A legacy `part`-table fallback was measured and rejected: all 432 empty assistant
messages without `session_part` rows hold only `step-start`/`patch` legacy parts, so
the fallback would add zero entries.

Runtime UI check on `dist\opencode-session.exe` version `1.4.5` (window captured with
`PrintWindow`, read-only against the workspace snapshot):

- `Execution plan for agents-memory` (OpenCode 2.4.3, previously no agent bubbles):
  user prompt, tool bubble, and assistant replies render.
- `TIMEMAXX ENGINE` (OpenCode 2.3.0, embedded layout): user and assistant bubbles
  render unchanged.
- All 390 sessions load through `GetConversation` without error.

