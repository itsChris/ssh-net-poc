# Instruction: Embedded SSH Terminal Control for WPF

## Goal

Build a reusable WPF SSH terminal control that provides a native terminal experience (no browser, no external processes) using **SSH.NET** for the SSH connection and **VtNetCore** for VT100/xterm terminal emulation.

## Architecture Overview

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

## Required NuGet Packages

```xml
<PackageReference Include="SSH.NET" Version="2025.1.0" />
<PackageReference Include="VtNetCore" Version="1.0.9" />
```

## Implementation Steps

### Step 1: Create the Terminal Data Model

Create a class that bridges VtNetCore's terminal model with SSH.NET's shell stream.

```
File: Controls/Terminal/TerminalSession.cs
```

**Responsibilities:**
- Manage the `SshClient` and `ShellStream` lifecycle (connect, disconnect, dispose)
- Feed incoming SSH data into `VtNetCore.VirtualTerminal.DataProcessor`
- Forward user keystrokes from WPF to `ShellStream`
- Expose terminal state (character buffer, cursor position, colors) for rendering
- Handle terminal resize (send window-change request via `ShellStream`)
- Run the SSH read loop on a background thread
- Raise events: `DataReceived`, `Disconnected`, `ErrorOccurred`

**Key SSH.NET usage:**
```csharp
var client = new SshClient(host, port, username, password);
// Or with private key:
// var keyFile = new PrivateKeyFile(keyPath, passphrase);
// var client = new SshClient(host, port, username, keyFile);

client.Connect();

var stream = client.CreateShellStream(
    terminalType: "xterm-256color",
    columns: (uint)columns,
    rows: (uint)rows,
    width: 0,
    height: 0,
    bufferSize: 65536
);
```

**Key VtNetCore usage:**
```csharp
var terminal = new VirtualTerminalController();
var dataConsumer = new DataConsumer(terminal);

// Feed SSH data into terminal
dataConsumer.Push(Encoding.UTF8.GetBytes(data));

// Access character grid
var line = terminal.GetVisualLine(row); // returns list of TerminalCharacter
// Each TerminalCharacter has: Char, Attributes (bold, italic, underline, etc.), ForegroundColor, BackgroundColor
```

**Terminal resize:**
```csharp
terminal.ResizeView(columns, rows);
stream.SendWindowChangeRequest((uint)columns, (uint)rows, 0, 0);
```

### Step 2: Create the WPF Terminal Renderer

Create a custom WPF control that renders the VtNetCore character buffer.

```
File: Controls/Terminal/TerminalRenderer.cs (inherits FrameworkElement or UserControl)
```

**Responsibilities:**
- Render the character grid using `DrawingContext` / `DrawingVisual` or a `WriteableBitmap`
- Use a monospace font (Consolas, Cascadia Code, or similar)
- Map VtNetCore's color indices to actual colors (standard 16 ANSI colors + 256-color palette + true color)
- Render the cursor (blinking block/underline/bar)
- Handle text selection with mouse (copy to clipboard)
- Support scrollback buffer rendering with scroll offset

**Rendering approach (recommended: DrawingVisual):**
```
- Calculate cell size from font metrics (character width × line height)
- On each frame/update:
  1. Iterate over visible rows and columns from VtNetCore's buffer
  2. Draw background rectangle for each cell (or run of same-background cells for performance)
  3. Draw text using FormattedText or GlyphRun for each run of same-styled characters
  4. Draw cursor overlay
- Trigger re-render on DataReceived event (use Dispatcher.InvokeAsync for thread safety)
```

**Performance tips:**
- Batch cells with identical formatting into single draw calls (draw runs, not individual chars)
- Only re-render dirty lines if VtNetCore exposes dirty tracking, otherwise re-render all visible lines
- Use `CompositionTarget.Rendering` or a `DispatcherTimer` to throttle rendering to ~60fps max
- Consider `WriteableBitmap` if DrawingVisual is too slow for large terminals

### Step 3: Handle Keyboard Input

```
File: Controls/Terminal/TerminalInputHandler.cs
```

