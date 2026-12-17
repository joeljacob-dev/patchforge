# TOKEN CONFIG — PATCHFORGE

Token-saving configuration for the PATCHFORGE project. Goal: minimise context consumption while maintaining engineering quality.

## 1. Documentation rules
- Maintain PROJECT_STATE.md, ARCHITECTURE.md, DECISIONS.md, SKILL_REGISTRY.md (single source of truth)
- Do NOT regenerate unchanged documentation
- Avoid redundant agents; one agent per task
- Return concise reports (few lines)
- Use `file_path:line_number` references when citing code

## 2. File inspection rules
- Never read the whole repository unnecessarily
- Use targeted inspection (grep/glob/read with offset/limit)
- Read files only when needed for the current task
- Prefer searching over browsing

## 3. Reusable scripts
- Store deterministic task scripts in `scripts/`
- Version-control scripts; reuse across phases
- Example: `scripts/validate-manifest.ps1` for manifest schema validation

## 4. Persistent project documentation
- `docs/ARCHITECTURE.md` — system design
- `docs/DECISIONS.md` — technology decisions with rationale
- `docs/PRODUCT_REQUIREMENTS.md` — FR/NFR
- `docs/SECURITY_THREAT_MODEL.md` — threat model
- `docs/GITHUB_DEPENDENCIES.md` — dependency evaluation
- `docs/DEVELOPMENT_ROADMAP.md` — phased plan
- `docs/MVP_DEFINITION.md` — MVP scope
- `docs/SKILL_REGISTRY.md` — installed skills
- `PROJECT_STATE.md` — current status

## 5. AI model policy (token-related)
- Auto Free for routine engineering (low token cost)
- Nemotron Ultra only for complex reasoning when needed (explicit)
- Nemotron Super VL for visual analysis only when needed
- No paid models without explicit approval

## 6. AGENTS.md recommendation
Create `AGENTS.md` at repo root with:
- Build/test commands (`dotnet build`, `dotnet test`)
- Lint/typecheck commands
- Coding conventions (C# style, comment policy)
- Directory structure overview
- Onboarding notes for new agents

## 7. Context budget
- Max output: concise, < 4 lines unless detail requested
- No preamble/postamble
- No emojis unless requested
- No comments in code unless asked
