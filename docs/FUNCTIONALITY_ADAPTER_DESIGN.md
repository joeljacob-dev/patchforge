# FUNCTIONALITY ADAPTER DESIGN — PATCHFORGE

## Design Principles

1. **No unrestricted native DLL injection** — DLL injection into arbitrary processes is a security risk and can cause instability
2. **No bypass of application security** — patches targeting DRM, licensing, authentication, anti-cheat are out of scope
3. **Least privilege** — extensions run with minimal required permissions
4. **Isolation** — faulty extensions cannot crash the host or other extensions
5. **Reversible** — all functionality extensions can be rolled back
6. **Explicit approval** — users must explicitly approve each functionality extension

## Supported Extension Mechanisms (in priority order)

### Mechanism 1: Managed Plugin Loading (.NET applications)

For .NET target applications, load extension assemblies into the target process's AppDomain using `AssemblyLoadContext`.

**How it works:**
1. Target application must expose a plugin API (e.g., `IPlugin` interface)
2. PATCHFORGE loads the extension DLL into a isolated `AssemblyLoadContext`
3. Extension communicates with the target via the exposed plugin API

**Safety:**
- AssemblyLoadContext can be unloaded
- Extension runs in managed code with CLR security
- No native memory corruption risk

**Applicable to:** .NET applications with plugin APIs

---

### Mechanism 2: Out-of-Process Extensions (IPC)

Run extensions as separate processes that communicate with the target via IPC (named pipes, TCP, or COM).

**How it works:**
1. Extension runs as a separate PATCHFORGE-managed process
2. Target application exposes an automation/API interface (if available)
3. Extension sends commands to the target via IPC

**Safety:**
- Process isolation — extension crash doesn't affect target
- Can be killed and restarted independently
- No code injection into target process

**Applicable to:** Applications with COM automation, CLI, or network APIs

---

### Mechanism 3: Windows API Instrumentation (Read-only + limited write)

Use Windows APIs to instrument application behavior without code injection.

**Techniques:**
- `SetWindowsHookEx` for UI-level hooks (message monitoring)
- `EnumWindows`/`GetWindowText` for window inspection
- `GetProcAddress`/`GetModuleHandle` for read-only API inspection
- Registry/INI file monitoring for configuration changes

**Safety:**
- No memory modification of target process
- Uses documented Windows APIs
- Can be cleanly uninstalled

**Applicable to:** UI automation, window management, configuration monitoring

---

### Mechanism 4: Native Hooking (Restricted, Expert Mode Only)

Native function hooking via inline hooks or IAT patching. **Only available in expert mode with explicit user acknowledgment of risks.**

**How it works:**
1. C++ native bridge DLL injected into target process
2. Inline hook or IAT hook redirects target function calls
3. Trampoline preserves original function behavior

**Safety mitigations:**
- Only loaded when a functionality patch requires it
- Hooks are trampoline-based (restorable)
- Rollback removes all hooks
- Target process restart recovers from instability
- Expert mode warning dialog

**Applicable to:** Native Win32 applications without plugin APIs

---

## Functionality Adapter Architecture

```
FunctionalityAdapter
├── ExtensionRegistry — tracks active extensions per target app
├── ExtensionLoader — loads extensions via appropriate mechanism
├── HookManager — manages native hooks (expert mode only)
├── IPCChannel — communicates with out-of-process extensions
└── RollbackManager — reverses extension changes
```

### Extension Lifecycle

1. **Discover** — scan manifest for hooks/extensions targeting installed app
2. **Validate** — check compatibility, permissions, security policy
3. **Approve** — user explicitly approves extension with risk disclosure
4. **Backup** — snapshot target files/state before modification
5. **Load** — load extension via appropriate mechanism
6. **Monitor** — track extension health, resource usage
7. **Unload** — remove extension, restore original state
8. **Rollback** — restore from backup if needed

## Security Policy

| Policy | Rule |
|--------|------|
| DLL Injection | Blocked by default; expert mode only |
| Native Hooking | Blocked by default; expert mode only |
| Managed Plugin Loading | Allowed for .NET apps with plugin APIs |
| Out-of-Process Extensions | Allowed with IPC |
| Windows API Instrumentation | Allowed (read-only hooks) |
| DRM/Licensing/Anti-Cheat | Strictly blocked |
| System Files | Strictly blocked |
| Kernel Drivers | Strictly blocked |

## User Consent Model

Before applying a functionality extension:

```
┌─────────────────────────────────────────────────────────┐
│  PATCHFORGE — Extension Approval Required              │
├─────────────────────────────────────────────────────────┤
│  Extension: Notepad++ Plugin Loader                     │
│  Target: Notepad++ v8.6.2                               │
│  Mechanism: Managed Plugin Loading                      │
│  Changes:                                               │
│    • Load PluginLoader.dll into Notepad++ process       │
│    • Hook WndProc for plugin notifications              │
│  Risks:                                                 │
│    ⚠ May cause application instability                  │
│    ⚠ Extension runs with application privileges         │
│    ⚠ Can be rolled back via PATCHFORGE                  │
│                                                          │
│  [I understand the risks]  [Apply]  [Cancel]            │
└─────────────────────────────────────────────────────────┘
```

## Implementation Phases

### Phase 5a: Managed Plugin Loading
- Implement `ManagedExtensionLoader` for .NET applications
- Support `IPlugin` interface discovery and loading
- Add AssemblyLoadContext isolation

### Phase 5b: Out-of-Process Extensions
- Implement `IpcExtensionHost` for named pipe communication
- Support out-of-process extension processes
- Add process lifecycle management

### Phase 5c: Windows API Instrumentation
- Implement `WinApiInstrumenter` for UI-level hooks
- Support `SetWindowsHookEx` for message monitoring
- Add window enumeration and inspection

### Phase 5d: Native Hooking (Expert Mode)
- Implement C++ native bridge for inline/IAT hooks
- Add expert mode consent dialog
- Implement hook trampoline management

## Files to Create

- `src/PatchForge.Core/Adapters/FunctionalityAdapter.cs` — update with safe architecture
- `src/PatchForge.Core/Adapters/ManagedExtensionLoader.cs` — new
- `src/PatchForge.Core/Adapters/IpcExtensionHost.cs` — new
- `src/PatchForge.Core/Adapters/WinApiInstrumenter.cs` — new
- `src/PatchForge.Core/Adapters/NativeHookBridge.cs` — new (C++ bridge interface)
