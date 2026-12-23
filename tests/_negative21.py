# -*- coding: utf-8 -*-
# 负向对照 21：证明本轮新增 Verify 断言（diy kind+commit / popup / queue / copyback / mm-bold-chips / swap）真的会变红。
# 用真实代码替换注入（不是注释），跑完还原。
import shutil, subprocess, sys, os

root = r'E:\dayin\winforms-app'
logic = os.path.join(root, 'MainForm.Logic.cs')
main  = os.path.join(root, 'MainForm.cs')
store = os.path.join(root, 'DataStore.cs')
eng = os.path.join(root, 'Engine.cs')
diy = os.path.join(root, 'DiyCards.cs')
logic_bak = logic + '.ncbak'
main_bak  = main + '.ncbak'
store_bak = store + '.ncbak'
eng_bak = eng + '.ncbak'
diy_bak = diy + '.ncbak'

def run_verify():
    p = subprocess.run(['powershell', '-ExecutionPolicy', 'Bypass', '-File',
                        os.path.join(root, 'tests', '_verify_build.ps1')],
                       capture_output=True, text=True, errors='replace', timeout=300)
    return (p.stdout or '') + (p.stderr or '')

def restore():
    shutil.copy(logic_bak, logic)
    shutil.copy(diy_bak, diy)
    shutil.copy(main_bak, main)
    shutil.copy(store_bak, store)
    shutil.copy(eng_bak, eng)

