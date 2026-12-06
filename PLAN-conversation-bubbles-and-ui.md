# Plan: chat bubbles + on-demand conversation + toolbar polish

Status: **draft, awaiting `execute`**. Baseline: commit `987f1af` (version 1.3).
Revision 2: self-review pass — fixed a data-loss trap, an in-flight-load race,
the transcript layout approach, bubble measurement, and the terse-vs-correct
trade-offs. Added risks R13–R20 and the guardrails that close them.

## Goal

Turn the right pane into a WhatsApp-style chat that loads **on demand**, and
polish the left toolbar.

Two workstreams that touch different owners:

- **A — left panel polish** (`SessionListPanel`): clear-search button, search box
  height matches the Refresh button, status text wraps to two lines, dark
  scrollbars.
- **B — right panel conversation** (`ConversationPanel`): blank CTA screen,
  explicit open, loading state, chat bubbles rendered bottom-up, dark scrollbars.

Feature 6 (row click does not auto-load) also changes one behavior in
`SessionLauncherWindow`.

## Verified decisions (locked with the operator)

- Row click **selects only**; it does **not** load the conversation.
- The right pane shows a blank screen with a centered **OPEN CONVERSATION** button.
  The button is **enabled only when a row is selected**; otherwise disabled with a
  short hint.
- Pressing the button shows a **"loading …"** state (no scrollbar), then the
  conversation opens **at the bottom (newest)** and stays there.
- Bubbles: **user = right**, **assistant = left**; **tool / reasoning / system**
  get their own distinct bubble colors (still bubbles).
- Scrollbars: **auto-hide if trivial, otherwise plain dark**. (Dark is achievable,
  auto-hide is not — see R1. Plan delivers dark-only.)
- Search: **X** clear button (inside the box), search box height = Refresh button,
  status text **wraps to two lines**.

## Current shape (owners)

```text
src/
  WindowsDarkTitleBar.cs                 native DWM title-bar interop (pattern to copy)
  SessionLauncherWindow.cs               composition + WHEN a conversation loads
  UI/LauncherTheme.cs                    shared colors + dark menu renderer
  Features/Sessions/
    SessionListPanel.cs                  left: refresh btn, search box, status, grid
    ConversationPanel.cs                 right: header, 3 toggles, RichTextBox
    ConversationEntry.cs                 { Kind, Text, CreatedAt }
```

Today the right pane is a single `RichTextBox`, and
`SessionLauncherWindow.HandleSessionSelected` auto-loads via
`LoadConversationAsync` on every row select — that is the behavior being removed.
`LoadConversationAsync` both sets `_selectedSessionId` and cancels the previous
load; that interplay is reused below (R14).

## Review findings (what Revision 2 changed)

1. **Data-loss trap in the bubble plan (was under-specified).** Owner-drawn
   `TextRenderer` text does not break a single very long token, and tool/reasoning
   bodies are JSON blobs — they would overflow the bubble. Fixed with a display-
   only long-token breaker (R15) plus a measurement-consistency rule.
2. **Transcript layout was hand-rolled and would double-offset under `AutoScroll`.**
   Replaced the custom-positioned `Panel` with a subclassed `FlowLayoutPanel`
   (R16), which owns stacking, the scroll range, and `AutoScrollPosition`
   translation. Right-alignment of user bubbles is done with computed `Margin`.
3. **In-flight load race.** With auto-load removed, selecting another row no longer
   cancels the load in flight, so an old conversation could pop in over the CTA.
   Fixed by cancelling on selection change and by keeping the `_selectedSessionId`
   completion guard (R14).
4. **Control leak on re-render.** `Controls.Clear()` does not dispose. Fixed with
   explicit disposal of removed bubbles (R13).
5. **Search-height equality made structural**, not numeric: the box and the button
   both fill the same toolbar row, and the box gets a dark 1px border via a host
   panel (R19). Removes the font-guessing.
