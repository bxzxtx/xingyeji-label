# -*- coding: utf-8 -*-
# 授权探针驱动：LicenseGen 真实签发 5 个注册码 → 编译 License.cs+探针 → 运行断言
import subprocess, os, sys, shutil
ROOT = r'E:\dayin\winforms-app'
TOOLS = os.path.join(ROOT, 'tools')
TESTS = os.path.join(ROOT, 'tests')
EXE = os.path.join(TOOLS, 'LicenseGen.exe')

def sign(mc, *args):
    r = subprocess.run([EXE, 'sign', mc] + list(args), capture_output=True, cwd=TOOLS)
    o = r.stdout.decode('gbk', errors='replace')
    lines = o.splitlines()
    if r.returncode != 0 or len(lines) < 3:
        print('SIGN FAIL rc=%d out=%r' % (r.returncode, o)); sys.exit(2)
    return lines[-1].strip()

# 机器码钩子 A1B2-C3D4-E5F6-0708；"今天"=2026-12-25（探针内固定）
M = 'A1B2-C3D4-E5F6-0708'
OTHER = 'FFFF-EEEE-DDDD-CCCC'
codes = [
    sign(M, '测试用户'),            # 0 默认一年
    sign(M, '2027-06-30', '指定到期'),  # 1
    sign(M, '0', '永久用户'),        # 2 永久
    sign(M, '2026-12-24', '过期用户'),  # 3 已过期（今天 2026-12-25）
    sign(OTHER, '0', '他机用户'),    # 4 换机器
]
open(os.path.join(TOOLS, 'codes.txt'), 'w', encoding='utf-8').write('\n'.join(codes))

# 编译：License.cs + 探针（v3.5 csc，与主程序同链路）
out = os.path.join(TESTS, '_lic_probe.exe')
csc = r'C:\Windows\Microsoft.NET\Framework\v3.5\csc.exe'
r = subprocess.run([csc, '/nologo', '/target:exe', '/platform:anycpu', '/out:' + out,
                    os.path.join(ROOT, 'License.cs'), os.path.join(TESTS, '_lic_probe.cs'),
                    '/r:System.dll'], capture_output=True, cwd=TESTS)
o = (r.stdout or b'').decode('gbk', errors='replace') + (r.stderr or b'').decode('gbk', errors='replace')
if r.returncode != 0:
    print('PROBE BUILD FAIL:', o[-1200:]); sys.exit(3)

r = subprocess.run([out], capture_output=True, cwd=TESTS)
print((r.stdout or b'').decode('gbk', errors='replace'))
try: os.remove(out)
except OSError: pass
sys.exit(r.returncode)
