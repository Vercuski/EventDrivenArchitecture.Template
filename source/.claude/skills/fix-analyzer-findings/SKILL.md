---
name: fix-analyzer-findings
description: Fix VBB architecture findings and other build errors or warnings in this service. Use when a build or verify_service reports a VBB rule, or any warning (warnings are errors here).
---

# Fix analyzer findings

1. **Get the findings.** Call the `factory` MCP server's `verify_service` (its `architectureFindings` list has the rule,
   file and line), or run `dotnet build --no-incremental` and read the `error VBB....` lines.
2. **Understand the rule.** Call `explain_rule` with its ID, or read the table in `AGENTS.md`. The usual fixes:
   - VBB1001: an inner layer uses an outer one. Move the code inwards, or put an interface in the inner layer.
   - VBB1002: a library where it doesn't belong. In a slice, use `IEventPublisher` or `IEventHandler<TEvent>` instead of the
     messaging library. Code for one broker goes in `Event-Driven-Architecture.Infrastructure/Messaging/Providers/`.
   - VBB1003: one feature uses another feature's types. Publish an event and handle it: see the `add-event` skill.
   - VBB1004: add `sealed`.
   - VBB1005: move the endpoint or handler under `Features/<Feature>/`.
   - VBB1006: rename the class to end in `Endpoint`, `Handler` or `Validator`.
   - VBB0001: `AddSlices` in `Event-Driven-Architecture.Api/Common/SliceInfrastructure.cs` has the wrong shape. Restore it.
3. **Fix the code, not the rule.** Never add `#pragma warning disable`, `[SuppressMessage]`, `NoWarn` or an
   `.editorconfig` severity for a VBB rule, and never change the `vbb_*` settings to make a finding go away. If a rule seems
   wrong for a real design need, stop and ask.
4. **Fix other warnings the same way**, because the build treats warnings as errors.
5. **Verify again** until the build is clean and the tests pass.
