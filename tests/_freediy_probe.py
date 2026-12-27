# -*- coding: utf-8 -*-
# 渲染探针：BuildFree DIY 分支渲染 text（回归旧 bug：读 label/value 导致只有行尾能画出来）
import subprocess, os, sys

root = r'E:\dayin\winforms-app'
csc = r'C:\Windows\Microsoft.NET\Framework\v3.5\csc.exe'
if not os.path.exists(csc):
    csc = r'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
srcs = ['Json.cs', 'Model.cs', 'Pinyin.cs', 'DataStore.cs', 'License.cs', 'LicenseForm.cs', 'Engine.cs']
args = [csc, '/nologo', '/t:exe',
        '/out:' + os.path.join(root, 'tests', '_freediy_probe.exe'),
        '/r:System.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll']
args += [os.path.join(root, s) for s in srcs]
args.append(os.path.join(root, 'tests', '_freediy_probe.cs'))
p = subprocess.Popen(args, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
out = p.communicate()[0].decode('gbk', errors='replace')
sys.stdout.buffer.write(out.encode('utf-8'))
if p.returncode != 0:
    print('csc exit=', p.returncode)
    sys.exit(1)
p = subprocess.Popen([os.path.join(root, 'tests', '_freediy_probe.exe')],
                     stdout=subprocess.PIPE, stderr=subprocess.STDOUT, cwd=root)
out, _ = p.communicate(timeout=60)
if isinstance(out, bytes):
    out = out.decode('gbk', errors='replace')
sys.stdout.buffer.write(out.encode('utf-8'))
print('run exit=', p.returncode)
