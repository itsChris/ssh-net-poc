# FEAT-011: Keyboard Input Handling

## Metadata

| Attribute | Value |
|-----------|-------|
| **Feature ID** | FEAT-011 |
| **Title** | Keyboard Input Handling |
| **Category** | MVP |
| **Priority** | P0 (Critical) |
| **PRD Sections** | §6 F-005 |
| **Depends On** | FEAT-005 (SSH Connection — provides ShellStream for writing) |
| **Dependents** | FEAT-013 (UserControl Assembly) |
| **Estimated Complexity** | M (3-5 days) |

---

## 1. Overview

### 1.1 Purpose
Translate WPF keyboard events into VT100/xterm escape sequences and write them to the SSH ShellStream. This enables the user to interact with the remote shell — typing commands, using arrow keys, Ctrl shortcuts, function keys, and pasting from clipboard.

### 1.2 Scope
**In Scope:**
- `TerminalInputHandler` class that processes WPF key events
- Mapping all printable characters to UTF-8 bytes
- Mapping special keys (arrows, Home, End, PgUp, PgDn, Insert, Delete, F1-F12, Tab, Escape, Backspace, Enter) to VT escape sequences
- Application cursor mode variants (DECCKM) for arrow keys
- Ctrl+key sequences (Ctrl+A=0x01 through Ctrl+Z=0x1A)
- Clipboard paste via Ctrl+V and Ctrl+Shift+V
- Writing translated bytes to ShellStream

**Out of Scope:**
- Mouse input (FEAT-101)
- Focus management (FEAT-013)
- Text selection keyboard shortcuts (FEAT-019)

### 1.3 Key Decisions
- Use `PreviewKeyDown` for special keys (arrows, function keys, etc.) and `PreviewTextInput` for printable characters
- Ctrl+V intercepts WPF's default paste behavior and writes clipboard text to ShellStream instead
- Application mode for arrow keys is determined by querying VtNetCore's terminal state (`DECCKM` mode)

### 1.4 Assumptions
> [!NOTE]
> **Implementation Assumptions:** The following choices are NOT specified in the PRD:
> - [ASSUMPTION] Backspace sends `\x7F` (DEL) by default, not `\x08` (BS). Most modern terminals expect DEL. PRD lists both.
> - [ASSUMPTION] Ctrl+V always pastes (even without Shift). The PRD mentions both Ctrl+V and Ctrl+Shift+V; we support both.
> - [ASSUMPTION] Pasted text is sent character-by-character with no throttling. For very large pastes, a small delay between chunks may be needed (not implemented in MVP).

---

## 2. User Stories & Acceptance Criteria

### US-011-01: Basic Typing
**As a** user
**I want to** type characters and see them appear in the terminal
**So that** I can enter commands

**Acceptance Criteria:**
- [ ] AC1: Printable ASCII characters (a-z, 0-9, symbols) are sent to ShellStream
- [ ] AC2: Characters appear in the terminal after the remote shell echoes them
- [ ] AC3: Typing speed feels instant (no perceptible delay)

### US-011-02: Special Keys
**As a** user
**I want to** use arrow keys, Home, End, PgUp, PgDn, and function keys
**So that** I can navigate in bash, vim, and other programs

**Acceptance Criteria:**
- [ ] AC1: Arrow keys navigate command history in bash (up/down) and cursor (left/right)
- [ ] AC2: Arrow keys work correctly in vim (hjkl alternatives)
- [ ] AC3: Home/End move to start/end of line in bash
- [ ] AC4: F1-F12 send correct escape sequences
- [ ] AC5: Tab triggers shell completion

### US-011-03: Ctrl+Key Shortcuts
**As a** user
**I want to** use Ctrl+C, Ctrl+D, Ctrl+Z, and other Ctrl sequences
**So that** I can interrupt processes and send signals

**Acceptance Criteria:**
- [ ] AC1: Ctrl+C sends `0x03` (interrupt/SIGINT)
- [ ] AC2: Ctrl+D sends `0x04` (EOF)
- [ ] AC3: Ctrl+Z sends `0x1A` (SIGTSTP/suspend)
- [ ] AC4: Ctrl+L sends `0x0C` (clear screen)
- [ ] AC5: Ctrl+A sends `0x01` (beginning of line in bash)

### US-011-04: Clipboard Paste
**As a** user
**I want to** paste text from my clipboard into the terminal
**So that** I can quickly enter commands or text

