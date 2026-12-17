# BINARY PATCHING RESEARCH — PATCHFORGE

## Evaluation Summary

This document evaluates binary patching libraries for the four modification categories in PATCHFORGE. No single library supports all categories — different libraries are appropriate for different binary types.

## Libraries Evaluated

### DeltaSharp

| Property | Value |
|----------|-------|
| Repo | github.com/israellot/DeltaSharp |
| License | MIT |
| .NET Support | .NET 6, 7, 8, 9, 10, 11, netstandard2.0 |
| Purpose | Binary diff generation and patch application |

**Strengths:**
- Purpose-built for binary delta (diff/patch) operations
- Actively maintained
- MIT license (permissive)
- .NET 10 compatible

**Weaknesses:**
- Focused on binary delta, not PE-specific manipulation
- Limited documentation

**Best for:** Binary delta generation and application (category 4)

---

### AsmResolver

| Property | Value |
|----------|-------|
| Repo | github.com/Washi1337/AsmResolver |
| License | MIT |
| .NET Support | .NET 6, 7, 8, 9, 10, netstandard2.0 |
| Purpose | PE file and .NET module read/write/modify |

**Strengths:**
- Comprehensive PE file parsing and modification
- Supports .NET module metadata manipulation
- Can read, modify, and write PE executables and DLLs
- Actively maintained (3500+ commits)
- MIT license

**Weaknesses:**
- Complex API surface
- .NET module modification requires understanding of CLR metadata

**Best for:** Managed .NET assemblies (category 2), Native PE executables (category 3)

---

### PeNet

| Property | Value |
|----------|-------|
| Repo | github.com/secana/PeNet |
| License | MIT |
| .NET Support | .NET 10 |
| Purpose | PE header parsing |

**Strengths:**
- Lightweight PE parser
- .NET 10 target
- MIT license

**Weaknesses:**
- Parser-focused, limited write/modify capabilities
- Less feature-complete than AsmResolver

**Best for:** PE header reading (supplementary to AsmResolver)

---

### SNR Patch Engine

| Property | Value |
|----------|-------|
| License | MIT |
| Purpose | C# search/replace with masks for binary patching |

**Strengths:**
- Simple pattern-based binary patching
- MIT license

**Weaknesses:**
- Less actively maintained
- Limited to search/replace, no delta generation

**Best for:** Simple binary pattern patches (supplementary)

---

## Library Selection by Category

| Category | Library | Rationale |
|----------|---------|-----------|
| **1. Managed .NET assemblies** | AsmResolver | Full PE + .NET metadata read/write/modify |
| **2. Native PE executables** | AsmResolver | PE file modification, section editing, import/export table |
| **3. Native DLLs** | AsmResolver | PE DLL modification, export table patching |
| **4. Binary delta generation** | DeltaSharp | Purpose-built binary diff |
| **5. Binary delta application** | DeltaSharp | Purpose-built binary patch apply |

## Implementation Plan

### Phase 4a: Add NuGet Dependencies
- Add `DeltaSharp` NuGet package to PatchForge.Core
- Add `AsmResolver` NuGet package to PatchForge.Core
- Remove `PeNet` (superseded by AsmResolver)

### Phase 4b: Update BinaryAdapter
- Rewrite `BinaryAdapter` to use DeltaSharp for delta patch apply
- Use AsmResolver for PE file validation and modification
- Add PE integrity verification (import/export table, checksum)

### Phase 4c: Add Managed Assembly Adapter
- Create `ManagedAssemblyAdapter` for .NET DLL modification using AsmResolver
- Support metadata token patching, method body modification, attribute injection

## Security Considerations

- All binary modifications must be verified with SHA-256 before and after
- PE files must be validated for import/export table consistency
- .NET assemblies must be validated for metadata token consistency
- Binary patches must include rollback information (original bytes)
- No modifications to signed binaries without invalidating signature (documented)

## Licensing Compliance

All selected libraries are MIT licensed — compatible with PATCHFORGE's MIT/Apache-2.0 licensing approach.
