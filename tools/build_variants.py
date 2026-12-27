# -*- coding: utf-8 -*-
"""
构建「非单文件版」与「安装版」（Win7 SP1 / .NET 3.5，零第三方运行时依赖）。

产物：
  dist-multi/                     多文件绿色版目录（exe + Shared.dll + config + 图标 + 说明）
  XingYeJiLabel-multi-win.zip     多文件绿色版压缩包
  XingYeJiLabel-Setup.exe         NSIS 标准安装包（可选择安装位置、开始菜单/桌面快捷方式、卸载）

拆分方式：把纯公共类（Json / Pinyin / WheelNumeric / WheelCombo / Theme）编译为
XingYeJiLabel.Shared.dll，主程序 exe 引用它；单文件版 build.ps1 仍把所有源码
编译进单个 exe，两条链路互不干扰。
"""
import os, re, shutil, subprocess, sys, zipfile, hashlib

ROOT = r'E:\dayin\winforms-app'
MAKENSIS = os.environ.get('MAKENSIS', r'E:\dayin\_tools\nsis3\nsis-3.08\makensis.exe')
CSC_CANDIDATES = [
    r'C:\Windows\Microsoft.NET\Framework\v3.5\csc.exe',
    r'C:\Windows\Microsoft.NET\Framework64\v3.5\csc.exe',
    r'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe',
]

SHARED = ['Json.cs', 'Pinyin.cs', 'WheelNumeric.cs', 'WheelCombo.cs', 'Theme.cs']
MAIN = ['AssemblyInfo.cs', 'Model.cs', 'DataStore.cs', 'License.cs', 'LicenseForm.cs',
        'Engine.cs', 'PrintService.cs', 'DiyCards.cs', 'MainForm.cs', 'MainForm.Logic.cs',
        'UpdateCheck.cs', 'Program.cs']

def run(cmd, cwd=ROOT):
    p = subprocess.run(cmd, cwd=cwd, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    out = p.stdout.decode('gbk', errors='replace')
    if out.strip():
        print(out.strip())
    if p.returncode != 0:
        raise RuntimeError('command failed (%d): %s' % (p.returncode, ' '.join(cmd)))
    return out

def hash_of(path):
    h_md5, h_sha = hashlib.md5(), hashlib.sha256()
    with open(path, 'rb') as f:
        for chunk in iter(lambda: f.read(65536), b''):
            h_md5.update(chunk); h_sha.update(chunk)
    return h_md5.hexdigest(), h_sha.hexdigest()

def main():
    csc = next((c for c in CSC_CANDIDATES if os.path.exists(c)), None)
    if not csc:
        raise RuntimeError('找不到 csc.exe')
    ver = re.search(r'AssemblyVersion\("([^"]+)"\)',
                    open(os.path.join(ROOT, 'AssemblyInfo.cs'), encoding='utf-8').read()).group(1)
    out = os.path.join(ROOT, 'dist-multi')
    if os.path.exists(out):
        shutil.rmtree(out)
    os.makedirs(out)
    refs = ['/r:System.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll']

    print('=== 1/4 编译 XingYeJiLabel.Shared.dll ===')
    run([csc, '/nologo', '/target:library', '/out:' + os.path.join(out, 'XingYeJiLabel.Shared.dll')]
        + refs + [os.path.join(ROOT, s) for s in SHARED])

    print('=== 2/4 编译 XingYeJiLabel.exe（引用 Shared.dll） ===')
    run([csc, '/nologo', '/target:winexe',
         '/out:' + os.path.join(out, 'XingYeJiLabel.exe'),
         '/win32icon:' + os.path.join(ROOT, 'app.ico'),
         '/r:XingYeJiLabel.Shared.dll'] + refs + [os.path.join(ROOT, s) for s in MAIN], cwd=out)

    shutil.copy(os.path.join(ROOT, 'XingYeJiLabel.exe.config'), out)
    shutil.copy(os.path.join(ROOT, 'app.ico'), out)
    # 内置手写字体（SIL OFL 1.1）：随包分发，Win7 无需安装即可选「手写体（内置）」
    font_src = os.path.join(ROOT, 'fonts')
    font_dst = os.path.join(out, 'fonts')
    if os.path.exists(font_dst):
        shutil.rmtree(font_dst)
    if os.path.exists(font_src):
        shutil.copytree(font_src, font_dst)
    readme = (
        '星野集标签打印 ' + ver + '（非单文件绿色版）\n'
        '=========================================\n\n'
        '本目录包含：\n'
        '  XingYeJiLabel.exe          主程序\n'
        '  XingYeJiLabel.Shared.dll   公共类库（必须与 exe 同目录）\n'
        '  XingYeJiLabel.exe.config   .NET 运行时配置\n'
        '  app.ico                    程序图标\n'
        '  fonts\\                     内置手写字体（马善政毛笔楷书，SIL OFL 1.1 开源授权）\n\n'
        '使用方式：解压整个文件夹到任意位置，双击 XingYeJiLabel.exe 即可运行；\n'
        '请勿单独移动 exe，需与 XingYeJiLabel.Shared.dll、fonts 文件夹保持在同一目录。\n'
        '字体无需安装：在字体列表选「手写体（内置）」即可；如需给其他软件用，\n'
        '点菜单「帮助 → 安装手写字体到系统（可选）」，Win7 无需管理员权限。\n'
        '数据文件 XingYeJiLabel-data.json 会在首次运行时生成于同目录。\n\n'
        '如需选择安装位置、创建开始菜单/桌面快捷方式，请改用安装版 Setup.exe。\n'
        '授权说明：30 天全功能试用，注册码免费，QQ 群 1139124077，官网 https://www.xingyeji.com/label/\n'
    )
    with open(os.path.join(out, '使用说明.txt'), 'w', encoding='utf-8') as f:
        f.write(readme)

    print('=== 3/4 打包多文件绿色版 zip ===')
    zip_path = os.path.join(ROOT, 'XingYeJiLabel-multi-win.zip')
    with zipfile.ZipFile(zip_path, 'w', zipfile.ZIP_DEFLATED) as z:
        for name in sorted(os.listdir(out)):
            p = os.path.join(out, name)
            if os.path.isdir(p):
                for sub in sorted(os.listdir(p)):
                    z.write(os.path.join(p, sub), name + '/' + sub)
            else:
                z.write(p, name)

    print('=== 4/4 编译 NSIS 安装包 ===')
    if not os.path.exists(MAKENSIS):
        raise RuntimeError('找不到 makensis.exe：' + MAKENSIS)
    run([MAKENSIS, '/V2', '/INPUTCHARSET', 'UTF8', '/DAPP_VERSION=' + ver, '/DROOT=' + ROOT,
         os.path.join(ROOT, 'tools', 'setup.nsi')])

    print('\n=== 产物校验 ===')
    for p in [os.path.join(ROOT, 'XingYeJiLabel.exe'),
              os.path.join(out, 'XingYeJiLabel.exe'),
              os.path.join(out, 'XingYeJiLabel.Shared.dll'),
              zip_path,
              os.path.join(ROOT, 'XingYeJiLabel-Setup.exe')]:
        md5, sha = hash_of(p)
        print('%-34s %8d B  MD5=%s  SHA256=%s' % (os.path.basename(p), os.path.getsize(p), md5, sha))

if __name__ == '__main__':
    main()
