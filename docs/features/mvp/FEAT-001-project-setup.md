# FEAT-001: Project Setup & Configuration Types

## Metadata

| Attribute | Value |
|-----------|-------|
| **Feature ID** | FEAT-001 |
| **Title** | Project Setup & Configuration Types |
| **Category** | MVP |
| **Priority** | P0 (Critical) |
| **PRD Sections** | §9 File Structure, §10 Dependencies |
| **Depends On** | — (no dependencies) |
| **Dependents** | FEAT-005 (SSH Connection Management) |
| **Estimated Complexity** | S (1-2 days) |

---

## 1. Overview

### 1.1 Purpose
Bootstrap the WPF project with the correct target framework, NuGet dependencies, folder structure, and shared configuration types that all other features will build upon.

### 1.2 Scope
**In Scope:**
- WPF application project (.csproj) creation and configuration
- NuGet package references (SSH.NET, VtNetCore)
- `TerminalOptions` configuration record
- Folder structure under `Controls/Terminal/`
- Demo `MainWindow` that hosts the terminal control (placeholder)

**Out of Scope:**
- SSH connection logic (FEAT-005)
- Color scheme definitions (FEAT-003)
- Any rendering or input handling

### 1.3 Key Decisions
- Target `net10.0-windows` with `<UseWPF>true</UseWPF>`
- Use `xterm-256color` as the terminal type identifier throughout the project
- Configuration values must never be hardcoded — `TerminalOptions` carries all settings

### 1.4 Assumptions
> [!NOTE]
> **Implementation Assumptions:** The following choices are NOT specified in the PRD:
> - [ASSUMPTION] Target framework is .NET 10. The PRD says ".NET (WPF)" without specifying version.
> - [ASSUMPTION] Project is a WPF Application (not a class library). A demo MainWindow is created to test the control during development. The control itself is designed to be reusable in any WPF app.

---

## 2. User Stories & Acceptance Criteria

### US-001-01: Project Compiles and Runs
**As a** developer
**I want to** clone the repo and build/run the project
**So that** I have a working baseline to implement features on

**Acceptance Criteria:**
- [ ] AC1: `dotnet build` succeeds with zero errors and zero warnings
- [ ] AC2: `dotnet run` launches a WPF window
- [ ] AC3: NuGet packages SSH.NET and VtNetCore restore successfully

### US-001-02: Configuration Types Available
**As a** developer implementing terminal features
**I want to** use `TerminalOptions` to access all configurable settings
**So that** no values are hardcoded across the codebase

**Acceptance Criteria:**
- [ ] AC1: `TerminalOptions` contains all properties from PRD §7 (Host, Port, Username, Password, PrivateKeyPath, FontFamily, FontSize, BackgroundColor, ForegroundColor)
- [ ] AC2: Default values match PRD: Port=22, FontFamily="Consolas", FontSize=14

---

## 3. Functional Requirements

| Req ID | Requirement | Priority | PRD Ref |
|--------|-------------|----------|---------|
| FR-001-01 | Create WPF application project targeting .NET 10 | Must | §9 |
| FR-001-02 | Add SSH.NET NuGet package reference (2024.*) | Must | §10 |
| FR-001-03 | Add VtNetCore NuGet package reference (1.*) | Must | §10 |
| FR-001-04 | Create `Controls/Terminal/` folder structure | Must | §9 |
| FR-001-05 | Create `TerminalOptions` class with all configurable properties | Must | §7 |
| FR-001-06 | Create placeholder `MainWindow` that will host the terminal control | Should | — |

---

## 4. Data Model

### 4.1 Entities

#### TerminalOptions
```csharp
public class TerminalOptions
{
    // Connection
    public string Host { get; set; }
    public int Port { get; set; } = 22;
    public string Username { get; set; }
    public string Password { get; set; }
    public string PrivateKeyPath { get; set; }

    // Appearance
    public string FontFamily { get; set; } = "Consolas";
    public double FontSize { get; set; } = 14;
    public Color BackgroundColor { get; set; } = Color.FromRgb(0x1E, 0x1E, 0x1E);
    public Color ForegroundColor { get; set; } = Color.FromRgb(0xCC, 0xCC, 0xCC);

    // Terminal
    public string TerminalType { get; set; } = "xterm-256color";
    public int BufferSize { get; set; } = 65536;
}
```

| Property | Type | Required | Default | Description |
|----------|------|----------|---------|-------------|
| Host | string | Yes | — | SSH server hostname or IP |
| Port | int | No | 22 | SSH port |
| Username | string | Yes | — | SSH username |
| Password | string | No | — | SSH password |
| PrivateKeyPath | string | No | — | Path to private key file |
| FontFamily | string | No | "Consolas" | Monospace font for rendering |
| FontSize | double | No | 14 | Font size in points |
| BackgroundColor | Color | No | #1E1E1E | Terminal background |
| ForegroundColor | Color | No | #CCCCCC | Default text color |
| TerminalType | string | No | "xterm-256color" | Terminal type for SSH |
| BufferSize | int | No | 65536 | SSH stream buffer size |

---

## 5. API Specification

N/A — this feature defines internal types only.

---

## 6. UI Components

### 6.1 Pages

#### MainWindow (Demo Host)
| Aspect | Detail |
|--------|--------|
| **Purpose** | Development test harness for the terminal control |
| **Content** | Placeholder for `SshTerminalControl` (added in FEAT-013) |

---

## 7. Validation Rules

N/A — validation of connection parameters is handled in FEAT-005.

---

## 8. Error Handling

N/A — no runtime logic in this feature.

---

## 9. Security

### 9.1 Data Protection

| Data | Classification | Protection |
|------|----------------|------------|
| Password | Secret | Never hardcode; passed at runtime via TerminalOptions |
| PrivateKeyPath | Sensitive | File path only; key contents never stored in memory longer than needed |

---

## 10. Testing

### 10.1 Unit Tests

| Test ID | Case | Input | Expected | Mocks |
|---------|------|-------|----------|-------|
| UT-001-01 | Default options values | `new TerminalOptions()` | Port=22, FontFamily="Consolas", FontSize=14, TerminalType="xterm-256color" | None |
| UT-001-02 | Custom options | Set all properties | All properties return set values | None |

---

## 11. Implementation Notes

### 11.1 Approach
1. Create the WPF project with `dotnet new wpf`
2. Add NuGet references to `.csproj`
3. Create the `Controls/Terminal/` directory
4. Implement `TerminalOptions.cs`
5. Verify build succeeds

### 11.2 Code Structure
```
SshTerminalPoc/
├── SshTerminalPoc.csproj
├── App.xaml / App.xaml.cs
├── MainWindow.xaml / MainWindow.xaml.cs
└── Controls/
    └── Terminal/
        └── TerminalOptions.cs
```

### 11.3 Dependencies
| Package | Version | Purpose |
|---------|---------|---------|
| SSH.NET | 2024.* | SSH connection and ShellStream |
| VtNetCore | 1.* | VT100/xterm terminal emulation |

---

## 12. References

### PRD Sections
- §9: File Structure — defines the `Controls/Terminal/` layout
- §10: Dependencies — specifies SSH.NET and VtNetCore packages

### Related Features
- FEAT-005: First consumer of TerminalOptions for SSH connection
- FEAT-003: Will add TerminalColorScheme.cs to the same folder
