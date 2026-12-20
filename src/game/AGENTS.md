<!-- AIBRIDGE:START {"assistant":"aibridge","templateId":"unity-integration","version":11,"target":"root-rule"} -->
## AIBridge Bootstrap

**CLI Alias**: `$CLI = ./.aibridge/cli/AIBridgeCLI.exe`
- `$CLI` points to the project-local AIBridge CLI. In PowerShell, assign `$CLI = "./.aibridge/cli/AIBridgeCLI.exe"`, then run `& $CLI <command> [action] [options]`

**Common Commands**:
```bash
$CLI compile unity
$CLI get_logs --logType Error
$CLI editor log --message "Hello" --logType Warning
```

**Routing Rules**:
- Quick tasks: answer or execute directly without loading `aibridge-development-workflow` for pure Q&A, code explanation, simple search/display, or tasks with no code or Unity asset changes and no review, validation, or root-cause verdict
- Workflow tasks: load `aibridge-development-workflow` first when the task requires code or Unity asset changes, persistent AGENTS/Skill/workflow rule changes, root-cause debugging, Runtime/log evidence, or a risk review/validation verdict
- After entering the workflow, `aibridge-development-workflow` reads harness-readiness as Preflight gate, chooses the task branch, and decides whether to load additional Skills

**Skill Loading**:
- Load `aibridge-development-workflow` from `/.aibridge/skills/aibridge-development-workflow/SKILL.md` before workflow tasks
- AIBridge Skills are installed under `/.aibridge/skills/<skill-name>/SKILL.md`; load sibling Skills from that directory when this root rule or the workflow requires them

**Temporary Files**:
- Store short-lived Agent and script output under `.aibridge/tmp/`; do not write `tmp_*` or `tmp-*` files to `.aibridge/`

**Project Version**:
- Current Unity version: 6000.6.11f1
- Current C# language requirement: compatible with C# 9.0; do not use newer syntax
- Object identity: prefer `--entityId` on this Unity version; `--instanceId` remains a wire-compatible alias and should not be recommended as the primary parameter

**Current Capabilities**:
- Project-side capabilities are authoritative in this Root Rule and installed workflow rules; do not call `$CLI harness status` for Code Index, Skill, or assistant enablement/freshness preflight. Optional diagnostic snapshot: `.aibridge/harness/capabilities.json`. Selected assistants: codex. Skill root: .aibridge/skills. Code Index: disabled. External agent/sub-agent capability: unknown to Unity
- Code Index: disabled. Do not load `aibridge-code-index` or call `code_index`
<!-- AIBRIDGE:END -->
