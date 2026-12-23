# -*- coding: utf-8 -*-
# 只编译 DiySpinnerColumn.cs 的探针：拿原始 csc 错误（PowerShell 会吞 stderr）
import subprocess, os, sys

root = r'E:\dayin\winforms-app'
csc = r'C:\Windows\Microsoft.NET\Framework\v3.5\csc.exe'
if not os.path.exists(csc):
    csc = r'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
args = [csc, '/nologo', '/t:library',
        '/out:' + os.path.join(root, 'tests', '_spin_probe.dll'),
        '/r:System.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
        os.path.join(root, 'DiySpinnerColumn.cs')]
p = subprocess.Popen(args, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
out = p.communicate()[0].decode('gbk', errors='replace')
sys.stdout.buffer.write(out.encode('utf-8'))
print('exit=', p.returncode)
