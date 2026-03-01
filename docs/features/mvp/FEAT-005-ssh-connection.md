# FEAT-005: SSH Connection Management

## Metadata

| Attribute | Value |
|-----------|-------|
| **Feature ID** | FEAT-005 |
| **Title** | SSH Connection Management |
| **Category** | MVP |
| **Priority** | P0 (Critical) |
| **PRD Sections** | §6 F-001, §8 Threading Model |
| **Depends On** | FEAT-001 (TerminalOptions) |
| **Dependents** | FEAT-007 (Terminal Emulation), FEAT-011 (Keyboard Input) |
| **Estimated Complexity** | M (3-5 days) |

---

## 1. Overview

### 1.1 Purpose
Manage the full SSH connection lifecycle using SSH.NET: connect (password or private key), create a ShellStream, run a background read loop, handle disconnection, and dispose resources cleanly. This is the foundation of `TerminalSession.cs`.

### 1.2 Scope
**In Scope:**
- `SshClient` creation and connection (password and private key auth)
- `ShellStream` creation with `xterm-256color` terminal type
- Background read loop that reads from ShellStream
- Connection lifecycle events: `Connected`, `Disconnected`, `ErrorOccurred`
- `ConnectAsync()` and `Disconnect()` methods
- `IDisposable` implementation for clean resource disposal
- Error handling for SSH-specific exceptions
- Auto-reconnect option with exponential backoff

**Out of Scope:**
- VtNetCore integration / data processing (FEAT-007)
- Writing user input to ShellStream (FEAT-011)
- Window change requests (FEAT-015)

### 1.3 Key Decisions
- Background read loop runs on a dedicated thread (not Task.Run) for continuous I/O
- All events are raised; consumers (FEAT-007) decide how to dispatch to UI thread
- `ConnectAsync` wraps the blocking `SshClient.Connect()` in `Task.Run` to avoid UI freezes

### 1.4 Assumptions
> [!NOTE]
> **Implementation Assumptions:** The following choices are NOT specified in the PRD:
> - [ASSUMPTION] Read loop uses a `byte[]` buffer of 4096 bytes per read. The PRD specifies 65536 for ShellStream buffer but not the read chunk size.
> - [ASSUMPTION] Auto-reconnect uses exponential backoff: 1s, 2s, 4s, 8s, max 30s, max 5 retries. PRD says "exponential backoff" without specifying parameters.
> - [ASSUMPTION] `CancellationToken` is used to cleanly stop the background read loop on disconnect/dispose.

---

## 2. User Stories & Acceptance Criteria

### US-005-01: Password Authentication
**As a** user
**I want to** connect to an SSH server using username and password
**So that** I can access a remote shell

**Acceptance Criteria:**
- [ ] AC1: `ConnectAsync()` connects successfully with valid password credentials
- [ ] AC2: `Connected` event fires after successful connection
- [ ] AC3: `ErrorOccurred` event fires with `SshAuthenticationException` on wrong password
- [ ] AC4: UI does not freeze during connection

### US-005-02: Private Key Authentication
**As a** user
**I want to** connect using a private key file
**So that** I can use key-based authentication

**Acceptance Criteria:**
- [ ] AC1: `ConnectAsync()` connects with a valid private key file path
- [ ] AC2: Private key with passphrase is supported
- [ ] AC3: `ErrorOccurred` fires if key file is missing or invalid

### US-005-03: Disconnect and Cleanup
**As a** user
**I want to** disconnect from the SSH server cleanly
**So that** all resources are released and I can reconnect

**Acceptance Criteria:**
- [ ] AC1: `Disconnect()` stops the background read loop
- [ ] AC2: `Disconnected` event fires
- [ ] AC3: `SshClient` and `ShellStream` are disposed
- [ ] AC4: Calling `ConnectAsync()` after `Disconnect()` works (reconnection)

