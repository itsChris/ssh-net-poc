# PRD: Embedded SSH Terminal Control for WPF

## 1. Overview

A reusable WPF UserControl that provides a fully native, in-process SSH terminal experience. The control connects to remote SSH servers and renders an interactive terminal — no browser components, no embedded external processes.

**Target framework:** .NET 10 (`net10.0-windows`)
**Key libraries:** SSH.NET 2025.1.0 (Renci.SshNet), VtNetCore 1.0.9

---

## 2. Problem Statement

WPF applications that need embedded SSH terminal access currently lack a clean native option. Existing approaches rely on browser-based terminals (WebView2 + xterm.js) or embedding external processes (PuTTY), both of which add complexity, dependency overhead, and integration friction. A self-contained WPF control that handles SSH connectivity and terminal emulation in-process would simplify integration and reduce dependencies.

---

## 3. Goals

- Provide a drop-in WPF UserControl for SSH terminal access
- Support full VT100/xterm terminal emulation with 256-color and true-color support
- Deliver a responsive, native-feeling terminal experience (no UI freezes)
- Enable password and private key authentication
- Support interactive programs (vim, nano, tmux, htop, mc)
- Allow multiple simultaneous terminal instances

## 4. Non-Goals

- Web-based or browser-based terminal rendering
- Embedding external terminal processes (PuTTY, cmd, PowerShell)
- SFTP / file transfer functionality
- Terminal multiplexing (handled by remote tmux/screen)
- Built-in SSH key management or agent forwarding

---

## 5. Architecture

```
┌──────────────────────────────────────┐
│           WPF Application            │
│  ┌────────────────────────────────┐  │
│  │     SshTerminalControl (UC)    │  │
│  │  ┌──────────────────────────┐  │  │
│  │  │  Terminal Renderer       │  │  │
│  │  │  (DrawingVisual/Canvas)  │  │  │
│  │  └──────────┬───────────────┘  │  │
│  │             │                  │  │
│  │  ┌──────────▼───────────────┐  │  │
│  │  │  VtNetCore               │  │  │
│  │  │  (VT100/xterm parser)    │  │  │
│  │  └──────────┬───────────────┘  │  │
│  │             │                  │  │
│  │  ┌──────────▼───────────────┐  │  │
│  │  │  SSH.NET ShellStream     │  │  │
│  │  │  (Renci.SshNet)          │  │  │
│  │  └──────────────────────────┘  │  │
│  └────────────────────────────────┘  │
└──────────────────────────────────────┘
```

**Data flow:**
- **Inbound:** SSH ShellStream → background read thread → `Dispatcher.InvokeAsync` → VtNetCore DataConsumer → re-render
- **Outbound:** WPF key/mouse events → VT escape sequence translation → ShellStream.Write

---

## 6. Features

### F-001: SSH Connection Management

**Priority:** Must-have

The control manages the full SSH connection lifecycle through `TerminalSession`.

**Requirements:**
- Connect using password authentication
- Connect using private key authentication (with optional passphrase)
- Terminal type: `xterm-256color`, buffer size: 65536
- Async connection (`ConnectAsync`) — UI must not block
- Clean disconnect and resource disposal (`SshClient`, `ShellStream`, background threads)
- Events: `Connected`, `Disconnected`, `ErrorOccurred`
- Error handling for `SshAuthenticationException`, `SocketException`, `SshConnectionException`
- Auto-reconnect option with exponential backoff
- Graceful handling of connection loss (status feedback, allow reconnect)

### F-002: Terminal Emulation (VtNetCore Integration)

**Priority:** Must-have

VtNetCore parses incoming SSH data into a character grid with attributes.

**Requirements:**
- Feed SSH data into `VirtualTerminalController` via `DataConsumer.Push`
- Expose terminal state: character buffer, cursor position, colors, attributes
- Support terminal resize: `ResizeView(columns, rows)` + `SendWindowChangeRequest`
- UTF-8 character support
- Full attribute support: bold, italic, underline, foreground/background colors

