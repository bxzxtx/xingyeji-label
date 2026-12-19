# -*- coding: utf-8 -*-
# 负向对照 21：证明本轮两条新 Verify 断言（dialog diy kind+commit / diy combo popup）真的会变红。
# 用真实代码替换注入（不是注释），跑完还原。
import shutil, subprocess, sys, os

root = r'E:\dayin\winforms-app'
logic = os.path.join(root, 'MainForm.Logic.cs')
main  = os.path.join(root, 'MainForm.cs')
logic_bak = logic + '.ncbak'
main_bak  = main + '.ncbak'

def run_verify():
    p = subprocess.run(['powershell', '-ExecutionPolicy', 'Bypass', '-File',
                        os.path.join(root, 'tests', '_verify_build.ps1')],
                       capture_output=True, text=True, errors='replace', timeout=300)
    return (p.stdout or '') + (p.stderr or '')

def restore():
    shutil.copy(logic_bak, logic)
    shutil.copy(main_bak, main)

shutil.copy(logic, logic_bak)
shutil.copy(main, main_bak)
fails = []
try:
    # 1) 对话框：去掉 EndEdit 与 kind 写入 → kind+commit 断言应变红
    s = open(logic, encoding='utf-8').read()
    s = s.replace('diyGrid.EndEdit();', '// negative21: endedit removed')
    s = s.replace('kind = kd == "para" ? "para" : "row"', 'kind = "row"')
    open(logic, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case1: 期望变红但 VERIFY OK')
    else:
        print('case1 变红 OK (dialog diy kind+commit)')
    restore()

    # 2) 右侧面板：类型下拉改回 Flat → popup 断言应变红
    s = open(main, encoding='utf-8').read()
    s = s.replace('FlatStyle = FlatStyle.Popup });', 'FlatStyle = FlatStyle.Flat });')
    open(main, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case2: 期望变红但 VERIFY OK')
    else:
        print('case2 变红 OK (diy combo popup)')
    restore()

    # 3) 入队守卫改回无条件拦 DIY → diy queue 断言应变红
    s = open(logic, encoding='utf-8').read()
    s = s.replace('if (p.t == "diy" && !DiyHasItems(p)) return;   // 无条目的 DIY 空白标签不入队，有条目照常入队',
                  'if (p.t == "diy") return;   // DIY 空白标签不入队')
    open(logic, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case3: 期望变红但 VERIFY OK')
    else:
        print('case3 变红 OK (diy queue with items)')
finally:
    restore()
    for f in (logic_bak, main_bak):
        if os.path.exists(f):
            os.remove(f)

out = run_verify()
if fails:
    print('FAILS:', fails)
    sys.exit(1)
if 'VERIFY OK' not in out:
    print('还原后 verify 未复绿，人工检查')
    sys.exit(1)
print('NEGATIVE21 OK：两条新断言均证明会变红，还原后复绿')
