# -*- coding: utf-8 -*-
# 星野集本地编译链 runner：verify → negative → build → zip
# 由 python 直接执行（宿主 PowerShell 工具故障，csc 无法从命令行直调），
# 与自动化链 078e97c9 的 5 步流程完全一致，任何一步失败立即停止并如实报告。
import subprocess, sys, os, hashlib, zipfile, struct, time

ROOT = r'E:\dayin\winforms-app'
PY = sys.executable

def run(cmd, timeout=600, cwd=None):
    p = subprocess.run(cmd, capture_output=True, text=True,
                       errors='replace', timeout=timeout, cwd=cwd or ROOT)
    out = (p.stdout or '') + (p.stderr or '')
    return p.returncode, out

def step(name, cmd, expect, timeout=600):
    print('==== %s ====' % name, flush=True)
    rc, out = run(cmd, timeout=timeout)
    tail = out.strip()[-3000:]
    print('exit=%d' % rc, flush=True)
    print(tail, flush=True)
    if expect and expect not in out:
        print('!! STEP FAILED: expected %r in output' % expect, flush=True)
        sys.exit(2)
    return out

# 1) 源码级验证（编译 verify.dll + 断言）
step('VERIFY', ['powershell', '-NoProfile', '-ExecutionPolicy', 'Bypass',
                '-File', os.path.join(ROOT, 'tests', '_verify_build.ps1')],
     'VERIFY OK', timeout=300)

# 2) 负向对照（30 case，自带备份还原）
step('NEGATIVE', [PY, os.path.join(ROOT, 'tests', '_negative21.py')],
     'NEGATIVE21 OK', timeout=900)

# 3) 编译 exe（csc v3.5，含签名钩子 SKIP）
step('BUILD', ['powershell', '-NoProfile', '-ExecutionPolicy', 'Bypass',
               '-File', os.path.join(ROOT, 'build.ps1')],
     'OK -> ', timeout=300)

exe = os.path.join(ROOT, 'XingYeJiLabel.exe')
zipPath = os.path.join(ROOT, 'XingYeJiLabel.zip')
mtime = os.path.getmtime(exe)
print('exe mtime:', time.strftime('%Y-%m-%d %H:%M:%S', time.localtime(mtime)), flush=True)
cutoff = time.mktime(time.strptime('2026-12-22 19:10:00', '%Y-%m-%d %H:%M:%S'))
if mtime <= cutoff:
    print('!! exe mtime not newer than 19:10', flush=True)
    sys.exit(3)

# 4) zip 重打 + md5/sha256
def md5f(p):
    h = hashlib.md5()
    with open(p, 'rb') as f:
        for chunk in iter(lambda: f.read(65536), b''):
            h.update(chunk)
    return h.hexdigest()

exe_md5 = md5f(exe)
with zipfile.ZipFile(zipPath, 'w', zipfile.ZIP_DEFLATED) as z:
    z.write(exe, 'XingYeJiLabel.exe')
    # config 必须随包：useLegacyV2RuntimeActivationPolicy + supportedRuntime。
    # 缺 config 时无 .NET 3.5 的机器走 CLR4，混合模式程序集加载直接崩
    # （实测报「混合模式程序集是针对 v2.0.50727 版的运行时生成的」）
    cfg = os.path.join(ROOT, 'XingYeJiLabel.exe.config')
    if os.path.exists(cfg):
        z.write(cfg, 'XingYeJiLabel.exe.config')
    # 单文件版程序仍只有一个 exe；fonts/ 为可选内置手写字体，不解压也能运行
    fontDir = os.path.join(ROOT, 'fonts')
    if os.path.isdir(fontDir):
        for fn in sorted(os.listdir(fontDir)):
            z.write(os.path.join(fontDir, fn), 'fonts/' + fn)
with zipfile.ZipFile(zipPath) as z:
    inner_md5 = hashlib.md5(z.read('XingYeJiLabel.exe')).hexdigest()
    bad = z.testzip()   # None = 无损坏项
sha = hashlib.sha256(open(zipPath, 'rb').read()).hexdigest()
print('zip rebuilt:', zipPath, os.path.getsize(zipPath), flush=True)
print('exe md5 :', exe_md5, flush=True)
print('zip内 md5:', inner_md5, flush=True)
print('md5 一致:', exe_md5 == inner_md5, flush=True)
print('zip sha256:', sha, flush=True)

# 5) 非单文件版 + NSIS 安装版（多文件 zip + Setup.exe）
step('VARIANTS', [PY, os.path.join(ROOT, 'tools', 'build_variants.py')],
     'XingYeJiLabel-Setup.exe', timeout=300)
print('ALL DONE', flush=True)