6. **Copy regression** kept as a small per-bubble context menu (R6), since
   owner-drawn controls cannot be selected.
7. **Scope trimmed:** only the empty CTA is a new control; loading and message
   states are plain centered labels inside `ConversationPanel` (no extra files).

## Scope

In scope:

- A: search clear (X) button; search box height = Refresh button; status wraps to
  2 lines; dark scrollbars on the grid.
- B: blank CTA state; explicit open; loading state; bubble transcript; open at
  bottom; dark scrollbar on the transcript.
- Wire the CTA to the existing `LoadConversationAsync` path.
- `LauncherTheme` bubble colors.
- README line; version bump to `1.4`; rebuild; commit; push (per AGENTS.md).

## Explicit non-goals (anti-overengineering)

1. **No third-party UI library.** Bubbles + theming use `System.Drawing` + Win32
   interop only.
2. **No custom-drawn scrollbar control.** Dark comes from the OS theme call (R1).
3. **No `Application.SetColorMode` / experimental dark mode** (`WFO5001`). Manual
   theming + the scrollbar theme call only.
4. **No virtualization / paging** unless a measured session is actually slow (R7).
   No search-in-conversation, reactions, avatars, or grouped timestamps.
5. **No change** to `SessionDeleteService`, `SessionSnapshotService`,
   `SessionSnapshotRepository`, `SessionSearch`, or the snapshot refresh path.
6. **No change** to grid sorting / width persistence (must keep working).
7. **No new persistence.** Conversation open state is not saved.
8. **No RichTextBox-per-bubble.** Rejected: correct wrapping would come free, but
   one native control per message is heavier and the win is not worth it here.

## Ownership and files

```text
src/
  WindowsDarkScrollBar.cs                     NEW: dark scrollbars via SetWindowTheme
  SessionLauncherWindow.cs                    EDIT: no auto-load; wire CTA
  UI/LauncherTheme.cs                         EDIT: bubble + clear-button colors
  Features/Sessions/
    SessionListPanel.cs                       EDIT: toolbar polish + dark grid scrollbar
    ConversationPanel.cs                      EDIT: state machine; hosts transcript/CTA
    ConversationBubble.cs                     NEW: one owner-drawn message bubble
    ConversationTranscriptView.cs             NEW: scrollable, bottom-anchored bubble stack
    ConversationEmptyState.cs                 NEW: centered CTA button + hint
README.md                                     EDIT: one line on the new behavior
version.props                                 EDIT: 1.3 -> 1.4
```

`SessionLauncherWindow` stays a thin composition owner: it decides *when* to load,
the panel decides *how* to render.

## Contracts

`ConversationPanel` (right-screen state machine). Public surface:

- `void ShowEmptyState(bool sessionSelected)` — blank CTA; button enabled/disabled;
  hint "Select a session" when nothing is selected.
- `void ShowLoading(SessionSummary session)` — header set; centered "Loading
  conversation …"; transcript hidden (no scrollbar).
- `void ShowConversation(SessionSummary session, IReadOnlyList<ConversationEntry> entries)`
  — transcript visible, bubbles rendered, scrolled to bottom.
- `void ShowError(string message)` / `void ShowMessage(string message, Color? color = null)`
  — centered message (existing call sites keep working).
- `void Clear()` — back to empty/disabled (used on selection cleared).
- event `EventHandler? ConversationOpenRequested` — CTA pressed; window loads.

Internally the body is one host with exactly one visible child at a time
(`_transcript`, `_emptyState`, `_statusLabel`), toggled by a private `ShowState`
helper that hides all, shows one, and `BringToFront`s it. The toolbar (header +
3 toggles) sits on top and never changes.

`ConversationBubble : Control`:
- ctor/props: `EntryText`, `HeaderText` (kind + timestamp), `Kind`, `AlignRight`.
- `SetStyle(UserPaint | AllPaintingInWmPaint | OptimizedDoubleBuffer | ResizeRedraw, true)`.
- `OnPaint`: anti-aliased rounded background (`GraphicsPath` + `AddArc`), header
  line (bold, small, colored by kind), wrapped body.