### F-003: Terminal Rendering

**Priority:** Must-have

A custom WPF `FrameworkElement` renders the VtNetCore character buffer.

**Requirements:**
- Render character grid using `DrawingContext` / `DrawingVisual`
- Monospace font (default: Consolas, 14pt) — configurable
- Cursor rendering with blinking (block/underline/bar styles)
- Calculate cell size from font metrics (char width x line height)
- Batch cells with identical formatting into single draw calls for performance
- Throttle rendering to ~60fps max via `CompositionTarget.Rendering` or `DispatcherTimer`
- Fallback to `WriteableBitmap` if DrawingVisual proves too slow for large terminals
- Configurable background and foreground colors

### F-004: Color Support

**Priority:** Must-have

Full terminal color palette implementation.

**Requirements:**
- Standard 16 ANSI colors (colors 0-15: normal + bright variants)
- 256-color palette: 6x6x6 color cube (colors 16-231) + 24-shade grayscale ramp (232-255)
- True color (24-bit RGB) from VtNetCore attributes
- Default color scheme based on a standard theme (One Dark, Solarized, or VS Code Dark)
- Color scheme defined in `TerminalColorScheme` class

### F-005: Keyboard Input Handling

**Priority:** Must-have

Translate WPF keyboard events to VT100/xterm escape sequences.

**Requirements:**
- Capture via `PreviewKeyDown`, `PreviewTextInput`, `TextInput`
- Special key mapping: arrows, Home, End, PgUp, PgDn, Insert, Delete, F1-F12, Tab, Escape, Backspace, Enter
- Application mode variants for arrow keys (`\x1BOA` vs `\x1B[A`)
- Ctrl+key sequences (Ctrl+A = 0x01, Ctrl+C = 0x03, etc.)
- Paste support: Ctrl+V and Ctrl+Shift+V (read clipboard, write to ShellStream)
- Control must be `Focusable = true` and handle focus correctly
- Tab completion must work (forward Tab character)

### F-006: Terminal Resize

**Priority:** Must-have

Dynamic resize when the WPF control dimensions change.

**Requirements:**
- Recalculate columns/rows from control size and font metrics
- Update VtNetCore: `ResizeView(columns, rows)`
- Update SSH: `SendWindowChangeRequest(columns, rows, 0, 0)`
- Trigger full re-render after resize
- Debounce resize events (~100ms) to avoid flooding the SSH server
- Display current dimensions in status bar

### F-007: Scrollback Buffer

**Priority:** Must-have

Access to terminal history above the visible viewport.

**Requirements:**
- Leverage VtNetCore's built-in scrollback buffer
- Mouse wheel scrolling (when not in mouse tracking mode)
- Track scroll offset; render from `buffer[offset]` to `buffer[offset + visibleRows]`
- Auto-scroll to bottom on new output (unless user has scrolled up)
- Optional scrollbar

### F-008: Text Selection and Copy

**Priority:** Must-have

Mouse-based text selection with clipboard integration.

**Requirements:**
- Click and drag to select text region
- Copy selected text to clipboard
- Visual highlight of selected region

### F-009: Mouse Support

**Priority:** Should-have

Forward mouse events to remote applications that request mouse tracking.

**Requirements:**
- Detect mouse tracking mode from VtNetCore terminal state
- Capture `MouseDown`, `MouseUp`, `MouseMove`, `MouseWheel` on the renderer
- Translate pixel coordinates to cell coordinates
- Send X10/SGR mouse escape sequences for button press, release, scroll
- Only active when remote application enables mouse mode; otherwise mouse is used for text selection/scrollback

---

## 7. Public API

### Dependency Properties

