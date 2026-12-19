# -*- coding: utf-8 -*-
# 负向对照 15：把本轮新行为删回旧状态（删行，不是注释），新断言应至少 3 项变红
#   1) DataStore 导入删掉 template→t 映射行（旧：读不到 open，全落 prod）
#   2) PresetEditForm 删掉 DIY 隐藏固定字段的 ShowRow 行（旧：固定字段始终显示）
#   3) 删掉 ↑ 按钮文字行（旧：按钮空白不可辨）
#   4) 删掉一处 UpdateDiyGridHeight 调用（旧：高度不自适应）
import io, os, shutil, subprocess, sys

APP = r'E:\dayin\winforms-app'
STORE = APP + r'\DataStore.cs'
LOG = APP + r'\MainForm.Logic.cs'
BAK_S = STORE + '.bak15'
BAK_L = LOG + '.bak15'

def del_lines(path, keys):
    s = io.open(path, encoding='utf-8').read()
    out = []
    hit = 0
    for line in s.split('\n'):
        if any(k in line for k in keys):
            hit += 1
            continue
        out.append(line)
    if hit == 0:
        print('MISS:', keys)
        return None
    io.open(path, 'w', encoding='utf-8', newline='').write('\n'.join(out))
    return hit

shutil.copy(STORE, BAK_S); shutil.copy(LOG, BAK_L)
h1 = del_lines(STORE, ['Json.Get(o, "template")'])
h2 = del_lines(LOG, ['ShowRow(qtyLbl, qty, !diy)'])
h3 = del_lines(LOG, ['cUp.Name = "up";'])
h4 = del_lines(LOG, ['UpdateDiyGridHeight();'])
if None in (h1, h2, h3, h4) or 0 in (h1, h2, h3, h4):
    shutil.copy(BAK_S, STORE); shutil.copy(BAK_L, LOG)
    os.remove(BAK_S); os.remove(BAK_L)
    sys.exit('patch failed')

r = subprocess.call(['powershell', '-ExecutionPolicy', 'Bypass',
                     '-File', APP + r'\tests\_verify_build.ps1'])
shutil.copy(BAK_S, STORE); shutil.copy(BAK_L, LOG)
os.remove(BAK_S); os.remove(BAK_L)
print('NEGATIVE15 exit=%d (期望非 0=新断言变红)' % r)
