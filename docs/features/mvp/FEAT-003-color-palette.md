# FEAT-003: Color Palette Definitions

## Metadata

| Attribute | Value |
|-----------|-------|
| **Feature ID** | FEAT-003 |
| **Title** | Color Palette Definitions |
| **Category** | MVP |
| **Priority** | P1 (High) |
| **PRD Sections** | §6 F-004 |
| **Depends On** | — (no dependencies) |
| **Dependents** | FEAT-009 (Terminal Rendering) |
| **Estimated Complexity** | S (1-2 days) |

---

## 1. Overview

### 1.1 Purpose
Define the full terminal color palette (ANSI 16, 256-color, true color) and provide a default color scheme. This class is consumed by the terminal renderer to map VtNetCore color indices to WPF `Color` values.

### 1.2 Scope
**In Scope:**
- `TerminalColorScheme` class with the full 256-color palette
- Default ANSI 16-color mapping based on a standard dark theme
- 6x6x6 color cube computation (colors 16-231)
- 24-shade grayscale ramp (colors 232-255)
- True color (24-bit RGB) passthrough helper
- Lookup method: index → `Color`

**Out of Scope:**
- Rendering (FEAT-009)
- User-switchable themes at runtime (post-MVP)

### 1.3 Key Decisions
- The PRD suggests One Dark, Solarized, or VS Code Dark. The default scheme should be chosen once and used consistently.
- The 256-color palette math is standardized (not theme-dependent); only colors 0-15 vary by scheme.

### 1.4 Assumptions
> [!NOTE]
> **Implementation Assumptions:** The following choices are NOT specified in the PRD:
> - [ASSUMPTION] Default color scheme will be VS Code Dark (most familiar to target developers). PRD lists "One Dark, Solarized, or VS Code Dark" without choosing.
> - [ASSUMPTION] The palette is stored as a `Color[]` array of 256 entries for O(1) lookup. True color bypasses the palette entirely.

---

## 2. User Stories & Acceptance Criteria

### US-003-01: Palette Lookup
**As a** terminal renderer
**I want to** look up any color index (0-255) and get a WPF `Color`
**So that** I can paint character backgrounds and foregrounds correctly

**Acceptance Criteria:**
- [ ] AC1: `GetColor(0)` through `GetColor(15)` return the 16 ANSI theme colors
- [ ] AC2: `GetColor(16)` through `GetColor(231)` return correct 6x6x6 cube colors
- [ ] AC3: `GetColor(232)` through `GetColor(255)` return correct grayscale ramp
- [ ] AC4: True color values (R, G, B) are converted to `Color` without palette lookup

---

## 3. Functional Requirements

| Req ID | Requirement | Priority | PRD Ref |
|--------|-------------|----------|---------|
| FR-003-01 | Define standard 16 ANSI colors (0-7 normal, 8-15 bright) | Must | §6 F-004 |
| FR-003-02 | Compute 6x6x6 color cube (colors 16-231): index = 16 + 36r + 6g + b | Must | §6 F-004 |
| FR-003-03 | Compute 24-shade grayscale ramp (colors 232-255) | Must | §6 F-004 |
| FR-003-04 | Support true color (24-bit RGB) passthrough | Must | §6 F-004 |
| FR-003-05 | Use a standard dark theme for ANSI 16 defaults | Must | §6 F-004 |

---

## 4. Data Model

### 4.1 Entities

#### TerminalColorScheme
```csharp
public class TerminalColorScheme
{
    private readonly Color[] _palette = new Color[256];

    public TerminalColorScheme()
    {
        InitializeAnsi16();
        InitializeColorCube();
        InitializeGrayscale();
    }

    public Color GetColor(int index) => _palette[index];

    public static Color FromRgb(byte r, byte g, byte b) => Color.FromRgb(r, g, b);
}
```

### 4.2 ANSI 16 Colors (VS Code Dark defaults)

