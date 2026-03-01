# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

WPF SSH terminal control proof-of-concept. Provides a native, in-process terminal experience using **SSH.NET** for SSH connections and **VtNetCore** for VT100/xterm terminal emulation. No browser components (WebView2/xterm.js) or external processes (PuTTY) — everything runs in-process as a reusable WPF UserControl.

**Target framework:** .NET 10 (`net10.0-windows`)

## Build & Run

```powershell
cd SshTerminalPoc
dotnet build
dotnet run
```

## Architecture

Three-layer stack inside a single WPF UserControl (`SshTerminalControl`):

1. **TerminalRenderer** — Custom WPF `FrameworkElement` that renders VtNetCore's character buffer via `DrawingVisual`/`DrawingContext`. Handles cursor rendering (blinking block, 530ms interval), text selection, scrollback display, and ANSI color mapping (16 + 256-color palette).

2. **VtNetCore VirtualTerminalController** — Parses VT100/xterm escape sequences from SSH data into a character grid with attributes (colors, bold, italic, underline). Also handles terminal resize via `ResizeView()`.

3. **SSH.NET ShellStream** — Manages the SSH connection. `SshClient` creates a `ShellStream` with terminal type `xterm-256color`. A background read thread feeds data into VtNetCore. User keystrokes are translated to VT escape sequences and written to the stream.

**Data flow:**
- **Inbound:** SSH ShellStream → background thread reads 4096-byte chunks → `Dispatcher.InvokeAsync` → VtNetCore `DataConsumer.Push` → dirty flag → `CompositionTarget.Rendering` triggers render
- **Outbound:** WPF key events → `TerminalInputHandler` maps to VT escape sequences → `ShellStream.Write`

## Key Files

```
SshTerminalPoc/
  SshTerminalPoc.csproj                # .NET 10, WPF, SSH.NET 2025.1.0 + VtNetCore 1.0.9
  App.xaml / App.xaml.cs               # WPF application entry point
  MainWindow.xaml / .cs                # Demo host with connection bar + last-connection persistence
  Controls/Terminal/
    SshTerminalControl.xaml(.cs)       # UserControl with 11 DPs, public API, auto-reconnect
    TerminalSession.cs                 # SSH.NET + VtNetCore bridge, connection lifecycle
    TerminalRenderer.cs                # WPF DrawingVisual rendering, scrollback, text selection
    TerminalInputHandler.cs            # Keyboard/mouse → VT escape sequence mapping
    TerminalColorScheme.cs             # ANSI 256-color palette (VS Code Dark theme)
    TerminalOptions.cs                 # Configuration: host, port, auth, font, colors, terminal type
```

## NuGet Dependencies

| Package | Version | Purpose |
|---|---|---|
| SSH.NET (Renci.SshNet) | 2025.1.0 | SSH connection, authentication, shell stream |
| VtNetCore | 1.0.9 | VT100/xterm terminal emulation |

## Threading Model

- SSH read loop runs on a background `Thread` (`IsBackground=true`, named `SSH-ReadLoop`)
- All VtNetCore model access and UI rendering happen on the WPF dispatcher thread
- Pattern: background read → `Dispatcher.InvokeAsync` to process data + set dirty flag → `CompositionTarget.Rendering` triggers render
- Resize events debounced at 100ms via `DispatcherTimer`
- Cursor blink via `DispatcherTimer` at 530ms interval

## VtNetCore API Notes

These are important quirks discovered during implementation:
- `LayoutSpan.ForgroundColor` — note the **typo** (not `ForegroundColor`), must use misspelled property
- Colors from `GetPageSpans()` are **hex strings** (e.g., `"#CD3131"`), parse with `TerminalColorScheme.FromHex()`
- `GetKeySequence(string key, bool ctrl, bool shift)` for VT key translation — returns `byte[]?`
- `VirtualTerminalController` does **not** have a public `SendData` event — use `GetKeySequence()` + manual fallback mapping
- `DataConsumer` constructor takes `IVirtualTerminalController`
- `TextRange` / `TextPosition` use property assignment (not constructor args)
- `ShellStream.ChangeWindowSize()` — not `SendWindowChangeRequest()` as some docs suggest

## Features Implemented

- Password and private key authentication (with passphrase support)
- Full VT100/xterm rendering with 256-color palette
- Keyboard input with VtNetCore key mapping + manual fallback (arrows, F-keys, Ctrl+A-Z)
- Application cursor mode (DECCKM) support
- Clipboard paste (Ctrl+V) with bracketed paste mode
- Text selection (click-drag) + copy (Ctrl+C dual-purpose: copy with selection, SIGINT without)
- Scrollback buffer with mouse wheel (±3 lines per notch)
- Dynamic terminal resize with debounce
- Auto-reconnect with exponential backoff (1s → 2s → 4s → 8s → 15s → 30s)
- Last-connection persistence (`%LOCALAPPDATA%/SshTerminalPoc/last-connection.json`)
- DPI-aware rendering via `PresentationSource.CompositionTarget.TransformToDevice`
- Input validation (host, username, port range, auth method required)
- Graceful handling of disposed streams on disconnect (no error dialogs after `exit`)

## Constraints

- Must be fully native WPF — no browser, no embedded external processes
- Must be self-contained and reusable (drop into any WPF window, set connection properties)
- Use `xterm-256color` terminal type for compatibility
- UI must never freeze — use async/await for connection and data transfer
- Connection config (host, port, credentials) must not be hardcoded
