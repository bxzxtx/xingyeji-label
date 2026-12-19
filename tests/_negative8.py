# -*- coding: utf-8 -*-
# 负向对照：还原日期分隔符/字母索引为旧行为，确认断言变红，最后还原。
import subprocess, sys
from pathlib import Path

root = Path(r'E:\dayin\winforms-app')
engine, logic, store = root/'Engine.cs', root/'MainForm.Logic.cs', root/'DataStore.cs'
verify = root/'tests'/'verify.exe'
orig = {p: p.read_text(encoding='utf-8') for p in (engine, logic, store)}

def run():
    r = subprocess.run([str(verify)], capture_output=True)
    return r.returncode

rc = run()
print('baseline rc =', rc, '(expect 0)')
assert rc == 0

M = []
# 1) 引擎日期回退为固定点分隔（不带 L.dateSep）
m = orig[engine].replace('DateUtil.Format(v.prodDate, L.dateSep)', 'DateUtil.Format(v.prodDate)', 1)
m = m.replace('DateUtil.Format(f.date, L.dateSep)', 'DateUtil.Format(f.date)', 1)
M.append((engine, m, 'engine fixed dot sep'))
# 2) 字母索引不参与过滤
m = orig[logic].replace('        // 字母索引：按名称首字母 / 拼音首字母（GB2312 区位）过滤\n        if (letterFilter.Length > 0 && NameIndexLetter(p.name) != letterFilter) continue;', '', 1)
M.append((logic, m, 'letter filter disabled'))
# 3) DataStore 不读 dateSep（旧数据永远回退为点）
m = orig[store].replace('      l.dateSep = Json.Str(Json.Get(o, "dateSep"));\n', '', 1)
M.append((store, m, 'dateSep not persisted'))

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