**Acceptance Criteria:**
- [ ] AC1: Ctrl+V pastes clipboard content into the terminal
- [ ] AC2: Ctrl+Shift+V also pastes clipboard content
- [ ] AC3: Multi-line paste works correctly
- [ ] AC4: Paste does not freeze the UI

---

## 3. Functional Requirements

| Req ID | Requirement | Priority | PRD Ref |
|--------|-------------|----------|---------|
| FR-011-01 | Capture `PreviewKeyDown` for special keys | Must | §6 F-005 |
| FR-011-02 | Capture `PreviewTextInput` for printable characters | Must | §6 F-005 |
| FR-011-03 | Map arrow keys to `\x1B[A/B/C/D` (normal) or `\x1BOA/B/C/D` (application mode) | Must | §6 F-005 |
| FR-011-04 | Map Home to `\x1B[H`, End to `\x1B[F` | Must | §6 F-005 |
| FR-011-05 | Map Insert to `\x1B[2~`, Delete to `\x1B[3~` | Must | §6 F-005 |
| FR-011-06 | Map PgUp to `\x1B[5~`, PgDn to `\x1B[6~` | Must | §6 F-005 |
| FR-011-07 | Map F1-F4 to `\x1BOP` through `\x1BOS` | Must | §6 F-005 |
| FR-011-08 | Map F5-F12 to `\x1B[15~` through `\x1B[24~` | Must | §6 F-005 |
| FR-011-09 | Map Backspace to `\x7F` | Must | §6 F-005 |
| FR-011-10 | Map Tab to `\x09` | Must | §6 F-005 |
| FR-011-11 | Map Enter to `\x0D` | Must | §6 F-005 |
| FR-011-12 | Map Escape to `\x1B` | Must | §6 F-005 |
| FR-011-13 | Map Ctrl+A through Ctrl+Z to `0x01` through `0x1A` | Must | §6 F-005 |
| FR-011-14 | Intercept Ctrl+V and Ctrl+Shift+V for clipboard paste | Must | §6 F-005 |
| FR-011-15 | Write translated bytes to ShellStream | Must | §6 F-005 |
| FR-011-16 | Query VtNetCore DECCKM mode for arrow key application mode | Should | §6 F-005 |
| FR-011-17 | Mark handled key events as `e.Handled = true` to prevent WPF default behavior | Must | — |

---

## 4. Data Model

### 4.1 Entities

#### TerminalInputHandler
```csharp
public class TerminalInputHandler
{
    private readonly TerminalSession _session;

    public TerminalInputHandler(TerminalSession session);

    public void HandleKeyDown(object sender, KeyEventArgs e);
    public void HandleTextInput(object sender, TextCompositionEventArgs e);

    private void WriteToStream(string data);
    private void WriteToStream(byte[] data);
    private bool IsApplicationCursorMode();
    private void PasteFromClipboard();
}
```

### 4.2 Key Mapping Table

| Key | Normal Mode | Application Mode |
|-----|-------------|------------------|
| Up | `\x1B[A` | `\x1BOA` |
| Down | `\x1B[B` | `\x1BOB` |
| Right | `\x1B[C` | `\x1BOC` |
| Left | `\x1B[D` | `\x1BOD` |
| Home | `\x1B[H` | — |
| End | `\x1B[F` | — |
| Insert | `\x1B[2~` | — |
| Delete | `\x1B[3~` | — |
| PgUp | `\x1B[5~` | — |
| PgDn | `\x1B[6~` | — |
| F1 | `\x1BOP` | — |
| F2 | `\x1BOQ` | — |
| F3 | `\x1BOR` | — |
| F4 | `\x1BOS` | — |
| F5 | `\x1B[15~` | — |
| F6 | `\x1B[17~` | — |
| F7 | `\x1B[18~` | — |
| F8 | `\x1B[19~` | — |
| F9 | `\x1B[20~` | — |
| F10 | `\x1B[21~` | — |
| F11 | `\x1B[23~` | — |
| F12 | `\x1B[24~` | — |
| Backspace | `\x7F` | — |
| Tab | `\x09` | — |
| Enter | `\x0D` | — |
| Escape | `\x1B` | — |

---

## 5. API Specification

N/A — internal class; wired up in FEAT-013.

---

## 6. UI Components

N/A — input processing only.

---

## 7. Validation Rules

