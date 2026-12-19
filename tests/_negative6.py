# -*- coding: utf-8 -*-
# 负向对照：把本轮修复逐项还原成旧行为，确认对应断言变红（verify.exe 返回 1），最后还原。
import subprocess, sys
from pathlib import Path

root = Path(r'E:\dayin\winforms-app')
main = root / 'MainForm.cs'
logic = root / 'MainForm.Logic.cs'
verify = root / 'tests' / 'verify.exe'

orig_main = main.read_text(encoding='utf-8')
orig_logic = logic.read_text(encoding='utf-8')

def run_verify():
    r = subprocess.run([str(verify)], capture_output=True)
    out = r.stdout.decode('utf-8', errors='replace')
    return r.returncode, out

# 0) 基线：原代码应全绿
rc, out = run_verify()
print('baseline rc =', rc, '(expect 0)')
assert rc == 0, 'baseline should pass'

mutations = []

# 1) 恢复 ↑ 列（旧行为：队列带顺序调整按钮）
mutations.append((
    main, orig_main,
    orig_main.replace(
        '      dgvQueue.Columns.Add(new DataGridViewButtonColumn { Name = "Del"',
        '      dgvQueue.Columns.Add(new DataGridViewButtonColumn { Name = "Up", HeaderText = "u", Width = 34 });\n'
        '      dgvQueue.Columns.Add(new DataGridViewButtonColumn { Name = "Del"', 1),
    'restore Up/Down column'))

# 2) 方向下拉从工具条移除（旧行为：藏在排版页）
mutations.append((
    main, None,
    orig_main.replace('      bar.Items.Add(new ToolStripControlHost(cmbOrientation));', '      ;', 1),
    'remove toolbar orientation'))

# 3) 排版标签列退回 Percent 25 均分（旧行为：标签与输入框距离随容器变大）
old_cols = (
    '      t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));\n'
    '      t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));\n'
    '      t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));\n'
    '      t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));')
new_cols = (
    '      for (int i = 0; i < 4; i++) t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));')
mutations.append((
    main, None,
    orig_main.replace(old_cols, new_cols, 1),
    'revert label col to Percent 25'))

# 4) 方向切换不再交换纸宽/纸高（旧行为：方向只是死数据）
mutations.append((
    logic, orig_logic,
    orig_logic.replace('      cmbOrientation.SelectedIndex = l.paperW >= l.paperH ? 0 : 1;',
                       '      cmbOrientation.SelectedIndex = 0;', 1),
    'no dims swap on orientation'))

failures = 0
for path, restore_text, mutated, label in mutations:
    path.write_text(mutated, encoding='utf-8')
    rc, out = run_verify()
    red = rc != 0
    failures += 0 if red else 1
    print(('[OK]  ' if red else '[BAD] ') + label + ' -> rc=' + str(rc))
    # 还原
    path.write_text(orig_main if path == main else orig_logic, encoding='utf-8')

rc, out = run_verify()
print('restored rc =', rc, '(expect 0)')
if rc != 0: failures += 1

print('NEGATIVE ' + ('OK' if failures == 0 else 'FAILED %d' % failures))
sys.exit(0 if failures == 0 else 1)