- **Measurement consistency:** height is computed with `TextRenderer.MeasureText`
  and the text is drawn with `TextRenderer.DrawText`, both with
  `TextFormatFlags.WordBreak | NoPadding`, so measure and render never disagree.
- Long-token safety: display text is pre-broken (R15) before measuring/drawing.
- Context menu "Copy message text" (R6).

`ConversationTranscriptView : FlowLayoutPanel`:
- `FlowDirection = TopDown`, `WrapContents = false`, `AutoScroll = true`,
  `DoubleBuffered = true`.
- `SetEntries(...)` rebuilds bubbles (disposing the old ones — R13); user bubbles
  right-aligned via computed `Margin.Left`; `OpenAtBottom()` calls
  `ScrollControlIntoView(lastBubble)` after layout, re-asserted once via
  `BeginInvoke` (R5); `OnResize` re-wraps (suspended layout, skipped when the width
  is unchanged — R12).

`SessionListPanel` toolbar:
- `searchHost` is a bordered (`BorderStyle.FixedSingle`, dark) fixed-height host
  containing `_searchBox` (`BorderStyle = None`, Dock Fill, 1px inner padding) and
  `_clearButton` (`✕`, Dock Right, ~26px). The Refresh button fills the same
  toolbar row, so the box and button are structurally the same height (R19).
- `_clearButton` clears `_searchBox.Text`; enabled only when text is non-empty;
  disabled together with the box by `SetBusy` (R20).
- `_statusLabel`: `AutoSize = false`, `AutoEllipsis = false`, Dock Fill; the
  toolbar height is raised so two wrapped lines fit (R18).

`WindowsDarkScrollBar`:
- `static void Apply(nint handle)` → `SetWindowTheme(handle, "DarkMode_Explorer", null)`.
- Guarded by `OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763)`; mirrors the
  existing `WindowsDarkTitleBar` interop style.

## Bug and risk register (guardrails)

**R1 — High — scrollbars cannot be themed via managed properties.** WinForms uses
native scrollbars. Approach: `SetWindowTheme(handle, "DarkMode_Explorer", null)`
on the grid and the transcript host, called from `HandleCreated` (handle must
exist). If a control ignores it, add the process-level fallback
`SetPreferredAppMode(ForceDark)` at startup (classic uxtheme interop, same file).
**Auto-hide is not achievable this way**, so we ship always-visible dark
(operator-approved). Do not build a custom scrollbar. Verify visually (gate 10).

**R2 — High — losing the auto-load contract breaks existing flows.** Delete uses
selection to pick rows; that must still work with no conversation loading.
Guardrail: keep selection/`SessionSelected` behavior; remove only the
`LoadConversationAsync` call from the select handler.

**R3 — High — event-name collision.** The grid raises `OpenRequested` (grid button
→ open the session in OpenCode). The CTA is a different action. Guardrail: name the
CTA event `ConversationOpenRequested`; never reuse `OpenRequested`.

**R4 — Medium — TextBox height is font-driven.** A single-line `TextBox` cannot be
freely made as tall as a button. Guardrail: host it in a fixed-height bordered
panel (`BorderStyle = None`), and let the Refresh button fill the same toolbar row;
do not hard-code a font size to chase a pixel height (see R19).

**R5 — Medium — open-at-bottom races layout.** Scrolling before bubbles are laid
out is a no-op. Guardrail: `ScrollControlIntoView(lastBubble)` after
`SuspendLayout/ResumeLayout`, re-asserted once via `BeginInvoke`.

**R6 — Medium — copy regression.** Replacing the `RichTextBox` removes text
selection/copy. Guardrail: per-bubble "Copy message text" context menu.

**R7 — Medium — many bubbles freeze the UI.** Build inside
`SuspendLayout/ResumeLayout(false)` on a double-buffered host; do not add paging
now. If a real session is visibly slow, report before adding a cap that would
silently truncate content.