N/A — keys are mapped; invalid keys are ignored (not handled).

---

## 8. Error Handling

### 8.1 Error Scenarios

| Scenario | Trigger | Response | Log Level |
|----------|---------|----------|-----------|
| ShellStream not available | Write when disconnected | Ignore silently (no crash) | Debug |
| Clipboard empty | Ctrl+V with empty clipboard | Do nothing | Debug |
| Clipboard access error | Clipboard locked by another app | Ignore, log warning | Warn |

### 8.2 Edge Cases

| Case | Detection | Handling |
|------|-----------|----------|
| Key repeat (held down) | Multiple KeyDown events | Process each event normally |
| IME input (CJK) | TextCompositionEventArgs with multi-char | Send full composition string |
| Alt+key combinations | Alt modifier detected | Do not send to terminal (let WPF handle for menu access etc.) |

---

## 9. Security

### 9.1 Input Sanitization
- Clipboard text is sent as-is to the ShellStream (the remote shell handles parsing)
- No local command injection risk — all text goes through SSH to the remote system

---

## 10. Testing

### 10.1 Unit Tests

| Test ID | Case | Input | Expected | Mocks |
|---------|------|-------|----------|-------|
| UT-011-01 | Arrow Up (normal mode) | Key.Up | `\x1B[A` written to stream | Mock ShellStream, Mock DECCKM=off |
| UT-011-02 | Arrow Up (app mode) | Key.Up, DECCKM=on | `\x1BOA` written to stream | Mock ShellStream, Mock DECCKM=on |
| UT-011-03 | Ctrl+C | Ctrl+Key.C | `0x03` written to stream | Mock ShellStream |
| UT-011-04 | Printable char | TextInput "a" | `a` written to stream | Mock ShellStream |
| UT-011-05 | Enter key | Key.Enter | `\x0D` written to stream | Mock ShellStream |
| UT-011-06 | F5 | Key.F5 | `\x1B[15~` written to stream | Mock ShellStream |
| UT-011-07 | Backspace | Key.Back | `\x7F` written to stream | Mock ShellStream |
| UT-011-08 | Tab | Key.Tab | `\x09` written to stream | Mock ShellStream |
| UT-011-09 | Ctrl+V paste | Ctrl+Key.V, clipboard="test" | "test" written to stream | Mock ShellStream, Mock Clipboard |
| UT-011-10 | Disconnected write | Any key, session disconnected | No exception thrown | Mock disconnected session |

### 10.2 Integration Tests

| Test ID | Case | Setup | Steps | Expected |
|---------|------|-------|-------|----------|
| IT-011-01 | Type ls command | Connected session | Type "ls" + Enter | `ls` + `\x0D` sent; output appears |
| IT-011-02 | Arrow keys in bash | Connected session | Press Up arrow | Previous command recalled |
| IT-011-03 | Ctrl+C interrupts | Connected, run `sleep 100` | Press Ctrl+C | Process interrupted, prompt returns |
| IT-011-04 | Tab completion | Connected session | Type partial command + Tab | Completion appears |
| IT-011-05 | Vim navigation | Connected, vim open | Press arrow keys | Cursor moves in vim |

---

## 11. Implementation Notes

### 11.1 Approach
1. Create `TerminalInputHandler.cs` in `Controls/Terminal/`
2. Constructor takes `TerminalSession` reference
3. `HandleKeyDown`: switch on `e.Key`, check modifiers, map to escape sequence, write to stream, set `e.Handled = true`
4. `HandleTextInput`: encode `e.Text` as UTF-8 bytes, write to stream, set `e.Handled = true`
5. For Ctrl+V: read `Clipboard.GetText()`, encode, write to stream
6. For application mode: check `_session.Terminal` cursor mode state

### 11.2 Code Structure
```
Controls/Terminal/
  TerminalInputHandler.cs
```

### 11.3 Event Wiring (done in FEAT-013)
```csharp
// In SshTerminalControl.xaml.cs
PreviewKeyDown += _inputHandler.HandleKeyDown;
PreviewTextInput += _inputHandler.HandleTextInput;
```

---

## 12. References

### PRD Sections
- §6 F-005: Keyboard Input Handling — complete key mapping table and requirements

### Related Features
- FEAT-005: Provides ShellStream to write input bytes to
- FEAT-007: Provides VtNetCore terminal state for DECCKM mode query
- FEAT-013: Wires up event handlers on the UserControl
