# FEAT-000: Master Index & Dependency Graph

## Project Metadata

| Attribute | Value |
|-----------|-------|
| **Project Name** | Embedded SSH Terminal Control for WPF |
| **Project Type** | Reusable WPF UserControl library |
| **Tech Stack** | .NET / WPF, C#, SSH.NET, VtNetCore |
| **PRD** | `PRD.md` |

---

## PRD to Feature Mapping

| PRD Section | Title | Feature(s) |
|-------------|-------|------------|
| §1 | Overview | — (context only) |
| §2 | Problem Statement | — (context only) |
| §3 | Goals | — (context only) |
| §4 | Non-Goals | — (context only) |
| §5 | Architecture | All features |
| §6 F-001 | SSH Connection Management | FEAT-005 |
| §6 F-002 | Terminal Emulation | FEAT-007 |
| §6 F-003 | Terminal Rendering | FEAT-009 |
| §6 F-004 | Color Support | FEAT-003 |
| §6 F-005 | Keyboard Input Handling | FEAT-011 |
| §6 F-006 | Terminal Resize | FEAT-015 |
| §6 F-007 | Scrollback Buffer | FEAT-017 |
| §6 F-008 | Text Selection and Copy | FEAT-019 |
| §6 F-009 | Mouse Support | FEAT-101 |
| §7 | Public API | FEAT-013 |
| §8 | Threading Model | FEAT-005, FEAT-007, FEAT-009 |
| §9 | File Structure | FEAT-001 |
| §10 | Dependencies | FEAT-001 |
| §11 | Constraints | All features |
| §12 | Acceptance Criteria | All features |

---

## MVP Features

| ID | Title | Layer | Dependencies | Complexity | Status |
|----|-------|-------|--------------|------------|--------|
| FEAT-001 | Project Setup & Configuration Types | 0 | — | S | Done |
| FEAT-003 | Color Palette Definitions | 0 | — | S | Done |
| FEAT-005 | SSH Connection Management | 1 | FEAT-001 | M | Done |
| FEAT-007 | Terminal Emulation (VtNetCore) | 1 | FEAT-005 | M | Done |
| FEAT-009 | Terminal Rendering | 2 | FEAT-003, FEAT-007 | L | Done |
| FEAT-011 | Keyboard Input Handling | 2 | FEAT-005 | M | Done |
| FEAT-013 | UserControl Assembly | 3 | FEAT-009, FEAT-011 | M | Done |
| FEAT-015 | Terminal Resize | 3 | FEAT-013 | S | Done |
| FEAT-017 | Scrollback Buffer | 3 | FEAT-009 | S | Done |
| FEAT-019 | Text Selection & Copy | 3 | FEAT-009 | S | Done |

## Post-MVP Features

| ID | Title | MVP Dependencies | Complexity | Status |
|----|-------|------------------|------------|--------|
| FEAT-101 | Mouse Tracking Support | FEAT-013 | M | Pending |

---

## Dependency Graph

```mermaid
graph TD
    subgraph "Layer 0: Foundation"
        F001["FEAT-001<br/>Project Setup"]
        F003["FEAT-003<br/>Color Palette"]
    end

    subgraph "Layer 1: Core"
        F005["FEAT-005<br/>SSH Connection"]
        F007["FEAT-007<br/>Terminal Emulation"]
    end

    subgraph "Layer 2: UI Components"
        F009["FEAT-009<br/>Terminal Rendering"]
        F011["FEAT-011<br/>Keyboard Input"]
    end

    subgraph "Layer 3: Integration"
        F013["FEAT-013<br/>UserControl Assembly"]
        F015["FEAT-015<br/>Terminal Resize"]
        F017["FEAT-017<br/>Scrollback Buffer"]
        F019["FEAT-019<br/>Text Selection & Copy"]
    end

    subgraph "Post-MVP"
        F101["FEAT-101<br/>Mouse Tracking"]
    end

    F001 --> F005
    F005 --> F007
    F005 --> F011
    F003 --> F009
    F007 --> F009
    F009 --> F013
    F011 --> F013
    F013 --> F015
    F009 --> F017
    F009 --> F019
    F013 --> F101
```

---

## Implementation Tracks

### Track A: Data Pipeline (Sequential)

| Sprint | Features | Milestone |
|--------|----------|-----------|
| 1 | FEAT-001, FEAT-003 | Foundation — project compiles, config types defined |
| 2 | FEAT-005, FEAT-007 | Core — SSH connects, VtNetCore processes data |
| 3 | FEAT-009, FEAT-011 | UI — terminal renders, keyboard works |
| 4 | FEAT-013 | Integration — UserControl functional end-to-end |
| 5 | FEAT-015, FEAT-017, FEAT-019 | Polish — resize, scrollback, selection |

### Track B: Post-MVP (After Track A completes)

| Sprint | Features | Notes |
|--------|----------|-------|
| 6+ | FEAT-101 | Mouse tracking for interactive apps (tmux, vim, mc) |

---

## Cross-Cutting Concerns

| Concern | Owner Feature | Affected Features |
|---------|---------------|-------------------|
| Threading / Dispatcher marshalling | FEAT-005 (defines pattern) | FEAT-007, FEAT-009, FEAT-015 |
| Resource disposal (IDisposable) | FEAT-005 | FEAT-007, FEAT-013 |
| Error handling (SSH exceptions) | FEAT-005 | FEAT-013 |
| Font metrics / cell size calculation | FEAT-009 | FEAT-015, FEAT-017, FEAT-019 |
| VtNetCore terminal state access | FEAT-007 | FEAT-009, FEAT-011, FEAT-015, FEAT-017, FEAT-101 |

---

## Implementation Status

All 10 MVP features have been implemented and verified (build: 0 errors, 0 warnings).

Additional enhancements beyond original spec:
- Auto-reconnect with exponential backoff (1s → 30s, 6 attempts)
- Private key passphrase support
- Last-connection persistence to `%LOCALAPPDATA%`
- DPI-aware rendering
- Input validation (host, username, port range, auth method)
- Graceful handling of disposed streams on disconnect

## Completeness Checklist

- [x] All PRD sections mapped to features
- [x] All MVP scope items (F-001 through F-008) have FEAT documents
- [x] All Post-MVP items (F-009) have FEAT documents
- [x] No separate deployable components (single UserControl library)
- [x] Public API fully specified (FEAT-013)
- [x] All data flow paths covered
- [x] All cross-cutting concerns documented
- [x] No circular dependencies
- [x] All [ASSUMPTION] tags documented in individual features
- [x] All MVP features implemented and building successfully
