# -*- coding: utf-8 -*-
# 负向对照 21：证明本轮新增 Verify 断言（diy kind+commit / popup / queue / copyback / mm-bold-chips / swap）真的会变红。
# 用真实代码替换注入（不是注释），跑完还原。
import shutil, subprocess, sys, os

root = r'E:\dayin\winforms-app'
logic = os.path.join(root, 'MainForm.Logic.cs')
main  = os.path.join(root, 'MainForm.cs')
store = os.path.join(root, 'DataStore.cs')
eng = os.path.join(root, 'Engine.cs')
logic_bak = logic + '.ncbak'
main_bak  = main + '.ncbak'
store_bak = store + '.ncbak'
eng_bak = eng + '.ncbak'

def run_verify():
    p = subprocess.run(['powershell', '-ExecutionPolicy', 'Bypass', '-File',
                        os.path.join(root, 'tests', '_verify_build.ps1')],
                       capture_output=True, text=True, errors='replace', timeout=300)
    return (p.stdout or '') + (p.stderr or '')

def restore():
    shutil.copy(logic_bak, logic)
    shutil.copy(main_bak, main)
    shutil.copy(store_bak, store)
    shutil.copy(eng_bak, eng)

shutil.copy(logic, logic_bak)
shutil.copy(main, main_bak)
shutil.copy(store, store_bak)
shutil.copy(eng, eng_bak)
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
    restore()

    # 4) EditPreset 删掉 DIY 字段回写整段 → edit preset diy copyback 断言应变红
    s = open(logic, encoding='utf-8').read()
    s = s.replace('''      p.diyItems = edited.diyItems;
      p.diyCenter = edited.diyCenter;
      p.diyVert = edited.diyVert;
      p.diyBold = edited.diyBold;
      p.diyMm = edited.diyMm;''', '')
    open(logic, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case4: 期望变红但 VERIFY OK')
    else:
        print('case4 变红 OK (edit preset diy copyback)')
    restore()

    # 5) 排序交换回退为 3 列 → diy swap 6 cols 断言应变红
    s = open(logic, encoding='utf-8').read()
    s = s.replace('for (int c = 0; c < 6; c++)', 'for (int c = 0; c < 3; c++)')
    open(logic, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case5: 期望变红但 VERIFY OK')
    else:
        print('case5 变红 OK (diy swap 6 cols)')
    restore()

    # 6) 到期日期重算改为空操作 → diy typed value cells 断言应变红
    s = open(logic, encoding='utf-8').read()
    s = s.replace('DateUtil.AddSpan(baseDate, n, u)', 'string.Empty')
    open(logic, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case6: 期望变红但 VERIFY OK')
    else:
        print('case6 变红 OK (diy typed value cells)')
    restore()
    # 7) 主题接入摘掉（主窗与对话框的 Theme.Apply 全删除）→ theme apply 断言应变红
    s = open(main, encoding='utf-8').read()
    s = s.replace('Theme.Apply(this);', '// negative21: theme removed')
    open(main, 'w', encoding='utf-8').write(s)
    s = open(logic, encoding='utf-8').read()
    s = s.replace('Theme.Apply(this);', '// negative21: theme removed')
    open(logic, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case7: 期望变红但 VERIFY OK')
    else:
        print('case7 变红 OK (theme apply)')
    restore()
    # 8) 清单编辑优化摘掉（左侧禁改行高 + 右侧表头/分隔线）→ list edit grid 断言应变红
    s = open(logic, encoding='utf-8').read()
    s = s.replace('grid.AllowUserToResizeRows = false;', '// negative21: row resize allowed')
    s = s.replace('presetHead.Paint +=', '// negative21: no header lines')
    open(logic, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case8: 期望变红但 VERIFY OK')
    else:
        print('case8 变红 OK (list edit grid)')
    restore()
    # 9) DIY 持久化读回摘掉（PresetFrom 不读 diyItems）→ 往返断言应变红
    s = open(store, encoding='utf-8').read()
    s = s.replace('ReadDiyFields(p, o);\n      return p;', '// negative21: diy fields not read\n      return p;')
    open(store, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case9: 期望变红但 VERIFY OK')
    else:
        print('case9 变红 OK (diy persistence roundtrip)')
    restore()
    # 10) DIY 逐条字号改回全局 items[0].mm + FitSize 不再锁 → 两条渲染级断言应变红
    s = open(eng, encoding='utf-8').read()
    s = s.replace('if (locked) return size;', '// negative21: size not locked')
    s = s.replace('rowSize[i] = items[i].mm * scale;', 'rowSize[i] = items[0].mm * scale;')
    open(eng, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case10: 期望变红但 VERIFY OK')
    else:
        print('case10 变红 OK (diy per-row font size)')
    restore()
    # 11) 列表批量更新摘掉（lstPresets.BeginUpdate → 无）→ 流畅性断言应变红
    s = open(logic, encoding='utf-8').read()
    s = s.replace('lstPresets.BeginUpdate();\n      lstPresets.Items.Clear();',
                  '// negative21: no batch update\n      lstPresets.Items.Clear();')
    open(logic, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case11: 期望变红但 VERIFY OK')
    else:
        print('case11 变红 OK (ui batch update)')
    restore()
    # 12) 网格绝对行改回 AutoSize + 高度同步摘掉 → 「编辑预设提速」断言应变红
    s = open(logic, encoding='utf-8').read()
    s = s.replace('new RowStyle(SizeType.Absolute, 140)', 'new RowStyle(SizeType.AutoSize)')
    s = s.replace('ed.RowStyles[2].Height = h + 8;', '// negative21: no absolute row sync')
    open(logic, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case12: 期望变红但 VERIFY OK')
    else:
        print('case12 变红 OK (preset dialog layout speedup)')
    restore()
    # 13) 分组持久化读取摘掉 → 「分组独立实体」断言应变红
    s = open(store, encoding='utf-8').read()
    s = s.replace('v = Json.Get(raw, "groups");', '// negative21: groups not read')
    open(store, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case13: 期望变红但 VERIFY OK')
    else:
        print('case13 变红 OK (group entity persistence)')
    restore()
    # 14) 截图体验修复摘掉：末字贴右/列宽自适应/窗高/网格列宽 → 「截图体验修复」断言应变红
    s = open(logic, encoding='utf-8').read()
    s = s.replace('int w = i == t.Length - 1 ? Math.Max(1, r.Right - x) : ws[i] + gap + 2;',
                  'int w = ws[i] + 2;')
    s = s.replace('t.ColumnStyles[0] = new ColumnStyle(SizeType.Absolute, Math.Min(maxLbl, 190));',
                  '// negative21: fixed label column')
    s = s.replace('MinimumSize = new Size(700, 300);', 'MinimumSize = new Size(700, 560);')
    s = s.replace('cKind.HeaderText = "类型"; cKind.Width = 66;', 'cKind.HeaderText = "类型"; cKind.Width = 52;')
    open(logic, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case14: 期望变红但 VERIFY OK')
    else:
        print('case14 变红 OK (screenshot fixes)')
    restore()
    # 15) Win7 125% 实拍修复摘掉：主窗贴合/三栏百分比/类型标签宽度/DIY 高度重算 → 断言应变红
    s = open(logic, encoding='utf-8').read()
    s = s.replace('type.SelectedIndexChanged += delegate { ApplyTypeRows(); FitDialogHeight(); };',
                  'type.SelectedIndexChanged += delegate { ApplyTypeRows(); };')
    s = s.replace('TextRenderer.MeasureText(tag, fTag, new Size(int.MaxValue, headH), flags).Width\n                   + Math.Max(6, (int)(10 * s));',
                  'Math.Max(26, (int)(32 * s));')
    open(logic, 'w', encoding='utf-8').write(s)
    m = open(main, encoding='utf-8').read()
    m = m.replace('Load += delegate { ApplyWindowFit(); ApplySplitterLayout(); };',
                  'Load += delegate { ApplySplitterLayout(); };')
    open(main, 'w', encoding='utf-8').write(m)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case15: 期望变红但 VERIFY OK')
    else:
        print('case15 变红 OK (win7 125 percent fixes)')
    restore()
    # 16) 网格线统一摘掉 → 「grid lines」断言应变红
    s = open(logic, encoding='utf-8').read()
    # Theme.cs 不在备份列表，单独备份还原
    theme = os.path.join(root, 'Theme.cs')
    theme_bak = theme + '.ncbak'
    shutil.copy(theme, theme_bak)
    t = open(theme, encoding='utf-8').read()
    t = t.replace('g.CellBorderStyle = DataGridViewCellBorderStyle.Single;',
                  'g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;')
    t = t.replace('Color.FromArgb(185, 196, 208)', 'Color.FromArgb(229, 234, 240)')
    open(theme, 'w', encoding='utf-8').write(t)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case16: 期望变红但 VERIFY OK')
    else:
        print('case16 变红 OK (grid lines)')
    shutil.copy(theme_bak, theme)
    os.remove(theme_bak)
    restore()
    # 17) 退回到 Dpi 自动缩放 + 去掉 DPI-aware → 「dpi strategy」断言应变红
    prog = os.path.join(root, 'Program.cs')
    prog_bak = prog + '.ncbak'
    shutil.copy(prog, prog_bak)
    p = open(prog, encoding='utf-8').read()
    p = p.replace('try { SetProcessDPIAware(); } catch { }', '// negative21: no dpi aware')
    open(prog, 'w', encoding='utf-8').write(p)
    m = open(main, encoding='utf-8').read()
    m = m.replace('AutoScaleMode = AutoScaleMode.None;', 'AutoScaleMode = AutoScaleMode.Dpi;')
    open(main, 'w', encoding='utf-8').write(m)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case17: 期望变红但 VERIFY OK')
    else:
        print('case17 变红 OK (dpi strategy)')
    shutil.copy(prog_bak, prog)
    os.remove(prog_bak)
    restore()
    # 18) 三栏比例退回「中间宽右侧窄」→ 「split ratio」断言应变红
    s = open(logic, encoding='utf-8').read()
    s = s.replace('int preview = (rw * 45) / 100;', 'int preview = (rw * 32) / 100;')
    s = s.replace('rightSplit.Panel1MinSize = (rw * 35) / 100;', 'rightSplit.Panel1MinSize = (rw * 40) / 100;')
    s = s.replace('rightSplit.Panel2MinSize = Math.Min(preview, (rw * 32) / 100);',
                  'rightSplit.Panel2MinSize = Math.Min(preview, (rw * 25) / 100);')
    open(logic, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case18: 期望变红但 VERIFY OK')
    else:
        print('case18 变红 OK (split ratio)')
    restore()
    # 19) 按钮宽度自适应摘掉 → 「button text fit」断言应变红
    tb19 = theme + '.ncbak19'
    shutil.copy(theme, tb19)
    s = open(main, encoding='utf-8').read()
    s = s.replace('TextRenderer.MeasureText(text, f).Width + 18', 'width')
    s = s.replace('b.Height = 30;   // 28→30，给 15px 字体留上下余量', 'b.Height = 28;')
    open(main, 'w', encoding='utf-8').write(s)
    t = open(theme, encoding='utf-8').read()
    t = t.replace('if (b.Width < needW) b.Width = needW;', '// negative21: no width fit')
    open(theme, 'w', encoding='utf-8').write(t)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case19: 期望变红但 VERIFY OK')
    else:
        print('case19 变红 OK (button text fit)')
    restore()
    shutil.copy(tb19, theme)
    os.remove(tb19)
    # 20) 编辑清单搜索功能摘掉 → 「list edit search」断言应变红
    s = open(logic, encoding='utf-8').read()
    s = s.replace('internal static bool WebLikeSearch(Preset p, string q)', 'private static bool WebLikeSearch(Preset p, string q)')
    s = s.replace('if (MainForm.WebLikeSearch(p, q)) visiblePresets.Add(p);', 'visiblePresets.Add(p);')
    s = s.replace('Preset p = e.Index < visiblePresets.Count ? visiblePresets[e.Index] : null;',
                  'Preset p = e.Index < presets.Count ? presets[e.Index] : null;')
    open(logic, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case20: 期望变红但 VERIFY OK')
    else:
        print('case20 变红 OK (list edit search)')
    restore()
    # 21) 分组批量管理摘掉 → 「group batch manage」断言应变红
    s = open(logic, encoding='utf-8').read()
    s = s.replace('foreach (Preset p in moved) p.group = target;', '// negative21: no batch move')
    s = s.replace('private const string AllKey = "全部预设";', 'private const string AllKey = "ALL";')
    s = s.replace('GroupManageForm.Ask(this, groups, d.presets,', 'GroupManageForm.Ask(this, groups,')
    open(logic, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case21: 期望变红但 VERIFY OK')
    else:
        print('case21 变红 OK (group batch manage)')
    restore()
    # 22) 按钮栏等宽表格摘掉 → 「button bars layout」断言应变红
    s = open(main, encoding='utf-8').read()
    s = s.replace('private static TableLayoutPanel MakeBtnBar(DockStyle dock, int height, int cols, params Button[] bs)',
                  'private static TableLayoutPanel MakeBtnBarLegacy(DockStyle dock, int height, int cols, params Button[] bs)')
    s = s.replace('TableLayoutPanel qtyPanel = new TableLayoutPanel();',
                  'FlowLayoutPanel qtyPanel = new FlowLayoutPanel();')
    open(main, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case22: 期望变红但 VERIFY OK')
    else:
        print('case22 变红 OK (button bars layout)')
    restore()
    # 23) 排版设置右下角裁切修复摘掉 → 「layout page right corner」断言应变红
    s = open(main, encoding='utf-8').read()
    s = s.replace('AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft',
                  'AutoSize = true, Dock = DockStyle.Fill')
    s = s.replace('TableLayoutPanel actions = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1',
                  'FlowLayoutPanel actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false')
    open(main, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case23: 期望变红但 VERIFY OK')
    else:
        print('case23 变红 OK (layout page right corner)')
    restore()
    # 24) 拼音边界表还原旧表 → 「自定义名称首字母准确」断言应变红（土豆→x）
    py = os.path.join(root, 'Pinyin.cs')
    py_bak = py + '.ncbak24'
    shutil.copy(py, py_bak)
    s = open(py, encoding='utf-8').read()
    s = s.replace('48119, 49063, 49324, 49896, 50371, 50614, 50618, 50906, 51387, 51446, 52218, 52698, 52980, 53689, 54481',
                  '48119, 49062, 49540, 49745, 49858, 50071, 50390, 50614, 50622, 50906, 51387, 51446, 52218, 52698, 52980')
    open(py, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case24: 期望变红但 VERIFY OK')
    else:
        print('case24 变红 OK (pinyin boundary)')
    shutil.copy(py_bak, py)
    os.remove(py_bak)
    restore()
    # 25) 清除筛选按钮 + 份数行紧凑对齐摘掉 → 断言应变红
    s = open(main, encoding='utf-8').read()
    s = s.replace('MakeBtn("清除筛选", 76, delegate { ClearPresetFilters(); })', 'new Label()')
    s = s.replace('numQty.AutoSize = false;', '// negative25: autoscale left on')
    s = s.replace('bottomBar.Height = 38;', 'bottomBar.Height = 48;')
    open(main, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case25: 期望变红但 VERIFY OK')
    else:
        print('case25 变红 OK (clear filter + qty row alignment)')
    restore()
    # 26) 开封镜像恢复只读 + 移出编辑链 → 断言应变红
    s = open(main, encoding='utf-8').read()
    s = s.replace('t.Dock = DockStyle.Fill;\n      t.Margin = new Padding(2);\n      t.Name = "txtTitleMirror";',
                  't.Dock = DockStyle.Fill;\n      t.ReadOnly = true;\n      t.Name = "txtTitleMirror";')
    open(main, 'w', encoding='utf-8').write(s)
    l = open(logic, encoding='utf-8').read()
    l = l.replace('"txtTitleMirror", "txtStorageMirror", "txtByMirror"', '"no_such_mirror"')
    open(logic, 'w', encoding='utf-8').write(l)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case26: 期望变红但 VERIFY OK')
    else:
        print('case26 变红 OK (open preset editable mirrors)')
    restore()
    # 27) 三栏比例回 45 + 摘掉 DIY 条目行内排序按钮 → 断言应变红
    l = open(logic, encoding='utf-8').read()
    l = l.replace('int preview = (rw * 52) / 100;', 'int preview = (rw * 45) / 100;')
    open(logic, 'w', encoding='utf-8').write(l)
    s = open(main, encoding='utf-8').read()
    s = s.replace('dgvDiy.Columns.Add(cDiyUp);', '// negative27: no up button')
    open(main, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case27: 期望变红但 VERIFY OK')
    else:
        print('case27 变红 OK (split ratio + diy row sort buttons)')
    restore()
finally:
    if os.path.exists(os.path.join(root, 'Pinyin.cs') + '.ncbak24'):
        shutil.copy(os.path.join(root, 'Pinyin.cs') + '.ncbak24', os.path.join(root, 'Pinyin.cs'))
        os.remove(os.path.join(root, 'Pinyin.cs') + '.ncbak24')
    if os.path.exists(theme + '.ncbak19'):
        shutil.copy(theme + '.ncbak19', theme)
        os.remove(theme + '.ncbak19')
    restore()
    for f in (logic_bak, main_bak, store_bak, eng_bak):
        if os.path.exists(f):
            os.remove(f)

out = run_verify()
if fails:
    print('FAILS:', fails)
    sys.exit(1)
if 'VERIFY OK' not in out:
    print('还原后 verify 未复绿，人工检查')
    sys.exit(1)
print('NEGATIVE21 OK：27 个 case 全部证明会变红，还原后复绿')
