from pathlib import Path
import subprocess

root = Path(r'E:\dayin\winforms-app')
engine = root / 'Engine.cs'
original = engine.read_text(encoding='utf-8')
old = 'if (q.preset != null) j = BuildPreset(L, q.preset, q.values, scale);'
bad = 'if (q.preset != null) j = q.job; // NEGATIVE: simulate old snapshot behaviour'
assert old in original, 'target line not found'
engine.write_text(original.replace(old, bad, 1), encoding='utf-8')
try:
    proc = subprocess.run(
        ['powershell', '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File',
         str(root / 'tests' / '_verify_build.ps1')],
        capture_output=True, text=True, encoding='utf-8', errors='replace')
    out = (proc.stdout or '') + (proc.stderr or '')
    for line in out.splitlines():
        if 'FAIL' in line or 'VERIFY' in line:
            print(line.strip())
    print('RETURNCODE', proc.returncode)
finally:
    engine.write_text(original, encoding='utf-8')
    print('Engine.cs restored')
