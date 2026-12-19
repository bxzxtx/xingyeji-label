# -*- coding: utf-8 -*-
# 负向对照 12：本轮（字体下拉点选 / 预设库列表自绘可读）还原旧行为，断言应变红。
import subprocess, sys
from pathlib import Path

root = Path(r'E:\dayin\winforms-app')
main, logic = root/'MainForm.cs', root/'MainForm.Logic.cs'
verify = root/'tests'/'verify.exe'
orig = {p: p.read_text(encoding='utf-8') for p in (main, logic)}

def run():
    r = subprocess.run([str(verify)], capture_output=True)
    return r.returncode

rc = run()
print('baseline rc =', rc, '(expect 0)')
assert rc == 0

M = []
# 1) 字体下拉回退为输入模式
m = orig[main].replace('cmbFont = new WheelCombo { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };',
                       'cmbFont = new WheelCombo { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDown };', 1)
assert m != orig[main], 'mutation 1 not found'
M.append((main, m, 'font combo back to editable'))
# 2) 字体动态补入回退为 Text 赋值
m = orig[logic].replace(
    '      if (cmbFont.Items.IndexOf(l.fontName) < 0) cmbFont.Items.Add(l.fontName);\n      cmbFont.SelectedItem = l.fontName;',
    '      cmbFont.Text = l.fontName;', 1)
assert m != orig[logic], 'mutation 2 not found'
M.append((logic, m, 'font bind back to Text assignment'))
# 3) 预设库列表自绘去掉（回默认行高/主题底色）
m = orig[logic].replace('lstPresets.DrawMode = DrawMode.OwnerDrawFixed;', '', 1)
M.append((logic, m, 'owner draw removed'))
# 4) 行高固定去掉
m = orig[logic].replace('lstPresets.ItemHeight = 22;', '', 1)
M.append((logic, m, 'item height removed'))
# 5) 灰字区分去掉
m = orig[logic].replace('inList ? Color.FromArgb(150, 150, 150) : Color.Black',
                        'Color.Black', 1)
M.append((logic, m, 'gray in-list removed'))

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
