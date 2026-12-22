# -*- coding: utf-8 -*-
# 只跑源码级验证并打印 FAIL 行（_run_all.py 尾部截断会吞掉 FAIL 行，此脚本用于排查）
import os
import subprocess
import sys

ROOT = r'E:\dayin\winforms-app'
PS1 = os.path.join(ROOT, 'tests', '_verify_build.ps1')

p = subprocess.run(
    ['powershell', '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', PS1],
    capture_output=True, timeout=300)
out = p.stdout.decode('gbk', 'replace')
lines = out.splitlines()
fails = [l for l in lines if l.startswith('FAIL')]
for l in fails:
    print(l[:220])
ok = any('VERIFY OK' in l for l in lines)
print('VERIFY OK' if ok and not fails else 'VERIFY FAILED %d' % len(fails))
sys.exit(0 if (ok and not fails) else 1)
