# FEAT-015: Terminal Resize

## Metadata

| Attribute | Value |
|-----------|-------|
| **Feature ID** | FEAT-015 |
| **Title** | Terminal Resize |
| **Category** | MVP |
| **Priority** | P1 (High) |
| **PRD Sections** | §6 F-006 |
| **Depends On** | FEAT-013 (UserControl Assembly — provides the SizeChanged event context) |
| **Dependents** | — |
| **Estimated Complexity** | S (1-2 days) |

---

## 1. Overview

### 1.1 Purpose
Dynamically adjust the terminal dimensions (columns × rows) when the WPF control is resized. This involves recalculating dimensions from pixel size and font metrics, updating VtNetCore's internal model, notifying the SSH server via a window-change request, and triggering a full re-render.

### 1.2 Scope
**In Scope:**
- Handle `SizeChanged` event on the UserControl
- Recalculate columns and rows from `ActualWidth / CellWidth` and `ActualHeight / CellHeight`
- Call `TerminalSession.ResizeTerminal(columns, rows)` (VtNetCore)
- Call `TerminalSession.SendWindowChangeRequest(columns, rows)` (SSH)
- Debounce resize events (~100ms) to avoid flooding the SSH server
- Update status bar dimensions text
- Trigger full re-render

**Out of Scope:**
- Font metrics calculation (FEAT-009 provides `CellWidth`/`CellHeight`)
- VtNetCore ResizeView implementation (FEAT-007)
- SSH SendWindowChangeRequest implementation (FEAT-005)

### 1.3 Key Decisions
- Debounce using a `DispatcherTimer` reset on each `SizeChanged` — only the final size after 100ms of inactivity triggers the actual resize.
- Minimum terminal size is 1×1 (clamped).

### 1.4 Assumptions
> [!NOTE]
> **Implementation Assumptions:** The following choices are NOT specified in the PRD:
> - [ASSUMPTION] Debounce interval is 100ms. PRD says "e.g., 100ms delay" — we use exactly 100ms.
> - [ASSUMPTION] Minimum terminal dimensions are 1 column × 1 row. PRD doesn't specify a minimum.

---

## 2. User Stories & Acceptance Criteria

### US-015-01: Window Resize Updates Terminal
**As a** user
**I want to** resize the application window and have the terminal adapt
**So that** I can use more or fewer columns/rows as needed

**Acceptance Criteria:**
- [ ] AC1: Resizing the window changes the terminal dimensions
- [ ] AC2: `stty size` on the remote shell reports the new dimensions
- [ ] AC3: Status bar shows the updated dimensions (e.g., "120x40")
- [ ] AC4: Content re-renders correctly at the new size
- [ ] AC5: No rapid flickering during live resize (debounced)

---

## 3. Functional Requirements

| Req ID | Requirement | Priority | PRD Ref |
|--------|-------------|----------|---------|
| FR-015-01 | Subscribe to `SizeChanged` on the terminal area | Must | §6 F-006 |
| FR-015-02 | Calculate new columns = `(int)(ActualWidth / CellWidth)` | Must | §6 F-006 |
| FR-015-03 | Calculate new rows = `(int)(ActualHeight / CellHeight)` | Must | §6 F-006 |
| FR-015-04 | Clamp columns and rows to minimum of 1 | Must | — |
| FR-015-05 | Debounce resize events with ~100ms delay | Must | §6 F-006 |
| FR-015-06 | Call `TerminalSession.ResizeTerminal(columns, rows)` | Must | §6 F-006 |
| FR-015-07 | Call `TerminalSession.SendWindowChangeRequest(columns, rows)` | Must | §6 F-006 |
| FR-015-08 | Update `DimensionsText` in status bar | Must | §6 F-006 |
| FR-015-09 | Trigger full re-render after resize | Must | §6 F-006 |

---

## 4. Data Model

N/A — uses existing properties from FEAT-009 (CellWidth, CellHeight) and FEAT-007 (ResizeTerminal).

---

## 5. API Specification

N/A — internal behavior within the UserControl.

---

## 6. UI Components

### 6.1 Status Bar Update
The dimensions text in the status bar (from FEAT-013) is updated:
```
Before: "80x24"
After:  "120x40"  (after resize)
```

---

## 7. Validation Rules

| Field | Rule | Handling |
|-------|------|---------|
| columns | Must be ≥ 1 | Clamp to 1 |
| rows | Must be ≥ 1 | Clamp to 1 |

---

## 8. Error Handling

### 8.1 Edge Cases

| Case | Detection | Handling |
|------|-----------|----------|
| Control too small for even 1 cell | `ActualWidth < CellWidth` | Clamp to 1×1 |
| Resize while disconnected | `IsConnected == false` | Update renderer dimensions only; skip SSH window change |
| Resize during connection | Session connecting | Queue resize; apply after connected |

---

## 9. Security

N/A.

---

## 10. Testing

### 10.1 Unit Tests

| Test ID | Case | Input | Expected | Mocks |
|---------|------|-------|----------|-------|
| UT-015-01 | Dimension calculation | 800x600 area, cell 8x16 | 100 cols × 37 rows | None |
| UT-015-02 | Minimum clamp | 5x5 area, cell 8x16 | 1 col × 1 row | None |
| UT-015-03 | Debounce fires once | 5 rapid SizeChanged events | ResizeTerminal called once (after 100ms) | Mock timer |

### 10.2 Integration Tests

| Test ID | Case | Setup | Steps | Expected |
|---------|------|-------|-------|----------|
| IT-015-01 | Resize updates remote | Connected terminal | Resize window | `stty size` shows new dimensions |
| IT-015-02 | Status bar updates | Connected terminal | Resize window | Dimensions text changes |
| IT-015-03 | Content reflows | Connected, text on screen | Resize narrower | Text wraps/reflows correctly |

---

## 11. Implementation Notes

### 11.1 Approach
1. In `SshTerminalControl.xaml.cs`, add a `DispatcherTimer` for debouncing (100ms interval, initially stopped)
2. Subscribe to the terminal area Border's `SizeChanged` event
3. On `SizeChanged`: restart the debounce timer
4. On timer tick: stop timer, calculate new dimensions, call ResizeTerminal + SendWindowChangeRequest, update status bar, invalidate renderer

### 11.2 Code Pattern
```csharp
private DispatcherTimer _resizeTimer;

private void OnTerminalAreaSizeChanged(object sender, SizeChangedEventArgs e)
{
    _resizeTimer.Stop();
    _resizeTimer.Start(); // restart 100ms countdown
}

private void OnResizeTimerTick(object sender, EventArgs e)
{
    _resizeTimer.Stop();

    int cols = Math.Max(1, (int)(TerminalArea.ActualWidth / Renderer.CellWidth));
    int rows = Math.Max(1, (int)(TerminalArea.ActualHeight / Renderer.CellHeight));

    _session?.ResizeTerminal(cols, rows);
    if (_session?.IsConnected == true)
        _session.SendWindowChangeRequest(cols, rows);

    DimensionsText.Text = $"{cols}x{rows}";
    Renderer.InvalidateTerminal();
}
```

---

## 12. References

### PRD Sections
- §6 F-006: Terminal Resize — requirements and debounce guidance

### Related Features
- FEAT-009: Provides CellWidth/CellHeight for dimension calculation
- FEAT-007: Provides ResizeTerminal for VtNetCore
- FEAT-005: Provides SendWindowChangeRequest for SSH
- FEAT-013: Provides the UserControl context and status bar
