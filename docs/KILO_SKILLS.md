# KILO SKILLS — PATCHFORGE

## Recommended Kilo skills for this project

| Skill | Purpose | Install? | Trust check needed |
|-------|---------|----------|-------------------|
| graphify | Codebase knowledge graph — essential for understanding architecture, file relationships, and impact of changes across the modular adapter system | Yes | Yes (review source first) |
| kilo-config | Kilo configuration management — for setting up commands, agents, skills, AGENTS.md | Yes | Built-in, trusted |

## Skills policy compliance

Before installing any skill:
1. [ ] Inspect source code
2. [ ] Review executable scripts and hooks
3. [ ] Check permissions
4. [ ] Check licensing
5. [ ] Evaluate security
6. [ ] Check duplication (don't install overlapping skills)
7. [ ] Estimate token overhead
8. [ ] Request approval for administrator-level or security-sensitive changes

## Project-specific skills to create

Consider creating PATCHFORGE-specific skills in `.kilo/`:
- `patch-manifest-schema` — validate/author patch manifests
- `winui3-component` — scaffold WinUI 3 views following project conventions
- `adapter-template` — generate a new patch adapter scaffold

## SKILL_REGISTRY.md

Maintained at `E:\patchforge/SKILL_REGISTRY.md` — see that file.

## Installation order
1. graphify (load existing knowledge graph if `graphify-out/` exists; otherwise build from PATCHFORGE source)
2. kilo-config (configure commands/agents)