shutil.copy(logic, logic_bak)
shutil.copy(main, main_bak)
shutil.copy(store, store_bak)
shutil.copy(eng, eng_bak)
shutil.copy(diy, diy_bak)
fails = []
try:
    # 1) 对话框：去掉 EndEdit 与 kind 写入 → kind+commit 断言应变红
    s = open(logic, encoding='utf-8').read()
    s = s.replace('tmp.diyItems = diyCards.Export();', 'tmp.diyItems = new List<DiyRow>();   // negative21: export removed')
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
    s = open(diy, encoding='utf-8').read()
    s = s.replace('IconBtn("↑", small, delegate { owner.MoveCard(this, -1); })',
                  'IconBtn("▲", small, delegate { owner.MoveCard(this, -1); })')
    open(diy, 'w', encoding='utf-8').write(s)
    open(logic, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case5: 期望变红但 VERIFY OK')
    else:
        print('case5 变红 OK (diy swap 6 cols)')
    restore()

    # 6) 到期日期重算改为空操作 → diy typed value cells 断言应变红
    s = open(logic, encoding='utf-8').read()
    s = open(diy, encoding='utf-8').read()
    s = s.replace('tailPanel = new Panel { BackColor = Color.FromArgb(247, 247, 247), Visible = false };',
                  'tailPanel = new Panel { BackColor = Color.FromArgb(247, 247, 247), Visible = true };')
    open(diy, 'w', encoding='utf-8').write(s)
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
    s = s.replace('new RowStyle(SizeType.Absolute, 174)', 'new RowStyle(SizeType.AutoSize)')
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
    # 14) 截图体验修复摘掉：紧凑列宽/窗高/网格列宽 → 「截图体验修复」断言应变红
    s = open(logic, encoding='utf-8').read()
    s = s.replace('int colW = FormLabel.CompactWidth(labels, 150);',
                  '// negative21: fixed label column')
    s = s.replace('MinimumSize = new Size(700, 300);', 'MinimumSize = new Size(700, 560);')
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
    m = m.replace('Load += delegate { ApplyWindowFit(); ApplySplitterLayout(); ArrangeEditorRows(false); ArrangeEditorRows(true); };',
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
    s = s.replace('int preview = (rw * 52) / 100;', 'int preview = (rw * 32) / 100;')
    s = s.replace('rightSplit.Panel1MinSize = (rw * 32) / 100;', 'rightSplit.Panel1MinSize = (rw * 40) / 100;')
    s = s.replace('rightSplit.Panel2MinSize = Math.Min(preview, (rw * 36) / 100);',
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
    # 25) 清除筛选按钮样式 + 份数行移除摘掉 → 断言应变红
    s = open(main, encoding='utf-8').read()
    s = s.replace('MakeBtn("清除筛选", 76, delegate { ClearPresetFilters(); })', 'new Label()')
    s = s.replace('btnClearFilter.BackColor = Theme.Accent;', '// negative25: no accent style')
    s = s.replace('searchRow.BackColor = Color.White;', '// negative25: gray gap visible')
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
    s = open(diy, encoding='utf-8').read()
    s = s.replace('IconBtn("↓", small, delegate { owner.MoveCard(this, 1); })',
                  'IconBtn("▼", small, delegate { owner.MoveCard(this, 1); })')
    open(diy, 'w', encoding='utf-8').write(s)
    open(main, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case27: 期望变红但 VERIFY OK')
    else:
        print('case27 变红 OK (split ratio + diy row sort buttons)')
    restore()
    # 28) 表单标签左对齐紧凑 + 括号换行还原成旧的宽列/不换行 → 新断言应变红
    l = open(logic, encoding='utf-8').read()
    l = l.replace('Text = full.Substring(0, p).TrimEnd() + "\\n" + full.Substring(p);',
                  'Text = full;')
    open(logic, 'w', encoding='utf-8').write(l)
    s = open(main, encoding='utf-8').read()
    s = s.replace('CompactFormLabels(openTable, 150);', '// negative28: old 130px column')
    open(main, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case28: 期望变红但 VERIFY OK')
    else:
        print('case28 变红 OK (left aligned compact form labels)')
    restore()
    # 29) 完整字段名 / 预设行内排序 / 开封储存方式下拉 / 防重影 / 份数 FixedHeight 还原 → 新断言应变红
    l = open(logic, encoding='utf-8').read()
    l = l.replace('SetLabelText(autoLbl, open ? "开封到期日期（自动）" : "到期日期（自动）");',
                  'SetLabelText(autoLbl, open ? "开封到期（自动）" : "到期日期（自动）");')
    l = l.replace('content.Invalidate(true);', '// negative29: no full repaint')
    open(logic, 'w', encoding='utf-8').write(l)
    s = open(main, encoding='utf-8').read()
    s = s.replace('OrderRow(prodTable, 1, "生产日期", txtProdDate, "prodDate", false);',
                  'Row(prodTable, 1, "生产日期", txtProdDate);')
    s = s.replace('Name = "txtStorageMirror", DropDownStyle = ComboBoxStyle.DropDown',
                  'Name = "txtStorageMirror", DropDownStyle = ComboBoxStyle.DropDownList')
    open(main, 'w', encoding='utf-8').write(s)
    wpath = os.path.join(root, 'WheelNumeric.cs')
    shutil.copy(wpath, wpath + '.ncbak29')
    w = open(wpath, encoding='utf-8').read()
    w = w.replace('SetStyle(ControlStyles.FixedHeight, false);', '// negative29: fixed height kept')
    open(wpath, 'w', encoding='utf-8').write(w)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case29: 期望变红但 VERIFY OK')
    else:
        print('case29 变红 OK (full names + inline order + storage dropdown + no flicker)')
    restore()
    # 30) 弹窗字段行排序与主窗原子交换防抖摘掉 → 新断言应变红
    l = open(logic, encoding='utf-8').read()
    l = l.replace('dateBar = AddSortBar(t, r, "prodDate", "openDate"); r++;',
                  '// negative30: no dialog sort bar')
    l = l.replace('private void ArrangeDialogRows()', 'private void ArrangeDialogRowsRemoved()')
    open(logic, 'w', encoding='utf-8').write(l)
    s = open(main, encoding='utf-8').read()
    s = s.replace('for (int r = 0; r < t.RowCount; r++) t.RowStyles[r].Height = 32;',
                  '// negative30: no row height reset')
    open(main, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case30: 期望变红但 VERIFY OK')
    else:
        print('case30 变红 OK (dialog sort + atomic row swap)')
    restore()
    # 31) 排序按钮固定尺寸 / 交换显式落屏 / 主窗编辑区行序跟随保存顺序摘掉 → 新断言应变红
    l = open(logic, encoding='utf-8').read()
    l = l.replace('AutoSize = false, Size = new Size(20, 24)', 'AutoSize = false, Size = new Size(20, 90)')
    l = l.replace('t.PerformLayout();\n      t.Invalidate(true);\n      t.Update();',
                  '// negative31: no explicit repaint in dialog')
    l = l.replace('ArrangeEditorRows(false);\n        ArrangeEditorRows(true);\n        RefreshPreview(); Save();',
                  'RefreshPreview(); Save();')
    l = l.replace('ArrangeEditorRows(false);\n      ArrangeEditorRows(true);\n      RefreshPreview(); Save();',
                  'RefreshPreview(); Save();')
    open(logic, 'w', encoding='utf-8').write(l)
    s = open(main, encoding='utf-8').read()
    s = s.replace('ArrangeEditorRows(false); ArrangeEditorRows(true); };', '};')
    s = s.replace('t.PerformLayout();\n      t.Invalidate(true);\n      t.Update();',
                  '// negative31: no explicit repaint in main')
    open(main, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case31: 期望变红但 VERIFY OK')
    else:
        print('case31 变红 OK (sort bar size + explicit repaint + editor row order)')
    restore()
    # 32) 填写人/储存方式拆行还原成合并 → 断言应变红
    s = open(main, encoding='utf-8').read()
    s = s.replace('OrderRow(prodTable, 4, "储存方式", txtStorage, "storage", false);\n      OrderRow(prodTable, 5, "填写人", txtBy, "by", false);',
                  'OrderRow(prodTable, 4, "储存方式 / 填写人", Pair(txtStorage, txtBy), "storage,by", false);')
    s = s.replace('OrderRow(openTable, 6, "填写人", MakeByMirror(), "by", true);\n      OrderRow(openTable, 7, "储存方式", MakeStorageMirror(), "storage", true);',
                  'OrderRow(openTable, 6, "填写人 / 储存方式", MakeByMirror(), "by", true);')
    open(main, 'w', encoding='utf-8').write(s)
    e = open(eng, encoding='utf-8').read()
    e = e.replace('if (!string.IsNullOrEmpty(v.storage))', 'if (false)')
    e = e.replace('tail = (open && i == count - 1)', 'tail = (false && i == count - 1)')
    open(eng, 'w', encoding='utf-8').write(e)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case32: 期望变红但 VERIFY OK')
    else:
        print('case32 变红 OK (storage and by separate rows)')
    restore()
    # 33) 新增二级菜单/类型专属界面/字段顺序放大摘掉 → 断言应变红
    l = open(logic, encoding='utf-8').read()
    l = l.replace('PresetEditForm.AskNew(this, t, AllGroups(), d, out ordProd, out ordOpen)',
                  'PresetEditForm.Ask(this, null, AllGroups(), d, out ordProd, out ordOpen)')
    l = l.replace('if (fixedType != null) { typeRowLbl.Visible = false; type.Visible = false; }',
                  '// negative33: type row visible')
    l = l.replace('menu.Show(btnNewPreset, new Point(0, btnNewPreset.Height + 2));',
                  '// negative33: no menu show')
    l = l.replace('ClientSize = new Size(620, 460);', 'ClientSize = new Size(560, 320);')
    l = l.replace('TableLayoutPanel t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(10) };',
                  'TableLayoutPanel t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Padding = new Padding(10) };')
    open(logic, 'w', encoding='utf-8').write(l)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case33: 期望变红但 VERIFY OK')
    else:
        print('case33 变红 OK (new preset type menu + field order sizing)')
    restore()
    # 34) 搜索框垂直居中/菜单向上展开/弹窗收窄重居中摘掉 → 断言应变红
    s = open(main, encoding='utf-8').read()
    s = s.replace('Panel searchInner = new Panel();', '// negative34: no inner panel')
    s = s.replace('searchInner.Padding = new Padding(4, top, 2, 0);', '// negative34: no centering pad')
    s = s.replace('searchInner.Controls.Add(search);', '// negative34: search not in inner')
    open(main, 'w', encoding='utf-8').write(s)
    l = open(logic, encoding='utf-8').read()
    l = l.replace('menu.Location = new Point(scr.X, Math.Max(0, scr.Y - menu.Height - 2));', '// negative34: menu stays below')
    l = l.replace('else if (fixedType == "open") { w = 750; h = 660; }', 'else if (fixedType == "open") { w = 760; h = 660; }')
    l = l.replace('else if (fixedType == "prod") { w = 710; h = 580; }', 'else if (fixedType == "prod") { w = 720; h = 580; }')
    l = l.replace('else if (p != null) w = p.t == "open" ? 560 : (p.t == "diy" ? 700 : 520);', '// negative34: edit width not synced')
    l = l.replace('ClientSize = new Size(diy ? 890 : (open ? 750 : 710), ClientSize.Height);', '// negative34: no width follow')
    l = l.replace('if (panelProdFields.Visible == wantProd && panelOpenFields.Visible == open) return;', '// negative34: no early exit')
    l = l.replace('Control host = panelProdFields.Parent;', 'Control host = null;')
    l = l.replace('this.Shown += delegate { FitDialogHeight(); };', '// negative34: no shown refit')
    l = l.replace('if (Visible && Owner != null)', 'if (false && Visible && Owner != null)')
    open(logic, 'w', encoding='utf-8').write(l)
    s = open(main, encoding='utf-8').read()
    open(main, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case34: 期望变红但 VERIFY OK')
    else:
        print('case34 变红 OK (search center + upward menu + dialog width/center)')
    restore()
    # 35) 字母条键盘化/PyCode 修正表同步摘掉 → 断言应变红
    s = open(main, encoding='utf-8').read()
    s = s.replace('AddLetterChip("←");', '// negative35: no backspace chip')
    s = s.replace('UpdateLetterChipStyles();   // 手输或字母条追加的字母都会同步点亮对应字母键', '// negative35: no chip sync')
    open(main, 'w', encoding='utf-8').write(s)
    l = open(logic, encoding='utf-8').read()
    l = l.replace('else search.Text += t.ToLowerInvariant();', '// negative35: no append')
    l = l.replace('if (stripped != search.Text) search.Text = stripped;', '// negative35: no strip')
    l = l.replace('bool letterKey = tag.Length == 1', 'bool letterKey = false && tag.Length == 1')
    l = l.replace('49063, 49324, 49896, 50371, 50614, 50618', '49062, 49324, 49858, 50071, 50390, 50614')
    open(logic, 'w', encoding='utf-8').write(l)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case35: 期望变红但 VERIFY OK')
    else:
        print('case35 变红 OK (letter bar keyboard compose + synced py table)')
    restore()
    # 36) 字体切换刷新预览摘掉 → 断言应变红
    s = open(main, encoding='utf-8').read()
    s = s.replace('cmbFont.SelectedIndexChanged += delegate { ReadLayoutUI(); RefreshPreview(); Save(); };',
                  '// negative36: font switch no refresh')
    open(main, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case36: 期望变红但 VERIFY OK')
    else:
        print('case36 变红 OK (font switch preview)')
    # 37) 打印机枚举 RPC 防崩降级摘掉 → 断言应变红（PrintService 自备份自还原）
    svc = os.path.join(root, 'PrintService.cs')
    shutil.copy(svc, svc + '.psbak37')
    s = open(main, encoding='utf-8').read()
    s = s.replace('枚举系统打印机失败（打印服务可能未启动）', 'negative37: no startup guard')
    open(main, 'w', encoding='utf-8').write(s)
    sv = open(svc, encoding='utf-8').read()
    sv = sv.replace('找不到目标打印机：交给系统默认', 'negative37: no print guard')
    open(svc, 'w', encoding='utf-8').write(sv)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case37: 期望变红但 VERIFY OK')
    else:
        print('case37 变红 OK (printer enum rpc guard)')
    shutil.copy(svc + '.psbak37', svc)
    os.remove(svc + '.psbak37')
    restore()
    # 38) 开封储存方式右对齐贴填写人行尾还原成独立行 → 断言应变红
    e = open(eng, encoding='utf-8').read()
    e = e.replace('rowList.Add(new string[] { "填写人", v.by, string.IsNullOrEmpty(v.storage) ? "" : v.storage });',
                  'rowList.Add(new string[] { "填写人", v.by });\n        if (!string.IsNullOrEmpty(v.storage))\n          rowList.Add(new string[] { "储存方式", v.storage });')
    e = e.replace('string right = rowList[i].Length > 2 && !string.IsNullOrEmpty(rowList[i][2]) ? rowList[i][2] : null;',
                  'string right = null; // negative38: no right-aligned tail')
    e = e.replace('OpenKeys = { "openDate", "openShelf", "openExpiry", "origProdDate", "origShelf", "by" };',
                  'OpenKeys = { "openDate", "openShelf", "openExpiry", "origProdDate", "origShelf", "by", "storage" };')
    e = e.replace('OpenNames = { "开封日期", "开封保质期", "开封到期日期", "原始生产日期", "原始保质期", "填写人" };',
                  'OpenNames = { "开封日期", "开封保质期", "开封到期日期", "原始生产日期", "原始保质期", "填写人", "储存方式" };')
    open(eng, 'w', encoding='utf-8').write(e)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case38: 期望变红但 VERIFY OK')
    else:
        print('case38 变红 OK (open storage merged into by row)')
    restore()
    # 39) DIY 条目结构化升级（日期代号/显隐/spinner/标题开关）摘掉 → 断言应变红
    e = open(eng, encoding='utf-8').read()
    e = e.replace('if (!r.show) continue;', 'if (false) continue; // negative39')
    e = e.replace('if (f.diyTitleShow && title.Length > 0)', 'if (f.diyTitleShow && false && title.Length > 0)')
    open(eng, 'w', encoding='utf-8').write(e)
    s = open(main, encoding='utf-8').read()
    open(main, 'w', encoding='utf-8').write(s)
    l = open(logic, encoding='utf-8').read()
    l = l.replace('mkChip(fl, "今天(自动)", "{today}", "")', 'mkChip(fl, "今天NEV", "{today}", "")')
    open(logic, 'w', encoding='utf-8').write(l)
    st = open(store, encoding='utf-8').read()
    st = st.replace('r.show = Json.Bool(Json.Get(it, "show"), true)', 'r.show = true; // negative39')
    open(store, 'w', encoding='utf-8').write(st)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case39: 期望变红但 VERIFY OK')
    else:
        print('case39 变红 OK (diy structured upgrade)')
    restore()

    # ---- case40：卡片宽度不再跟随容器 → 卡片紧凑化断言变红 ----
    s = open(diy, encoding='utf-8').read()
    s = s.replace('Width = w;', '// negative40: card width removed')
    open(diy, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case40: 期望变红但 VERIFY OK')
    else:
        print('case40 变红 OK (diy card compact layout)')
    restore()

    # ---- case41：底部按钮栏改回 64px 大按钮 → 紧凑按钮栏断言变红 ----
    s = open(main, encoding='utf-8').read()
    s = s.replace('FlowLayoutPanel diyBar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 30',
                  'FlowLayoutPanel diyBar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 64')
    open(main, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case41: 期望变红但 VERIFY OK')
    else:
        print('case41 变红 OK (diy compact bar)')
    restore()

    # ---- case42：BuildFree diy 分支退回读旧字段 label/value → 预览渲染断言变红 ----
    e = open(eng, encoding='utf-8').read()
    e = e.replace('string tx = ExpandDiyTokens(r.text == null ? "" : r.text.Trim(), L.dateSep);',
                  'string tx = ExpandDiyTokens(r.label == null ? "" : r.label.Trim(), L.dateSep);')
    open(eng, 'w', encoding='utf-8').write(e)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case42: 期望变红但 VERIFY OK')
    else:
        print('case42 变红 OK (free diy text render)')
    restore()

    # ---- case43：panelFree 塞回 TLP → 自适应断言变红 ----
    s = open(main, encoding='utf-8').read()
    s = s.replace('content.Controls.Add(panelFree);', '// negative43: panelFree back into TLP')
    open(main, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case43: 期望变红但 VERIFY OK')
    else:
        print('case43 变红 OK (adaptive edit column)')
    restore()

    # ---- case44：DIY 高度自适应失效 → 断言变红 ----
    s = open(main, encoding='utf-8').read()
    s = s.replace('if (panelDiy.Height != target) panelDiy.Height = target;', '// negative44: no adaptive height')
    open(main, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case44: 期望变红但 VERIFY OK')
    else:
        print('case44 变红 OK (adaptive height)')
    restore()

    # ---- case45：弹窗预览断开卡片事件 → 实时预览断言变红 ----
    l = open(logic, encoding='utf-8').read()
    l = l.replace('diyCards.Changed += pvRefresh;', '// negative45: preview not wired')
    open(logic, 'w', encoding='utf-8').write(l)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case45: 期望变红但 VERIFY OK')
    else:
        print('case45 变红 OK (dialog live preview)')
    restore()

    # ---- case46：滚动保持失效 → 断言变红 ----
    s = open(diy, encoding='utf-8').read()
    s = s.replace('private void RestoreScroll(Point sp, bool revealActive)', 'private void RestoreScrollX(Point sp, bool revealActive)')
    open(diy, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case46: 期望变红但 VERIFY OK')
    else:
        print('case46 变红 OK (diy scroll keep)')
    restore()

    # ---- case47：↑↓ 排序退回全量 Rebuild（控件销毁重建抖动）→ 防抖断言变红 ----
    s = open(diy, encoding='utf-8').read()
    s = s.replace('stack.Controls.SetChildIndex(card, j);', 'Rebuild();  // negative47: full rebuild')
    open(diy, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case47: 期望变红但 VERIFY OK')
    else:
        print('case47 变红 OK (no-flicker card reuse)')
    restore()

    # ---- case48：弹窗预览退回「品名空即返回 null」→ 预览断言变红 ----
    l = open(logic, encoding='utf-8').read()
    l = l.replace('Preset tmp = CollectResult(true);', 'Preset tmp = CollectResult();  // negative48: empty name kills preview')
    open(logic, 'w', encoding='utf-8').write(l)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case48: 期望变红但 VERIFY OK')
    else:
        print('case48 变红 OK (dialog preview empty name)')
    restore()

    # ---- case49：↑↓ 调序后不刷新预览 → 预览断言变红 ----
    l = open(logic, encoding='utf-8').read()
    l = l.replace('// ↑↓ 调序后预览要立刻跟着变', '// negative49: order preview removed')
    l = l.replace('      RefreshDialogPreview();\n    }\n\n    // 从字段行当前视觉位置反推打印顺序',
                  '    }\n\n    // 从字段行当前视觉位置反推打印顺序')
    open(logic, 'w', encoding='utf-8').write(l)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case49: 期望变红但 VERIFY OK')
    else:
        print('case49 变红 OK (dialog order live preview)')
    restore()

    # ---- case50：预览比例布局移除 → 预览断言变红 ----
    l = open(logic, encoding='utf-8').read()
    l = l.replace('private void LayoutDialogPreview()', 'private void LayoutDialogPreviewX()')
    open(logic, 'w', encoding='utf-8').write(l)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case50: 期望变红但 VERIFY OK')
    else:
        print('case50 变红 OK (dialog preview ratio)')
    restore()

    # ---- case51：打印说明退回旧版 → 帮助断言变红 ----
    s = open(main, encoding='utf-8').read()
    s = s.replace('【打印】先「+ 加入队列」并设置份数', 'negative51: old help')
    open(main, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case51: 期望变红但 VERIFY OK')
    else:
        print('case51 变红 OK (help print guide)')
    restore()
    shutil.copy(os.path.join(root, 'WheelNumeric.cs') + '.ncbak29', os.path.join(root, 'WheelNumeric.cs'))
    os.remove(os.path.join(root, 'WheelNumeric.cs') + '.ncbak29')
finally:
    if os.path.exists(os.path.join(root, 'WheelNumeric.cs') + '.ncbak29'):
        shutil.copy(os.path.join(root, 'WheelNumeric.cs') + '.ncbak29', os.path.join(root, 'WheelNumeric.cs'))
        os.remove(os.path.join(root, 'WheelNumeric.cs') + '.ncbak29')
    if os.path.exists(os.path.join(root, 'Pinyin.cs') + '.ncbak24'):
        shutil.copy(os.path.join(root, 'Pinyin.cs') + '.ncbak24', os.path.join(root, 'Pinyin.cs'))
        os.remove(os.path.join(root, 'Pinyin.cs') + '.ncbak24')
    if os.path.exists(theme + '.ncbak19'):
        shutil.copy(theme + '.ncbak19', theme)
        os.remove(theme + '.ncbak19')
    restore()
    for f in (logic_bak, main_bak, store_bak, eng_bak, diy_bak):
        if os.path.exists(f):
            os.remove(f)

out = run_verify()
if fails:
    print('FAILS:', fails)
    sys.exit(1)
if 'VERIFY OK' not in out:
    print('还原后 verify 未复绿，人工检查')
    sys.exit(1)
print('NEGATIVE21 OK：51 个 case 全部证明会变红，还原后复绿')
