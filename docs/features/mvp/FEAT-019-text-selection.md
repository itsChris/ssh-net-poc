# FEAT-019: Text Selection & Copy

## Metadata

| Attribute | Value |
|-----------|-------|
| **Feature ID** | FEAT-019 |
| **Title** | Text Selection & Copy |
| **Category** | MVP |
| **Priority** | P1 (High) |
| **PRD Sections** | §6 F-008 |
| **Depends On** | FEAT-009 (Terminal Rendering — extends renderer with selection overlay) |
| **Dependents** | — |
| **Estimated Complexity** | S (1-2 days) |

---

## 1. Overview

### 1.1 Purpose
Allow users to select text in the terminal using click-and-drag with the mouse, visually highlight the selection, and copy the selected text to the system clipboard.

### 1.2 Scope
**In Scope:**
- Click-and-drag to select a rectangular or line-based text region
- Visual highlight overlay on selected cells (inverted colors or semi-transparent overlay)
- Copy selected text to clipboard (Ctrl+C when selection exists, or right-click context)
- Clear selection on next keypress or click elsewhere

**Out of Scope:**
- Mouse tracking mode (FEAT-101 — selection is disabled when mouse mode is active)
- Keyboard-based selection (Shift+arrows)
- Find/search within terminal

### 1.3 Key Decisions
- Selection is line-based (like most terminals), not rectangular block selection.
- Selection coordinates are in cell (column, row) space, converted from pixel mouse coordinates.
- When text is selected and user presses Ctrl+C: copy selection (do not send SIGINT). When no selection: Ctrl+C sends SIGINT as normal (FEAT-011 behavior).

### 1.4 Assumptions
> [!NOTE]
> **Implementation Assumptions:** The following choices are NOT specified in the PRD:
> - [ASSUMPTION] Selection style is inverted foreground/background colors (standard terminal behavior). PRD says "visual highlight" without specifying style.
> - [ASSUMPTION] Selection is line-based (wrapping), not rectangular block selection. PRD says "text region" without specifying.
> - [ASSUMPTION] Ctrl+C copies when text is selected; sends interrupt when no selection. PRD doesn't specify this dual behavior explicitly but it's standard terminal behavior.

---

## 2. User Stories & Acceptance Criteria

### US-019-01: Select Text with Mouse
**As a** user
**I want to** click and drag to select text in the terminal
**So that** I can copy specific output

**Acceptance Criteria:**
- [ ] AC1: Mouse down starts selection at the clicked cell
- [ ] AC2: Mouse drag extends selection to the current cell
- [ ] AC3: Selected cells are visually highlighted
- [ ] AC4: Mouse up finalizes the selection (it remains visible)

### US-019-02: Copy to Clipboard
**As a** user
**I want to** copy the selected text to my clipboard
**So that** I can paste it elsewhere

**Acceptance Criteria:**
- [ ] AC1: Ctrl+C copies the selected text to the clipboard (when selection exists)
- [ ] AC2: The copied text preserves line breaks for multi-line selections
- [ ] AC3: Trailing whitespace on each line is trimmed

### US-019-03: Clear Selection
**As a** user
**I want to** clear the selection when I start typing or click elsewhere
**So that** the highlight doesn't persist unnecessarily

**Acceptance Criteria:**
- [ ] AC1: Pressing any key (except Ctrl+C) clears the selection
- [ ] AC2: Clicking without dragging clears the selection
- [ ] AC3: New output does not clear the selection (until user interacts)

---

## 3. Functional Requirements

| Req ID | Requirement | Priority | PRD Ref |
|--------|-------------|----------|---------|
| FR-019-01 | Track selection start and end positions (column, row) | Must | §6 F-008 |
| FR-019-02 | Handle `MouseLeftButtonDown` to start selection | Must | §6 F-008 |
| FR-019-03 | Handle `MouseMove` (while button down) to extend selection | Must | §6 F-008 |
| FR-019-04 | Handle `MouseLeftButtonUp` to finalize selection | Must | §6 F-008 |
| FR-019-05 | Convert pixel coordinates to cell coordinates using CellWidth/CellHeight | Must | §6 F-008 |
| FR-019-06 | Render selection highlight overlay (inverted colors) | Must | §6 F-008 |
| FR-019-07 | Copy selected text to clipboard on Ctrl+C (when selection exists) | Must | §6 F-008 |
| FR-019-08 | Extract text from VtNetCore character buffer for selected range | Must | §6 F-008 |
| FR-019-09 | Trim trailing whitespace per line in copied text | Should | — |
| FR-019-10 | Clear selection on keypress (except Ctrl+C) or click-without-drag | Must | — |

