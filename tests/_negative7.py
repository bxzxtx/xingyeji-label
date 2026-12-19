# -*- coding: utf-8 -*-
# 负向对照：还原本轮 4 项修复为旧行为，确认对应断言变红，最后还原。
import subprocess, sys
from pathlib import Path

root = Path(r'E:\dayin\winforms-app')
main, logic, ps = root/'MainForm.cs', root/'MainForm.Logic.cs', root/'PrintService.cs'
verify = root/'tests'/'verify.exe'
orig = {p: p.read_text(encoding='utf-8') for p in (main, logic, ps)}

def run():
    r = subprocess.run([str(verify)], capture_output=True)
    return r.returncode

rc = run()
print('baseline rc =', rc, '(expect 0)')
assert rc == 0

M = []
# 1) Landscape 回退为无条件横排
M.append((ps, orig[ps].replace(
    '      DefaultPageSettings.Landscape = swappedMedia;',
    '      DefaultPageSettings.Landscape = paperW > paperH;', 1),
    'landscape unconditional'))
# 2) 校准页文字写死 40 x 30
M.append((ps, orig[ps].replace(
    '      txt.text = string.Format("{0:0.#} x {1:0.#} mm 校准", j.labelW, j.labelH);',
    '      txt.text = "40 x 30 mm 校准";', 1),
    'hardcoded calibration text'))
# 3) 份数列不居中
M.append((main, orig[main].replace(
    '      dgvQueue.Columns["Qty"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;',
    '      ;', 1),
    'qty not centered'))
# 4) 改份数不刷新预览
M.append((logic, orig[logic].replace(
    '        RefreshQueue(false); RefreshPreview(); Save(); return;',
    '        RefreshQueue(false); Save(); return;', 1),
    'no preview refresh on qty'))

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