| Property | Type | Default | Description |
|---|---|---|---|
| Host | string | — | SSH server hostname or IP |
| Port | int | 22 | SSH port |
| Username | string | — | SSH username |
| Password | string | — | SSH password (or use PrivateKeyPath) |
| PrivateKeyPath | string | — | Path to private key file |
| FontFamily | string | "Consolas" | Terminal font |
| FontSize | double | 14 | Terminal font size |
| BackgroundColor | Color | #1E1E1E | Terminal background |
| ForegroundColor | Color | #CCCCCC | Default text color |

### Methods

| Method | Description |
|---|---|
| `Task ConnectAsync()` | Establish SSH connection |
| `void Disconnect()` | Close connection and clean up |
| `void SendText(string text)` | Programmatically send text to the shell |

### Events

| Event | Description |
|---|---|
| `Connected` | Fired when SSH connection is established |
| `Disconnected` | Fired when connection is closed or lost |
| `ErrorOccurred` | Fired on connection or runtime errors |

---

## 8. Threading Model

| Concern | Thread | Notes |
|---|---|---|
| SSH read loop | Background thread | Reads from ShellStream continuously |
| VtNetCore data processing | UI thread | Via `Dispatcher.InvokeAsync` from read loop |
| Rendering | UI thread | Triggered after VtNetCore processes data |
| User input | UI thread | Key/mouse events dispatched normally |
| Resize notifications | UI thread | Debounced before sending to SSH |

VtNetCore model access must be synchronized — recommended approach is to marshal all access to the UI thread.

---

## 9. File Structure

```
Controls/
  Terminal/
    SshTerminalControl.xaml          # UserControl XAML (terminal + status bar)
    SshTerminalControl.xaml.cs       # UserControl code-behind, public API
    TerminalSession.cs               # SSH.NET + VtNetCore bridge, connection lifecycle
    TerminalRenderer.cs              # WPF DrawingVisual rendering of character grid
    TerminalInputHandler.cs          # Keyboard/mouse → VT escape sequence mapping
    TerminalColorScheme.cs           # ANSI 256-color palette definitions
    TerminalOptions.cs               # Configuration record/class
```

---

## 10. Dependencies

| Package | Version | Purpose |
|---|---|---|
| SSH.NET (Renci.SshNet) | 2025.1.0 | SSH connection, authentication, ShellStream |
| VtNetCore | 1.0.9 | VT100/xterm terminal emulation and parsing |

No additional runtime dependencies. No browser engines, no native interop.

---

## 11. Constraints

- **No browser components:** WebView2, xterm.js, or any HTML/JS-based rendering is prohibited
- **No external processes:** PuTTY, OpenSSH client, or any spawned terminal process is prohibited
- **Self-contained:** The control must work by dropping into any WPF window and setting connection properties
- **Non-blocking UI:** All connection and data transfer operations must be async; the UI thread must never freeze
- **Configuration-driven:** Connection parameters (host, port, credentials) must never be hardcoded

---

## 12. Acceptance Criteria

- [x] Connect with password authentication
- [x] Connect with private key authentication (with optional passphrase)
- [x] Basic shell interaction (ls, cd, cat, echo)
- [x] Colors render correctly (ANSI 16, 256-color)
- [x] Arrow keys work in bash and in editors (vim, nano)
- [x] Ctrl+C interrupts a running process (dual-purpose: copy with selection)
- [x] Ctrl+V pastes clipboard content (bracketed paste mode aware)
- [x] Tab completion works
- [x] Terminal resize works (verifiable with `stty size` or `tput cols`/`tput lines`)
- [ ] Interactive programs work: top, htop, vim, nano, tmux, mc — *needs verification*
- [ ] UTF-8 characters render correctly — *needs verification*
- [x] Connection loss handled gracefully (error feedback, auto-reconnect with exponential backoff)
- [ ] Multiple terminal instances run simultaneously without interference — *needs verification*
- [x] Scrollback buffer works (scroll up to see history)
- [x] Mouse selection + copy to clipboard works
- [ ] No memory leaks on connect/disconnect cycles — *needs verification*
