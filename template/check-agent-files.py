"""Checks the files that --agents generates, from inside a generated solution: every path, type and skill they name
exists. Usage: check-agent-files.py <solution name>"""
import json
import pathlib
import re
import sys

name = sys.argv[1]
root = pathlib.Path(".")
errors = []
claude = root / "CLAUDE.md"
skills = {path.parent.name: path for path in sorted(root.glob(".claude/skills/*/SKILL.md"))}
files = [root / "AGENTS.md", *([claude] if claude.exists() else []), *skills.values()]
text = {file: file.read_text(encoding="utf-8") for file in files}
code = "\n".join(path.read_text(encoding="utf-8") for path in root.glob("*/**/*.cs") if "obj" not in path.parts)

server = json.loads((root / ".mcp.json").read_text(encoding="utf-8"))["mcpServers"]["factory"]
if server["command"] != "dotnet" or server["args"] != ["tool", "exec", "Vercuski.Factory.Mcp", "--", "--workspace", "."]:
    errors.append(".mcp.json does not start the factory's MCP server on this folder")

path_pattern = re.compile(r"`((?:" + re.escape(name) + r"\.|\.github/|deploy/|\.claude/)[^`\s]*|[\w.]+\.(?:md|json|cs))`")
type_pattern = re.compile(r"`(I?[A-Z][A-Za-z]+(?:Async|Bus|Context|Publisher|Handler|Work|Endpoint|Registration))\b[^`]*`")
for file, content in text.items():
    for reference in sorted(set(path_pattern.findall(content))):
        if "<" in reference and "/" not in reference:
            continue  # a namespace
        # The part before a placeholder has to exist. A bare file name may be anywhere.
        target = reference.split("<")[0]
        if not (root / target).exists() and not ("/" not in target and any(root.glob(f"*/**/{target}"))):
            errors.append(f"{file} names {reference}, which was not generated")
    for reference in sorted(set(type_pattern.findall(content))):
        if reference != "SaveChangesAsync" and not re.search(rf"\b{reference}\b", code):
            errors.append(f"{file} names {reference}, which is not in the code")
    for skill in sorted(set(re.findall(r"`((?:add|fix)-[a-z-]+)`", content)) - set(skills)):
        errors.append(f"{file} names the skill {skill}, which was not generated")

for skill, file in skills.items():
    header = re.match(r"---\nname: ([a-z-]+)\ndescription: ([^\n]+)\n---\n", text[file])
    if not header or header.group(1) != skill or len(header.group(2)) > 1024:
        errors.append(f"{file} does not start with its name and description")
if claude.exists():
    if "\n@AGENTS.md\n" not in text[claude]:
        errors.append("CLAUDE.md does not import AGENTS.md")
    for skill in sorted(set(skills) - set(re.findall(r"`((?:add|fix)-[a-z-]+)`", text[claude]))):
        errors.append(f"CLAUDE.md does not name the skill {skill}")
    if not skills:
        errors.append("CLAUDE.md was generated without skills")
elif skills:
    errors.append("skills were generated without CLAUDE.md")

analyzers = "vbb_layers" in (root / ".editorconfig").read_text(encoding="utf-8")
if analyzers != ("VBB1001" in text[files[0]]) or (not analyzers and "VBB" in "".join(text.values())):
    errors.append("the agent files list the VBB rules without the analyzers, or the other way round")

if errors:
    sys.exit("\n".join(errors))
print(f"agent files name only what exists, {len(skills)} skills")