**R8 — Medium — toggles with no transcript.** Hide tools/reasoning/system must not
crash in CTA/loading state. Guardrail: re-render only when entries are loaded; keep
the toggles enabled only in the transcript state.

**R9 — Medium — CTA enablement vs selection.** Button disabled at startup, enabled
only after a row is selected, and must not double-fire. Guardrail: single
`SessionSummary? _selectedSession` in the window; enablement driven by
`ShowEmptyState(sessionSelected)`; `LoadConversationAsync` cancels the previous
`_conversationLoad` first (already the case).

**R10 — Low — bubble identity.** Alignment is `AlignRight = kind == User`; no other
kind is right-aligned. Colors are visual only.

**R11 — Low — DPI.** Bubble wrapping and the raised toolbar height differ across
display scales. Accepted; same class of limitation as grid widths.

**R12 — Low — relayout churn on resize.** Guardrail: skip re-wrap when the client
width is unchanged; wrap the resize relayout in suspend/resume.

**R13 — High — bubble control leak.** `Controls.Clear()` does not dispose.
Guardrail: dispose every removed bubble in `SetEntries`.

**R14 — High — stale conversation overwrites the CTA.** With auto-load removed
(v1 plan) the in-flight load was not cancelled by a new selection. Guardrail:
`HandleSessionSelected` updates `_selectedSession`/`_selectedSessionId` **and**
cancels `_conversationLoad`; `ShowConversation` still runs only when
`_selectedSessionId == session.Id`.

**R15 — Medium — long unbroken tokens overflow the bubble.** Tool/reasoning/system
bodies are JSON/code with single very long tokens; `WordBreak` will not split them.
Guardrail: a display-only pre-break that inserts a line break into runs longer than
N chars (~60) before measuring and drawing. Display only; stored text unchanged.

**R16 — High — hand-rolled scroll layout double-offsets.** A custom-positioned
`Panel` with `AutoScroll` translates child coordinates, so manual `Location`
math collides with it. Guardrail: use `FlowLayoutPanel` (owns stacking + scroll
translation); right-align with `Margin`, keeping
`Margin.Left + Width + Margin.Right <= client width` so no horizontal scrollbar
appears.

**R17 — Low — accessibility.** Custom bubbles are not exposed as text to screen
readers (the old `RichTextBox` already exposed only a Document role). Accepted;
noted, not solved here.

**R18 — Medium — raised toolbar shrinks the grid.** Two wrapped status lines need a
taller toolbar, which also grows the Refresh button and search host (all fill the
row). Guardrail: choose one `ToolbarHeight` constant, keep the grid a Fill sibling,
and confirm the grid still has usable height at `MinimumSize` (1000x600).

**R19 — Medium — "same height" must be structural.** Guardrail: box and button both
fill the same toolbar row; the box's visible border comes from a dark host border,
not from `BorderStyle.FixedSingle` on the `TextBox` (which has a fixed font height
and a light border).

**R20 — Low — clear button vs busy state.** `SetBusy(true)` disables the search box
but would leave the X clickable. Guardrail: toggle `_clearButton.Enabled` together
with the box, and only when text is non-empty.

## Ordered phases

| Phase | Work | Gate |
|---|---|---|
| 1. Bubble primitives | `LauncherTheme` bubble colors; `ConversationBubble`; `WindowsDarkScrollBar` | Build `-warnaserror`; a bubble renders rounded + wrapped; a long JSON token wraps (R15) |
| 2. Transcript + states | `ConversationTranscriptView` (FlowLayoutPanel); `ConversationEmptyState`; rework `ConversationPanel` to the state machine | Loading → transcript at bottom (R5); empty CTA enabled/disabled; no leak on re-render (R13) |
| 3. Wire the window | Remove auto-load; add `_selectedSession`; cancel on select (R14); handle `ConversationOpenRequested` | Row click shows CTA only; switching rows never pops an old conversation; CTA loads at bottom |
| 4. Left toolbar | Search X, structural height match, status 2-line wrap, dark grid scrollbar | Gates 7–10 |
| 5. Verify, document, ship | All gates; README line; bump `1.4`; close instance; `build.ps1`; smoke test; commit; push | All gates pass; published exe smoke-tested; pushed |

