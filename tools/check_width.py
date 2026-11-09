"""Verify authored code without requiring an initialized Git repository."""
from pathlib import Path
import sys

root = Path(__file__).resolve().parents[1]
problems = []
for path in root.rglob('*'):
    if not path.is_file() or any(p in {'.git', 'bin', 'obj', 'artifacts'} for p in path.relative_to(root).parts):
        continue
    if path.suffix not in {'.cs', '.csproj', '.props', '.targets', '.slnx', '.axaml'}:
        continue
    for number, line in enumerate(path.read_text(encoding='utf-8-sig').splitlines(), 1):
        if len(line) > 140:
            problems.append(f'{path.relative_to(root)}:{number}: {len(line)} characters; maximum 140')
print('\n'.join(problems) if problems else 'Line-width verification passed.')
sys.exit(bool(problems))
