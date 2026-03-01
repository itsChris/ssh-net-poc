# SSH Terminal POC

A native WPF SSH terminal control proof-of-concept. Connects to remote SSH servers and renders a fully interactive terminal — no browser components (WebView2/xterm.js), no embedded external processes (PuTTY). Everything runs in-process as a reusable WPF `UserControl`.

![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4)
![WPF](https://img.shields.io/badge/UI-WPF-blue)
![SSH.NET](https://img.shields.io/badge/SSH-SSH.NET%202025.1.0-green)
![VtNetCore](https://img.shields.io/badge/Terminal-VtNetCore%201.0.9-orange)

## Features

- **Password and private key authentication** (with optional passphrase)
- **Full VT100/xterm emulation** — colors, bold, italic, underline, cursor positioning
- **256-color palette** — ANSI 16 (VS Code Dark theme) + 6x6x6 color cube + grayscale ramp
- **Keyboard input** — arrow keys, F-keys, Ctrl+key sequences, Tab completion, application cursor mode (DECCKM)
- **Interactive programs** — works with bash, vim, nano, tmux, htop, mc
- **Clipboard** — Ctrl+V to paste (with bracketed paste mode support), Ctrl+C to copy selection
- **Terminal resize** — dynamic resize with 100ms debounce, sends window-change request to server
- **Scrollback buffer** — mouse wheel scrolling (3 lines per notch), auto-scroll on new output
- **Text selection** — click-drag to select, visual highlight via VtNetCore selection inversion
- **Auto-reconnect** — optional exponential backoff (1s, 2s, 4s, 8s, 15s, 30s) on unexpected disconnect
- **Connection persistence** — last connection settings saved to `%LOCALAPPDATA%/SshTerminalPoc/last-connection.json`
- **Non-blocking UI** — async connection, background SSH read thread, dispatcher marshalling

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) or later
- Windows (WPF application)

## Build & Run

```powershell
cd SshTerminalPoc
dotnet build
dotnet run
```

The application opens a window with a connection bar (host, port, username, password) and a terminal area. Enter your SSH credentials and click **Connect**.

## Architecture

Three-layer stack inside a single WPF `UserControl` (`SshTerminalControl`):

```
+--------------------------------------+
|           WPF Application            |
|  +--------------------------------+  |
|  |     SshTerminalControl (UC)    |  |
|  |  +--------------------------+  |  |
|  |  |  TerminalRenderer       |  |  |
|  |  |  (DrawingVisual)        |  |  |
|  |  +------------+-------------+  |  |
|  |               |                |  |
|  |  +------------v-------------+  |  |
|  |  |  VtNetCore              |  |  |
|  |  |  (VT100/xterm parser)   |  |  |
|  |  +------------+-------------+  |  |
|  |               |                |  |
|  |  +------------v-------------+  |  |
|  |  |  SSH.NET ShellStream    |  |  |
|  |  |  (Renci.SshNet)         |  |  |
|  |  +--------------------------+  |  |
|  +--------------------------------+  |
+--------------------------------------+
```

**Data flow:**
- **Inbound:** SSH ShellStream -> background read thread -> `Dispatcher.InvokeAsync` -> VtNetCore `DataConsumer.Push` -> dirty flag -> `CompositionTarget.Rendering` -> `DrawingVisual` render
- **Outbound:** WPF key events -> `TerminalInputHandler` maps to VT escape sequences -> `ShellStream.Write`

## Project Structure

```
SshTerminalPoc/
  SshTerminalPoc.csproj              # .NET 10, WPF, SSH.NET + VtNetCore
  App.xaml / App.xaml.cs             # WPF application entry point
  MainWindow.xaml / .cs              # Demo host with connection bar + terminal
  Controls/Terminal/
    SshTerminalControl.xaml / .cs    # Reusable UserControl (public API)
    TerminalSession.cs               # SSH.NET + VtNetCore bridge
    TerminalRenderer.cs              # WPF DrawingVisual rendering engine
    TerminalInputHandler.cs          # Keyboard -> VT escape sequence mapping
    TerminalColorScheme.cs           # ANSI 256-color palette (VS Code Dark)
    TerminalOptions.cs               # Connection and appearance configuration
docs/
  features/                          # Feature specifications (FEAT-001 through FEAT-101)
PRD.md                               # Product Requirements Document
instruction.md                       # Original implementation instructions
CLAUDE.md                            # AI assistant guidelines
```

## Public API

### Usage in XAML

```xml
<terminal:SshTerminalControl x:Name="Terminal"
    Host="myserver.com"
    Port="22"
    Username="admin"
    Password="secret"
    FontFamilyName="Consolas"
    TerminalFontSize="14"
    TerminalBackground="#1E1E1E"
    TerminalForeground="#CCCCCC"
    AutoReconnect="False" />
```

### Dependency Properties

| Property | Type | Default | Description |
|---|---|---|---|
| `Host` | `string` | `""` | SSH server hostname or IP |
| `Port` | `int` | `22` | SSH port |
| `Username` | `string` | `""` | SSH username |
| `Password` | `string` | `""` | SSH password |
| `PrivateKeyPath` | `string` | `""` | Path to private key file |
| `PrivateKeyPassphrase` | `string` | `""` | Passphrase for encrypted private key |
| `FontFamilyName` | `string` | `"Consolas"` | Terminal font family |
| `TerminalFontSize` | `double` | `14.0` | Terminal font size |
| `TerminalBackground` | `string` | `"#1E1E1E"` | Background color (hex) |
| `TerminalForeground` | `string` | `"#CCCCCC"` | Foreground color (hex) |
| `AutoReconnect` | `bool` | `false` | Auto-reconnect on unexpected disconnect |

### Methods

| Method | Description |
|---|---|
| `Task ConnectAsync()` | Establish SSH connection and start terminal |
| `void Disconnect()` | Close connection and clean up resources |
| `void SendText(string text)` | Programmatically send text to the shell |

### Events

| Event | Description |
|---|---|
| `TerminalConnected` | Fired when SSH connection is established |
| `TerminalDisconnected` | Fired when connection is closed or lost |
| `TerminalErrorOccurred` | Fired on connection or runtime errors |

## Keyboard Shortcuts

| Shortcut | Action |
|---|---|
| Ctrl+C | Copy selected text (or send SIGINT if no selection) |
| Ctrl+V | Paste clipboard content (bracketed paste mode aware) |
| Arrow keys | Navigation (supports application cursor mode) |
| F1-F12 | Function keys |
| Tab | Shell tab completion |
| Ctrl+A through Ctrl+Z | Control character sequences |

## Threading Model

| Concern | Thread | Notes |
|---|---|---|
| SSH read loop | Background (`Thread`, `IsBackground=true`) | Reads 4096-byte chunks from `ShellStream` |
| VtNetCore data processing | UI (Dispatcher) | `Dispatcher.InvokeAsync` from read loop |
| Rendering | UI (Dispatcher) | `CompositionTarget.Rendering` with dirty flag |
| Keyboard/mouse input | UI (Dispatcher) | Standard WPF event routing |
| Resize notifications | UI (Dispatcher) | Debounced 100ms via `DispatcherTimer` |

## Dependencies

| Package | Version | Purpose |
|---|---|---|
| [SSH.NET](https://github.com/sshnet/SSH.NET) | 2025.1.0 | SSH connection, authentication, shell stream |
| [VtNetCore](https://github.com/nickvdyck/VtNetCore) | 1.0.9 | VT100/xterm terminal emulation and parsing |

No additional runtime dependencies. No browser engines, no native interop.

## Known Limitations

- Mouse tracking mode (for tmux, vim mouse support) is not yet implemented (see FEAT-101)
- Cursor style is block only (no underline/bar variants)
- No SFTP / file transfer support
- No SSH agent forwarding or key management
- Password is stored in plaintext in the last-connection JSON file

## License

This is a proof-of-concept project.

## Author

[itsChris](https://github.com/itsChris)
