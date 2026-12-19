# -*- coding: utf-8 -*-
# 负向对照 11：本轮（字号不被行距偷改 / SplitContainer 移到 Load 设置）还原旧行为，断言应变红。
import subprocess, sys
from pathlib import Path

root = Path(r'E:\dayin\winforms-app')
engine, logic = root/'Engine.cs', root/'MainForm.Logic.cs'
verify = root/'tests'/'verify.exe'
orig = {p: p.read_text(encoding='utf-8') for p in (engine, logic)}

def run():
    r = subprocess.run([str(verify)], capture_output=True)
    return r.returncode

rc = run()
print('baseline rc =', rc, '(expect 0)')
assert rc == 0

M = []
# 1) 字号钳制回退：恢复 rowSize = Math.Min(rowSize, rowH * 0.72)
m = orig[engine].replace(
    '        double fitStep = Math.Max(2.0, avail / count);  // 均分可用高度的行距',
    '        rowSize = Math.Min(rowSize, rowH * 0.72);\n        double fitStep = Math.Max(2.0, avail / count);', 1)
assert m != orig[engine], 'mutation 1 source not found'
M.append((engine, m, 'rowSize clamp restored (font clamped by rowH)'))
# 2) needStep 保底去掉（行距可小于文字高度 → 重叠）
m = orig[engine].replace('rowStep = Math.Max(Math.Min(rowStep, fitStep), needStep);',
                         'rowStep = Math.Min(rowStep, fitStep);', 1)
M.append((engine, m, 'needStep floor removed'))
# 3) SplitterDistance 挪回构造期（模拟抛异常的旧布局方式）
m = orig[logic].replace(
    '      Load += delegate',
    '      if (false) Load += delegate', 1).replace(
    'sc.Panel1MinSize = 220;',
    'Panel1MinSize = 220,', 1)
M.append((logic, m, 'min sizes back in initializer (constructor throws)'))
# 4) SplitterDistance 计算删掉
m = orig[logic].replace(
    'sc.SplitterDistance = Math.Max(300, Math.Min(340, sc.Width - 260 - sc.SplitterWidth));', '', 1)
M.append((logic, m, 'splitter distance assignment removed'))

bad = 0
for path, mutated, label in M:
    path.write_text(mutated, encoding='utf-8')
    rc = run()
    red = rc != 0
    bad += 0 if red else 1
    print(('[OK]  ' if red else '[BAD] ') + label + ' -> rc=' + str(rc))
    path.write_text(orig[path], encoding='utf-8')

rc = run()
print('restored rc =', rc, '(expect 0)')
if rc != 0: bad += 1
print('NEGATIVE ' + ('OK' if bad == 0 else 'FAILED %d' % bad))
sys.exit(0 if bad == 0 else 1)
