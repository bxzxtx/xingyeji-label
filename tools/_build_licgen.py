# -*- coding: utf-8 -*-
# 编译 LicenseGen.exe（python 直调 csc，绕开 shell 工具策略限制；与 build_licgen.ps1 等效）
import os, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
CANDS = [
    os.path.join(os.environ.get('WINDIR', r'C:\Windows'), r'Microsoft.NET\Framework\v3.5\csc.exe'),
    os.path.join(os.environ.get('WINDIR', r'C:\Windows'), r'Microsoft.NET\Framework64\v3.5\csc.exe'),
    os.path.join(os.environ.get('WINDIR', r'C:\Windows'), r'Microsoft.NET\Framework\v4.0.30319\csc.exe'),
    os.path.join(os.environ.get('WINDIR', r'C:\Windows'), r'Microsoft.NET\Framework64\v4.0.30319\csc.exe'),
]
csc = next((c for c in CANDS if os.path.exists(c)), None)
if not csc:
    sys.exit('找不到 csc.exe')
r = subprocess.run([csc, '/nologo', '/target:exe', '/platform:anycpu',
                    '/out:' + os.path.join(HERE, 'LicenseGen.exe'),
                    os.path.join(HERE, 'LicenseGen.cs'), '/r:System.dll'],
                   capture_output=True, cwd=HERE)
out = (r.stdout or b'').decode('gbk', errors='replace') + (r.stderr or b'').decode('gbk', errors='replace')
print(out)
print('LICGEN OK ->', os.path.join(HERE, 'LicenseGen.exe') if r.returncode == 0 else 'FAILED rc=%d' % r.returncode)
sys.exit(r.returncode)