### US-005-04: Connection Loss Handling
**As a** user
**I want to** be notified when the connection drops unexpectedly
**So that** I can see the error and optionally reconnect

**Acceptance Criteria:**
- [ ] AC1: `Disconnected` event fires when the server closes the connection
- [ ] AC2: `ErrorOccurred` event provides the exception details
- [ ] AC3: No unhandled exceptions crash the application

---

## 3. Functional Requirements

| Req ID | Requirement | Priority | PRD Ref |
|--------|-------------|----------|---------|
| FR-005-01 | Connect with password auth via `SshClient(host, port, username, password)` | Must | §6 F-001 |
| FR-005-02 | Connect with private key auth via `PrivateKeyFile` | Must | §6 F-001 |
| FR-005-03 | Create ShellStream with `xterm-256color`, configurable columns/rows, bufferSize=65536 | Must | §6 F-001 |
| FR-005-04 | Run background read loop on ShellStream | Must | §8 |
| FR-005-05 | Raise `DataReceived` event with byte[] payload from read loop | Must | §8 |
| FR-005-06 | Raise `Connected` event after successful connection | Must | §6 F-001 |
| FR-005-07 | Raise `Disconnected` event on clean or unexpected disconnect | Must | §6 F-001 |
| FR-005-08 | Raise `ErrorOccurred` event with exception details | Must | §6 F-001 |
| FR-005-09 | `ConnectAsync()` must not block the UI thread | Must | §6 F-001 |
| FR-005-10 | `Disconnect()` stops read loop and disposes SSH resources | Must | §6 F-001 |
| FR-005-11 | Implement `IDisposable` for deterministic cleanup | Must | §6 F-001 |
| FR-005-12 | Handle `SshAuthenticationException`, `SocketException`, `SshConnectionException` | Must | §6 F-001 |
| FR-005-13 | Auto-reconnect with exponential backoff (optional, configurable) | Should | §6 F-001 |
| FR-005-14 | Expose `ShellStream` for writing by other features (FEAT-011) | Must | — |
| FR-005-15 | Expose method to send window-change request (used by FEAT-015) | Must | §6 F-001 |

---

## 4. Data Model

### 4.1 Entities

#### TerminalSession (SSH portion)
```csharp
public class TerminalSession : IDisposable
{
    private SshClient _client;
    private ShellStream _stream;
    private CancellationTokenSource _readCts;
    private Thread _readThread;

    public bool IsConnected => _client?.IsConnected == true;
    public ShellStream Stream => _stream;

    // Events
    public event EventHandler Connected;
    public event EventHandler Disconnected;
    public event EventHandler<byte[]> DataReceived;
    public event EventHandler<Exception> ErrorOccurred;

    public Task ConnectAsync(TerminalOptions options, int columns = 80, int rows = 24);
    public void Disconnect();
    public void SendWindowChangeRequest(int columns, int rows);
    public void Dispose();
}
```

---

## 5. API Specification

N/A — internal class; public API is exposed through FEAT-013 (UserControl).

---

## 6. UI Components

N/A — no UI in this feature.

---

## 7. Validation Rules

### 7.1 Field Validations

| Field | Rule | Error Message |
|-------|------|---------------|
| Host | Not null or empty | "Host is required" |
| Username | Not null or empty | "Username is required" |
| Password / PrivateKeyPath | At least one must be provided | "Either Password or PrivateKeyPath is required" |
| Port | 1-65535 | "Port must be between 1 and 65535" |

---

## 8. Error Handling

### 8.1 Error Scenarios

| Scenario | Trigger | Response | User Message | Log Level |
|----------|---------|----------|--------------|-----------|
| Auth failure | Wrong password or invalid key | Raise `ErrorOccurred` | "Authentication failed" | Error |
| Connection refused | Server unreachable | Raise `ErrorOccurred` | "Connection refused: {host}:{port}" | Error |
| Connection timeout | Network timeout | Raise `ErrorOccurred` | "Connection timed out" | Error |
| Connection dropped | Server closes connection | Stop read loop, raise `Disconnected` + `ErrorOccurred` | "Connection lost" | Warn |
| Stream read error | IOException during read | Stop read loop, raise `ErrorOccurred` | "Read error: {message}" | Error |