**Responsibilities:**
- Capture `PreviewKeyDown`, `PreviewTextInput`, and `TextInput` events on the terminal control
- Translate WPF key events to VT100/xterm escape sequences
- Handle special keys: arrows, Home, End, PgUp, PgDn, Insert, Delete, F1-F12, Tab, Escape, Backspace, Enter
- Handle modifier combinations: Ctrl+C, Ctrl+V (paste into terminal), Ctrl+A, Ctrl+L, etc.
- Handle Ctrl+key sequences (Ctrl+A = 0x01, Ctrl+C = 0x03, etc.)
- Support paste via Ctrl+Shift+V or Ctrl+V (read from clipboard, write to ShellStream)

**Key mapping reference:**
```
Arrow Up    → \x1B[A  (or \x1BOA in application mode)
Arrow Down  → \x1B[B
Arrow Right → \x1B[C
Arrow Left  → \x1B[D
Home        → \x1B[H  (or \x1B[1~)
End         → \x1B[F  (or \x1B[4~)
Insert      → \x1B[2~
Delete      → \x1B[3~
PgUp        → \x1B[5~
PgDn        → \x1B[6~
F1          → \x1BOP
F2          → \x1BOQ
F3          → \x1BOR
F4          → \x1BOS
F5-F12      → \x1B[15~ through \x1B[24~
Backspace   → \x7F (or \x08)
Tab         → \x09
Enter       → \x0D
Escape      → \x1B
```

**Important:** Set `Focusable = true` on the terminal control and handle focus properly. The control must receive keyboard focus to capture input.

### Step 4: Create the UserControl (XAML)

```
File: Controls/Terminal/SshTerminalControl.xaml / .xaml.cs
```

**XAML structure:**
```xml
<UserControl>
    <Grid>
        <Grid.RowDefinitions>
            <RowDefinition Height="*" />           <!-- Terminal area -->
            <RowDefinition Height="Auto" />        <!-- Optional status bar -->
        </Grid.RowDefinitions>

        <!-- Terminal renderer -->
        <Border Grid.Row="0" Background="#1E1E1E" ClipToBounds="True">
            <local:TerminalRenderer x:Name="Renderer" />
        </Border>

        <!-- Status bar (connection info, dimensions) -->
        <StatusBar Grid.Row="1">
            <TextBlock x:Name="StatusText" Text="Disconnected" />
            <TextBlock x:Name="DimensionsText" Text="80x24" />
        </StatusBar>
    </Grid>
</UserControl>
```

**Dependency Properties / Public API:**
```csharp
// Connection properties
public string Host { get; set; }
public int Port { get; set; } = 22;
public string Username { get; set; }
public string Password { get; set; }       // or SecureString
public string PrivateKeyPath { get; set; }

// Appearance
public string FontFamily { get; set; } = "Consolas";
public double FontSize { get; set; } = 14;
public Color BackgroundColor { get; set; }
public Color ForegroundColor { get; set; }

// Methods
Task ConnectAsync();
void Disconnect();
void SendText(string text);  // for programmatic input

// Events
event EventHandler Connected;
event EventHandler Disconnected;
event EventHandler<ErrorEventArgs> ErrorOccurred;
```

### Step 5: Handle Resize

When the WPF control resizes:
1. Recalculate columns and rows based on new control size and font metrics:
   ```
   columns = (int)(actualWidth / cellWidth)
   rows = (int)(actualHeight / cellHeight)
   ```
2. Call `terminal.ResizeView(columns, rows)` on VtNetCore
3. Call `stream.SendWindowChangeRequest(columns, rows, 0, 0)` on SSH.NET
4. Trigger a full re-render

Debounce resize events (e.g., 100ms delay) to avoid flooding the SSH server with resize requests during live resizing.

### Step 6: Color Support

Implement the full terminal color palette:

