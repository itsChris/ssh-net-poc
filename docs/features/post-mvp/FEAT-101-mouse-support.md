# FEAT-101: Mouse Tracking Support

## Metadata

| Attribute | Value |
|-----------|-------|
| **Feature ID** | FEAT-101 |
| **Title** | Mouse Tracking Support |
| **Category** | Post-MVP |
| **Priority** | P2 (Medium) |
| **PRD Sections** | §6 F-009 |
| **Depends On** | FEAT-013 (UserControl Assembly — fully wired control required) |
| **Dependents** | — |
| **Estimated Complexity** | M (3-5 days) |

---

## 1. Overview

### 1.1 Purpose
Forward mouse events to remote applications that request mouse tracking (e.g., tmux, vim, mc, htop). When the remote application enables mouse mode via VT escape sequences, the terminal control translates WPF mouse events (clicks, releases, movement, scroll) into the corresponding X10/SGR mouse escape sequences and sends them to the SSH ShellStream.

### 1.2 Scope
**In Scope:**
- Detect mouse tracking mode from VtNetCore terminal state
- Capture `MouseDown`, `MouseUp`, `MouseMove`, `MouseWheel` on the renderer
- Translate pixel coordinates to cell coordinates
- Send X10 mouse escape sequences for button press, release, scroll
- Dual-mode behavior: mouse tracking ON → forward to remote app; mouse tracking OFF → use for text selection (FEAT-019) and scrollback (FEAT-017)

**Out of Scope:**
- SGR extended mouse mode (coordinates > 223) — post-post-MVP
- Mouse highlight tracking mode
- Text selection while mouse tracking is active

### 1.3 Key Decisions
- Mouse tracking is entirely controlled by the remote application. The terminal control only responds to mode changes detected in VtNetCore's state.
- When mouse tracking is disabled, mouse events are handled by FEAT-019 (text selection) and FEAT-017 (scrollback) as before.

### 1.4 Assumptions
> [!NOTE]
> **Implementation Assumptions:** The following choices are NOT specified in the PRD:
> - [ASSUMPTION] Only X10 normal tracking mode is implemented initially. PRD lists X10/SGR but SGR is deferred.
> - [ASSUMPTION] Column/row offsets use +33 encoding (standard X10). PRD shows this encoding in the examples.
> - [ASSUMPTION] Maximum reportable coordinate is 223 (256 - 33) due to X10 encoding limitation. SGR mode (no limit) is deferred.

---

## 2. User Stories & Acceptance Criteria

### US-101-01: Mouse Clicks in tmux/vim
**As a** user
**I want to** click in tmux panes or vim buffers and have the cursor move
**So that** I can interact with mouse-aware programs naturally

**Acceptance Criteria:**
- [ ] AC1: Clicking in a tmux pane switches to that pane
- [ ] AC2: Clicking in vim moves the cursor to the clicked position
- [ ] AC3: Mouse clicks are only forwarded when the remote app has enabled mouse mode

### US-101-02: Mouse Scroll in Interactive Apps
**As a** user
**I want to** scroll with the mouse wheel in tmux or less
**So that** I can navigate content in mouse-aware programs

**Acceptance Criteria:**
- [ ] AC1: Mouse wheel scrolls within tmux scroll buffer
- [ ] AC2: Mouse wheel navigates pages in `less` (when mouse mode enabled)
- [ ] AC3: When mouse mode is OFF, scroll falls back to local scrollback (FEAT-017)

### US-101-03: Mode Switching
**As a** user
**I want to** seamlessly switch between local selection and remote mouse tracking
**So that** text selection works in normal shell and mouse works in tmux

**Acceptance Criteria:**
- [ ] AC1: In normal bash prompt (no mouse mode): click-drag selects text (FEAT-019)
- [ ] AC2: After entering tmux (mouse mode ON): click-drag interacts with tmux
- [ ] AC3: After exiting tmux (mouse mode OFF): click-drag selects text again

---

## 3. Functional Requirements

| Req ID | Requirement | Priority | PRD Ref |
|--------|-------------|----------|---------|
| FR-101-01 | Query VtNetCore terminal state for mouse tracking mode | Must | §6 F-009 |
| FR-101-02 | Capture `MouseDown` event, translate to X10 press escape sequence | Must | §6 F-009 |
| FR-101-03 | Capture `MouseUp` event, translate to X10 release escape sequence | Must | §6 F-009 |
| FR-101-04 | Capture `MouseWheel` event, translate to X10 scroll escape sequences | Must | §6 F-009 |
| FR-101-05 | Translate pixel coordinates to cell coordinates (column, row) | Must | §6 F-009 |
| FR-101-06 | Encode cell coordinates with +33 offset (X10 encoding) | Must | §6 F-009 |
| FR-101-07 | When mouse mode OFF: do not forward events (let FEAT-019/017 handle) | Must | §6 F-009 |
| FR-101-08 | Write mouse escape sequences to ShellStream | Must | §6 F-009 |
| FR-101-09 | Support left, middle, right button identification | Should | §6 F-009 |

---

## 4. Data Model

### 4.1 X10 Mouse Escape Sequences

