# FEAT-013: UserControl Assembly

## Metadata

| Attribute | Value |
|-----------|-------|
| **Feature ID** | FEAT-013 |
| **Title** | UserControl Assembly (SshTerminalControl) |
| **Category** | MVP |
| **Priority** | P0 (Critical) |
| **PRD Sections** | §5 Architecture, §7 Public API |
| **Depends On** | FEAT-009 (Terminal Rendering), FEAT-011 (Keyboard Input) |
| **Dependents** | FEAT-015 (Terminal Resize), FEAT-101 (Mouse Support) |
| **Estimated Complexity** | M (3-5 days) |

---

## 1. Overview

### 1.1 Purpose
Assemble all terminal components into a single, self-contained WPF `UserControl` (`SshTerminalControl`) that consumers can drop into any WPF window. This control exposes the public API (dependency properties, methods, events) defined in the PRD, wires up all internal components, and manages their lifecycle.

### 1.2 Scope
**In Scope:**
- `SshTerminalControl.xaml` / `.xaml.cs` UserControl
- XAML layout: terminal renderer + status bar
- WPF Dependency Properties for all configurable settings (§7)
- Public methods: `ConnectAsync()`, `Disconnect()`, `SendText()`
- Public events: `Connected`, `Disconnected`, `ErrorOccurred`
- Wiring: TerminalSession ↔ TerminalRenderer ↔ TerminalInputHandler
- Focus management (`Focusable = true`, keyboard focus handling)
- Status bar showing connection state and terminal dimensions
- Integration into demo `MainWindow`

**Out of Scope:**
- Internal implementation of rendering (FEAT-009), input (FEAT-011), SSH (FEAT-005), emulation (FEAT-007)
- Resize logic (FEAT-015)
- Scrollback (FEAT-017)
- Text selection (FEAT-019)

### 1.3 Key Decisions
- The UserControl is the single public entry point for consumers. All other classes are internal.
- Dependency properties use WPF's standard property system for XAML bindability.
- `ConnectAsync` creates internal components, connects, and starts the data pipeline.

### 1.4 Assumptions
> [!NOTE]
> **Implementation Assumptions:** The following choices are NOT specified in the PRD:
> - [ASSUMPTION] Status bar text is simple — "Connected to {host}:{port}" or "Disconnected". PRD says "connection info, dimensions" without exact format.
> - [ASSUMPTION] The control takes keyboard focus automatically when clicked. PRD says `Focusable = true` but doesn't specify auto-focus behavior.

---

## 2. User Stories & Acceptance Criteria

### US-013-01: Drop-In Usage
**As a** WPF developer
**I want to** add `<local:SshTerminalControl />` to my XAML and set properties
**So that** I get a working SSH terminal with minimal code

**Acceptance Criteria:**
- [ ] AC1: Control renders in XAML designer (dark background, status bar)
- [ ] AC2: Setting `Host`, `Port`, `Username`, `Password` via XAML or code-behind works
- [ ] AC3: Calling `ConnectAsync()` establishes connection and shows terminal output
- [ ] AC4: Calling `Disconnect()` cleans up and shows "Disconnected" in status bar

### US-013-02: Public Events
**As a** WPF developer
**I want to** subscribe to connection events
**So that** I can react to connection state changes in my application

**Acceptance Criteria:**
- [ ] AC1: `Connected` event fires after successful SSH connection
- [ ] AC2: `Disconnected` event fires when connection is closed or lost
- [ ] AC3: `ErrorOccurred` event fires with exception details on errors

### US-013-03: Keyboard Focus
**As a** user
**I want to** click the terminal control and start typing
**So that** keyboard input flows to the remote shell

**Acceptance Criteria:**
- [ ] AC1: Clicking the terminal area gives it keyboard focus
- [ ] AC2: Once focused, all keystrokes are captured by the terminal
- [ ] AC3: Tab key is captured (does not move focus to next WPF control)

### US-013-04: Multiple Instances
**As a** WPF developer
**I want to** place multiple `SshTerminalControl` instances in my window
**So that** I can have multiple SSH sessions open simultaneously

**Acceptance Criteria:**
- [ ] AC1: Two or more controls can connect to different servers independently
- [ ] AC2: Each control maintains its own session, renderer, and input handler
- [ ] AC3: Focus switches correctly between instances

