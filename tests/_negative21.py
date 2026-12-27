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
model = os.path.join(root, 'Model.cs')
theme = os.path.join(root, 'Theme.cs')
logic_bak = logic + '.ncbak'
main_bak  = main + '.ncbak'
store_bak = store + '.ncbak'
eng_bak = eng + '.ncbak'
diy_bak = diy + '.ncbak'
model_bak = model + '.ncbak'
theme_base_bak = theme + '.basebak'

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
    shutil.copy(model_bak, model)
    if os.path.exists(theme_base_bak):
        shutil.copy(theme_base_bak, theme)

shutil.copy(logic, logic_bak)
shutil.copy(main, main_bak)
shutil.copy(store, store_bak)
shutil.copy(eng, eng_bak)
shutil.copy(diy, diy_bak)
shutil.copy(model, model_bak)
shutil.copy(theme, theme_base_bak)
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

    # 2) 打印列表按钮列退回 Popup → 悬停边框断言应变红
    s = open(main, encoding='utf-8').read()
    s = s.replace('DataGridViewButtonColumn { Name = "Minus", HeaderText = "−", Width = 30, FlatStyle = FlatStyle.Flat }',
                  'DataGridViewButtonColumn { Name = "Minus", HeaderText = "−", Width = 30, FlatStyle = FlatStyle.Popup }   // negative2')
    open(main, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case2: 期望变红但 VERIFY OK')
    else:
        print('case2 变红 OK (grid button not popup)')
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
    l = l.replace('SyncMirrors(s as Control);   // sender=镜像框 → 镜像→主字段；其余 → 主字段→镜像',
                  'SyncMirrors(c);')
    l = l.replace('c.TextChanged += delegate(object s, EventArgs e)', 'c.TextChanged += delegate')
    l = l.replace('private void SyncMirrors(Control source)', 'private void SyncMirrors()')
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
    l = l.replace('typeRowLbl.Visible = false;\n      type.Visible = false;',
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
    l = l.replace('fitW = diy ? 890 : (open ? 750 : 710);', '// negative34: no width follow')
    l = l.replace('int w = fitW > 0 ? fitW : ClientSize.Width;', 'int w = ClientSize.Width;')
    l = l.replace('chips.PerformLayout();', '// negative34: no load chips refit')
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
    e = e.replace('fp.diyTitleShow = f.diyTitleShow;', 'fp.diyTitleShow = false; // negative39')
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
    s = s.replace('先「+ 加入队列」并设置份数', 'negative51: old help')
    open(main, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case51: 期望变红但 VERIFY OK')
    else:
        print('case51 变红 OK (help print guide)')
    restore()

    # ---- case52：编辑 DIY 预设漏回写 diyTitleShow → 断言变红 ----
    l = open(logic, encoding='utf-8').read()
    l = l.replace('p.diyTitleShow = edited.diyTitleShow;', '// negative52: missing copyback')
    open(logic, 'w', encoding='utf-8').write(l)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case52: 期望变红但 VERIFY OK')
    else:
        print('case52 变红 OK (preset diy title show)')
    restore()

    # ---- case53：右栏编辑区退回可编辑 → 只读断言变红 ----
    l = open(logic, encoding='utf-8').read()
    l = l.replace('tb.ReadOnly = editLocked;', 'tb.ReadOnly = false; // negative53')
    open(logic, 'w', encoding='utf-8').write(l)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case53: 期望变红但 VERIFY OK')
    else:
        print('case53 变红 OK (readonly editor gate)')
    restore()

    # ---- case54：更新预设按钮退回常亮 → 按钮状态断言变红 ----
    l = open(logic, encoding='utf-8').read()
    l = l.replace('btnUpdatePreset.Enabled = unlocked && editorDirty && presetMode && p.t != "diy";',
                  'btnUpdatePreset.Enabled = true; // negative54')
    open(logic, 'w', encoding='utf-8').write(l)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case54: 期望变红但 VERIFY OK')
    else:
        print('case54 变红 OK (right action buttons)')
    restore()

    # ---- case55：预览按钮退回两行含点阵 → 预览区断言变红 ----
    s = open(main, encoding='utf-8').read()
    s = s.replace('MakeBtnBar(DockStyle.Bottom, 36, 4,', 'MakeBtnBar(DockStyle.Bottom, 64, 2,')
    s = s.replace('MakeBtn("放大", 52, delegate { Zoom(0.1); }),',
                  'MakeBtn("放大", 52, delegate { Zoom(0.1); }),\n        MakeBtn("203dpi 点阵预览", 120, null));')
    open(main, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case55: 期望变红但 VERIFY OK')
    else:
        print('case55 变红 OK (no dot preview)')
    restore()

    # ---- case56：名称行退回普通 Panel 混排 → 水平对齐断言变红 ----
    l = open(logic, encoding='utf-8').read()
    l = l.replace('TableLayoutPanel nameRow = new TableLayoutPanel {', 'Panel nameRow = new Panel { // negative56')
    open(logic, 'w', encoding='utf-8').write(l)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case56: 期望变红但 VERIFY OK')
    else:
        print('case56 变红 OK (name row horizontal align)')
    restore()

    # ---- case57：字库移除手写体 → 字库断言变红 ----
    m = open(model, encoding='utf-8').read()
    m = m.replace('      "华文行楷"\n', '      // negative57: removed handwriting\n', 1)
    m = m.replace('      "SimSun",\n      // negative57', '      "SimSun" // negative57', 1)
    open(model, 'w', encoding='utf-8').write(m)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case57: 期望变红但 VERIFY OK')
    else:
        print('case57 变红 OK (font catalog handwriting)')
    restore()

    # ---- case58：DiyRow.Clone 漏复制 font → 模型/持久化断言变红 ----
    m = open(model, encoding='utf-8').read()
    m = m.replace('r.mm = mm; r.font = font;', 'r.mm = mm; // negative58')
    open(model, 'w', encoding='utf-8').write(m)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case58: 期望变红但 VERIFY OK')
    else:
        print('case58 变红 OK (diy row clone font)')
    restore()

    # ---- case59：引擎 AddText 忽略条目字体 → 渲染断言 + 运行时断言变红 ----
    e = open(eng, encoding='utf-8').read()
    e = e.replace('e.xScale = xScale; e.para = para; e.font = string.IsNullOrEmpty(font) ? j.fontName : font;',
                  'e.xScale = xScale; e.para = para; e.font = j.fontName; // negative59')
    open(eng, 'w', encoding='utf-8').write(e)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case59: 期望变红但 VERIFY OK')
    else:
        print('case59 变红 OK (diy item font render)')
    restore()

    # ---- case60：引擎垂直居中失效 → 源码断言 + 运行时断言变红 ----
    e = open(eng, encoding='utf-8').read()
    e = e.replace('private static void CenterDiyVertically(LabelJob j, bool on)',
                  'private static void CenterDiyVerticallyX(LabelJob j, bool on)')
    open(eng, 'w', encoding='utf-8').write(e)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case60: 期望变红但 VERIFY OK')
    else:
        print('case60 变红 OK (diy vertical center render)')
    restore()

    # ---- case61：弹窗「+ 自定义条目」退回只加行 → 段落断言变红 ----
    l = open(logic, encoding='utf-8').read()
    l = l.replace('diyAddMenu.Items.Add("段落", null, delegate { diyCards.AddEntry(true); });',
                  '// negative61: no paragraph')
    open(logic, 'w', encoding='utf-8').write(l)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case61: 期望变红但 VERIFY OK')
    else:
        print('case61 变红 OK (diy add paragraph)')
    restore()

    # ---- case62：Preset.Clone 漏 diyVCenter → 断言变红 ----
    m = open(model, encoding='utf-8').read()
    m = m.replace('p.diyVCenter = diyVCenter;', '// negative62: clone lost')
    open(model, 'w', encoding='utf-8').write(m)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case62: 期望变红但 VERIFY OK')
    else:
        print('case62 变红 OK (diy vertical center clone)')
    restore()

    # ---- case63：默认项文案退回「跟随」 → 命名断言变红 ----
    s = open(diy, encoding='utf-8').read()
    s = s.replace('cmbFont.Items.Add("默认字体");', 'cmbFont.Items.Add("跟随");')
    open(diy, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case63: 期望变红但 VERIFY OK')
    else:
        print('case63 变红 OK (diy default item labels)')
    restore()

    # ---- case64：选中 DIY 预设不切自由填写/漏带数据 → 断言变红 ----
    l = open(logic, encoding='utf-8').read()
    l = l.replace('f.diyVCenter = p.diyVCenter;', '// negative64: lost global style')
    open(logic, 'w', encoding='utf-8').write(l)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case64: 期望变红但 VERIFY OK')
    else:
        print('case64 变红 OK (diy preset to draft)')
    restore()

    # ---- case65：BuildFree 不再委托 BuildDiy → 渲染等价断言变红 ----
    e = open(eng, encoding='utf-8').read()
    e = e.replace('return BuildDiy(j, L, fp, scale);', 'return j; // negative65')
    open(eng, 'w', encoding='utf-8').write(e)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case65: 期望变红但 VERIFY OK')
    else:
        print('case65 变红 OK (free diy delegates BuildDiy)')
    restore()

    # ---- case66：FreeData.Clone 漏 diyVCenter → 断言变红 ----
    m = open(model, encoding='utf-8').read()
    m = m.replace('d.diyVCenter = diyVCenter;', '// negative66: free clone lost')
    open(model, 'w', encoding='utf-8').write(m)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case66: 期望变红但 VERIFY OK')
    else:
        print('case66 变红 OK (free diy clone style)')
    restore()

    # ---- case67：RefreshDiyGrid 退回只比 List 引用 → 示例/恢复断言变红 ----
    l = open(logic, encoding='utf-8').read()
    l = l.replace('if (diyCards.MatchesDraft(d.draft.diyRows)) return;',
                  'if (object.ReferenceEquals(diyCards.Rows, d.draft.diyRows)) return; // negative67')
    open(logic, 'w', encoding='utf-8').write(l)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case67: 期望变红但 VERIFY OK')
    else:
        print('case67 变红 OK (diy sample/restore chain)')
    restore()

    # ---- case68：去掉 Click 共用入口 → 重复点同一预设无法恢复，断言变红 ----
    l = open(logic, encoding='utf-8').read()
    l = l.replace("lstPresets.IndexFromPoint(me.Location) == lstPresets.SelectedIndex", "false")
    open(logic, 'w', encoding='utf-8').write(l)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case68: 期望变红但 VERIFY OK')
    else:
        print('case68 变红 OK (preset click path)')
    restore()

    # ---- case69：LayoutCard 不按真实宽度重算段落高度 → 大片空白回归，断言变红 ----
    d = open(diy, encoding='utf-8').read()
    d = d.replace('if (Row.kind == "para") GrowEditor();', '// negative69: stale para height')
    open(diy, 'w', encoding='utf-8').write(d)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case69: 期望变红但 VERIFY OK')
    else:
        print('case69 变红 OK (para height recompute)')
    restore()

    # ---- case70：字号/对齐下拉宽度退回窄值 → 显示不全回归，断言变红 ----
    d = open(diy, encoding='utf-8').read()
    d = d.replace('row.mm : 0), Width = 56,', 'row.mm : 0), Width = 40,')
    d = d.replace('Width = 78, Margin', 'Width = 60, Margin')
    open(diy, 'w', encoding='utf-8').write(d)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case70: 期望变红但 VERIFY OK')
    else:
        print('case70 变红 OK (diy toolbar widths)')
    restore()

    # ---- case71：stack 宽度不预留滚动条宽 → v/h 滚动条打架回归，滚动状态机断言变红 ----
    d = open(diy, encoding='utf-8').read()
    d = d.replace('int sw = ClientSize.Width - barW;', 'int sw = ClientSize.Width;')
    open(diy, 'w', encoding='utf-8').write(d)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case71: 期望变红但 VERIFY OK')
    else:
        print('case71 变红 OK (diy scroll state machine)')
    restore()

    # ---- case72：ApplyDiyHeight 不补偿横向滚动条 → panelDiy 高度 17px 抖动回归，断言变红 ----
    d = open(main, encoding='utf-8').read()
    d = d.replace('if (content.HorizontalScroll.Visible) ch += SystemInformation.HorizontalScrollBarHeight;',
                  '// negative72: no hscroll compensation')
    open(main, 'w', encoding='utf-8').write(d)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case72: 期望变红但 VERIFY OK')
    else:
        print('case72 变红 OK (diy height hscroll compensation)')
    restore()

    # ---- case73：卡片视觉区隔全部撤掉（描边/色带/画布色阶/白输入区/间距）→ 区隔断言变红 ----
    d = open(diy, encoding='utf-8').read()
    d = d.replace('e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);', '; // negative73: no card border')
    d = d.replace('header.BackColor = DiyCards.HeaderBand;', '// negative73: no header tint')
    d = d.replace('BackColor = CanvasColor;', 'BackColor = Color.White;')
    d = d.replace('BackColor = DiyCards.CardColor;', 'BackColor = Color.White;')
    d = d.replace('ed.BackColor = on ? DiyCards.CardColor : Color.White;', 'ed.BackColor = DiyCards.CardColor;')
    d = d.replace('y += c.Height + 10;', 'y += c.Height + 2;')
    open(diy, 'w', encoding='utf-8').write(d)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case73: 期望变红但 VERIFY OK')
    else:
        print('case73 变红 OK (diy card separation)')
    restore()

    # ---- case74：＋日期按钮移除 → 工具栏排序断言（btnDate 位置）变红 ----
    d = open(diy, encoding='utf-8').read()
    d = d.replace('header.Controls.Add(btnDate);', '// negative74: date btn removed')
    open(diy, 'w', encoding='utf-8').write(d)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case74: 期望变红但 VERIFY OK')
    else:
        print('case74 变红 OK (diy toolbar order)')
    restore()

    # ---- case75：品名输入框列退回 Percent 100 → 定宽断言变红 ----
    d = open(logic, encoding='utf-8').read()
    d = d.replace('nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280));',
                  'nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));')
    open(logic, 'w', encoding='utf-8').write(d)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case75: 期望变红但 VERIFY OK')
    else:
        print('case75 变红 OK (dialog name width cap)')
    restore()

    # ---- case76：字库手写体撤掉 → 字库断言变红 ----
    d = open(model, encoding='utf-8').read()
    d = d.replace('"华文行楷", "楷体", "隶书", "华文隶书", "华文新魏"', '"华文行楷"')
    open(model, 'w', encoding='utf-8').write(d)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case76: 期望变红但 VERIFY OK')
    else:
        print('case76 变红 OK (font catalog handwriting)')
    restore()

    # ---- case77：ReadOnly 切换不重排 → 解锁后工具栏高度 0 回归，断言变红 ----
    d = open(diy, encoding='utf-8').read()
    d = d.replace('        // 要等最大化触发 Resize 才把工具栏刷出来（用户实测）。\n        LayoutCards(false, true);',
                  '        // 要等最大化触发 Resize 才把工具栏刷出来（用户实测）。')
    open(diy, 'w', encoding='utf-8').write(d)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case77: 期望变红但 VERIFY OK')
    else:
        print('case77 变红 OK (diy unlock relayout)')
    restore()

    # ---- case78：工具栏高度缓存撤掉（每次都 400px 实排往返）→ 断言变红 ----
    d = open(diy, encoding='utf-8').read()
    d = d.replace('if (headerW != iw || headerVis != header.Visible)', 'if (true)')
    open(diy, 'w', encoding='utf-8').write(d)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case78: 期望变红但 VERIFY OK')
    else:
        print('case78 变红 OK (diy header height cache)')
    restore()

    # ---- case79：WS_EX_COMPOSITED 撤掉 → 合成抗闪断言变红 ----
    d = open(diy, encoding='utf-8').read()
    d = d.replace('cp.ExStyle |= 0x02000000;', '// negative79: no composited style')
    open(diy, 'w', encoding='utf-8').write(d)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case79: 期望变红但 VERIFY OK')
    else:
        print('case79 变红 OK (diy composited)')
    restore()

    # ---- case80：header 测量期间不 SuspendLayout → 断言变红 ----
    d = open(diy, encoding='utf-8').read()
    d = d.replace('header.SuspendLayout();', '// negative80: no header suspend')
    open(diy, 'w', encoding='utf-8').write(d)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case80: 期望变红但 VERIFY OK')
    else:
        print('case80 变红 OK (diy header suspend layout)')
    restore()

    # ---- case81：帮助打印说明退回单块 TextBox → 分区排版断言变红 ----
    s = open(main, encoding='utf-8').read()
    s = s.replace('helpBox.AutoScrollMinSize = new Size(0, hy);', '// negative81: no scroll help box')
    open(main, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case81: 期望变红但 VERIFY OK')
    else:
        print('case81 变红 OK (help print guide layout)')
    restore()

    # ---- case82：内置示例不是 3 个 → 示例标签断言变红 ----
    m = open(model, encoding='utf-8').read()
    m = m.replace('p.AddRange(new Preset[] { demoProd, demoOpen, demoDiy });',
                  'p.AddRange(new Preset[] { demoProd, demoOpen, demoDiy, demoProd });')
    open(model, 'w', encoding='utf-8').write(m)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case82: 期望变红但 VERIFY OK')
    else:
        print('case82 变红 OK (builtin demo count)')
    restore()

    # ---- case83：恢复 presets 为空时自动回填 → 清空尊重断言变红 ----
    s = open(store, encoding='utf-8').read()
    s = s.replace('// if (d.presets.Count == 0) d.presets = AppData.BuiltinPresets();',
                  'if (d.presets.Count == 0) d.presets = AppData.BuiltinPresets();')
    open(store, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case83: 期望变红但 VERIFY OK')
    else:
        print('case83 变红 OK (no auto refill presets)')
    restore()

    # ---- case84：弹窗键值对菜单撤掉 → 断言变红 ----
    l = open(logic, encoding='utf-8').read()
    l = l.replace('diyAddMenu.Items.Add("键值对", null, delegate { diyCards.AddKv(); });',
                  '// negative84: no kv menu')
    open(logic, 'w', encoding='utf-8').write(l)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case84: 期望变红但 VERIFY OK')
    else:
        print('case84 变红 OK (diy kv menu)')
    restore()

    # ---- case85：键值对换行不压缩 → 单行输出断言变红 ----
    m = open(model, encoding='utf-8').read()
    m = m.replace('.Replace("\\r\\n", " ").Replace("\\r", " ").Replace("\\n", " ")', '')
    open(model, 'w', encoding='utf-8').write(m)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case85: 期望变红但 VERIFY OK')
    else:
        print('case85 变红 OK (diy kv single line)')
    restore()

    # ---- case86：编辑清单名称输入框退回铺满整行 → 断言变红 ----
    l = open(logic, encoding='utf-8').read()
    l = l.replace('nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280));',
                  'nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));')
    open(logic, 'w', encoding='utf-8').write(l)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case86: 期望变红但 VERIFY OK')
    else:
        print('case86 变红 OK (list edit name width)')
    restore()

    # ---- case87：右下角品名标题退回「品名 / 标题」 → 断言变红 ----
    s = open(main, encoding='utf-8').read()
    s = s.replace('OrderRow(prodTable, 0, "品名", txtTitle', 'OrderRow(prodTable, 0, "品名 / 标题", txtTitle')
    open(main, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case87: 期望变红但 VERIFY OK')
    else:
        print('case87 变红 OK (editor name caption)')
    restore()

    # ---- case88：预设字段行退回逐行 FitSize（字号/粗细不一）→ 断言变红 ----
    e = open(eng, encoding='utf-8').read()
    e = e.replace('double size = unifiedSize;',
                  'double size = FitSize(line, rowSize, textW / Math.Max(0.2, sx), j.fontName, rowBold);')
    open(eng, 'w', encoding='utf-8').write(e)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case88: 期望变红但 VERIFY OK')
    else:
        print('case88 变红 OK (preset unified size)')
    restore()

    # ---- case89：字段行粗细写死非跟随排版设置 → 断言变红 ----
    e = open(eng, encoding='utf-8').read()
    e = e.replace('size, rowBold, 0, sx, false);', 'size, false, 0, sx, false);')
    open(eng, 'w', encoding='utf-8').write(e)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case89: 期望变红但 VERIFY OK')
    else:
        print('case89 变红 OK (preset weight follows layout)')
    restore()

    # ---- case90：竖版 DIY 不做整体旋转 → 断言变红 ----
    e = open(eng, encoding='utf-8').read()
    e = e.replace('if (p.diyOrient != "portrait") return BuildDiyCore(j, L, p, scale);',
                  'return BuildDiyCore(j, L, p, scale); // negative90')
    open(eng, 'w', encoding='utf-8').write(e)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case90: 期望变红但 VERIFY OK')
    else:
        print('case90 变红 OK (diy portrait rotate)')
    restore()

    # ---- case91：竖版文字不跟随旋转 90° → 断言变红 ----
    e = open(eng, encoding='utf-8').read()
    e = e.replace('g.RotateTransform(el.rotate);', '// negative91: no text rotation')
    open(eng, 'w', encoding='utf-8').write(e)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case91: 期望变红但 VERIFY OK')
    else:
        print('case91 变红 OK (diy portrait text rotation)')
    restore()

    # ---- case92：DataStore 不读回 diyOrient → 断言变红 ----
    s = open(store, encoding='utf-8').read()
    s = s.replace('p.diyOrient = Json.Str(Json.Get(o, "diyOrient")) == "portrait" ? "portrait" : "landscape";',
                  'p.diyOrient = "landscape"; // negative92')
    open(store, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case92: 期望变红但 VERIFY OK')
    else:
        print('case92 变红 OK (diy orient persistence)')
    restore()

    # ---- case93：预览旋转显示开关撤掉 → 断言变红 ----
    s = open(main, encoding='utf-8').read()
    s = s.replace('MakeBtn("旋转 90°", 72, delegate { TogglePreviewRotate(); }));',
                  'MakeBtn("适应", 52, delegate { ZoomFit(); }));')
    open(main, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case93: 期望变红但 VERIFY OK')
    else:
        print('case93 变红 OK (preview rotate toggle)')
    restore()

    # ---- case94：编辑预设回写漏掉 diyOrient → 断言变红 ----
    s = open(logic, encoding='utf-8').read()
    s = s.replace('p.diyOrient = edited.diyOrient;   // 横版/竖版也要回写，否则编辑保存后方向永远不变',
                  '')
    open(logic, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case94: 期望变红但 VERIFY OK')
    else:
        print('case94 变红 OK (edit preset orient copyback)')
    restore()

    # ---- case95：存为预设（源=预设）漏掉 diyOrient → 断言变红 ----
    s = open(logic, encoding='utf-8').read()
    s = s.replace('np.diyOrient = src.diyOrient;   // 横版/竖版随预设带走', '')
    open(logic, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case95: 期望变红但 VERIFY OK')
    else:
        print('case95 变红 OK (save-as from preset orient)')
    restore()

    # ---- case96：存为预设（源=自由草稿）漏掉 diyOrient → 断言变红 ----
    s = open(logic, encoding='utf-8').read()
    s = s.replace('np.diyOrient = d.draft.diyOrient;   // 横版/竖版随草稿带走', '')
    open(logic, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case96: 期望变红但 VERIFY OK')
    else:
        print('case96 变红 OK (save-as from draft orient)')
    restore()

    # ---- case97：新增 DIY 预设后不把数据带入草稿 → 断言变红 ----
    s = open(logic, encoding='utf-8').read()
    s = s.replace('if (p.t == "diy") SyncDiyPresetToDraft(p);', '')
    open(logic, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case97: 期望变红但 VERIFY OK')
    else:
        print('case97 变红 OK (new diy preset draft sync)')
    restore()

    # ---- case98：预览旋转方向改回顺时针（与竖版输出不一致、上下颠倒）→ 断言变红 ----
    s = open(logic, encoding='utf-8').read()
    s = s.replace('RotateFlipType.Rotate270FlipNone', 'RotateFlipType.Rotate90FlipNone')
    open(logic, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case98: 期望变红但 VERIFY OK')
    else:
        print('case98 变红 OK (preview rotate direction)')
    restore()

    # ---- case99：弹窗预览旋转 90° 按钮撤掉 → 断言变红 ----
    s = open(logic, encoding='utf-8').read()
    s = s.replace('btnPrevRotate.Click += delegate { dialogRotate = !dialogRotate; RefreshDialogPreview(); };',
                  '')
    open(logic, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case99: 期望变红但 VERIFY OK')
    else:
        print('case99 变红 OK (dialog preview rotate)')
    restore()

    # ---- case100：工具栏测量前恢复 header.SuspendLayout（挂起中 PerformLayout 空操作
    #      → 运行中新加卡片带上 ~75px 空白工具栏）→ 断言变红 ----
    s = open(diy, encoding='utf-8').read()
    s = s.replace('header.SetBounds(1, 1, iw, 400);',
                  'header.SuspendLayout(); header.SetBounds(1, 1, iw, 400);')
    open(diy, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case100: 期望变红但 VERIFY OK')
    else:
        print('case100 变红 OK (header measure suspend)')
    restore()

    # ---- case101：弹窗 chips 预留行撤掉 Shown 真实收高 → 断言变红 ----
    s = open(logic, encoding='utf-8').read()
    s = s.replace('diyEditor.RowStyles[1].Height = realChipsH + 4;',
                  'diyEditor.RowStyles[1].Height = chips.Height + 4;')
    open(logic, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case101: 期望变红但 VERIFY OK')
    else:
        print('case101 变红 OK (dialog chips real height)')
    restore()
    # ---- case102：撤掉开封保质期独立设置持久化（更新预设写回）→ 断言变红 ----
    l = open(logic, encoding='utf-8').read()
    l = l.replace('if (ParseShelf(d.presetState.openShelf, out osn, out osu)) { p.openShelf = osn; p.openUnit = osu; }',
                  '// negative102: openShelf not persisted')
    open(logic, 'w', encoding='utf-8').write(l)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case102: 期望变红但 VERIFY OK')
    else:
        print('case102 变红 OK (openShelf persist)')
    restore()
    # 103) 摘掉三处打印门禁 → 授权断言应变红
    l = open(logic, encoding='utf-8').read()
    l = l.replace('if (!EnsureCanPrint()) return;', '// negative103: no gate')
    open(logic, 'w', encoding='utf-8').write(l)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case103: 期望变红但 VERIFY OK')
    else:
        print('case103 变红 OK (license print gates)')
    restore()
    # 104) 清空公钥（授权验签失效）→ 授权断言应变红（License.cs 不在全局备份列表，单独备份还原）
    licpath = os.path.join(root, 'License.cs')
    licbak = licpath + '.ncbak'
    shutil.copy(licpath, licbak)
    s = open(licpath, encoding='utf-8').read()
    s = s.replace('public const string PublicKeyXml =\n    "<RSAKeyValue><Modulus>rr0DxROZaIPv2HSnqwXiKLm7AtGMocqUDRYsdLEo5PYOMmr5uzTMOYjqyDFuolvdFwFkR0/W0f/QFPqNBFtsrBJFZ3tVrtazlEYJhJ5j/eCiEBj7OSjlOlZ3sniQsqTG/oQTDRqJpKWXT9FnlsPbnmEZa2oIQjAW05T5vbhkN48RQ/P9ayEYfU+oQS2cOipQnU41947MXMUvTTTaFXc6qmHEzzR26tDKuJ7omTc7qqGTrli1zU8p9L/+IFPP8AIMOBwwElsgvqiJQW2fzvshzfuWwr/NF/l2vv+Fs9ktxIh1QDiKSbUcq5DQh1VVBCYUHihJlZs2ZsfKkqRZFsBGwQ==</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";',
                  'public const string PublicKeyXml = "";   // negative104: no key')
    open(licpath, 'w', encoding='utf-8').write(s)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case104: 期望变红但 VERIFY OK')
    else:
        print('case104 变红 OK (public key stripped)')
    shutil.copy(licbak, licpath)
    os.remove(licbak)
    restore()
    # 105) 字库过滤回退成全量列表 → 「过滤未安装字体」断言应变红（main/diy 各一处）
    mainpath = os.path.join(root, 'MainForm.cs')
    diypath = os.path.join(root, 'DiyCards.cs')
    mainbak105, diybak105 = mainpath + '.ncbak105', diypath + '.ncbak105'
    shutil.copy(mainpath, mainbak105)
    shutil.copy(diypath, diybak105)
    m = open(mainpath, encoding='utf-8').read().replace(
        'cmbFont.Items.AddRange(FontCatalog.Installed());', 'cmbFont.Items.AddRange(FontCatalog.All);   // negative105: no filter')
    open(mainpath, 'w', encoding='utf-8').write(m)
    dd = open(diypath, encoding='utf-8').read().replace(
        'cmbFont.Items.AddRange(FontCatalog.Installed());', 'cmbFont.Items.AddRange(FontCatalog.All);   // negative105: no filter')
    open(diypath, 'w', encoding='utf-8').write(dd)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case105: 期望变红但 VERIFY OK')
    else:
        print('case105 变红 OK (font catalog filter)')
    shutil.copy(mainbak105, mainpath)
    shutil.copy(diybak105, diypath)
    os.remove(mainbak105)
    os.remove(diybak105)
    restore()

    # ---- case106：编辑清单双击/添加后恢复「跳回第一个」→ 断言应变红 ----
    l = open(logic, encoding='utf-8').read()
    l = l.replace('int keepSel = resetPosition ? -1 : lstPresets.SelectedIndex;',
                  'int keepSel = -1;   // negative106: reset to first')
    l = l.replace('int keepTop = resetPosition ? 0 : lstPresets.TopIndex;',
                  'int keepTop = 0;   // negative106: reset scroll')
    open(logic, 'w', encoding='utf-8').write(l)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case106: 期望变红但 VERIFY OK')
    else:
        print('case106 变红 OK (list edit keep position)')
    restore()

    # ---- case107：DIY 全局字号说明放回表单之前 + 不折行 → 断言应变红 ----
    l = open(logic, encoding='utf-8').read()
    l = l.replace('WrapContents = true, Margin = new Padding(0), Padding = new Padding(2, 4, 2, 2)',
                  'WrapContents = false, Margin = new Padding(0), Padding = new Padding(0, 4, 0, 0)')
    l = l.replace('diyOpts.Controls.Add(numDiyMm);\n      diyOpts.Controls.Add(mmTip);',
                  'diyOpts.Controls.Add(mmTip);\n      diyOpts.Controls.Add(numDiyMm);')
    open(logic, 'w', encoding='utf-8').write(l)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case107: 期望变红但 VERIFY OK')
    else:
        print('case107 变红 OK (diy global options order)')
    restore()

    # ---- case108：Dock=Fill 按钮不自动缩字号 → 断言应变红 ----
    t = open(theme, encoding='utf-8').read().replace('    FitButtonFont(b);', '    // FitButtonFont(b); // negative108')
    open(theme, 'w', encoding='utf-8').write(t)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case108: 期望变红但 VERIFY OK')
    else:
        print('case108 变红 OK (dock button font fit)')
    restore()

    # ---- case109：首次运行授权初始化早于 BuildStatus 且无空守卫 → 断言应变红 ----
    l = open(logic, encoding='utf-8').read().replace(
        'private void Status(string s) { if (statusText != null) statusText.Text = s; }',
        'private void Status(string s) { statusText.Text = s; }   // negative109')
    m = open(main, encoding='utf-8').read()
    m = m.replace('      InitializeLicense();\n', '')
    m = m.replace('      BuildStatus();\n', '      InitializeLicense();   // negative109: before BuildStatus\n      BuildStatus();\n')
    open(logic, 'w', encoding='utf-8').write(l)
    open(main, 'w', encoding='utf-8').write(m)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case109: 期望变红但 VERIFY OK')
    else:
        print('case109 变红 OK (license init order)')
    restore()

    # ---- case110：DIY 卡片恢复描边边框 → 去边框断言应变红 ----
    d = open(diy, encoding='utf-8').read()
    d = d.replace('      // 无卡片描边：靠工具栏浅色带 + 条目间距分区，去掉所有边框线（用户截图反馈）',
                  '      Paint += delegate(object s, PaintEventArgs e) { using (Pen pen = new Pen(Color.Gray)) e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1); }; // negative110')
    open(diy, 'w', encoding='utf-8').write(d)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case110: 期望变红但 VERIFY OK')
    else:
        print('case110 变红 OK (diy borderless)')
    restore()

    # ---- case111：备份恢复不再逐名询问清单冲突 → 清单导入断言应变红 ----
    l = open(logic, encoding='utf-8').read().replace(
        'AskListConflict(this, inc.name, exists.items.Count, inc.items.Count)',
        '(DialogResult)0   // negative111')
    open(logic, 'w', encoding='utf-8').write(l)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case111: 期望变红但 VERIFY OK')
    else:
        print('case111 变红 OK (list conflict prompt)')
    restore()

    # ---- case112：编辑清单取消多选 → 多选断言应变红 ----
    l = open(logic, encoding='utf-8').read().replace(
        'lstPresets.SelectionMode = SelectionMode.MultiExtended;',
        'lstPresets.SelectionMode = SelectionMode.One;   // negative112')
    open(logic, 'w', encoding='utf-8').write(l)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case112: 期望变红但 VERIFY OK')
    else:
        print('case112 变红 OK (multi select)')
    restore()

    # ---- case113：工具按钮退 Popup → 悬停配色断言应变红 ----
    t = open(theme, encoding='utf-8').read().replace(
        'public static void ToolButton(Button b)\n  {\n    if (b == null) return;\n    b.FlatStyle = FlatStyle.Flat;',
        'public static void ToolButton(Button b)\n  {\n    if (b == null) return;\n    b.FlatStyle = FlatStyle.Popup;   // negative113')
    open(theme, 'w', encoding='utf-8').write(t)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case113: 期望变红但 VERIFY OK')
    else:
        print('case113 变红 OK (hover style)')
    restore()

    # ---- case114：引擎不再用 PrivateFontCollection → 内置字体断言应变红 ----
    e = open(eng, encoding='utf-8').read().replace(
        'System.Drawing.FontFamily pf = PrivateFonts.Find(family);',
        'System.Drawing.FontFamily pf = null;   // negative114')
    open(eng, 'w', encoding='utf-8').write(e)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case114: 期望变红但 VERIFY OK')
    else:
        print('case114 变红 OK (private font)')
    restore()

    # ---- case115：安装目录改回中文 → 英文路径断言变红 ----
    nsi = os.path.join(root, 'tools', 'setup.nsi')
    nsi_bak = nsi + '.ncbak'
    shutil.copy(nsi, nsi_bak)
    d = open(nsi, encoding='utf-8').read()
    d = d.replace('InstallDir "$PROGRAMFILES\\${APP_DIR}"', 'InstallDir "$PROGRAMFILES\\${APP_NAME}"')
    open(nsi, 'w', encoding='utf-8').write(d)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case115: 期望变红但 VERIFY OK')
    else:
        print('case115 变红 OK (setup english installdir)')
    shutil.copy(nsi_bak, nsi)
    os.remove(nsi_bak)

    # ---- case116：+ 悬停提示撤出变化分支 → 防抖断言变红 ----
    d = open(main, encoding='utf-8').read()
    d = d.replace('else PlusHoverHint(false);', '// negative116: hint moved out of hover branch')
    open(main, 'w', encoding='utf-8').write(d)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case116: 期望变红但 VERIFY OK')
    else:
        print('case116 变红 OK (plus hint debounce)')
    restore()

    # ---- case117：DIY 输入框退回无边框 → 输入框边框断言变红 ----
    d = open(diy, encoding='utf-8').read()
    d = d.replace('BorderStyle = BorderStyle.FixedSingle,', 'BorderStyle = BorderStyle.None,   // negative117')
    open(diy, 'w', encoding='utf-8').write(d)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case117: 期望变红但 VERIFY OK')
    else:
        print('case117 变红 OK (diy input border)')
    restore()

    # ---- case118：试用期第三备份（%APPDATA%）被移除 → 三重备份断言变红 ----
    d = open(logic, encoding='utf-8').read()
    d = d.replace('License.FileSet(today);', '// negative118: appdata backup removed')
    open(logic, 'w', encoding='utf-8').write(d)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case118: 期望变红但 VERIFY OK')
    else:
        print('case118 变红 OK (trial triple backup)')
    restore()

    # ---- case119：DIY 卡片不再撑满/不再留左边距 → 宽度断言变红 ----
    d = open(diy, encoding='utf-8').read()
    d = d.replace('c.Left = left;', '// negative119: left margin removed')
    open(diy, 'w', encoding='utf-8').write(d)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case119: 期望变红但 VERIFY OK')
    else:
        print('case119 变红 OK (diy full width)')
    restore()

    # ---- case120：手写体安装退回旧实现（覆盖被锁文件 + 报「无法打开用户字体注册表」）→ 回退断言变红 ----
    d = open(logic, encoding='utf-8').read()
    d = d.replace('catch (System.IO.IOException) { /* 已在用：视为已安装，继续写注册表 */ }', '// negative120: overwrite locked file')
    open(logic, 'w', encoding='utf-8').write(d)
    out = run_verify()
    if 'VERIFY OK' in out:
        fails.append('case120: 期望变红但 VERIFY OK')
    else:
        print('case120 变红 OK (font install fallback)')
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
    for f in (logic_bak, main_bak, store_bak, eng_bak, diy_bak, model_bak, theme_base_bak):
        if os.path.exists(f):
            os.remove(f)

out = run_verify()
if fails:
    print('FAILS:', fails)
    sys.exit(1)
if 'VERIFY OK' not in out:
    print('还原后 verify 未复绿，人工检查')
    sys.exit(1)
print('NEGATIVE21 OK：120 个 case 全部证明会变红，还原后复绿')
