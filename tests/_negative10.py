# -*- coding: utf-8 -*-
# 负向对照 10：本轮（条目间距全版式 / 编辑清单左右栏 / 垂直居中 / 整行按钮 / 行序）还原旧行为，断言应变红。
import subprocess, sys
from pathlib import Path

root = Path(r'E:\dayin\winforms-app')
engine, logic, main, model = root/'Engine.cs', root/'MainForm.Logic.cs', root/'MainForm.cs', root/'Model.cs'
verify = root/'tests'/'verify.exe'
orig = {p: p.read_text(encoding='utf-8') for p in (engine, logic, main, model)}

def run():
    r = subprocess.run([str(verify)], capture_output=True)
    return r.returncode

rc = run()
print('baseline rc =', rc, '(expect 0)')
assert rc == 0

M = []
# 1) 预设版式回退：步长去 rowGap
m = orig[engine].replace('AddText(j, pad + L.indentMm, top + i * rowStep, textW, rowH, line,',
                         'AddText(j, pad + L.indentMm, top + i * rowH, textW, rowH, line,', 1)
M.append((engine, m, 'preset layout drops rowGap'))
# 2) 经典版式回退：yPos += rowH
m = orig[engine].replace('yPos += rowH + rowGap;', 'yPos += rowH;', 2)
M.append((engine, m, 'classic layout drops rowGap'))
# 3) 编辑清单条目列回退为下拉
m = orig[logic].replace('grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "品名", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, ReadOnly = true });',
                        'grid.Columns.Add(new DataGridViewComboBoxColumn());', 1)
M.append((logic, m, 'list edit name column back to combo'))
# 4) 防重复校验去掉
m = orig[logic].replace('if (it.name == pname) return;', '', 1)
M.append((logic, m, 'dupe check removed'))
# 5) Row2 垂直居中去掉
m = orig[main].replace('      if (c1.Dock != DockStyle.Fill) c1.Anchor = AnchorStyles.Left;\n', '', 1)
M.append((main, m, 'row2 vcenter removed'))
# 6) 加入队列回退为固定宽度小按钮
m = orig[main].replace('btnAddListQueue.Click += delegate { AddListToQueue(); };', '', 1)
M.append((main, m, 'full-width add removed'))
# 7) 纸张预设文案回退（宽松空格）
m = orig[model].replace('"40×30 标签纸"', '"40 × 30 mm（标签纸）"', 1)
M.append((model, m, 'paper label verbose'))
# 8) 排版行序回退：字体并回第一行、说明 span 去掉
m = orig[main].replace('      t.SetColumnSpan(layoutHint, 4);\n', '', 1)
M.append((main, m, 'hint span removed'))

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