---

## 3. Functional Requirements

| Req ID | Requirement | Priority | PRD Ref |
|--------|-------------|----------|---------|
| FR-013-01 | Create `SshTerminalControl` UserControl with XAML layout | Must | §5 |
| FR-013-02 | XAML contains `TerminalRenderer` and `StatusBar` with connection/dimensions text | Must | §5 |
| FR-013-03 | Expose `Host` dependency property (string) | Must | §7 |
| FR-013-04 | Expose `Port` dependency property (int, default 22) | Must | §7 |
| FR-013-05 | Expose `Username` dependency property (string) | Must | §7 |
| FR-013-06 | Expose `Password` dependency property (string) | Must | §7 |
| FR-013-07 | Expose `PrivateKeyPath` dependency property (string) | Must | §7 |
| FR-013-08 | Expose `FontFamily` dependency property (string, default "Consolas") | Must | §7 |
| FR-013-09 | Expose `TerminalFontSize` dependency property (double, default 14) | Must | §7 |
| FR-013-10 | Expose `TerminalBackground` dependency property (Color, default #1E1E1E) | Must | §7 |
| FR-013-11 | Expose `TerminalForeground` dependency property (Color, default #CCCCCC) | Must | §7 |
| FR-013-12 | Implement `ConnectAsync()` method | Must | §7 |
| FR-013-13 | Implement `Disconnect()` method | Must | §7 |
| FR-013-14 | Implement `SendText(string text)` method | Must | §7 |
| FR-013-15 | Expose `Connected`, `Disconnected`, `ErrorOccurred` events | Must | §7 |
| FR-013-16 | Set `Focusable = true` and handle `GotFocus` / click-to-focus | Must | §6 F-005 |
| FR-013-17 | Wire `PreviewKeyDown` and `PreviewTextInput` to `TerminalInputHandler` | Must | — |
| FR-013-18 | Wire `TerminalSession.TerminalUpdated` to `TerminalRenderer.InvalidateTerminal` | Must | — |
| FR-013-19 | Update status bar text on connection state changes | Must | §5 |
| FR-013-20 | Each instance creates its own `TerminalSession`, `TerminalRenderer`, `TerminalInputHandler` | Must | §12 |

---

## 4. Data Model

N/A — composition layer; no new data entities.

---

## 5. API Specification

### 5.1 Public API Summary

#### Dependency Properties

| Property | Type | Default | DP Name |
|----------|------|---------|---------|
| Host | string | null | HostProperty |
| Port | int | 22 | PortProperty |
| Username | string | null | UsernameProperty |
| Password | string | null | PasswordProperty |
| PrivateKeyPath | string | null | PrivateKeyPathProperty |
| FontFamily | string | "Consolas" | FontFamilyProperty |
| TerminalFontSize | double | 14 | TerminalFontSizeProperty |
| TerminalBackground | Color | #1E1E1E | TerminalBackgroundProperty |
| TerminalForeground | Color | #CCCCCC | TerminalForegroundProperty |

#### Methods

| Method | Signature | Description |
|--------|-----------|-------------|
| ConnectAsync | `Task ConnectAsync()` | Build TerminalOptions from DPs, create session, connect, start pipeline |
| Disconnect | `void Disconnect()` | Stop session, dispose resources, update status |
| SendText | `void SendText(string text)` | Write text to ShellStream (programmatic input) |

#### Events

| Event | Signature |
|-------|-----------|
| Connected | `event EventHandler Connected` |
| Disconnected | `event EventHandler Disconnected` |
| ErrorOccurred | `event EventHandler<Exception> ErrorOccurred` |

---

## 6. UI Components

### 6.1 SshTerminalControl Layout

```
┌─────────────────────────────────────────┐
│                                         │
│  TerminalRenderer (fills all space)     │
│  Background: #1E1E1E                    │
│  ClipToBounds: True                     │
│                                         │
│                                         │
│                                         │
├─────────────────────────────────────────┤
│  StatusBar                              │
│  [Connected to host:22]     [120x40]    │
└─────────────────────────────────────────┘
```

### 6.2 XAML Structure
```xml
<UserControl x:Class="SshTerminalPoc.Controls.Terminal.SshTerminalControl"
             Focusable="True">
    <Grid>
        <Grid.RowDefinitions>
            <RowDefinition Height="*" />
            <RowDefinition Height="Auto" />
        </Grid.RowDefinitions>

        <Border Grid.Row="0" Background="#1E1E1E" ClipToBounds="True">
            <local:TerminalRenderer x:Name="Renderer" />
        </Border>

        <StatusBar Grid.Row="1">
            <StatusBarItem>
                <TextBlock x:Name="StatusText" Text="Disconnected" />
            </StatusBarItem>
            <StatusBarItem HorizontalAlignment="Right">
                <TextBlock x:Name="DimensionsText" Text="80x24" />
            </StatusBarItem>
        </StatusBar>
    </Grid>
</UserControl>
```

---

## 7. Validation Rules

Validation of connection properties is delegated to FEAT-005 (`TerminalSession.ConnectAsync`).

---

## 8. Error Handling

### 8.1 Error Scenarios

| Scenario | Trigger | Response | User Message |
|----------|---------|----------|--------------|
| ConnectAsync fails | SSH exception | Raise `ErrorOccurred`, update status bar | Status: "Connection failed: {message}" |
| Already connected | ConnectAsync called twice | Disconnect first, then reconnect | — |
| Not connected | Disconnect called when not connected | No-op | — |
| SendText when disconnected | SendText called without connection | Ignore silently | — |

---

## 9. Security

### 9.1 Data Protection
- Password dependency property is `string` (not displayed in any UI element)
- Consider: consumers should use `SecureString` or vault integration for production use

---

## 10. Testing

### 10.1 Integration Tests

| Test ID | Case | Setup | Steps | Expected |
|---------|------|-------|-------|----------|
| IT-013-01 | End-to-end connect | Add control to window, set props | Call ConnectAsync | Terminal shows shell prompt |
| IT-013-02 | Type and execute | Connected terminal | Type "echo hello" + Enter | "hello" appears in output |
| IT-013-03 | Disconnect | Connected terminal | Call Disconnect | Status shows "Disconnected" |
| IT-013-04 | Multiple instances | Two controls in one window | Connect both | Both work independently |
| IT-013-05 | Focus switching | Two controls | Click each | Active control receives keystrokes |
| IT-013-06 | SendText | Connected terminal | `SendText("ls\n")` | Directory listing appears |

---

## 11. Implementation Notes

### 11.1 Approach
1. Create `SshTerminalControl.xaml` with the layout above
2. Create `SshTerminalControl.xaml.cs`:
   - Register all dependency properties
   - `ConnectAsync`: build `TerminalOptions` from DPs → create `TerminalSession` + `TerminalColorScheme` + `TerminalInputHandler` → attach to renderer → connect → wire events → update status
   - `Disconnect`: session.Disconnect → update status
   - Wire `PreviewKeyDown` / `PreviewTextInput` to input handler
   - On `MouseLeftButtonDown`: `Focus()` to grab keyboard focus
3. Update demo `MainWindow.xaml` to host the control with test connection properties
4. Test end-to-end

### 11.2 Code Structure
```
Controls/Terminal/
  SshTerminalControl.xaml
  SshTerminalControl.xaml.cs
```

### 11.3 Wiring Diagram
```
ConnectAsync():
  1. TerminalOptions ← Dependency Properties
  2. TerminalSession = new(options)
  3. TerminalColorScheme = new()
  4. TerminalInputHandler = new(session)
  5. Renderer.Attach(session, colorScheme)
  6. PreviewKeyDown += inputHandler.HandleKeyDown
  7. PreviewTextInput += inputHandler.HandleTextInput
  8. session.Connected += → StatusText = "Connected to {host}:{port}"
  9. session.Disconnected += → StatusText = "Disconnected"
  10. session.ErrorOccurred += → raise ErrorOccurred
  11. await session.ConnectAsync()
```

---

## 12. References

### PRD Sections
- §5: Architecture — component wiring diagram
- §7: Public API — dependency properties, methods, events

### Related Features
- FEAT-005: TerminalSession (SSH connection)
- FEAT-007: TerminalSession (VtNetCore emulation)
- FEAT-009: TerminalRenderer (visual output)
- FEAT-011: TerminalInputHandler (keyboard input)
- FEAT-015: Extends this with resize handling