| Action | Sequence | Button Byte |
|--------|----------|-------------|
| Left button press | `\x1B[M` + (0+32) + (col+33) + (row+33) | `\x20` (space) |
| Middle button press | `\x1B[M` + (1+32) + (col+33) + (row+33) | `\x21` |
| Right button press | `\x1B[M` + (2+32) + (col+33) + (row+33) | `\x22` |
| Button release | `\x1B[M` + (3+32) + (col+33) + (row+33) | `\x23` |
| Scroll up | `\x1B[M` + (64+32) + (col+33) + (row+33) | `\x60` |
| Scroll down | `\x1B[M` + (65+32) + (col+33) + (row+33) | `\x61` |

### 4.2 Coordinate Encoding
```
encoded_col = (byte)(col + 33)  // 0-based column + 33
encoded_row = (byte)(row + 33)  // 0-based row + 33
// Max reportable: column/row 222 (255 - 33)
```

---

## 5. API Specification

N/A — internal behavior extending TerminalInputHandler / TerminalRenderer.

---

## 6. UI Components

N/A — no new visual elements. Mouse cursor remains the default arrow/I-beam.

---

## 7. Validation Rules

| Field | Rule | Handling |
|-------|------|---------|
| Cell column | 0 ≤ col ≤ 222 | Clamp to range |
| Cell row | 0 ≤ row ≤ 222 | Clamp to range |

---

## 8. Error Handling

### 8.1 Edge Cases

| Case | Detection | Handling |
|------|-----------|----------|
| Click outside terminal area | Pixel beyond renderer bounds | Clamp to nearest valid cell |
| Coordinate > 222 | Terminal wider/taller than 223 cells | Clamp to 222 (X10 limitation) |
| Mouse mode changes mid-drag | VtNetCore state changes during mouse press | Complete current action, apply new mode on next event |
| ShellStream disconnected | IsConnected = false | Ignore mouse events |

---

## 9. Security

N/A — mouse coordinates are non-sensitive data.

---

## 10. Testing

### 10.1 Unit Tests

| Test ID | Case | Input | Expected | Mocks |
|---------|------|-------|----------|-------|
| UT-101-01 | Left click encoding | col=5, row=10 | `\x1B[M\x20\x26\x2B` | Mock ShellStream |
| UT-101-02 | Release encoding | col=5, row=10 | `\x1B[M\x23\x26\x2B` | Mock ShellStream |
| UT-101-03 | Scroll up encoding | col=0, row=0 | `\x1B[M\x60\x21\x21` | Mock ShellStream |
| UT-101-04 | Scroll down encoding | col=0, row=0 | `\x1B[M\x61\x21\x21` | Mock ShellStream |
| UT-101-05 | Coordinate clamping | col=250 | Clamped to 222 | None |
| UT-101-06 | Mouse mode OFF | Click event, mode=off | No escape sequence sent | Mock VtNetCore state |
| UT-101-07 | Mouse mode ON | Click event, mode=on | Escape sequence sent | Mock VtNetCore state |

### 10.2 Integration Tests

| Test ID | Case | Setup | Steps | Expected |
|---------|------|-------|-------|----------|
| IT-101-01 | tmux pane click | Connected, tmux running (2 panes) | Click in second pane | Second pane becomes active |
| IT-101-02 | vim cursor click | Connected, vim open | Click at line 10, col 5 | Vim cursor moves to 10,5 |
| IT-101-03 | tmux scroll | Connected, tmux with scroll buffer | Mouse wheel up | tmux scrolls up |
| IT-101-04 | Mode switch | Normal shell | Enter tmux, click | Mouse forwarded; exit tmux, click-drag | Text selection works |

---

## 11. Implementation Notes

### 11.1 Approach
1. Add mouse mode detection: query `_session.Terminal` for mouse tracking state (VtNetCore exposes this)
2. In `TerminalRenderer` or `TerminalInputHandler`, handle mouse events:
   - Check if mouse tracking is enabled
   - If enabled: convert pixel → cell, encode X10 sequence, write to ShellStream
   - If disabled: let existing handlers (FEAT-019 selection, FEAT-017 scroll) process
3. Build X10 escape sequence helper method
4. Test with tmux and vim

### 11.2 Code Structure
```
Controls/Terminal/
  TerminalInputHandler.cs  (extended with mouse handling methods)
```

### 11.3 Integration Point
The mouse event handlers need to be wired in the UserControl (FEAT-013):
```csharp
Renderer.MouseLeftButtonDown += OnMouseEvent;
Renderer.MouseLeftButtonUp += OnMouseEvent;
Renderer.MouseMove += OnMouseEvent;
Renderer.MouseWheel += OnMouseEvent;
```

Each handler checks `IsMouseTrackingEnabled` to decide whether to forward to remote or handle locally.

---

## 12. References

### PRD Sections
- §6 F-009: Mouse Support — X10 encoding, coordinate translation, mode detection

### Related Features
- FEAT-009: Terminal Rendering — provides pixel→cell conversion utilities
- FEAT-013: UserControl Assembly — wires up mouse event handlers
- FEAT-017: Scrollback Buffer — handles scroll when mouse tracking is OFF
- FEAT-019: Text Selection — handles click-drag when mouse tracking is OFF