## Verification gates (evidence required)

1. **Build:** `dotnet build .\opencode-session-launcher.csproj --configuration Release --warnaserror`
   → 0 warnings, 0 errors.
2. **No auto-load (R2):** select a row → CTA appears and **no** conversation loads;
   right-click still selects for delete; the context menu lists the row.
3. **CTA states (R9):** startup button **disabled** with a hint; after selecting a
   row it is **enabled**.
4. **Open flow (R5):** press CTA → "Loading conversation …" with **no scrollbar** →
   bubbles appear scrolled to the **bottom** (newest visible).
5. **No stale conversation (R14):** press CTA, then quickly select a different row →
   the finished load does **not** replace the CTA.
6. **Bubbles (R10/R15):** user right, assistant left, tool/reasoning/system each
   distinct; a tool entry with a very long JSON token stays inside its bubble.
7. **Toggles (R8):** hide tools/reasoning/system removes those bubbles in the
   transcript state; toggles are inert in the CTA state; no crash.
8. **Search clear (R20):** X empties the box, restores the full list, and is
   disabled when the box is empty or while busy.
9. **Height match (R19):** search box height equals the Refresh button height at the
   window's default size and at `MinimumSize`.
10. **Dark scrollbars (R1):** grid and transcript scrollbars render dark; record any
    control that ignored the theme call.
11. **Status wrap:** narrow the window → long status text wraps to two lines, no
    ellipsis; grid keeps usable height (R18).
12. **Regression:** grid sort still applies and survives search; Refresh copy still
    rebuilds; grid "Open" button still opens the session in OpenCode.
13. **Publish:** close any running instance with `CloseMainWindow()` and wait (never
    force-kill), `build.ps1`, launch `dist\opencode-session.exe`, confirm it opens,
    close normally; confirm `FileVersion 1.4.0`.

Gates 2–12 are observable UI checks (repo has no test project); report them as
manually verified.

## Preservation boundaries

- `data\opencode-snapshot.db` untouched; delete/refresh/repository code untouched.
- Grid sorting and `data\launcher-state.json` behavior unchanged.
- `data\`, `dist\`, `bin\`, `obj\` stay out of git.
- No new dependency; `Program.cs` stays composition-only.
- Do not force-kill the launcher; close gracefully before rebuilding.

## Cleanup and stop conditions

- Remove scratch files at completion; leave `.agents-temp\` empty.
- A failed gate means fix that phase and rerun the gate; never weaken it.
- If R7 (transcript slowness) is actually observed, stop and report before adding a
  cap.

## Completion criteria

- Row click selects only; the right pane shows the blank CTA; the button loads.
- Loading shows first, then the conversation opens at the bottom (newest).
- Bubbles: user right, others left; tool/reasoning/system visually distinct; long
  tokens stay inside the bubble.
- Search has an X clear; search box height matches the Refresh button; status wraps
  to two lines; scrollbars are dark.
- Clean build `-warnaserror`; published exe rebuilt (`1.4.0`) and smoke-tested.
- Delete, refresh, sort, and open behavior unchanged.

## Follow-up (declared, not planned here)

- Portable ZIP + GitHub Releases packaging (separate task).

## Changelog

- Rev 1: initial plan from the locked decisions.
- Rev 2: self-review. Switched the transcript to `FlowLayoutPanel` (R16); added the
  long-token breaker (R15); added the bubble-disposal guard (R13) and the
  stale-load cancel (R14); made search-height equality structural (R19); trimmed
  the state overlays to one new control; added R17–R20.
