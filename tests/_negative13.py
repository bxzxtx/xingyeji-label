# -*- coding: utf-8 -*-
# 负向对照 13：逐项把实现改回旧行为，验证 Verify 第 20 组断言真的会失败
import subprocess, shutil, sys, os
from pathlib import Path

ROOT = Path(r'E:\dayin\winforms-app')
TESTS = ROOT / 'tests'
VERIFY_PS = TESTS / '_verify_build.ps1'

files = ['MainForm.cs', 'MainForm.Logic.cs', 'Engine.cs', 'Model.cs', 'UpdateCheck.cs']
bak = {}
for f in files:
    p = ROOT / f
    bak[f] = p.read_bytes()

def run_verify():
    r = subprocess.run(['powershell', '-ExecutionPolicy', 'Bypass', '-File', str(VERIFY_PS)],
                       capture_output=True, text=True, encoding='utf-8', errors='replace')
    out = (r.stdout or '') + (r.stderr or '')
    return ('FAILED' in out) or ('error CS' in out)

def restore():
    for f, data in bak.items():
        (ROOT / f).write_bytes(data)

negatives = [
    # (名称, 文件, 旧片段, 新片段) —— 把新实现替换回旧行为
    ('brand (窗口标题改回旧名)', 'MainForm.cs',
     'Text = "星野集标签打印 · 40×30mm · GDI 矢量文字";',
     'Text = "野集标签打印 · 40×30mm · GDI 矢量文字";'),
    ('about box (删口号与开发者行)', 'MainForm.cs',
     '"「给我一滴水，润润我的喉。」\\n\\n" +\n          "星野集标签打印 · 版本 " + ver + "\\n" +\n          "开发者：星野集\\n\\n" +',
     '"关于\\n\\n" +'),
    ('update check (去掉 TLS1.2)', 'UpdateCheck.cs',
     'ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;',
     '// NEGATIVE tls'),
    ('by before storage (打印顺序换回)', 'Engine.cs',
     '"填写人", v.by },\n          { "储存方式", v.storage }',
     '"储存方式", v.storage },\n          { "填写人", v.by }'),
    ('diy preset apply (切回预设模式)', 'MainForm.Logic.cs',
     'd.mode = "free";\n          d.draft.freeLayout = "diy";',
     'd.mode = "preset";\n          // NEGATIVE'),
    ('diy no queue (允许 DIY 入队)', 'MainForm.Logic.cs',
     'if (p.t == "diy") return;   // DIY 空白标签不入队',
     '// NEGATIVE diy queue'),
    ('group filter (去掉分组过滤)', 'MainForm.Logic.cs',
     'if (gf != null && gf.Length > 0 && p.group != gf) continue;',
     '// NEGATIVE group'),
    ('shelf text (单位显示退回天数)', 'Model.cs',
     'if (u == "month") return n + " 个月";\n      if (u == "year") return n + " 年";',
     'return n + " 天";\n      if (u == "month") return n + " 个月";'),
]

results = []
for name, f, old, new in restore() or []:
    pass
restore()
for name, f, old, new in negatives:
    restore()
    p = ROOT / f
    s = p.read_text(encoding='utf-8')
    if old not in s:
        results.append((name, 'SKIP-OLD-NOT-FOUND'))
        continue
    p.write_text(s.replace(old, new, 1), encoding='utf-8')
    red = run_verify()
    results.append((name, 'RED' if red else 'NOT-RED!!'))
restore()

print('\n===== 负向对照 13 结果 =====')
bad = 0
for name, st in results:
    print(name, '->', st)
    if st == 'NOT-RED!!':
        bad += 1
print('RED %d/%d' % (sum(1 for _, s in results if s == 'RED'), len(results)))
sys.exit(1 if bad else 0)
