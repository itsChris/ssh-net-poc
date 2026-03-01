# FEAT-009: Terminal Rendering

## Metadata

| Attribute | Value |
|-----------|-------|
| **Feature ID** | FEAT-009 |
| **Title** | Terminal Rendering |
| **Category** | MVP |
| **Priority** | P0 (Critical) |
| **PRD Sections** | §6 F-003, §8 Threading Model |
| **Depends On** | FEAT-003 (Color Palette), FEAT-007 (Terminal Emulation — character grid) |
| **Dependents** | FEAT-013 (UserControl Assembly), FEAT-017 (Scrollback), FEAT-019 (Text Selection) |
| **Estimated Complexity** | L (1-2 weeks) |

---

## 1. Overview

### 1.1 Purpose
Create a custom WPF `FrameworkElement` (`TerminalRenderer`) that reads VtNetCore's character buffer and draws it to the screen using `DrawingVisual` / `DrawingContext`. This is the visual core of the terminal — responsible for rendering characters, colors, attributes, and the cursor.

### 1.2 Scope
**In Scope:**
- Custom `FrameworkElement` that hosts `DrawingVisual` children
- Rendering character grid from VtNetCore's buffer
- Font metrics calculation (cell width × line height from monospace font)
- Foreground/background color rendering per cell using FEAT-003's palette
- Text attribute rendering: bold (heavier font weight), italic, underline
- Cursor rendering (blinking block/underline/bar)
- Performance: batch same-styled character runs into single draw calls
- Render throttling to ~60fps max
- Expose cell size and visible dimensions (columns/rows) for other features

**Out of Scope:**
- Scrollback buffer navigation (FEAT-017)
- Text selection and copy (FEAT-019)
- Mouse tracking for remote apps (FEAT-101)
- Keyboard input (FEAT-011)

### 1.3 Key Decisions
- Use `DrawingVisual` approach (recommended by PRD) for WPF hardware-accelerated rendering
- `FormattedText` for character runs (simpler than GlyphRun, sufficient for terminal rendering)
- Cursor blink via `DispatcherTimer` at ~530ms interval (standard terminal blink rate)
- Render throttle via `CompositionTarget.Rendering` with dirty flag

### 1.4 Assumptions
> [!NOTE]
> **Implementation Assumptions:** The following choices are NOT specified in the PRD:
> - [ASSUMPTION] Default cursor style is blinking block. PRD lists block/underline/bar but doesn't specify default.
> - [ASSUMPTION] Cursor blink interval is 530ms (Windows default caret blink rate). PRD says "blinking" without specifying rate.
> - [ASSUMPTION] `FormattedText` is used for text rendering (not `GlyphRun`). PRD mentions both; FormattedText is simpler and sufficient.
> - [ASSUMPTION] Bold text is rendered with `FontWeights.Bold` on the same font. PRD says "bold" attribute support.

---

## 2. User Stories & Acceptance Criteria

### US-009-01: Character Grid Rendering
**As a** user
**I want to** see the terminal output rendered as a character grid
**So that** I can read command output and interact with the shell

**Acceptance Criteria:**
- [ ] AC1: All visible rows and columns render with correct characters
- [ ] AC2: Background colors render per-cell correctly
- [ ] AC3: Foreground colors render per-character correctly
- [ ] AC4: Empty cells show the terminal background color
- [ ] AC5: Monospace alignment is pixel-perfect (all columns align)

### US-009-02: Text Attributes
**As a** user
**I want to** see bold, italic, and underlined text
**So that** terminal programs display correctly

**Acceptance Criteria:**
- [ ] AC1: Bold text renders with heavier font weight
- [ ] AC2: Italic text renders with italic font style
- [ ] AC3: Underlined text has a visible underline drawn below the baseline

### US-009-03: Cursor Display
**As a** user
**I want to** see a blinking cursor at the current position
**So that** I know where my input will appear

**Acceptance Criteria:**
- [ ] AC1: Cursor renders at the correct row and column
- [ ] AC2: Cursor blinks on/off at ~530ms intervals
- [ ] AC3: Cursor is visible against both light and dark backgrounds (invert or contrasting color)

