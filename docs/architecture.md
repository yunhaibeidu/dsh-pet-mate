# dsh-pet-mate architecture

## Goal

A DSH plugin that renders a native Windows desktop pet and lets the user answer
tool approvals from a compact bubble card, without moving the DSH UI.

## Layers

1. **Host plugin (`src/`)**
   - TypeScript, runs inside the DSH Host.
   - Subscribes to `session/event` and `approval/request`.
   - Owns the selected-session state and the bounded protocol to the desktop.
   - Must not read credentials, prompts, tool arguments, or history beyond what
     the selected session surface exposes.

2. **Desktop helper (`desktop/`)**
   - WPF on .NET 10, Windows only.
   - Transparent, topmost, no taskbar window.
   - Animation, tray quick actions, status bubble, compact approval card.
   - Notifications: a one-shot `event` marker on the status message makes the
     helper show a tray-corner bubble while the pet is hidden; a visible pet is
     left alone. An approval may optionally reveal the pet because it blocks
     the agent.
   - Receives JSON Lines over the child process stdin/stdout; no HTTP, no
     listening ports.

3. **Protocol (`shared/`)**
   - Versioned JSON Lines, one object per line.
   - Strict key/type/length validation on both sides.
   - Approval request carries only a bounded action label, never tool
     arguments, paths, or reasons.
   - `state` carries the pet state plus an optional one-shot `event`
     (`completed` / `error` / `session-closed`) for notifications; events are
     UI hints only and are never persisted.

4. **Mobile (later)**
   - Web/PWA surface that reuses the host protocol over DSH's remote access.
   - Windows WPF remains the native desktop surface.

## MVP milestones

1. Bundle loads in DSH.
2. Host subscribes to session events and exposes a selected-session state.
3. WPF window shows/hides, drags, and displays a status bubble.
4. Host sends an approval request; WPF shows a compact card; the answer flows
   back as `allowed-once` or `rejected`.
5. Failed/closed helper fails closed, never auto-approves.
6. Package as a tgz and install through the DSH plugin page.

## Non-goals for the first version

- Cross-platform desktop helper.
- Bundled character art.
- Independent LLM client or its own model credentials.
- HTTP/WebSocket listener.
