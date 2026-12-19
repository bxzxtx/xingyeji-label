# -*- coding: utf-8 -*-
# 负向对照 14：把本轮三项新行为临时改回旧行为，断言应至少 3 项变红
#   1) Engine 空值跳行 → 恒定加入储存方式行（旧行为）
#   2) RefreshQueue 行数组恢复 5 列（旧行为）
#   3) DefaultValuesFor 原始日期恢复默认今天（旧行为）
import io, re, shutil, subprocess, sys

APP = r'E:\dayin\winforms-app'
ENG = APP + r'\Engine.cs'
LOG = APP + r'\MainForm.Logic.cs'
BAK_E = ENG + '.bak14'
BAK_L = LOG + '.bak14'

def patch(path, subs):
    s = io.open(path, encoding='utf-8').read()
    for old, new in subs:
        if old not in s:
            print('MISS:', old[:60]); return False
        s = s.replace(old, new, 1)
    io.open(path, 'w', encoding='utf-8', newline='').write(s)
    return True

shutil.copy(ENG, BAK_E); shutil.copy(LOG, BAK_L)
ok = patch(ENG, [
  ('if (!string.IsNullOrEmpty(v.storage))\n          rowList.Add(new string[] { "储存方式", v.storage });',
   'rowList.Add(new string[] { "储存方式", v.storage });'),
]) and patch(LOG, [
  ('dgvQueue.Rows.Add(new object[] { q.name, "×" });',
   'dgvQueue.Rows.Add(new object[] { q.name, "−", q.qty, "+", "×" });'),
  ('v.origProdDate = ""; v.origShelf = "";',
   'v.origProdDate = DateUtil.Today(); v.origShelf = shelfText;'),
])
if not ok:
    shutil.copy(BAK_E, ENG); shutil.copy(BAK_L, LOG); sys.exit('patch failed')

r = subprocess.call(['powershell', '-ExecutionPolicy', 'Bypass',
                     '-File', APP + r'\tests\_verify_build.ps1'])
shutil.copy(BAK_E, ENG); shutil.copy(BAK_L, LOG)
import os; os.remove(BAK_E); os.remove(BAK_L)
print('NEGATIVE14 exit=%d (期望非 0=断言变红)' % r)
sys.exit(0 if r != 0 else 1)
