# FEAT-017: Scrollback Buffer

## Metadata

| Attribute | Value |
|-----------|-------|
| **Feature ID** | FEAT-017 |
| **Title** | Scrollback Buffer |
| **Category** | MVP |
| **Priority** | P1 (High) |
| **PRD Sections** | §6 F-007 |
| **Depends On** | FEAT-009 (Terminal Rendering — extends renderer with scroll offset) |
| **Dependents** | — |
| **Estimated Complexity** | S (1-2 days) |

---

## 1. Overview

### 1.1 Purpose
Allow the user to scroll up through terminal history (output that has scrolled off the top of the visible viewport). VtNetCore maintains a scrollback buffer internally; this feature adds scroll offset tracking, mouse wheel navigation, and auto-scroll behavior to the renderer.

### 1.2 Scope
**In Scope:**
- Track scroll offset (number of lines scrolled back from the bottom)
- Mouse wheel scrolling to navigate the scrollback buffer
- Render from `buffer[scrollOffset]` to `buffer[scrollOffset + visibleRows]`
- Auto-scroll to bottom on new output (unless the user has scrolled up)
- Optional visual scrollbar

**Out of Scope:**
- Mouse tracking mode scrolling (FEAT-101 — when mouse mode is active, scroll events go to the remote app)
- Search within scrollback (post-MVP)
- Configurable scrollback buffer size (VtNetCore default)

### 1.3 Key Decisions
- When the user scrolls up, auto-scroll is paused. It resumes when the user scrolls back to the bottom.
- Mouse wheel delta: 3 lines per notch (standard Windows behavior).
- Scrollbar is optional — mouse wheel is the primary navigation method.

### 1.4 Assumptions
> [!NOTE]
> **Implementation Assumptions:** The following choices are NOT specified in the PRD:
> - [ASSUMPTION] Scroll speed is 3 lines per mouse wheel notch. PRD says "mouse wheel scrolling" without specifying speed.
> - [ASSUMPTION] VtNetCore's default scrollback buffer size is used (typically 1000 lines). PRD says "VtNetCore maintains a scrollback buffer" without specifying size.
> - [ASSUMPTION] Scrollbar is deferred to a polish pass. PRD says "optional scrollbar" — implementing mouse wheel first.

---

## 2. User Stories & Acceptance Criteria

### US-017-01: Scroll Up Through History
**As a** user
**I want to** scroll up with the mouse wheel to see previous output
**So that** I can review command results that scrolled off screen

**Acceptance Criteria:**
- [ ] AC1: Mouse wheel up scrolls the terminal view upward
- [ ] AC2: Previous output lines are visible when scrolled up
- [ ] AC3: The viewport does not scroll past the beginning of the scrollback buffer

### US-017-02: Auto-Scroll on New Output
**As a** user
**I want to** automatically see new output at the bottom
**So that** I don't have to manually scroll down for every new line

**Acceptance Criteria:**
- [ ] AC1: When at the bottom, new output auto-scrolls the view
- [ ] AC2: When scrolled up, new output does NOT auto-scroll (user stays at their position)
- [ ] AC3: Scrolling back to the very bottom re-enables auto-scroll

---

## 3. Functional Requirements

| Req ID | Requirement | Priority | PRD Ref |
|--------|-------------|----------|---------|
| FR-017-01 | Track `ScrollOffset` (0 = at bottom, positive = scrolled up N lines) | Must | §6 F-007 |
| FR-017-02 | Handle `MouseWheel` event on the renderer | Must | §6 F-007 |
| FR-017-03 | Scroll up: increase offset (capped at max scrollback lines) | Must | §6 F-007 |
| FR-017-04 | Scroll down: decrease offset (capped at 0) | Must | §6 F-007 |
| FR-017-05 | Render visible rows from `totalLines - visibleRows - scrollOffset` | Must | §6 F-007 |
| FR-017-06 | Auto-scroll to bottom on new data when `ScrollOffset == 0` | Must | §6 F-007 |
| FR-017-07 | Pause auto-scroll when `ScrollOffset > 0` | Must | §6 F-007 |
| FR-017-08 | 3 lines per mouse wheel notch | Should | — |