---

## 4. Data Model

### 4.1 State (added to TerminalRenderer)

```csharp
public struct CellPosition
{
    public int Column { get; set; }
    public int Row { get; set; }  // absolute row (including scrollback)
}

// Selection state
private CellPosition? _selectionStart;
private CellPosition? _selectionEnd;
private bool _isSelecting;

public bool HasSelection => _selectionStart.HasValue && _selectionEnd.HasValue;
```

---

## 5. API Specification

N/A — internal renderer behavior.

---

## 6. UI Components

### 6.1 Selection Overlay
During rendering (FEAT-009 render loop), after drawing characters:
- If a cell is within the selection range, draw an inverted overlay
- Implementation: swap foreground/background colors for selected cells, or draw a semi-transparent rectangle over them

---

## 7. Validation Rules

N/A — mouse coordinates are clamped to valid cell range.

---

## 8. Error Handling

### 8.1 Edge Cases

| Case | Detection | Handling |
|------|-----------|----------|
| Selection beyond buffer | Row exceeds scrollback | Clamp to available rows |
| Zero-width selection | Start == End (click without drag) | No selection; clear any existing |
| Selection across scrollback | Start in scrollback, end in viewport | Include all lines in between |
| Empty cells in selection | Cells with no character | Include as spaces |
| Clipboard access denied | OS clipboard locked | Log warning, no crash |

---

## 9. Security

### 9.1 Data Protection
- Selected text is placed on the system clipboard — same as any other application
- No sanitization of clipboard content (terminal text is user-visible data)

---

## 10. Testing

### 10.1 Unit Tests

| Test ID | Case | Input | Expected | Mocks |
|---------|------|-------|----------|-------|
| UT-019-01 | Pixel to cell conversion | (64, 32) with cell 8x16 | Column=8, Row=2 | None |
| UT-019-02 | Selection range (single line) | Start=(0,5), End=(10,5) | 11 cells on row 5 | None |
| UT-019-03 | Selection range (multi-line) | Start=(5,3), End=(10,5) | Rows 3-5, correct columns | None |
| UT-019-04 | Text extraction | Selected "Hello World" | "Hello World" string | Mock VtNetCore buffer |
| UT-019-05 | Trailing whitespace trim | "Hello   \n" | "Hello\n" | Mock VtNetCore buffer |

### 10.2 Integration Tests

| Test ID | Case | Setup | Steps | Expected |
|---------|------|-------|-------|----------|
| IT-019-01 | Select and copy | Terminal with output | Click-drag, Ctrl+C | Text in clipboard |
| IT-019-02 | Selection highlight | Terminal with output | Click-drag | Highlight visible |
| IT-019-03 | Clear on keypress | Active selection | Press any key | Selection cleared |

---

## 11. Implementation Notes

### 11.1 Approach
1. Add selection state fields to `TerminalRenderer`
2. Handle `MouseLeftButtonDown`: capture mouse, set `_selectionStart` from pixel→cell conversion, set `_isSelecting = true`
3. Handle `MouseMove` (while `_isSelecting`): update `_selectionEnd`, invalidate renderer
4. Handle `MouseLeftButtonUp`: set `_isSelecting = false`, release capture
5. In render loop: check each cell against selection range, apply inverted colors if selected
6. Modify FEAT-011's `HandleKeyDown`: if `HasSelection` and Ctrl+C → copy and clear selection instead of sending `0x03`; for other keys → clear selection first, then process normally
7. Text extraction: iterate selected rows from VtNetCore buffer, concatenate characters, trim trailing whitespace, join with `\n`

### 11.2 Coordinate Conversion
```csharp
private CellPosition PixelToCell(Point mousePosition)
{
    int col = Math.Clamp((int)(mousePosition.X / CellWidth), 0, VisibleColumns - 1);
    int row = Math.Clamp((int)(mousePosition.Y / CellHeight), 0, VisibleRows - 1);
    // Adjust row for scroll offset
    int absoluteRow = row + (TotalBufferLines - VisibleRows - ScrollOffset);
    return new CellPosition { Column = col, Row = absoluteRow };
}
```

---

## 12. References

### PRD Sections
- §6 F-008: Text Selection and Copy — click-drag, copy, highlight

### Related Features
- FEAT-009: Terminal Rendering — selection overlay is rendered as part of the draw loop
- FEAT-011: Keyboard Input — Ctrl+C behavior changes when selection is active
- FEAT-101: Mouse Support — when mouse tracking is active, selection is disabled
