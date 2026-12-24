# CLAUDE.md

The rules for this service are in AGENTS.md, shared with every coding agent:

@AGENTS.md

## Claude Code

<!--#if (SourceGenerators) -->
- Skills in `.claude/skills/` cover the common changes: `add-feature-slice`, `add-event`, `add-ef-migration` and
  `fix-analyzer-findings`.
<!--#else -->
- Skills in `.claude/skills/` cover the common changes: `add-feature-slice`, `add-event` and `add-ef-migration`.
<!--#endif -->
- When the `factory` MCP server is connected (see `.mcp.json`), run its `verify_service` tool before saying a change is
  done.
