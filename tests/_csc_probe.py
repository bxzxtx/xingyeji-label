# -*- coding: utf-8 -*-
# 直接调 csc 复现编译错误（build.ps1 的 stderr 包装会吞 csc 错误行）
import subprocess, os, glob

HERE = r'E:\dayin\winforms-app'
csc = r'C:\Windows\Microsoft.NET\Framework\v3.5\csc.exe'
files = ['AssemblyInfo.cs', 'Json.cs', 'Model.cs', 'Pinyin.cs', 'DataStore.cs',
         'Engine.cs', 'PrintService.cs', 'DiyCards.cs', 'MainForm.cs', 'MainForm.Logic.cs',
         'WheelNumeric.cs', 'WheelCombo.cs', 'UpdateCheck.cs', 'Theme.cs', 'Program.cs']
files = [os.path.join(HERE, f) for f in files]
refs = ['/r:System.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll']
tmp = os.path.join(HERE, 'tests', '_csc_probe.exe')
cmd = [csc, '/nologo', '/target:winexe', '/out:' + tmp, '/win32icon:' + os.path.join(HERE, 'app.ico')] + refs + files
p = subprocess.run(cmd, capture_output=True, timeout=300, cwd=HERE)
out = (p.stdout or b'') + b'\n' + (p.stderr or b'')
text = out.decode('gbk', errors='replace')
with open(os.path.join(HERE, 'tests', '_csc_probe.log'), 'w', encoding='utf-8') as f:
    f.write(text)
print('exit=%d' % p.returncode)
for ln in text.splitlines():
    if 'error' in ln.lower():
        try:
            print(ln)
        except Exception:
            print(ln.encode('utf-8', errors='replace'))
if p.returncode == 0:
    os.remove(tmp)
