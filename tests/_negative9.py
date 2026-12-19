# -*- coding: utf-8 -*-
# 负向对照 9：把本轮新功能临时还原为旧行为，确认新断言变红，最后还原。
# 覆盖：份数不重建 / CellMouseDown 载入 / 编辑锁 / 守卫数 / 清单编辑条 / 说明跨列 / 筛选白底 / Table2(13)
import subprocess, sys
from pathlib import Path

root = Path(r'E:\dayin\winforms-app')
logic, main = root/'MainForm.Logic.cs', root/'MainForm.cs'
verify = root/'tests'/'verify.exe'
orig = {p: p.read_text(encoding='utf-8') for p in (logic, main)}

def run():
    r = subprocess.run([str(verify)], capture_output=True)
    return r.returncode

rc = run()
print('baseline rc =', rc, '(expect 0)')
assert rc == 0

M = []
# 1) 份数±回退为整表重建（旧行为，应闪烁）
m = orig[logic].replace('''        bool prevUpd = updating; updating = true;
        dgvQueue.Rows[e.RowIndex].Cells["Qty"].Value = q.qty;
        updating = prevUpd;
        UpdateQueueTotals(); RefreshPreview(); Save(); return;''',
        'RefreshQueue(false); RefreshPreview(); Save(); return;', 1)
M.append((logic, m, 'qty plus/minus full rebuild'))
# 2) 移除队列单击名称的 CellMouseDown 载入
start = orig[main].find('      dgvQueue.CellMouseDown += delegate')
end = orig[main].find('      dgvQueue.CellClick += QueueCellClick;')
assert start >= 0 and end > start
m = orig[main][:start] + orig[main][end:]
M.append((main, m, 'cellmousedown load removed'))
# 3) 编辑锁默认解锁（丢掉防误删默认态）
M.append((main, orig[main].replace('private bool editLocked = true;', 'private bool editLocked = false;', 1), 'lock default off'))
# 4) 删 3 处守卫（守卫数应 < 7）
m = orig[logic].replace('      if (!EnsureUnlocked()) return;\n', '', 3)
M.append((logic, m, 'guards removed x3'))
# 5) 清单编辑条不再挂进布局（回到旧位置缺失）
M.append((main, orig[main].replace('      p2.Controls.Add(listEditBar);\n', '', 1), 'list edit bar removed'))
# 6) 说明不再跨列（回到截断旧行为）
M.append((main, orig[main].replace('      t.SetColumnSpan(layoutHint, 3);\n', '', 1), 'hint span removed'))
# 7) 筛选下拉不再白底
M.append((main, orig[main].replace('      filter.BackColor = Color.White;   // 白底让“这是可下拉的筛选项”一眼可见\n', '', 1), 'filter white removed'))
# 8) Table2 回 12 行（说明行挤进参数行）
M.append((main, orig[main].replace('Table2(13)', 'Table2(12)', 1), 'table2 rows back to 12'))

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
