# 负向对照 20：把离线版改回真实的联网/Process.Start 代码，验证新断言会变红。
# 必须注入真实代码（注释行子串仍会被源码级断言匹配，会造成假红）。
import io, os, shutil, subprocess, sys

ROOT = r'E:\dayin\winforms-app'
BUILD = os.path.join(ROOT, 'tests', '_verify_build.ps1')

RELS = ['UpdateCheck.cs', 'MainForm.cs', 'MainForm.Logic.cs']

def patch():
    # 1) UpdateCheck.cs：真加 System.Net 引用 + 真联网代码
    p = os.path.join(ROOT, 'UpdateCheck.cs')
    s = io.open(p, encoding='utf-8').read()
    s = s.replace('using System.Windows.Forms;',
                  'using System.Windows.Forms;\nusing System.Net;', 1)
    s = s.replace('      string current = CurrentVersion();',
                  '      string current = CurrentVersion();\n'
                  '      HttpWebRequest req = (HttpWebRequest)WebRequest.Create(SiteUrl);\n'
                  '      ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;', 1)
    io.open(p, 'w', encoding='utf-8', newline='').write(s)

    # 2) MainForm.cs：关于页链接改回真 Process.Start
    p = os.path.join(ROOT, 'MainForm.cs')
    s = io.open(p, encoding='utf-8').read()
    s = s.replace('MessageBox.Show(this, "请手动打开浏览器访问：\\n" + url,\n'
                  '          "官网地址", MessageBoxButtons.OK, MessageBoxIcon.Information);',
                  'System.Diagnostics.Process.Start(url);', 1)
    io.open(p, 'w', encoding='utf-8', newline='').write(s)

    # 3) MainForm.Logic.cs：打开文件夹改回真 Process.Start
    p = os.path.join(ROOT, 'MainForm.Logic.cs')
    s = io.open(p, encoding='utf-8').read()
    s = s.replace('MessageBox.Show("数据文件路径（请手动在资源管理器中打开）：\\n" + path,\n'
                  '          "数据文件夹", MessageBoxButtons.OK, MessageBoxIcon.Information);',
                  'System.Diagnostics.Process.Start("explorer.exe", path);', 1)
    io.open(p, 'w', encoding='utf-8', newline='').write(s)

def backup():
    for rel in RELS:
        cur = os.path.join(ROOT, rel)
        bak = cur + '.neg20bak'
        if not os.path.exists(bak):
            shutil.copy2(cur, bak)

def restore():
    for rel in RELS:
        cur = os.path.join(ROOT, rel)
        bak = cur + '.neg20bak'
        if os.path.exists(bak):
            shutil.move(bak, cur)

def run():
    r = subprocess.run(['powershell', '-ExecutionPolicy', 'Bypass', '-File', BUILD],
                       capture_output=True, timeout=180)
    out = (r.stdout or b'') + (r.stderr or b'')
    try:    text = out.decode('utf-8')
    except UnicodeDecodeError: text = out.decode('gbk', errors='replace')
    return text

if __name__ == '__main__':
    mode = sys.argv[1] if len(sys.argv) > 1 else 'run'
    if mode == 'backup':
        backup(); print('BACKED UP')
    elif mode == 'restore':
        restore(); print('RESTORED')
    else:
        backup()
        patch()
        text = run()
        print('--- negative run output ---')
        for line in text.splitlines():
            if 'FAIL' in line or 'VERIFY' in line:
                print(line)
        restore()
        print('--- restored ---')
        # 还原后复绿
        text2 = run()
        for line in text2.splitlines():
            if 'FAIL' in line or 'VERIFY' in line:
                print('RESTORE:', line)
