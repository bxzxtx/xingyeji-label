# -*- coding: utf-8 -*-
# 弹窗 DIY 区几何探针 runner：定位「添加条目上方空白 / 工具条与输入框之间空白」
import subprocess, os, sys

root = r'E:\dayin\winforms-app'
csc = r'C:\Windows\Microsoft.NET\Framework\v3.5\csc.exe'
if not os.path.exists(csc):
    csc = r'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
srcs = ['AssemblyInfo.cs', 'Json.cs', 'Model.cs', 'Pinyin.cs', 'DataStore.cs', 'License.cs', 'LicenseForm.cs', 'Engine.cs', 'PrintService.cs',
        'Theme.cs', 'MainForm.cs', 'MainForm.Logic.cs', 'WheelNumeric.cs', 'WheelCombo.cs',
        'DiyCards.cs', 'UpdateCheck.cs']
args = [csc, '/nologo', '/t:exe',
        '/out:' + os.path.join(root, 'tests', '_dlggeo_probe.exe'),
        '/r:System.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll']
args += [os.path.join(root, s) for s in srcs]
args.append(os.path.join(root, 'tests', '_dlggeo_probe.cs'))
p = subprocess.Popen(args, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
out = p.communicate()[0].decode('gbk', errors='replace')
sys.stdout.buffer.write(out.encode('utf-8'))
print('csc exit=', p.returncode)
if p.returncode != 0:
    sys.exit(1)
p = subprocess.Popen([os.path.join(root, 'tests', '_dlggeo_probe.exe')],
                     stdout=subprocess.PIPE, stderr=subprocess.STDOUT, cwd=root)
try:
    out, _ = p.communicate(timeout=90)
except subprocess.TimeoutExpired:
    p.kill()
    out, _ = p.communicate()
if isinstance(out, bytes):
    out = out.decode('gbk', errors='replace')
sys.stdout.buffer.write(out.encode('utf-8'))
print('run exit=', p.returncode)
