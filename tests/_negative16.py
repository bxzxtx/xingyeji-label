# -*- coding: utf-8 -*-
# 负向对照 16：本轮新行为改回旧值（删行/替换，不写注释），新断言应至少 4 项变红
#   1) 搜索恢复只按字母索引（删 WebLikeSearch 调用）
#   2) 卡片行高 42 -> 删行
#   3) 「全部」按钮 58 -> 44
#   4) 排版默认值 rowMm 3.0->2.7 / rowWeight 500->700 / dateSep "-"->"."
import io, os, shutil, subprocess, sys

APP = r'E:\dayin\winforms-app'
LOGIC = APP + r'\MainForm.Logic.cs'
MAIN = APP + r'\MainForm.cs'
MODEL = APP + r'\Model.cs'
BAKS = {p: p + '.bak16' for p in (LOGIC, MAIN, MODEL)}

def patch(path, pairs):
    s = io.open(path, encoding='utf-8').read()
    for old, new in pairs:
        if old not in s:
            print('MISS:', old[:60]); return False
        s = s.replace(old, new, 1)
    io.open(path, 'w', encoding='utf-8', newline='').write(s)
    return True

for p, b in BAKS.items():
    shutil.copy(p, b)
ok = patch(LOGIC, [
    ('        if (!WebLikeSearch(p, q)) continue;\n', ''),
    ('Width = text == "全部" ? 58 : 32', 'Width = text == "全部" ? 44 : 32'),
    ('Width = text == "全部" ? 58 : 52', 'Width = text == "全部" ? 44 : 52'),
]) and patch(MAIN, [
    ('      lstPresets.ItemHeight = 42;\n', ''),
]) and patch(MODEL, [
    ('public double rowMm = 3.0;', 'public double rowMm = 2.7;'),
    ('public int rowWeight = 500;', 'public int rowWeight = 700;'),
    ('public string dateSep = "-";', 'public string dateSep = ".";'),
])
if not ok:
    for p, b in BAKS.items(): shutil.copy(b, p); os.remove(b)
    sys.exit('patch failed')

r = subprocess.call(['powershell', '-ExecutionPolicy', 'Bypass',
                     '-File', APP + r'\tests\_verify_build.ps1'])
for p, b in BAKS.items(): shutil.copy(b, p); os.remove(b)
print('NEGATIVE16 exit=%d (expect non-zero)' % r)