### US-009-04: Rendering Performance
**As a** user
**I want to** see smooth output even during fast scrolling (e.g., `cat largefile.txt`)
**So that** the terminal feels responsive

**Acceptance Criteria:**
- [ ] AC1: Rendering is throttled to ~60fps max (no redundant re-draws)
- [ ] AC2: Character runs with identical styling are batched into single draw calls
- [ ] AC3: No visible flicker during rapid updates

---

## 3. Functional Requirements

| Req ID | Requirement | Priority | PRD Ref |
|--------|-------------|----------|---------|
| FR-009-01 | Inherit from `FrameworkElement` and host `DrawingVisual` | Must | §6 F-003 |
| FR-009-02 | Calculate cell size (width × height) from font metrics | Must | §6 F-003 |
| FR-009-03 | Render character grid: iterate visible rows/cols, draw backgrounds then text | Must | §6 F-003 |
| FR-009-04 | Use `FormattedText` for character run rendering | Must | §6 F-003 |
| FR-009-05 | Map VtNetCore color indices to WPF Colors via `TerminalColorScheme` | Must | §6 F-003 |
| FR-009-06 | Support true color (24-bit RGB) from VtNetCore attributes | Must | §6 F-004 |
| FR-009-07 | Render bold text with `FontWeights.Bold` | Must | §6 F-003 |
| FR-009-08 | Render italic text with `FontStyles.Italic` | Must | §6 F-003 |
| FR-009-09 | Render underline via `DrawLine` below text baseline | Must | §6 F-003 |
| FR-009-10 | Render cursor (blinking block) at current cursor position | Must | §6 F-003 |
| FR-009-11 | Batch cells with identical formatting into single draw calls | Must | §6 F-003 |
| FR-009-12 | Throttle rendering to ~60fps via `CompositionTarget.Rendering` or `DispatcherTimer` | Must | §6 F-003 |
| FR-009-13 | Expose `CellWidth`, `CellHeight`, `VisibleColumns`, `VisibleRows` properties | Must | — |
| FR-009-14 | Trigger re-render when `TerminalSession.TerminalUpdated` fires | Must | §8 |
| FR-009-15 | Use configurable font family and size from `TerminalOptions` | Must | §7 |
| FR-009-16 | Use configurable background and foreground colors from `TerminalOptions` | Must | §7 |

---

## 4. Data Model

### 4.1 Entities

#### TerminalRenderer
```csharp
public class TerminalRenderer : FrameworkElement
{
    private DrawingVisual _visual;
    private TerminalSession _session;
    private TerminalColorScheme _colorScheme;
    private DispatcherTimer _cursorBlinkTimer;
    private bool _cursorVisible = true;
    private bool _isDirty = true;

    // Font metrics
    public double CellWidth { get; private set; }
    public double CellHeight { get; private set; }
    public int VisibleColumns { get; private set; }
    public int VisibleRows { get; private set; }

    // Configuration
    public Typeface Typeface { get; set; }
    public double FontSize { get; set; }

    // FrameworkElement overrides
    protected override int VisualChildrenCount => 1;
    protected override Visual GetVisualChild(int index) => _visual;
    protected override Size MeasureOverride(Size availableSize);

    // Public methods
    public void Attach(TerminalSession session, TerminalColorScheme colorScheme);
    public void InvalidateTerminal(); // marks dirty, triggers re-render
}
```

---

## 5. API Specification

N/A — internal control; integrated via FEAT-013.

---

## 6. UI Components

### 6.1 Components

#### TerminalRenderer
| Parameter | Type | Required | Default | Description |
|-----------|------|----------|---------|-------------|
| session | TerminalSession | Yes | — | Terminal model to render from |
| colorScheme | TerminalColorScheme | Yes | — | Color palette for index→Color mapping |
| Typeface | Typeface | No | Consolas | Monospace font |
| FontSize | double | No | 14 | Font size in WPF device-independent units |

---

## 7. Validation Rules