```
Colors 0-7:    Standard ANSI (Black, Red, Green, Yellow, Blue, Magenta, Cyan, White)
Colors 8-15:   Bright ANSI variants
Colors 16-231: 6×6×6 color cube (index = 16 + 36r + 6g + b, each 0-5)
Colors 232-255: Grayscale ramp (24 shades)
True color:    RGB values passed directly from VtNetCore attributes
```

Use a standard color scheme (e.g., One Dark, Solarized, VS Code Dark) as the default ANSI color mapping.

### Step 7: Mouse Support (Optional but Recommended)

If the remote application requests mouse tracking (e.g., tmux, vim, mc):
- VtNetCore will indicate mouse mode via terminal state
- Capture `MouseDown`, `MouseUp`, `MouseMove`, `MouseWheel` on the renderer
- Translate pixel coordinates to cell coordinates
- Send appropriate escape sequences:
  ```
  Button press:   \x1B[M{button}{col+33}{row+33}
  Button release: \x1B[M#{col+33}{row+33}
  Scroll up:      \x1B[M`{col+33}{row+33}
  Scroll down:    \x1B[Ma{col+33}{row+33}
  ```

### Step 8: Scrollback Buffer

- VtNetCore maintains a scrollback buffer
- Implement scroll with mouse wheel (when not in mouse mode) or scrollbar
- Track scroll offset and render from `buffer[scrollOffset]` to `buffer[scrollOffset + visibleRows]`
- Auto-scroll to bottom on new output (unless user has scrolled up)

## Testing Checklist

- [ ] Connect with password authentication
- [ ] Connect with private key authentication
- [ ] Basic shell interaction (ls, cd, cat, echo)
- [ ] Colors render correctly (run `colortest` or print ANSI escapes)
- [ ] Arrow keys work in bash and in editors (vim, nano)
- [ ] Ctrl+C interrupts running process
- [ ] Ctrl+V or Ctrl+Shift+V pastes clipboard content
- [ ] Tab completion works
- [ ] Terminal resize works (check with `stty size` or `tput cols`/`tput lines`)
- [ ] Interactive programs work: top, htop, vim, nano, tmux, mc
- [ ] UTF-8 characters render correctly
- [ ] Connection loss is handled gracefully (show error, allow reconnect)
- [ ] Multiple terminal instances can run simultaneously
- [ ] Scrollback buffer works (scroll up to see history)
- [ ] Mouse selection + copy to clipboard works
- [ ] No memory leaks on connect/disconnect cycles

## Error Handling

- Wrap `SshClient.Connect()` in try-catch for `SshAuthenticationException`, `SocketException`, `SshConnectionException`
- Handle `ShellStream` read errors (connection dropped)
- Implement auto-reconnect option with exponential backoff
- Show meaningful error messages in the status bar or overlay
- Dispose all resources properly (`SshClient`, `ShellStream`, background threads)

## Thread Safety

- SSH read loop runs on a background thread
- All UI updates (re-render, status bar) must use `Dispatcher.InvokeAsync`
- VtNetCore terminal model access should be synchronized if read loop and renderer run on different threads (use a lock or process on UI thread)
- Recommended pattern: read SSH data on background thread → `Dispatcher.InvokeAsync` to feed into VtNetCore + trigger render on UI thread

## Project Structure

```
Controls/
  Terminal/
    SshTerminalControl.xaml          # UserControl XAML
    SshTerminalControl.xaml.cs       # UserControl code-behind
    TerminalSession.cs               # SSH.NET + VtNetCore bridge
    TerminalRenderer.cs              # WPF rendering of character grid
    TerminalInputHandler.cs          # Keyboard/mouse → escape sequences
    TerminalColorScheme.cs           # ANSI color palette definitions
    TerminalOptions.cs               # Configuration record/class
```

## Notes

- **Do NOT use WebView2, xterm.js, or any browser-based terminal.** The goal is a fully native WPF control.
- **Do NOT embed PuTTY or any external process.** Everything must run in-process.
- Use `xterm-256color` as the terminal type for best compatibility.
- The control must be self-contained and reusable — it should work by dropping it into any WPF window and setting connection properties.
- Prefer async/await patterns where possible. The UI must never freeze during connection or data transfer.