---

## 4. Data Model

### 4.1 State (added to TerminalRenderer)

| Property | Type | Description |
|----------|------|-------------|
| ScrollOffset | int | Lines scrolled up from bottom (0 = at bottom) |
| IsAutoScrollEnabled | bool | True when ScrollOffset == 0 |
| MaxScrollback | int | Total scrollback lines available from VtNetCore |

---

## 5. API Specification

N/A — internal renderer behavior.

---

## 6. UI Components

N/A — extends the existing TerminalRenderer from FEAT-009.

---

## 7. Validation Rules

| Field | Rule | Handling |
|-------|------|---------|
| ScrollOffset | 0 ≤ offset ≤ maxScrollback | Clamp |

---

## 8. Error Handling

### 8.1 Edge Cases

| Case | Detection | Handling |
|------|-----------|----------|
| Scroll past top | ScrollOffset > max | Clamp to max |
| Scroll past bottom | ScrollOffset < 0 | Clamp to 0 |
| No scrollback available | Buffer has fewer lines than visible rows | Mouse wheel does nothing |
| Resize while scrolled up | SizeChanged with ScrollOffset > 0 | Recalculate offset, keep approximate position |

---

## 9. Security

N/A.

---

## 10. Testing

### 10.1 Unit Tests

| Test ID | Case | Input | Expected | Mocks |
|---------|------|-------|----------|-------|
| UT-017-01 | Scroll up | Wheel up 1 notch | ScrollOffset increases by 3 | Mock VtNetCore buffer |
| UT-017-02 | Scroll down | Wheel down from offset 5 | ScrollOffset decreases by 3 (to 2) | Mock VtNetCore buffer |
| UT-017-03 | Clamp at bottom | Wheel down from offset 1 | ScrollOffset = 0 | Mock VtNetCore buffer |
| UT-017-04 | Clamp at top | Wheel up past max | ScrollOffset = maxScrollback | Mock VtNetCore buffer |
| UT-017-05 | Auto-scroll at bottom | New data, offset=0 | View shows latest lines | Mock VtNetCore buffer |
| UT-017-06 | No auto-scroll when scrolled | New data, offset=10 | View stays at offset 10 | Mock VtNetCore buffer |

### 10.2 Integration Tests

| Test ID | Case | Setup | Steps | Expected |
|---------|------|-------|-------|----------|
| IT-017-01 | Scroll through history | Run `seq 1 500`, connected | Scroll up | Previous numbers visible |
| IT-017-02 | Auto-scroll resumes | Scrolled up | Scroll all the way down, then run command | New output visible |

---

## 11. Implementation Notes

### 11.1 Approach
1. Add `ScrollOffset` property to `TerminalRenderer`
2. Handle `MouseWheel` event: adjust `ScrollOffset` by ±3 lines based on delta direction
3. Modify render loop: calculate starting row as `totalBufferLines - visibleRows - scrollOffset`
4. In `TerminalUpdated` handler: if `ScrollOffset == 0`, auto-scroll (no-op, already at bottom); if `ScrollOffset > 0`, keep current offset
5. When `ScrollOffset` reaches 0, auto-scroll is implicitly re-enabled

### 11.2 Render Offset Calculation
```csharp
int totalLines = _session.Terminal.Buffer.Count; // or equivalent
int startLine = Math.Max(0, totalLines - VisibleRows - ScrollOffset);

for (int row = 0; row < VisibleRows; row++)
{
    var line = _session.Terminal.GetVisualLine(startLine + row);
    // render line...
}
```

---

## 12. References

### PRD Sections
- §6 F-007: Scrollback Buffer — scroll offset, auto-scroll, mouse wheel

### Related Features
- FEAT-009: Terminal Rendering — this feature extends the render loop
- FEAT-101: Mouse Support — when mouse tracking is active, scroll events bypass scrollback