| Index | Name | Hex |
|-------|------|-----|
| 0 | Black | #1E1E1E |
| 1 | Red | #CD3131 |
| 2 | Green | #0DBC79 |
| 3 | Yellow | #E5E510 |
| 4 | Blue | #2472C8 |
| 5 | Magenta | #BC3FBC |
| 6 | Cyan | #11A8CD |
| 7 | White | #E5E5E5 |
| 8 | Bright Black | #666666 |
| 9 | Bright Red | #F14C4C |
| 10 | Bright Green | #23D18B |
| 11 | Bright Yellow | #F5F543 |
| 12 | Bright Blue | #3B8EEA |
| 13 | Bright Magenta | #D670D6 |
| 14 | Bright Cyan | #29B8DB |
| 15 | Bright White | #F5F5F5 |

### 4.3 Color Cube (16-231)
```
For index 16 to 231:
  offset = index - 16
  r_index = offset / 36
  g_index = (offset % 36) / 6
  b_index = offset % 6

  r = r_index == 0 ? 0 : 55 + r_index * 40
  g = g_index == 0 ? 0 : 55 + g_index * 40
  b = b_index == 0 ? 0 : 55 + b_index * 40
```

### 4.4 Grayscale Ramp (232-255)
```
For index 232 to 255:
  level = 8 + (index - 232) * 10
  Color.FromRgb(level, level, level)
```

---

## 5. API Specification

N/A — internal class consumed by FEAT-009 (renderer).

---

## 6. UI Components

N/A — data-only feature.

---

## 7. Validation Rules

### 7.1 Field Validations

| Field | Rule | Error Message |
|-------|------|---------------|
| index (GetColor) | 0 ≤ index ≤ 255 | `ArgumentOutOfRangeException` |

---

## 8. Error Handling

### 8.1 Error Scenarios

| Scenario | Trigger | Response | Log Level |
|----------|---------|----------|-----------|
| Invalid color index | index < 0 or > 255 | Throw `ArgumentOutOfRangeException` | — |

---

## 9. Security

N/A — no user input, no I/O.

---

## 10. Testing

### 10.1 Unit Tests

| Test ID | Case | Input | Expected | Mocks |
|---------|------|-------|----------|-------|
| UT-003-01 | ANSI black | `GetColor(0)` | #1E1E1E | None |
| UT-003-02 | ANSI bright white | `GetColor(15)` | #F5F5F5 | None |
| UT-003-03 | Color cube origin | `GetColor(16)` | #000000 (r=0,g=0,b=0) | None |
| UT-003-04 | Color cube max | `GetColor(231)` | #FFFFFF (r=5,g=5,b=5 → 255,255,255) | None |
| UT-003-05 | Color cube mid | `GetColor(82)` (r=1,g=2,b=0) | RGB(95,135,0) | None |
| UT-003-06 | Grayscale start | `GetColor(232)` | RGB(8,8,8) | None |
| UT-003-07 | Grayscale end | `GetColor(255)` | RGB(238,238,238) | None |
| UT-003-08 | True color passthrough | `FromRgb(128,64,32)` | RGB(128,64,32) | None |
| UT-003-09 | Out of range | `GetColor(256)` | ArgumentOutOfRangeException | None |
| UT-003-10 | Negative index | `GetColor(-1)` | ArgumentOutOfRangeException | None |

---

## 11. Implementation Notes

### 11.1 Approach
1. Create `TerminalColorScheme.cs` in `Controls/Terminal/`
2. Initialize the 256-entry `Color[]` in the constructor
3. ANSI 16 colors: hardcode from the VS Code Dark table above
4. Color cube: compute with the formula in §4.3
5. Grayscale: compute with the formula in §4.4
6. Add `FromRgb` static helper for true color passthrough

### 11.2 Code Structure
```
Controls/Terminal/
  TerminalColorScheme.cs
```

---

## 12. References

### PRD Sections
- §6 F-004: Full color palette specification with formulas

### Related Features
- FEAT-009: Terminal Rendering — primary consumer of this palette
