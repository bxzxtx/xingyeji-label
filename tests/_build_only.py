# -*- coding: utf-8 -*-
# 只跑 build.ps1 并完整落盘输出（_run_all.py 的 step() 只打尾部 3000 字符，会吞 csc 错误行）
import subprocess, sys

ROOT = r'E:\dayin\winforms-app'
p = subprocess.run(['powershell', '-NoProfile', '-ExecutionPolicy', 'Bypass',
                    '-File', ROOT + r'\build.ps1'],
                   capture_output=True, timeout=600, cwd=ROOT)
out = (p.stdout or b'') + b'\n' + (p.stderr or b'')
text = out.decode('gbk', errors='replace')
with open(ROOT + r'\tests\_build_full.log', 'w', encoding='utf-8') as f:
    f.write(text)
sys.stdout.buffer.write(('exit=%d\n' % p.returncode).encode('utf-8'))
for ln in text.splitlines():
    if 'error' in ln.lower() or '错误' in ln:
        sys.stdout.buffer.write((ln + '\n').encode('utf-8'))
