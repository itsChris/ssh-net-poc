# FEAT-007: Terminal Emulation (VtNetCore Integration)

## Metadata

| Attribute | Value |
|-----------|-------|
| **Feature ID** | FEAT-007 |
| **Title** | Terminal Emulation (VtNetCore Integration) |
| **Category** | MVP |
| **Priority** | P0 (Critical) |
| **PRD Sections** | §6 F-002, §8 Threading Model |
| **Depends On** | FEAT-005 (SSH Connection — provides DataReceived event and ShellStream) |
| **Dependents** | FEAT-009 (Terminal Rendering) |
| **Estimated Complexity** | M (3-5 days) |

---

## 1. Overview

### 1.1 Purpose
Integrate VtNetCore's `VirtualTerminalController` into `TerminalSession` to parse incoming SSH data into a structured character grid with attributes (colors, bold, italic, underline, cursor position). This provides the terminal model that the renderer (FEAT-009) draws from.

### 1.2 Scope
**In Scope:**
- `VirtualTerminalController` and `DataConsumer` creation and lifecycle
- Feeding SSH data (from FEAT-005's `DataReceived` event) into VtNetCore via `DataConsumer.Push`
- Exposing terminal state: character buffer (lines of `TerminalCharacter`), cursor position, terminal dimensions
- Terminal resize via `ResizeView(columns, rows)`
- Raising a `TerminalUpdated` event after data processing (for the renderer to trigger re-draw)
- UTF-8 encoding of incoming data
- Thread-safe access pattern: process data on UI thread via `Dispatcher.InvokeAsync`

**Out of Scope:**
- SSH connection management (FEAT-005)
- Rendering the character grid (FEAT-009)
- Keyboard input / writing to ShellStream (FEAT-011)

### 1.3 Key Decisions
- VtNetCore model is accessed exclusively on the UI thread to avoid synchronization issues
- The `DataReceived` handler marshals to the UI thread before calling `DataConsumer.Push`
- `TerminalUpdated` event fires on the UI thread after each data push, allowing the renderer to re-draw synchronously

### 1.4 Assumptions
> [!NOTE]
> **Implementation Assumptions:** The following choices are NOT specified in the PRD:
> - [ASSUMPTION] VtNetCore's `VirtualTerminalController` is created with default settings. The PRD does not specify custom VtNetCore configuration.
> - [ASSUMPTION] Data from SSH is UTF-8 encoded. The PRD specifies UTF-8 support but doesn't discuss other encodings.
> - [ASSUMPTION] Initial terminal dimensions are 80x24 (standard default). Changed on first resize event from the renderer.

---

## 2. User Stories & Acceptance Criteria

### US-007-01: Parse SSH Data into Terminal Model
**As a** terminal renderer
**I want to** access a structured character grid with attributes
**So that** I can draw the terminal screen correctly

**Acceptance Criteria:**
- [ ] AC1: After SSH data is received, `VirtualTerminalController` contains the parsed characters
- [ ] AC2: Each character has correct foreground/background color, bold, italic, underline attributes
- [ ] AC3: Cursor position is updated after each data push
- [ ] AC4: `TerminalUpdated` event fires on the UI thread after processing

### US-007-02: Terminal Resize
**As a** terminal control
**I want to** update the terminal model dimensions when the control resizes
**So that** the remote shell knows the new terminal size

**Acceptance Criteria:**
- [ ] AC1: `ResizeView(columns, rows)` updates VtNetCore's internal dimensions
- [ ] AC2: Character buffer reflects the new dimensions after resize

### US-007-03: UTF-8 Support
**As a** user
**I want to** see UTF-8 characters rendered correctly
**So that** I can work with international text and special characters

**Acceptance Criteria:**
- [ ] AC1: Multi-byte UTF-8 characters (e.g., emoji, CJK) appear in the character grid
- [ ] AC2: No garbled or missing characters for standard UTF-8 content

---

## 3. Functional Requirements

| Req ID | Requirement | Priority | PRD Ref |
|--------|-------------|----------|---------|
| FR-007-01 | Create `VirtualTerminalController` and `DataConsumer` on initialization | Must | §6 F-002 |
| FR-007-02 | Subscribe to `TerminalSession.DataReceived` and feed data via `DataConsumer.Push` | Must | §6 F-002 |
| FR-007-03 | Marshal data processing to UI thread via `Dispatcher.InvokeAsync` | Must | §8 |
| FR-007-04 | Expose terminal line access: `GetVisualLine(row)` returning `TerminalCharacter[]` | Must | §6 F-002 |
| FR-007-05 | Expose cursor position (row, column) | Must | §6 F-002 |
| FR-007-06 | Expose current terminal dimensions (columns, rows) | Must | §6 F-002 |
| FR-007-07 | Implement `ResizeView(columns, rows)` on VtNetCore controller | Must | §6 F-002 |
| FR-007-08 | Raise `TerminalUpdated` event after each data push | Must | — |
| FR-007-09 | Support full VtNetCore attribute set: bold, italic, underline, foreground, background | Must | §6 F-002 |
| FR-007-10 | Handle UTF-8 encoded data correctly | Must | §6 F-002 |

---

## 4. Data Model

### 4.1 Entities

#### TerminalSession (VtNetCore portion — extends FEAT-005)
```csharp
// Added to TerminalSession from FEAT-005
public class TerminalSession : IDisposable
{
    // From FEAT-005: SshClient, ShellStream, read loop...

    // VtNetCore
    private VirtualTerminalController _terminal;
    private DataConsumer _dataConsumer;
    private Dispatcher _dispatcher;

    // Terminal state access
    public VirtualTerminalController Terminal => _terminal;
    public int Columns { get; private set; } = 80;
    public int Rows { get; private set; } = 24;
    public int CursorRow => _terminal.CursorState.CurrentRow;
    public int CursorColumn => _terminal.CursorState.CurrentColumn;

    // Events
    public event EventHandler TerminalUpdated;

    public void ResizeTerminal(int columns, int rows);
}
```

### 4.2 VtNetCore Data Structures (from library)

#### TerminalCharacter (VtNetCore)
| Property | Type | Description |
|----------|------|-------------|
| Char | char | The character at this cell |
| Attributes | TerminalAttribute | Bold, italic, underline flags |
| ForegroundColor | TerminalColor | Foreground color (index or RGB) |
| BackgroundColor | TerminalColor | Background color (index or RGB) |

---

## 5. API Specification

N/A — internal class; exposed through FEAT-013 (UserControl).

---

## 6. UI Components

N/A — model layer only.

---

## 7. Validation Rules

### 7.1 Field Validations

| Field | Rule | Error Message |
|-------|------|---------------|
| columns (ResizeTerminal) | > 0 | "Columns must be positive" |
| rows (ResizeTerminal) | > 0 | "Rows must be positive" |

---

## 8. Error Handling

### 8.1 Error Scenarios

| Scenario | Trigger | Response | Log Level |
|----------|---------|----------|-----------|
| VtNetCore parse error | Malformed escape sequence | VtNetCore handles internally; no crash | Warn |
| Null data received | Empty byte array from SSH | Skip processing | Debug |

### 8.2 Edge Cases

| Case | Detection | Handling |
|------|-----------|----------|
| Rapid data bursts | Many DataReceived events in quick succession | Dispatcher.InvokeAsync queues them; processed in order |
| Resize during data processing | Resize called while Push is running | Both run on UI thread — no race condition |
| Disconnected state | DataReceived after disconnect | Ignore; check `IsConnected` before processing |

---

## 9. Security

N/A — data is already decrypted by SSH.NET before reaching VtNetCore.

---

## 10. Testing

### 10.1 Unit Tests

| Test ID | Case | Input | Expected | Mocks |
|---------|------|-------|----------|-------|
| UT-007-01 | Push plain text | "Hello" as bytes | Character grid contains H,e,l,l,o | Mock Dispatcher |
| UT-007-02 | Push ANSI color | "\x1B[31mRed\x1B[0m" | Characters have red foreground | Mock Dispatcher |
| UT-007-03 | Push bold text | "\x1B[1mBold\x1B[0m" | Characters have bold attribute | Mock Dispatcher |
| UT-007-04 | Cursor movement | "\x1B[5;10H" | Cursor at row=4, col=9 (0-indexed) | Mock Dispatcher |
| UT-007-05 | Resize terminal | ResizeTerminal(120, 40) | Columns=120, Rows=40 | None |

### 10.2 Integration Tests

| Test ID | Case | Setup | Steps | Expected |
|---------|------|-------|-------|----------|
| IT-007-01 | End-to-end data flow | Connected session | Run `echo "test"` on remote | "test" appears in character grid |
| IT-007-02 | Color rendering data | Connected session | Run `ls --color` | Characters have color attributes set |
| IT-007-03 | UTF-8 characters | Connected session | `echo "日本語"` | Correct characters in grid |

---

## 11. Implementation Notes

### 11.1 Approach
1. Add VtNetCore fields to `TerminalSession` (extends FEAT-005)
2. Initialize `VirtualTerminalController` and `DataConsumer` in constructor
3. In `ConnectAsync`, after connection: subscribe to `DataReceived` (from FEAT-005's read loop)
4. In `DataReceived` handler: `Dispatcher.InvokeAsync(() => { _dataConsumer.Push(data); TerminalUpdated?.Invoke(...); })`
5. Implement `ResizeTerminal`: `_terminal.ResizeView(columns, rows)` + update stored dimensions
6. Expose `Terminal` property for renderer access

### 11.2 Code Structure
```
Controls/Terminal/
  TerminalSession.cs    (extended with VtNetCore integration)
```

### 11.3 Threading Pattern
```
Read Thread (FEAT-005):
  → DataReceived(byte[])
      → Dispatcher.InvokeAsync(() =>
          {
              _dataConsumer.Push(data);    // VtNetCore parses on UI thread
              TerminalUpdated?.Invoke();    // Renderer re-draws on UI thread
          })
```

---

## 12. References

### PRD Sections
- §6 F-002: Terminal Emulation — VtNetCore integration requirements
- §8: Threading Model — UI thread marshalling pattern

### Related Features
- FEAT-005: Provides `DataReceived` event and `ShellStream`
- FEAT-009: Subscribes to `TerminalUpdated` to trigger rendering
- FEAT-015: Calls `ResizeTerminal` when control resizes