### 8.2 Edge Cases

| Case | Detection | Handling |
|------|-----------|----------|
| Double connect | `IsConnected == true` when `ConnectAsync` called | Disconnect first, then reconnect |
| Dispose while connected | `Dispose()` called | Call `Disconnect()` internally |
| Connect after dispose | `_disposed == true` | Throw `ObjectDisposedException` |

---

## 9. Security

### 9.1 Data Protection

| Data | Classification | Protection |
|------|----------------|------------|
| Password | Secret | Held in memory only during connection; not logged |
| PrivateKeyPath | Sensitive | File read by SSH.NET; path not logged |
| SSH traffic | Encrypted | SSH.NET handles encryption |

---

## 10. Testing

### 10.1 Unit Tests

| Test ID | Case | Input | Expected | Mocks |
|---------|------|-------|----------|-------|
| UT-005-01 | Validate missing host | Options with null Host | ArgumentException | None |
| UT-005-02 | Validate missing username | Options with null Username | ArgumentException | None |
| UT-005-03 | Validate no credentials | Options with null Password and null PrivateKeyPath | ArgumentException | None |
| UT-005-04 | Validate port range | Port = 0 | ArgumentException | None |
| UT-005-05 | Dispose releases resources | Create, connect, dispose | No exceptions, IsConnected=false | Mock SshClient |

### 10.2 Integration Tests

| Test ID | Case | Setup | Steps | Expected |
|---------|------|-------|-------|----------|
| IT-005-01 | Password auth connect | Running SSH server | ConnectAsync with password | Connected event fires, IsConnected=true |
| IT-005-02 | Private key auth connect | SSH server + key pair | ConnectAsync with key path | Connected event fires |
| IT-005-03 | Wrong password | Running SSH server | ConnectAsync with bad password | ErrorOccurred fires with SshAuthenticationException |
| IT-005-04 | Disconnect | Connected session | Call Disconnect() | Disconnected event fires, IsConnected=false |
| IT-005-05 | Data received | Connected session | Remote sends data | DataReceived event fires with byte[] |

---

## 11. Implementation Notes

### 11.1 Approach
1. Create `TerminalSession.cs` in `Controls/Terminal/`
2. Implement `ConnectAsync`: validate options, create `SshClient`, connect via `Task.Run`, create `ShellStream`, start read thread
3. Implement read loop: `while (!cancelled) { read from stream; raise DataReceived; }`
4. Implement `Disconnect`: cancel token, join thread, dispose stream + client
5. Implement `IDisposable` calling `Disconnect`
6. Add `SendWindowChangeRequest` passthrough to `ShellStream`

### 11.2 Code Structure
```
Controls/Terminal/
  TerminalSession.cs    (this feature: SSH connection portion)
```

### 11.3 Threading Pattern (Cross-Cutting)
```
Background read thread:
  while (!cancellationToken.IsCancellationRequested)
  {
      int bytesRead = stream.Read(buffer, 0, buffer.Length);
      if (bytesRead > 0)
          DataReceived?.Invoke(this, buffer[..bytesRead]);
      else
          break; // stream closed
  }
```

Consumers of `DataReceived` (FEAT-007) are responsible for marshalling to the UI thread via `Dispatcher.InvokeAsync`.

---

## 12. References

### PRD Sections
- §6 F-001: SSH Connection Management — full requirements
- §8: Threading Model — background read loop pattern

### Related Features
- FEAT-001: Provides TerminalOptions consumed by ConnectAsync
- FEAT-007: Subscribes to DataReceived to feed VtNetCore
- FEAT-011: Writes to ShellStream for user input
- FEAT-015: Calls SendWindowChangeRequest on resize
