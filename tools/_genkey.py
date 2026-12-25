# -*- coding: utf-8 -*-
# 一次性工具：生成 RSA 2048 密钥对（公钥/私钥 XML），与 build.ps1 同链路调用 powershell
import subprocess, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
p = subprocess.run(['powershell', '-NoProfile', '-ExecutionPolicy', 'Bypass',
                    '-File', os.path.join(HERE, '_genkey.ps1')], capture_output=True)
out = (p.stdout or b'').decode('gbk', errors='replace')
err = (p.stderr or b'').decode('gbk', errors='replace')
print(out.strip())
if err.strip():
    print('STDERR:', err.strip()[:300])
sys.exit(p.returncode)