N/A — rendering reads from VtNetCore model; no user input to validate.

---

## 8. Error Handling

### 8.1 Edge Cases

| Case | Detection | Handling |
|------|-----------|----------|
| Null session | `_session == null` | Render blank background only |
| Terminal not yet connected | `_session.Terminal == null` | Render blank background only |
| Zero-size control | `ActualWidth == 0 or ActualHeight == 0` | Skip rendering |
| Missing glyph in font | Character not in typeface | Fall back to `?` or tofu character |
| Very large terminal (200+ cols) | Performance concern | Batch aggressively; consider WriteableBitmap fallback |

---

## 9. Security

N/A — rendering layer only; no I/O.

---

## 10. Testing

### 10.1 Unit Tests

| Test ID | Case | Input | Expected | Mocks |
|---------|------|-------|----------|-------|
| UT-009-01 | Cell size calculation | Consolas 14pt | CellWidth > 0, CellHeight > 0, consistent | None |
| UT-009-02 | Visible dimensions | 800x600 control, known cell size | Correct VisibleColumns and VisibleRows | None |
| UT-009-03 | Color index mapping | Index 1 (red) | Correct red Color from scheme | Mock TerminalColorScheme |

### 10.2 Integration Tests

| Test ID | Case | Setup | Steps | Expected |
|---------|------|-------|-------|----------|
| IT-009-01 | Render plain text | Push "Hello World" into VtNetCore | Attach renderer | Characters visible on screen |
| IT-009-02 | Render ANSI colors | Push colored text sequences | Observe rendering | Correct foreground/background colors |
| IT-009-03 | Render bold/italic | Push styled text | Observe rendering | Bold appears heavier, italic appears slanted |
| IT-009-04 | Cursor blink | Connect to shell | Wait 2 seconds | Cursor toggles visibility |
| IT-009-05 | Rapid output | `cat /dev/urandom \| head -c 10000` | Observe | No flicker, ~60fps, no crash |

---

## 11. Implementation Notes

### 11.1 Approach
1. Create `TerminalRenderer.cs` inheriting `FrameworkElement`
2. Compute font metrics: create a `FormattedText` for "W", measure width/height → `CellWidth`, `CellHeight`
3. In `MeasureOverride`: calculate `VisibleColumns = ActualWidth / CellWidth`, `VisibleRows = ActualHeight / CellHeight`
4. Subscribe to `CompositionTarget.Rendering`: if `_isDirty`, call `Render()`
5. `Render()` method:
   a. Create `DrawingContext` from `_visual.RenderOpen()`
   b. Draw full background rectangle
   c. For each visible row, get line from VtNetCore
   d. Walk cells, accumulate runs of same-style characters
   e. For each run: draw background rect, then draw `FormattedText` with correct colors/weight/style
   f. Draw underline if needed
   g. Draw cursor overlay (if `_cursorVisible`)
   h. Close drawing context
6. Cursor blink: `DispatcherTimer` toggles `_cursorVisible` every 530ms, marks dirty

### 11.2 Code Structure
```
Controls/Terminal/
  TerminalRenderer.cs
```

### 11.3 Performance Notes
- **Run batching:** Walk a row, group consecutive cells with identical (fg, bg, bold, italic, underline). Draw each group as one `FormattedText` and one background `Rect`.
- **Dirty flag:** Only re-render when `_isDirty` is set (by TerminalUpdated event or cursor blink).
- **Avoid allocations:** Reuse `SolidColorBrush` instances for common colors. Cache frozen brushes for ANSI 16 colors.

---

## 12. References

### PRD Sections
- §6 F-003: Terminal Rendering — DrawingVisual approach, performance tips, font configuration
- §8: Threading Model — rendering runs on UI thread

### Related Features
- FEAT-003: Provides `TerminalColorScheme` for color index → Color mapping
- FEAT-007: Provides `VirtualTerminalController` with character grid data
- FEAT-013: Hosts this renderer in the UserControl XAML
- FEAT-017: Extends this with scroll offset support
- FEAT-019: Extends this with text selection highlight overlay
