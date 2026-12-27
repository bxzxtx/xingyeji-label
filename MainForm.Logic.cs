using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace XingYeJiLabel
{
  public partial class MainForm
  {
    private List<Preset> visiblePresets = new List<Preset>();
    private bool wired = false;

    // ---------------- 数据绑定 ----------------

    private void BindAll()
    {
      // 老数据若停在 DIY 预设的预设模式，启动时也归一到「自由填写 → DIY 自定义行」
      Preset initP = LabelBuilder.FindPreset(d, d.activePresetId);
      if (initP != null && initP.t == "diy") SyncDiyPresetToDraft(initP);
      updating = true;
      BindEditor();
      BindLayout();
      RefreshPresetList();
      RefreshLists();   // 内部已调 RefreshListItems（updating=true 时直接 return）
      RefreshHistory();
      RefreshQueue();
      RefreshDiyGrid();
      updating = false;
      // 清单内容必须在 updating=false 之后再刷一次：
      // 上面的 RefreshListItems 因 updating=true 会被函数开头直接 return，导致打开程序时清单区空白。
      RefreshListItems();
      if (!wired) { WireEditorChanges(); wired = true; }
    }

    // ---------------- 编辑锁 ----------------

    // 编辑锁总开关：锁定 = 右栏编辑区只读展示信息；解锁 = 进入编辑模式，
    // 可改内容并按状态启用「更新预设 / 编辑预设 / 存为预设 / 删除预设」。
    private void ApplyLock()
    {
      foreach (Control c in editGated) c.Enabled = !editLocked;
      foreach (Control c in editorReadonlyGated)
      {
        TextBox tb = c as TextBox;
        if (tb == null) continue;
        tb.ReadOnly = editLocked;
        tb.BorderStyle = editLocked ? BorderStyle.None : BorderStyle.FixedSingle;
      }
      foreach (Control c in editorEnableGated) c.Enabled = !editLocked;
      if (diyCards != null) diyCards.ReadOnly = editLocked;
      if (editorHint != null)
        editorHint.Text = editLocked
          ? "当前只读：点顶部「编辑 → 解锁编辑」后可修改内容、更新或另存预设。"
          : "已解锁编辑：修改后可点「更新预设」写回当前预设，或「存为预设」另存新标签。";
      if (editLocked) editorDirty = false;
      if (miUnlock != null)
        miUnlock.Text = editLocked ? "解锁编辑（当前已锁定）" : "锁定编辑";
      RefreshActionButtons();
    }

    // 右栏底部按钮按「锁定态 / 编辑态 / 是否有改动 / 当前模式」动态启用
    private void RefreshActionButtons()
    {
      if (btnUpdatePreset == null || d == null) return;
      // 选中 DIY 预设后右栏会切到「自由填写 → DIY 自定义行」，但左侧仍选中该预设，
      // 编辑预设/删除预设应继续针对它可用；「更新预设」仍仅对生产/开封预设开放
      Preset p = LabelBuilder.FindPreset(d, d.activePresetId);
      bool unlocked = !editLocked;
      bool presetMode = p != null;
      btnUpdatePreset.Enabled = unlocked && editorDirty && presetMode && p.t != "diy";
      btnEditPreset2.Enabled = unlocked && presetMode;
      btnSaveAsPreset.Enabled = unlocked;
      btnDelPreset2.Enabled = unlocked && presetMode;
    }

    private void MarkEditorDirty()
    {
      if (updating || editLocked) return;
      editorDirty = true;
      RefreshActionButtons();
    }

    // 编辑类操作的入口守卫：锁定时提示并拒绝
    private bool EnsureUnlocked()
    {
      if (!editLocked) return true;
      MessageBox.Show("编辑与删除已锁定。\n请点顶部菜单「编辑 → 解锁编辑」后再操作。",
        "编辑已锁定", MessageBoxButtons.OK, MessageBoxIcon.Information);
      return false;
    }

    private void WireEditorChanges()
    {
      // 选中项变化（键盘/不同项点击）与鼠标点击各接一条：ListBox 重复点同一个已选中项
      // 不会触发 SelectedIndexChanged，而那正是「点示例后想点回原标签恢复条目」的动作
      // （用户实测恢复不过来）。两条路径汇入同一入口，重复执行由 DiyDraftMatchesPreset 幂等拦截。
      // 用 MouseClick 并要求命中已选中项：点列表空白处不算「重选」，避免误把草稿重置。
      lstPresets.SelectedIndexChanged += delegate { OnPresetSelected(); };
      lstPresets.MouseClick += delegate(object ms, MouseEventArgs me)
      {
        if (me.Clicks > 0 && lstPresets.IndexFromPoint(me.Location) == lstPresets.SelectedIndex)
          OnPresetSelected();
      };

      List<Control> editFields = new List<Control>(new Control[] {
        txtTitle, txtProdDate, txtShelf, txtStorage, txtBy,
        txtOpenDate, txtOpenShelf, txtOrigProd, txtOrigShelf,
        txtName, txtModel, txtSpec, txtPrice, txtDate, txtNote, txtDiyTitle
      });
      // 开封标签的品名/填写人/储存方式镜像框一并纳入编辑链：改镜像即改主字段并刷新预览/落盘
      foreach (string mn in new string[] { "txtTitleMirror", "txtStorageMirror", "txtByMirror" })
      {
        Control[] found = Controls.Find(mn, true);
        if (found.Length > 0) editFields.Add(found[0]);
      }
      foreach (Control c in editFields)
      {
        // 注意不能用循环变量 c 当触发源：C# 3.0 的 foreach 变量被所有闭包共享，
        // 每个 handler 里的 c 都指向列表最后一个控件（txtDiyTitle）——在镜像框打字时
        // source 永远判不中镜像，走「主→镜像」分支把刚输入的字符抹掉（光标跳回开头）。
        // 必须用事件 sender 拿真正的触发控件。
        c.TextChanged += delegate(object s, EventArgs e)
        {
          if (updating || mirrorSyncing) return;
          SyncMirrors(s as Control);   // sender=镜像框 → 镜像→主字段；其余 → 主字段→镜像
          CollectEditor();
          MarkEditorDirty();
          RefreshPreview();
        };
        c.Leave += delegate
        {
          if (updating) return;
          CollectEditor();
          Save();
        };
      }
      CheckBox[] cbs = new CheckBox[] { cbShowModel, cbShowSpec, cbShowNote, cbShowPrice, cbShowDate, cbFreeBorder };
      foreach (CheckBox c in cbs)
      {
        c.CheckedChanged += delegate
        {
          if (updating) return;
          CollectEditor();
          MarkEditorDirty();
          RefreshPreview();
        };
      }
    }

    // 预设列表选中入口（SelectedIndexChanged 与 Click 共用，Click 覆盖「重复点同一已选项」）
    private void OnPresetSelected()
    {
      if (updating || lstPresets.SelectedIndex < 0 || lstPresets.SelectedIndex >= visiblePresets.Count) return;
      Preset p = visiblePresets[lstPresets.SelectedIndex];
      if (p.id == d.activePresetId)
      {
        // 重复点同一个 DIY 预设：若草稿已偏离预设（如点了「示例」），重新载入该标签，
        // 让用户能一键恢复原条目（用户实测：点示例后恢复不过来）。草稿与预设一致时不动作，
        // 避免无谓重建；非 DIY 预设保持不动。
        if (p.t != "diy" || DiyDraftMatchesPreset(p)) return;
        SyncDiyPresetToDraft(p);
        lastPresetId = "";
        BindEditor();
        RefreshPreview();
        Save();
        return;
      }
      // 先收集旧预设的编辑值，再切换，避免旧值写进新预设状态
      CollectEditor();
      d.activePresetId = p.id;
      if (p.t == "diy") SyncDiyPresetToDraft(p);
      else d.mode = "preset";
      lastPresetId = "";
      BindEditor();
      RefreshPreview();
      Save();
    }

    // 选中 DIY 预设 → 右下角切到「自由填写 → DIY 自定义行」，
    // 并把标题、条目、打印标题与全局排版整份带入草稿（预览/打印与预设完全一致）
    private void SyncDiyPresetToDraft(Preset p)
    {
      if (p == null || p.t != "diy") return;
      d.mode = "free";
      FreeData f = d.draft;
      f.freeLayout = "diy";
      f.diyTitle = p.name;
      f.diyTitleShow = p.diyTitleShow;
      f.diyOrient = p.diyOrient;
      f.diyCenter = p.diyCenter;
      f.diyVCenter = p.diyVCenter;
      f.diyVert = p.diyVert;
      f.diyBold = p.diyBold;
      f.diyMm = p.diyMm;
      f.diyRows.Clear();
      if (p.diyItems != null)
        foreach (DiyRow dr in p.diyItems) f.diyRows.Add(dr.Clone());
    }

    private void BindEditor()
    {
      bool prevUpdating = updating;
      updating = true;
      rbModePreset.Checked = d.mode != "free";
      rbModeFree.Checked = d.mode == "free";
      panelPreset.Visible = d.mode != "free";
      panelFree.Visible = d.mode == "free";

      Preset p = LabelBuilder.FindPreset(d, d.activePresetId);
      if (p != null && lastPresetId != p.id)
      {
        ApplyPresetDefaults(p);
        lastPresetId = p.id;
      }
      UpdatePresetFieldVisibility(p);

      PresetValues v = d.presetState;
      txtTitle.Text = v.title;
      txtProdDate.Text = v.prodDate;
      txtShelf.Text = v.shelf;
      txtStorage.Text = v.storage;
      txtBy.Text = v.by;
      txtOpenDate.Text = v.openDate;
      txtOpenShelf.Text = v.openShelf;
      txtOrigProd.Text = v.origProdDate;
      txtOrigShelf.Text = v.origShelf;
      SyncMirrors();
      RecalcExpiry();
      RecalcOpenExpiry();

      FreeData f = d.draft;
      rbClassic.Checked = f.freeLayout != "diy";
      rbDiy.Checked = f.freeLayout == "diy";
      ApplyFreeLayout();
      txtName.Text = f.name;
      txtModel.Text = f.model;
      txtSpec.Text = f.spec;
      txtPrice.Text = f.price;
      txtDate.Text = f.date;
      txtNote.Text = f.note;
      cbShowModel.Checked = f.show.model;
      cbShowSpec.Checked = f.show.spec;
      cbShowNote.Checked = f.show.note;
      cbShowPrice.Checked = f.show.price;
      cbShowDate.Checked = f.show.date;
      cbFreeBorder.Checked = f.border;
      txtDiyTitle.Text = f.diyTitle;
      chkDiyTitleShow.Checked = f.diyTitleShow;
      cmbBFreeOrient.SelectedIndex = f.diyOrient == "portrait" ? 1 : 0;
      chkBFreeHCenter.Checked = f.diyCenter;
      chkBFreeVCenter.Checked = f.diyVCenter;
      chkBFreeVert.Checked = f.diyVert;
      chkBFreeBold.Checked = f.diyBold;
      numBFreeMm.Value = (decimal)(f.diyMm > 20 ? 20 : (f.diyMm < 0 ? 0 : f.diyMm));
      editorDirty = false;
      RefreshActionButtons();
      updating = prevUpdating;
    }

    private void UpdatePresetFieldVisibility(Preset p)
    {
      bool open = p != null && p.t == "open";
      bool diy = p != null && p.t == "diy";
      bool wantProd = !open && !diy;
      if (panelProdFields == null) return;
      if (panelProdFields.Visible == wantProd && panelOpenFields.Visible == open) return;
      // 开封↔生产切换 = 两块 Dock=Top 的 AutoSize 面板一收一放：逐个设 Visible 会各触发
      // 一轮布局/局部重绘（用户感知为抖动）。挂起共同父容器链一次切换、一次重绘（同 ApplyMode）
      Control host = panelProdFields.Parent;
      Control content = host == null ? null : host.Parent;
      if (content != null) content.SuspendLayout();
      if (host != null) host.SuspendLayout();
      panelProdFields.Visible = wantProd;
      panelOpenFields.Visible = open;
      if (host != null) host.ResumeLayout(false);
      if (content != null)
      {
        content.ResumeLayout(false);
        content.PerformLayout();
        content.Invalidate(true);
        content.Update();
      }
    }

    // 镜像控件引用缓存：原实现每次 TextChanged 都做 3 次 Controls.Find(..., true) 递归全树搜索
    // （窗体数百控件），且 4 个日期/保质期字段还重复注册了 SyncMirrors——每敲一个字符要跑
    // 6 次全树查找。改为首次查找后缓存，且值未变化时不写 Text（避免无谓重绘）。
    private TextBox mirrorTitle, mirrorBy;
    private ComboBox mirrorStorage;   // 开封标签储存方式：可下拉选择
    private bool mirrorSyncing;   // 防止主字段→镜像→主字段的回环触发

    private void SyncMirrors()
    {
      SyncMirrors(null);
    }

    // source=触发 TextChanged 的控件：null（BindEditor 回填后）或主字段 → 主字段→镜像；
    // 是镜像框本身 → 镜像→主字段。此前只做 主→镜像 单向同步：在开封标签右下角的
    // 品名/储存方式/填写人镜像框里打字，第一个字符就被主字段旧值覆盖回去，
    // 表现为「开封标签改不了数据，修改自动变回原样」（生产/DIY 编辑的是主字段所以正常）。
    private void SyncMirrors(Control source)
    {
      if (mirrorTitle == null || mirrorStorage == null || mirrorBy == null)
      {
        Control[] all = Controls.Find("txtTitleMirror", true);
        if (all.Length > 0) mirrorTitle = all[0] as TextBox;
        all = Controls.Find("txtStorageMirror", true);
        if (all.Length > 0) mirrorStorage = all[0] as ComboBox;
        all = Controls.Find("txtByMirror", true);
        if (all.Length > 0) mirrorBy = all[0] as TextBox;
      }
      mirrorSyncing = true;
      try
      {
        if (source == mirrorTitle)
        {
          if (txtTitle.Text != mirrorTitle.Text) txtTitle.Text = mirrorTitle.Text;
        }
        else if (mirrorTitle != null && mirrorTitle.Text != txtTitle.Text) mirrorTitle.Text = txtTitle.Text;
        if (source == mirrorStorage)
        {
          if (txtStorage.Text != mirrorStorage.Text) txtStorage.Text = mirrorStorage.Text;
        }
        else if (mirrorStorage != null && mirrorStorage.Text != txtStorage.Text) mirrorStorage.Text = txtStorage.Text;
        if (source == mirrorBy)
        {
          if (txtBy.Text != mirrorBy.Text) txtBy.Text = mirrorBy.Text;
        }
        else if (mirrorBy != null && mirrorBy.Text != txtBy.Text) mirrorBy.Text = txtBy.Text;
      }
      finally { mirrorSyncing = false; }
    }

    private void ApplyMode()
    {
      // 从「自由填写」切回「预设标签」时两棵 AutoSize/Dock=Fill 面板树交替伸缩，
      // 若逐个设 Visible 会触发多轮嵌套布局与局部重绘，出现残影/重叠/抖动。
      // 挂起整个 stack/content 布局，一次切换可见性后整体重绘；RefreshPreview 内部
      // 已调用 CollectEditorSilent，不再重复 CollectEditor（原实现采集两遍）。
      bool prev = updating;
      updating = true;
      // panelPreset/panelFree 已改为直接 Dock=Top 挂在 content 上（TLP 对 AutoSize 子控件
      // 不铺满单元格，放大窗口后编辑区列宽卡死），这里挂起/恢复的容器就是 content。
      Control content = panelPreset.Parent;
      if (content != null) content.SuspendLayout();
      try
      {
        panelPreset.Visible = d.mode != "free";
        panelFree.Visible = d.mode == "free";
        UpdatePresetFieldVisibility(LabelBuilder.FindPreset(d, d.activePresetId));
      }
      finally
      {
        if (content != null) content.ResumeLayout(false);
      }
      if (content != null)
      {
        content.PerformLayout();
        content.Invalidate(true);
        content.Update();
      }
      updating = prev;
      editorDirty = false;
      RefreshActionButtons();
      RefreshPreview();
      Save();
    }

    // 经典 ↔ DIY 切换：两块 Dock=Top+AutoSize 面板一收一放。逐个设 Visible
    // 会各触发一轮布局/局部重绘，且 panelDiy 先以默认 260 上屏再被 fixWidth 拉高，
    // 用户看到明显抖动。挂起 panelFree+content 链、先同步 DIY 高度、一次切换+一次重绘。
    private void ApplyFreeLayout()
    {
      bool prev = updating;
      updating = true;
      Control host = panelClassic.Parent;
      Control content = host == null ? null : host.Parent;
      if (content != null) content.SuspendLayout();
      if (host != null) host.SuspendLayout();
      try
      {
        bool diy = d.draft.freeLayout == "diy";
        if (diy) ApplyDiyHeight(content as Panel);
        panelClassic.Visible = !diy;
        panelDiy.Visible = diy;
        RefreshDiyGrid();
      }
      finally
      {
        if (host != null) host.ResumeLayout(false);
        if (content != null) content.ResumeLayout(false);
      }
      if (content != null)
      {
        content.PerformLayout();
        content.Invalidate(true);
        content.Update();
      }
      updating = prev;
    }

    private void CollectEditor()
    {
      if (updating) return;
      if (d.mode == "preset")
      {
        PresetValues v = d.presetState;
        v.title = txtTitle.Text.Trim();
        v.prodDate = txtProdDate.Text.Trim();
        v.shelf = txtShelf.Text.Trim();
        v.storage = txtStorage.Text.Trim();
        v.by = txtBy.Text.Trim();
        v.openDate = txtOpenDate.Text.Trim();
        v.openShelf = txtOpenShelf.Text.Trim();
        v.origProdDate = txtOrigProd.Text.Trim();
        v.origShelf = txtOrigShelf.Text.Trim();
        v.expiry = lblExpiry.Text.Trim();
        v.openExpiry = txtOpenExpiry.Text.Trim();
      }
      else
      {
        FreeData f = d.draft;
        f.name = txtName.Text;
        f.model = txtModel.Text;
        f.spec = txtSpec.Text;
        f.price = txtPrice.Text;
        f.date = txtDate.Text;
        f.note = txtNote.Text;
        f.show.model = cbShowModel.Checked;
        f.show.spec = cbShowSpec.Checked;
        f.show.note = cbShowNote.Checked;
        f.show.price = cbShowPrice.Checked;
        f.show.date = cbShowDate.Checked;
        f.border = cbFreeBorder.Checked;
        f.freeLayout = rbDiy.Checked ? "diy" : "classic";
        f.diyTitle = txtDiyTitle.Text;
        f.diyTitleShow = chkDiyTitleShow.Checked;
        f.diyOrient = cmbBFreeOrient.SelectedIndex == 1 ? "portrait" : "landscape";
        f.diyCenter = chkBFreeHCenter.Checked;
        f.diyVCenter = chkBFreeVCenter.Checked;
        f.diyVert = chkBFreeVert.Checked;
        f.diyBold = chkBFreeBold.Checked;
        f.diyMm = (double)numBFreeMm.Value;
        CollectDiy();
      }
      d.draft.qty = 1;   // 加入队列固定 1 份，份数在打印队列里改
    }

    private void BindLayout()
    {
      bool prevUpdating = updating;
      updating = true;
      LayoutSettings l = d.layout;
      // 兼容历史坏数据：纸 40mm 却把标签设成 60mm，加载时先把标签缩回纸内，
      // 否则一打开程序标题就被推到右边并溢出纸张。
      l.FitLabelToPaper(false);
      // 纸张预设下拉：按当前宽高反推最接近的预设（兼容旧数据）
      string pkey = string.IsNullOrEmpty(l.paper) ? PaperCatalog.MatchKey(l.paperW, l.paperH) : l.paper;
      PaperPreset pp = PaperCatalog.Find(pkey);
      if (pp == null || (pp.w > 0 && (Math.Abs(pp.w - l.paperW) > 1 || Math.Abs(pp.h - l.paperH) > 1)))
        pkey = PaperCatalog.MatchKey(l.paperW, l.paperH);
      for (int i = 0; i < cmbPaper.Items.Count; i++)
      {
        PaperPreset item = PaperCatalog.All[i];
        if (item.key == pkey) { cmbPaper.SelectedIndex = i; break; }
      }
      numPaperW.Value = Clamp(l.paperW, numPaperW);
      numPaperH.Value = Clamp(l.paperH, numPaperH);
      numMarginL.Value = Clamp(l.marginLeft, numMarginL);
      numMarginT.Value = Clamp(l.marginTop, numMarginT);
      numLabelW.Value = Clamp(l.labelW, numLabelW);
      numLabelH.Value = Clamp(l.labelH, numLabelH);
      numGap.Value = Clamp(l.gap, numGap);
      numTitleMm.Value = Clamp(l.titleMm, numTitleMm);
      numRowMm.Value = Clamp(l.rowMm, numRowMm);
      numRowH.Value = Clamp(l.rowH, numRowH);
      numRowGap.Value = Clamp(l.rowGap, numRowGap);
      numXScale.Value = Clamp(l.xScale, numXScale);
      SetWeightCombo(cmbTitleWeight, l.titleWeight);
      SetWeightCombo(cmbRowWeight, l.rowWeight);
      numIndent.Value = Clamp(l.indentMm, numIndent);
      numDotThreshold.Value = Clamp(l.dotThreshold, numDotThreshold);
      numInk.Value = Clamp(l.inkMm, numInk);
      // DropDownList 模式下 Text 赋值对不在列表中的值无效：先动态补入再选中（兼容旧数据自定义字体）
      if (cmbFont.Items.IndexOf(l.fontName) < 0) cmbFont.Items.Add(l.fontName);
      cmbFont.SelectedItem = l.fontName;
      cmbOrientation.SelectedIndex = l.paperW >= l.paperH ? 0 : 1;
      cmbDateSep.SelectedIndex = l.dateSep == "-" ? 1 : (l.dateSep == "/" ? 2 : (l.dateSep == "年月日" ? 3 : 0));
      cmbPrinter.SelectedIndex = -1;
      for (int i = 0; i < cmbPrinter.Items.Count; i++)
        if (string.Equals((string)cmbPrinter.Items[i], l.printerName, StringComparison.OrdinalIgnoreCase))
        { cmbPrinter.SelectedIndex = i; break; }
      cbBorder.Checked = l.border;
      updating = prevUpdating;
    }

    // 选择纸张预设：填入纸宽/纸高，标签尺寸钳制到不超过纸张。
    // 选 A4 后用户把标签宽高设成 40×30 即可自动多列拼版。
    private void ApplyPaperPreset()
    {
      if (updating || cmbPaper.SelectedIndex < 0 || cmbPaper.SelectedIndex >= PaperCatalog.All.Length) return;
      PaperPreset pp = PaperCatalog.All[cmbPaper.SelectedIndex];
      d.layout.paper = pp.key;
      if (pp.w > 0)
      {
        d.layout.paperW = pp.w;
        d.layout.paperH = pp.h;
        // 标签不得超过纸张；标签纸预设让标签=纸张（单张）
        if (pp.key.StartsWith("label") || d.layout.labelW > pp.w || d.layout.labelH > pp.h)
        {
          d.layout.labelW = Math.Min(d.layout.labelW, pp.w);
          d.layout.labelH = Math.Min(d.layout.labelH, pp.h);
          if (pp.key.StartsWith("label"))
          {
            // 标签纸：标签尺寸直接等于纸张，边距/间距归零，单张输出
            d.layout.labelW = pp.w;
            d.layout.labelH = pp.h;
            d.layout.marginLeft = 0;
            d.layout.marginTop = 0;
            d.layout.gap = 0;
          }
        }
      }
      bool prev = updating;
      updating = true;
      BindLayout();
      updating = prev;
      RefreshPreview(); Save();
    }

    private static decimal Clamp(double v, NumericUpDown n)
    {
      decimal dv = (decimal)v;
      if (dv < n.Minimum) dv = n.Minimum;
      if (dv > n.Maximum) dv = n.Maximum;
      return dv;
    }

    // 粗细下拉：把 "700（粗体）" 这类文本解析成 700；非数字回落到 400（常规）
    private static int ParseWeight(string s)
    {
      if (s == null) return 400;
      string digits = "";
      for (int i = 0; i < s.Length; i++) if (s[i] >= '0' && s[i] <= '9') digits += s[i];
      int v;
      if (int.TryParse(digits, out v) && v >= 100) return v;
      return 400;
    }

    // 把当前 weight 吸附到下拉里最接近的有效档位（兼容旧数据里 621/702 这类无效整数）
    private static void SetWeightCombo(ComboBox cb, int weight)
    {
      int best = 0, bestDiff = int.MaxValue;
      for (int i = 0; i < cb.Items.Count; i++)
      {
        int diff = Math.Abs(ParseWeight((string)cb.Items[i]) - weight);
        if (diff < bestDiff) { bestDiff = diff; best = i; }
      }
      cb.SelectedIndex = best;
    }

    private void ReadLayoutUI() { ReadLayoutUI(false); }

    private void ReadLayoutUI(bool labelChanged)
    {
      if (updating) return;
      LayoutSettings l = d.layout;
      double oldW = l.paperW, oldH = l.paperH;
      l.paperW = (double)numPaperW.Value; l.paperH = (double)numPaperH.Value;
      // 手动改了纸宽/纸高：预设 key 更新为最接近的预设或 custom
      if (Math.Abs(oldW - l.paperW) > 0.01 || Math.Abs(oldH - l.paperH) > 0.01)
        l.paper = PaperCatalog.MatchKey(l.paperW, l.paperH);
      l.marginLeft = (double)numMarginL.Value; l.marginTop = (double)numMarginT.Value;
      l.labelW = (double)numLabelW.Value; l.labelH = (double)numLabelH.Value;
      // 标签超出纸面时协调：改标签自动扩纸，改纸自动缩标签。
      // 否则会出现“纸 40mm、标签 60mm”，标题被推到右侧并溢出纸张。
      if (l.FitLabelToPaper(labelChanged))
      {
        bool prev = updating;
        updating = true;
        numPaperW.Value = Clamp(l.paperW, numPaperW);
        numPaperH.Value = Clamp(l.paperH, numPaperH);
        numLabelW.Value = Clamp(l.labelW, numLabelW);
        numLabelH.Value = Clamp(l.labelH, numLabelH);
        l.paper = PaperCatalog.MatchKey(l.paperW, l.paperH);
        for (int i = 0; i < cmbPaper.Items.Count; i++)
          if (PaperCatalog.All[i].key == l.paper) { cmbPaper.SelectedIndex = i; break; }
        updating = prev;
      }
      l.gap = (double)numGap.Value;
      l.titleMm = (double)numTitleMm.Value; l.rowMm = (double)numRowMm.Value;
      l.rowH = (double)numRowH.Value; l.rowGap = (double)numRowGap.Value;
      l.xScale = (int)numXScale.Value;
      l.titleWeight = ParseWeight(cmbTitleWeight.Text); l.rowWeight = ParseWeight(cmbRowWeight.Text);
      l.indentMm = (double)numIndent.Value;
      l.dotThreshold = (double)numDotThreshold.Value; l.inkMm = (double)numInk.Value;
      l.fontName = string.IsNullOrEmpty(cmbFont.Text.Trim()) ? "宋体" : cmbFont.Text.Trim();
      // 方向与纸宽高一致：宽纸=横向(landscape)，高纸=纵向(portrait)；只做数据兼容存储
      l.orientation = cmbOrientation.SelectedIndex == 1 ? "portrait" : "landscape";
      l.dateSep = cmbDateSep.SelectedIndex == 1 ? "-" : (cmbDateSep.SelectedIndex == 2 ? "/" :
        (cmbDateSep.SelectedIndex == 3 ? "年月日" : "."));
      string pn = cmbPrinter.SelectedIndex > 0 ? (string)cmbPrinter.Items[cmbPrinter.SelectedIndex] : "";
      // 兼容旧文本：不是“使用系统默认打印机”
      if (pn != null && pn.IndexOf("默认") >= 0 && cmbPrinter.SelectedIndex == 0) pn = "";
      l.printerName = pn == null ? "" : pn;
      l.border = cbBorder.Checked;
    }

    private void RecalcExpiry()
    {
      lblExpiry.Text = DateUtil.AddShelf(txtProdDate.Text.Trim(), txtShelf.Text);
    }

    private void RecalcOpenExpiry()
    {
      txtOpenExpiry.Text = DateUtil.AddShelf(txtOpenDate.Text.Trim(), txtOpenShelf.Text);
    }

    private void ApplyPresetDefaults(Preset p)
    {
      PresetValues v = d.presetState;
      string today = DateUtil.Today();
      string shelfText = DateUtil.ShelfText(p.shelf, p.unit);
      // 开封保质期：预设里单独设置过（openShelf>0）用自己的，否则跟随保质期
      string openShelfText = p.openShelf > 0 ? DateUtil.ShelfText(p.openShelf, p.openUnit) : shelfText;
      int openN = p.openShelf > 0 ? p.openShelf : p.shelf;
      string openU = p.openShelf > 0 ? p.openUnit : p.unit;
      v.title = p.name;
      v.prodDate = today;
      v.shelf = shelfText;
      v.expiry = DateUtil.AddSpan(today, p.shelf, p.unit);
      v.storage = p.storage;
      v.by = p.by;
      v.openDate = today;
      v.openShelf = openShelfText;
      v.openExpiry = DateUtil.AddSpan(today, openN, openU);
      // 原始生产日期/原始保质期默认留空：给手写原材料信息用，空值不打印
      v.origProdDate = "";
      v.origShelf = "";
      d.draft.qty = 1;   // 加入队列固定 1 份
    }

    // 预设默认填写值：日期=今天、保质期带单位、到期按单位精确计算
    private PresetValues DefaultValuesFor(Preset p)
    {
      PresetValues v = new PresetValues();
      string today = DateUtil.Today();
      string shelfText = DateUtil.ShelfText(p.shelf, p.unit);
      string openShelfText = p.openShelf > 0 ? DateUtil.ShelfText(p.openShelf, p.openUnit) : shelfText;
      int openN = p.openShelf > 0 ? p.openShelf : p.shelf;
      string openU = p.openShelf > 0 ? p.openUnit : p.unit;
      v.title = p.name; v.prodDate = today; v.shelf = shelfText;
      v.expiry = DateUtil.AddSpan(today, p.shelf, p.unit);
      v.storage = p.storage; v.by = p.by;
      v.openDate = today; v.openShelf = openShelfText;
      v.openExpiry = DateUtil.AddSpan(today, openN, openU);
      // 原始生产日期/原始保质期默认留空：这是给手写原材料信息用的，标签上空值不打印
      v.origProdDate = ""; v.origShelf = "";
      return v;
    }

    // ---------------- 列表刷新 ----------------

    // chip 字号：中文（全部/生产/开封）在 32px 高按钮里用 8.5pt 避免上下被截，字母/DIY 用 9pt。
    // DPI-aware 后字体按真实 DPI 渲染（125% 下 8.5pt≈14px），字号略降 + 高度留余量可防裁字，
    // 同时控件不随 DPI 放大，可用空间不被挤压。
    private static float ChipFontSize(string text)
    {
      if (string.IsNullOrEmpty(text)) return 9f;
      foreach (char c in text) if (c > 0x7f) return 8.5f;
      return 9f;
    }

    // 字母索引条：全部 + ← + A-Z，点击字母=追加进搜索框组合首字母（「全部」摘掉字母、「←」撤一位）
    private void AddLetterChip(string text)
    {
      Button b = new Button
      {
        Text = text,
        // 「全部」两汉字在 9pt 下垂直空间不够会被截：高度 30px + 该按钮单独 8.5pt，宽度仍 58px 居中
        Width = text == "全部" ? 58 : 32,
        Height = 32,
        TextAlign = ContentAlignment.MiddleCenter,
        FlatStyle = FlatStyle.Flat,
        Margin = new Padding(1),
        Padding = new Padding(0),
        Tag = text,
        Font = new Font("Microsoft YaHei", ChipFontSize(text))
      };
      b.FlatAppearance.BorderColor = Color.Gainsboro;
      b.Click += delegate
      {
        string t = (string)b.Tag;
        // 字母条 = 拼音首字母「键盘」：单击字母追加进搜索框，连续组合如 b→c→p 即「半成品」；
        // 搜索框本身已支持 首字母串包含/纯字母子序列 匹配（WebLikeSearch）；
        // 「全部」只摘掉字母（保留手输的中文/名称词），「←」撤掉最后追加的一个字母
        if (t == "全部")
        {
          string stripped = "";
          foreach (char ch in search.Text)
            if (!((ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z'))) stripped += ch;
          if (stripped != search.Text) search.Text = stripped;
        }
        else if (t == "←")
        {
          string cur = search.Text;
          if (cur.Length > 0) search.Text = cur.Substring(0, cur.Length - 1);
        }
        else search.Text += t.ToLowerInvariant();
        // TextChanged 里 RefreshPresetList 已触发；这里只同步字母条高亮
        UpdateLetterChipStyles();
      };
      letterBar.Controls.Add(b);
    }

    private void UpdateLetterChipStyles()
    {
      if (letterBar == null) return;
      // 高亮跟随搜索框里的字母（组合 bcp → b/c/p 三个键同时点亮），无字母时亮「全部」
      string cur = search == null ? "" : search.Text.ToLowerInvariant();
      foreach (Control c in letterBar.Controls)
      {
        string tag = (string)c.Tag;
        bool letterKey = tag.Length == 1 && ((tag[0] >= 'A' && tag[0] <= 'Z') || (tag[0] >= 'a' && tag[0] <= 'z'));
        bool on = letterKey ? cur.IndexOf(char.ToLowerInvariant(tag[0])) >= 0
                            : (tag == "全部" ? cur.Length == 0 : false);
        Theme.Chip(c as Button, on);
      }
    }

    // 类型 tab 栏：全部 / 生产 / 开封 / DIY，点选即切换（样式与字母索引条一致）
    private void AddTypeChip(string text, int idx)
    {
      Button b = new Button
      {
        Text = text,
        Width = text == "全部" ? 58 : 52,
        Height = 32,
        TextAlign = ContentAlignment.MiddleCenter,
        FlatStyle = FlatStyle.Flat,
        Margin = new Padding(1),
        Padding = new Padding(0),
        Tag = idx,
        Font = new Font("Microsoft YaHei", ChipFontSize(text))
      };
      b.FlatAppearance.BorderColor = Color.Gainsboro;
      b.Click += delegate
      {
        typeFilter = idx;
        UpdateTypeChipStyles();
        RefreshPresetList();
      };
      typeBar.Controls.Add(b);
    }

    private void UpdateTypeChipStyles()
    {
      if (typeBar == null) return;
      foreach (Control c in typeBar.Controls)
      {
        bool on = (int)c.Tag == typeFilter;
        Theme.Chip(c as Button, on);
      }
    }

    // GB2312 区位 → 拼音首字母边界表（与 Pinyin.cs 的修正新表同步；旧表 N~Z 段漂移曾致「土」→X）
    private static readonly int[] PyCode = { 45217, 45253, 45761, 46318, 46826, 47010, 47297, 47614,
      48119, 49063, 49324, 49896, 50371, 50614, 50618, 50906, 51387, 51446, 52218, 52698, 52980, 53689, 54481 };
    private const string PyLetters = "ABCDEFGHJKLMNOPQRSTWXYZ";

    // 名称的索引字母：拉丁字母取首字母，汉字取拼音首字母（GB2312 区位推算），数字/其它归 #
    public static string NameIndexLetter(string name)
    {
      if (string.IsNullOrEmpty(name)) return "#";
      char c = char.ToUpperInvariant(name[0]);
      if (c >= 'A' && c <= 'Z') return c.ToString();
      if (c >= '0' && c <= '9') return "#";
      try
      {
        byte[] arr = System.Text.Encoding.GetEncoding("gb2312").GetBytes(name.Substring(0, 1));
        if (arr.Length == 2)
        {
          int code = arr[0] * 256 + arr[1];
          if (code >= PyCode[0])
          {
            for (int i = PyCode.Length - 1; i >= 0; i--)
              if (code >= PyCode[i]) return PyLetters[i].ToString();
          }
        }
      }
      catch { /* 编码表不可用时归 # */ }
      return "#";
    }

    // 照搬网页版 filteredPresets：标题包含 → 全拼包含 → 首字母串包含 → 纯字母子序列
    // 网页版：name.includes(q) || full.includes(q) || initials.includes(q) || /^[a-z]+$/.test(q) && isSubSeq(q, initials)
    internal static bool WebLikeSearch(Preset p, string q)
    {
      if (q.Length == 0) return true;
      if (p.name != null && p.name.ToLowerInvariant().IndexOf(q) >= 0) return true;
      string full = Pinyin.Full(p.name);
      string initials = Pinyin.Initials(p.name);
      if (full.IndexOf(q) >= 0 || initials.IndexOf(q) >= 0) return true;
      return Pinyin.IsLowerAscii(q) && Pinyin.IsSubSeq(q, initials);
    }

    // 一键清除全部筛选条件：搜索词（含字母条组合）/ 类型 / 分组
    private void ClearPresetFilters()
    {
      bool prev = updating;
      updating = true;
      search.Text = "";
      typeFilter = 0;
      if (groupFilter != null) groupFilter.SelectedIndex = 0;
      updating = prev;
      UpdateLetterChipStyles();
      UpdateTypeChipStyles();
      RefreshPresetList();
    }

    private List<Preset> FilteredPresets()
    {
      string q = search.Text.Trim().ToLowerInvariant();
      int f = typeFilter;   // 类型 tab 栏：0=全部 1=生产 2=开封 3=DIY
      string gf = groupFilter == null || groupFilter.SelectedIndex <= 0 ? "" :
        (string)groupFilter.SelectedItem;
      if (gf == "（未分组）") gf = "";
      List<Preset> outp = new List<Preset>();
      foreach (Preset p in d.presets)
      {
        if (f == 1 && p.t != "prod") continue;
        if (f == 2 && p.t != "open") continue;
        if (f == 3 && p.t != "diy") continue;
        if (gf != null && gf.Length > 0 && p.group != gf) continue;
        // 字母条已并入搜索框：单击字母追加进 q，首字母串包含/子序列组合匹配由 WebLikeSearch 完成
        if (!WebLikeSearch(p, q)) continue;
        outp.Add(p);
      }
      return outp;
    }

    // 分组下拉选项随预设库实际分组动态重建，尽量保持当前选择
    private void BindGroupFilter()
    {
      if (groupFilter == null) return;
      List<string> groups = new List<string>();
      foreach (string g in d.groups)
        if (!string.IsNullOrEmpty(g) && groups.IndexOf(g) < 0) groups.Add(g);
      bool hasEmpty = false;
      foreach (Preset p in d.presets)
      {
        if (string.IsNullOrEmpty(p.group)) { hasEmpty = true; continue; }
        if (groups.IndexOf(p.group) < 0) groups.Add(p.group);
      }
      groups.Sort(string.CompareOrdinal);
      if (hasEmpty) groups.Add("（未分组）");

      string keep = groupFilter.SelectedIndex > 0 ? (string)groupFilter.SelectedItem : null;
      bool prevUpdating = updating;
      updating = true;
      groupFilter.Items.Clear();
      groupFilter.Items.Add("全部分组");
      foreach (string g in groups) groupFilter.Items.Add(g);
      int sel = 0;
      if (keep != null)
        for (int i = 1; i < groupFilter.Items.Count; i++)
          if ((string)groupFilter.Items[i] == keep) { sel = i; break; }
      groupFilter.SelectedIndex = sel;
      updating = prevUpdating;
    }

    private void RefreshPresetList()
    {
      bool prevUpdating = updating;
      updating = true;
      BindGroupFilter();
      visiblePresets = FilteredPresets();
      // BeginUpdate：否则每 Add 一项就重绘一次，预设多时肉眼可见「一页页翻」的闪烁
      lstPresets.BeginUpdate();
      lstPresets.Items.Clear();
      foreach (Preset p in visiblePresets)
        lstPresets.Items.Add(p.name);   // 条目内容由 DrawPresetItem 自绘（两行卡片）
      int sel = -1;
      for (int i = 0; i < visiblePresets.Count; i++)
        if (visiblePresets[i].id == d.activePresetId) { sel = i; break; }
      if (sel >= 0) lstPresets.SelectedIndex = sel;
      lstPresets.EndUpdate();
      lblPresetCount.Text = "显示 " + visiblePresets.Count + " / 共 " + d.presets.Count + " 个预设（双击加入队列）";
      updating = prevUpdating;
    }

    // 预设库两行卡片：第一行 类型+分组+品名，第二行 常规信息（保质期 · 储存方式 · 默认张数）
    // 预设行右侧「+」按钮区域：行高按比例缩放，兼容 125%/150% DPI
    private static Rectangle PresetPlusRect(Rectangle row)
    {
      float s = row.Height / 42f;
      int w = Math.Max(22, (int)(26 * s));
      int h = Math.Max(20, (int)(22 * s));
      return new Rectangle(row.Right - w - Math.Max(4, (int)(6 * s)), row.Top + (row.Height - h) / 2, w, h);
    }

    private void DrawPresetItem(object sender, DrawItemEventArgs e)
    {
      if (e.Index < 0 || e.Index >= visiblePresets.Count) return;
      Preset p = visiblePresets[e.Index];
      bool sel = (e.State & DrawItemState.Selected) != DrawItemState.None;
      Color card = sel ? Theme.AccentSoft : ((e.Index % 2 == 0) ? Theme.Surface : Theme.Stripe);
      using (Brush bg = new SolidBrush(card)) e.Graphics.FillRectangle(bg, e.Bounds);
      // 卡片化：左侧类型色条 + 底部分隔线（尺寸按行高比例，兼容 125%/150% 缩放）
      float s = e.Bounds.Height / 42f;
      Color typeColor = p.t == "open" ? Color.FromArgb(217, 119, 6) :
                        (p.t == "diy" ? Color.FromArgb(124, 58, 237) : Theme.Accent);
      using (Brush bar = new SolidBrush(typeColor))
        e.Graphics.FillRectangle(bar, e.Bounds.X, e.Bounds.Y, Math.Max(2, (int)(3 * s)), e.Bounds.Height);
      using (Pen line = new Pen(Theme.GridLine))
        e.Graphics.DrawLine(line, e.Bounds.X + 1, e.Bounds.Bottom - 1, e.Bounds.Right - 1, e.Bounds.Bottom - 1);
      string tag = p.t == "open" ? "开封" : (p.t == "diy" ? "DIY" : "生产");
      string head = (p.group != null && p.group.Length > 0 ? p.group + " · " : "") + p.name;
      string info = PresetInfoLine(p);
      TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix |
                              TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
      int pad = Math.Max(4, (int)(7 * s));
      Rectangle plusR = PresetPlusRect(e.Bounds);
      int rightReserve = e.Bounds.Right - plusR.Left + Math.Max(2, (int)(3 * s));
      int textW = Math.Max(40, e.Bounds.Width - pad - rightReserve);
      int headY = e.Bounds.Y + Math.Max(1, (int)(2 * s));
      int headH = e.Bounds.Height / 2 - Math.Max(1, (int)(2 * s));
      int infoY = e.Bounds.Y + e.Bounds.Height / 2;
      int infoH = e.Bounds.Height / 2 - Math.Max(1, (int)(3 * s));
      using (Font fTag = new Font("Microsoft YaHei UI", 8f, FontStyle.Bold))
      using (Font fHead = new Font("Microsoft YaHei", 9f, FontStyle.Bold))
      using (Font fInfo = new Font("Microsoft YaHei", 8.5f))
      using (Font fPlus = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold))
      {
        // 按实际字体测量标签宽度：写死 32*s 在 125% DPI 下装不下「生产 / 开封 / DIY」，
        // 实测只剩首字+省略号（Win7 截图反馈）。下面按真实渲染宽度 + 余量分配，随 DPI 自适应。
        int tagW = TextRenderer.MeasureText(tag, fTag, new Size(int.MaxValue, headH), flags).Width
                   + Math.Max(6, (int)(10 * s));
        if (tagW > textW / 2) tagW = textW / 2;   // 极窄栏兜底，保证品名还有空间
        TextRenderer.DrawText(e.Graphics, tag, fTag,
          new Rectangle(e.Bounds.X + pad, headY, tagW, headH), typeColor, flags);
        TextRenderer.DrawText(e.Graphics, head, fHead,
          new Rectangle(e.Bounds.X + pad + tagW + Math.Max(2, (int)(4 * s)), headY,
                        Math.Max(10, textW - tagW - Math.Max(2, (int)(4 * s))), headH), sel ? Theme.Accent : Theme.Text, flags);
        TextRenderer.DrawText(e.Graphics, info, fInfo,
          new Rectangle(e.Bounds.X + pad, infoY, textW, infoH), Theme.Muted, flags);
        // 行尾「+」：单击直接加入打印队列，悬停加深底色（对比度足够），附文字提示
        bool hot = presetPlusHover == e.Index;
        using (SolidBrush pb = new SolidBrush(hot ? Theme.Accent : Theme.AccentSoft))
          e.Graphics.FillRectangle(pb, plusR);
        TextRenderer.DrawText(e.Graphics, "+", fPlus, plusR,
          hot ? Color.White : Theme.Accent,
          TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
      }
      if (sel) e.DrawFocusRectangle();
    }

    // 「+」悬停提示：写进状态栏计数行（lblPresetCount），不用浮层 ToolTip——
    // ToolTip.Show 弹在鼠标附近会盖住列表客户区，鼠标移近被浮层截获 →
    // MouseLeave 隐藏 → MouseMove 再弹，死循环闪烁（用户实测 + 号悬停闪烁）
    private void PlusHoverHint(bool on)
    {
      if (lblPresetCount == null) return;
      if (on) lblPresetCount.Text = "「+」= 单击加入打印队列（双击整行也可加入）";
      else lblPresetCount.Text = "显示 " + visiblePresets.Count + " / 共 " + d.presets.Count + " 个预设（双击加入队列）";
    }

    // 常规信息行：保质期 7 天 · 冷冻 · 默认 1 张（保质期/储存方式为空时自动跳过）
    private static string PresetInfoLine(Preset p)
    {
      List<string> parts = new List<string>();
      string shelf = DateUtil.ShelfText(p.shelf, p.unit);
      if (shelf.Length > 0) parts.Add("保质期 " + shelf);
      if (p.storage != null && p.storage.Trim().Length > 0) parts.Add(p.storage.Trim());
      parts.Add(p.qty > 1 ? "默认 " + p.qty + " 张" : "默认 1 张");
      return string.Join(" · ", parts.ToArray());
    }

    private LabelList ActiveList()
    {
      foreach (LabelList l in d.lists) if (l.id == d.activeListId) return l;
      return d.lists.Count > 0 ? d.lists[0] : null;
    }

    private void RefreshLists()
    {
      bool prevUpdating = updating;
      updating = true;
      lstLists.BeginUpdate();
      lstLists.Items.Clear();
      foreach (LabelList l in d.lists) lstLists.Items.Add(l.name);
      int sel = -1;
      for (int i = 0; i < d.lists.Count; i++) if (d.lists[i].id == d.activeListId) sel = i;
      if (sel < 0 && d.lists.Count > 0) sel = 0;
      if (sel >= 0)
      {
        lstLists.SelectedIndex = sel;
        d.activeListId = d.lists[sel].id;
      }
      lstLists.EndUpdate();
      updating = prevUpdating;
      RefreshListItems();
    }

    private void RefreshListItems()
    {
      if (updating) return;
      LabelList l = ActiveList();
      bool prevUpdating = updating;
      updating = true;
      dgvListItems.SuspendLayout();
      dgvListItems.Rows.Clear();
      if (l != null)
        foreach (ListItem it in l.items)
          dgvListItems.Rows.Add(new object[] { it.on ? "✓" : "", it.name, it.qty });
      dgvListItems.ResumeLayout(false);
      updating = prevUpdating;
    }

    private void RefreshHistory()
    {
      lstHistory.BeginUpdate();
      lstHistory.Items.Clear();
      foreach (HistoryEntry h in d.history)
        lstHistory.Items.Add(h.time + "  " + h.name + "  ×" + h.qty);
      lstHistory.EndUpdate();
    }

    private void RefreshQueue()
    {
      bool prevUpdating = updating;
      updating = true;
      dgvQueue.SuspendLayout();
      dgvQueue.Rows.Clear();
      foreach (QueueItem q in d.queue)
        dgvQueue.Rows.Add(new object[] { q.name, "−", q.qty, "+", "×" });
      dgvQueue.ResumeLayout(false);
      updating = prevUpdating;
      UpdateQueueTotals();
    }

    // 只刷新合计文案，不动表格行（供份数微调用，避免闪烁）
    private void UpdateQueueTotals()
    {
      int total = 0;
      foreach (QueueItem q in d.queue) total += q.qty;
      if (lblQueueCount != null)
        lblQueueCount.Text = "队列 " + d.queue.Count + " 项 · 共 " + total + " 张";
      if (btnPrintAll != null) btnPrintAll.Text = total > 0 ? "打印全部 · " + total + " 张" : "打印全部";
    }

    private void RefreshDiyGrid()
    {
      if (diyCards == null) return;
      // 卡片直接改绑定的 DiyRow 对象：卡片与列表仍一一对应时无需重建
      // （切经典/DIY 时重建整个卡片树会多一轮销毁/重绘，抖动诱因）。
      // 但 FillDiySample（示例）/SyncDiyPresetToDraft（选中 DIY 预设）都是原地 Clear+Add
      // 换成新 row 对象——只比 List 引用会漏掉这种「同 List、内容已换」的外部改动，
      // 导致预览已是示例而卡片区还是旧条目、重选预设也恢复不回来（用户实测）。
      // 因此比对「每张卡片绑定的 row 对象」与列表元素是否逐位相同：任一被替换就重建。
      if (diyCards.MatchesDraft(d.draft.diyRows)) return;
      bool prevUpdating = updating;
      updating = true;
      diyCards.SetData(d.draft.diyRows);
      updating = prevUpdating;
    }

    // 草稿 DIY 内容是否与预设一致（重复点选同一个 DIY 预设时判断要不要重新载入）
    private bool DiyDraftMatchesPreset(Preset p)
    {
      FreeData f = d.draft;
      if (f.freeLayout != "diy" || f.diyTitle != p.name || f.diyTitleShow != p.diyTitleShow ||
          f.diyOrient != p.diyOrient ||
          f.diyCenter != p.diyCenter || f.diyVCenter != p.diyVCenter || f.diyVert != p.diyVert ||
          f.diyBold != p.diyBold || f.diyMm != p.diyMm) return false;
      int na = f.diyRows.Count, nb = p.diyItems == null ? 0 : p.diyItems.Count;
      if (na != nb) return false;
      for (int i = 0; i < na; i++)
      {
        DiyRow a = f.diyRows[i], b = p.diyItems[i];
        if (a.kind != b.kind || a.text != b.text || a.rightOn != b.rightOn || a.right != b.right ||
            a.font != b.font || a.mm != b.mm || a.bold != b.bold || a.align != b.align || a.show != b.show)
          return false;
      }
      return true;
    }

    // 卡片编辑器实时写回绑定的 DiyRow 对象（每个 TextChanged 都同步），无需再从控件收集。
    // 保留空方法：CollectEditor 等调用点语义不变。
    private void CollectDiy() { }

    // 添加一条 DIY 条目（行/段落）；Changed 事件会触发 RefreshPreview + Save
    private void AddDiyRow(bool para)
    {
      diyCards.AddEntry(para);
    }

    // 添加键值对条目：字段名与值同一行输入，打印为单行「字段：值」
    private void AddDiyKv()
    {
      diyCards.AddKv();
    }

    private void RefreshPreview()
    {
      if (picPreview == null) return;
      CollectEditorSilent();
      LabelJob job = LabelBuilder.BuildCurrent(d);
      if (currentJob == null || currentJob.paperW != job.paperW || currentJob.paperH != job.paperH || currentJob.orientation != job.orientation)
      {
        previewZoom = 1.0; // 纸张变化时重置到适应
        previewAutoFit = true;
      }
      currentJob = job;

      // 用高分辨率位图渲染整张纸（含自动拼版），避免放大时像“字体变了”
      double renderPpm = 10.0; // ~254dpi
      // 第一格是当前编辑/选中的标签，后面接队列项：切换预设或改内容时预览立即更新
      List<LabelJob> sheetJobs = LabelBuilder.BuildPreviewSheet(d.layout, job, d.queue, d.draft.scale);
      Image oldImg = picPreview.Image;
      Image img = GdiEngine.RenderPreview(d.layout, sheetJobs, renderPpm);
      // 屏幕预览旋转 90°（仅显示，不改变打印/队列Job的方向）。
      // 竖版输出时设计稿被顺时针转 90° 落到横向标签上（文字随转），屏幕上必须
      // 逆时针转回 90° 文字才正读——此前误用 Rotate90（顺时针）变成 180°，上下颠倒
      if (previewRotate)
      {
        Image rot = (Image)img.Clone();
        rot.RotateFlip(RotateFlipType.Rotate270FlipNone);
        img.Dispose();
        img = rot;
      }
      picPreview.Image = img;
      if (oldImg != null) oldImg.Dispose();

      LayoutPreviewBox();

      lblPreviewNote.Text = PreviewNoteText(d.layout.paperW, d.layout.paperH);
    }

    private void LayoutPreviewBox()
    {
      if (picPreview == null || picPreview.Parent == null || currentJob == null) return;
      Panel box = picPreview.Parent as Panel;
      if (box == null) return;
      int availW = Math.Max(50, box.ClientSize.Width - 24);
      int availH = Math.Max(50, box.ClientSize.Height - 24);

      // 纸张真实宽高（mm），位图就是按这个尺寸渲染的，比例天然一致
      double paperW = d.layout.paperW > 0 ? d.layout.paperW : 40;
      double paperH = d.layout.paperH > 0 ? d.layout.paperH : 30;
      if (previewRotate) { double swap = paperW; paperW = paperH; paperH = swap; }

      // 适应窗口所需的显示倍率（px per mm），叠乘用户缩放
      double fitPpm = Math.Min(availW / paperW, availH / paperH);
      if (fitPpm <= 0.01) fitPpm = 0.01;
      if (previewAutoFit) previewZoom = 1.0;

      // 关键：显示框严格按纸张宽高比，且 <= 可用区域；超出时保持比例并由父容器滚动
      double ppm = fitPpm * previewZoom;
      int w = Math.Max(20, (int)Math.Round(paperW * ppm));
      int h = Math.Max(20, (int)Math.Round(paperH * ppm));

      picPreview.SizeMode = PictureBoxSizeMode.Zoom;   // 整纸等比缩放，永不裁切
      picPreview.Size = new Size(w, h);
      int x = 12 + Math.Max(0, (availW - w) / 2);
      int y = 12 + Math.Max(0, (availH - h) / 2);
      picPreview.Location = new Point(x, y);
    }

    // 纯屏幕预览旋转 90°：方便按竖版视角查看设计效果，打印输出不受影响
    private void TogglePreviewRotate()
    {
      previewRotate = !previewRotate;
      RefreshPreview();
      RefreshPreviewNoteOnly();
    }

    private void CollectEditorSilent()
    {
      bool prev = updating;
      updating = false;
      CollectEditor();
      updating = prev;
    }

    private void Zoom(double delta)
    {
      previewAutoFit = false;
      previewZoom = Math.Max(0.3, Math.Min(6.0, previewZoom + delta));
      LayoutPreviewBox();
      // 仅更新状态，不重绘位图（避免“字体变了”的错觉）
      RefreshPreviewNoteOnly();
      Save();
    }

    private void ZoomFit()
    {
      previewAutoFit = true;
      LayoutPreviewBox();
      RefreshPreviewNoteOnly();
      // zoom 不持久化为用户设置；保持自动适应
    }

    private void RefreshPreviewNoteOnly()
    {
      if (currentJob == null) { RefreshPreview(); return; }
      lblPreviewNote.Text = PreviewNoteText(currentJob.paperW, currentJob.paperH);
    }

    // 预览状态栏文字：原 RefreshPreview / RefreshPreviewNoteOnly 各写一份完全相同逻辑，
    // 抽取为单一实现，避免以后改一处漏一处。
    private string PreviewNoteText(double paperW, double paperH)
    {
      string modeName = d.mode == "free" ? "自由填写" : "预设标签";
      string who = d.mode == "free"
        ? (d.draft.freeLayout == "diy" ? (d.draft.diyTitle == null || d.draft.diyTitle.Trim().Length == 0 ? "DIY 标签" : d.draft.diyTitle.Trim()) : (d.draft.name == null || d.draft.name.Trim().Length == 0 ? "未命名" : d.draft.name.Trim()))
        : (d.presetState.title == null || d.presetState.title.Trim().Length == 0 ? "未选择预设" : d.presetState.title.Trim());
      return who + " · " + modeName + " · " + paperW.ToString("0") + "×" + paperH.ToString("0") +
        "mm · " + ((int)Math.Round(previewZoom * 100)) + "%";
    }

    // 由 MainForm 构造函数挂到 Load：句柄已创建、首帧绘制之前一次性定好分隔条，
    // 避免原先 OnShown+BeginInvoke 造成的「先按默认位置显示→再连改三次」翻书式闪烁。
    private void ApplySplitterLayout()
    {
      try
      {
        // 先挂起布局：三个 SplitterDistance 连续赋值只触发一次最终重排
        outerSplit.SuspendLayout();
        rightSplit.SuspendLayout();
        previewSplit.SuspendLayout();
        // 三栏宽度一律按当前实际宽度的百分比分配。此前用固定像素（左 290 / 右 420），
        // 125% 缩放下像素被放大而窗口可用宽度没等比增加，三栏比例严重失衡（截图反馈）。
        int ow = outerSplit.Width;
        if (ow > 640)
        {
          int left = (ow * 26) / 100;             // 左栏（预设库/清单库）约 26%
          outerSplit.Panel1MinSize = Math.Min(left, (ow * 22) / 100);
          outerSplit.Panel2MinSize = (ow * 55) / 100;
          outerSplit.SplitterDistance = Math.Max(outerSplit.Panel1MinSize,
            Math.Min(left, ow - outerSplit.Panel2MinSize));
        }
        int rw = rightSplit.Width;
        if (rw > 560)
        {
          int preview = (rw * 52) / 100;          // 右栏（打印预览）约 52%，中间队列区约 48%
          rightSplit.Panel1MinSize = (rw * 32) / 100;
          rightSplit.Panel2MinSize = Math.Min(preview, (rw * 36) / 100);
          rightSplit.SplitterDistance = Math.Max(rightSplit.Panel1MinSize,
            Math.Min(rw - preview, rw - rightSplit.Panel2MinSize - rightSplit.SplitterWidth));
        }
        if (previewSplit.Height > 320)
        {
          previewSplit.Panel1MinSize = 180;
          previewSplit.Panel2MinSize = 360;
          // 预览占上方约 38%，给编辑区留足空间
          int want = (int)(previewSplit.Height * 0.38);
          int min = previewSplit.Panel1MinSize;
          int max = previewSplit.Height - previewSplit.Panel2MinSize;
          if (want < min) want = min;
          if (want > max) want = max;
          previewSplit.SplitterDistance = want;
        }
      }
      catch { }
      finally
      {
        previewSplit.ResumeLayout(false);
        rightSplit.ResumeLayout(false);
        outerSplit.ResumeLayout(false);
      }
    }

    // ---------------- 队列 ----------------

    private string ItemKey(QueueItem q)
    {
      if (q.kind == "free")
        return "free|" + q.name + "|" + (q.free == null ? "" : Json.Stringify(q.free));
      return "preset|" + q.name + "|" + (q.values == null ? "" : Json.Stringify(q.values));
    }

    private void AddQueueItem(QueueItem q)
    {
      if (q == null || q.qty < 1) return;
      string key = ItemKey(q);
      foreach (QueueItem old in d.queue)
      {
        if (ItemKey(old) == key)
        {
          old.qty = Math.Max(1, Math.Min(99, old.qty + q.qty));
          RefreshQueue(); Save();
          Status("队列里已有相同标签，份数已累加");
          return;
        }
      }
      d.queue.Add(q);
      RefreshQueue(); Save();
      Status("已加入队列：" + q.name + " ×" + q.qty);
    }

    private QueueItem MakeQueueItem(Preset p, PresetValues v, int qty)
    {
      QueueItem q = new QueueItem();
      q.id = Guid.NewGuid().ToString("N");
      q.kind = "preset"; q.name = p.name; q.qty = qty;
      q.preset = p.Clone(); q.values = v.Clone();
      q.job = LabelBuilder.BuildPreset(d.layout, p, v, d.draft.scale);
      return q;
    }

    private void AddCurrentToQueue()
    {
      CollectEditor();
      if (d.mode == "free")
      {
        FreeData f = d.draft;
        bool any = !string.IsNullOrEmpty(f.name) || !string.IsNullOrEmpty(f.note) ||
                   !string.IsNullOrEmpty(f.model) || !string.IsNullOrEmpty(f.spec) ||
                   !string.IsNullOrEmpty(f.price) || !string.IsNullOrEmpty(f.date) ||
                   !string.IsNullOrEmpty(f.diyTitle) || f.diyRows.Count > 0;
        if (!any) { MessageBox.Show("请先填写至少一项内容", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        QueueItem q = new QueueItem();
        q.id = Guid.NewGuid().ToString("N");
        q.kind = "free";
        q.qty = Math.Max(1, f.qty);
        q.free = f.Clone();
        q.name = f.freeLayout == "diy"
          ? (string.IsNullOrEmpty(f.diyTitle) ? "DIY 标签" : f.diyTitle)
          : (string.IsNullOrEmpty(f.name) ? "自由标签" : f.name);
        q.job = LabelBuilder.BuildFree(d.layout, f);
        AddQueueItem(q);
      }
      else
      {
        Preset p = LabelBuilder.FindPreset(d, d.activePresetId);
        if (p == null) { MessageBox.Show("请先在左侧预设库中选择一个预设。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        // 使用当前编辑后的值（含日期/保质期）加入队列；固定 1 份，份数在队列里改
        PresetValues v = d.presetState.Clone();
        AddQueueItem(MakeQueueItem(p, v, 1));
      }
    }

    // DIY 预设是否已存有条目（有才允许入队/入清单；引擎 BuildPreset → BuildDiy 按预设条目渲染）
    private static bool DiyHasItems(Preset p)
    {
      if (p.diyItems == null) return false;
      foreach (DiyRow r in p.diyItems)
      {
        if (r == null) continue;
        // text 是自由流卡片的主字段（段落/自由行的内容都在这里），漏查会导致
        // 「明明有条目却提示还没有条目」（用户 Win7 实测）；label/value 是旧数据兼容字段
        string lb = r.label == null ? "" : r.label.Trim();
        string vl = r.value == null ? "" : r.value.Trim();
        string tl = r.right == null ? "" : r.right.Trim();
        string tx = r.text == null ? "" : r.text.Trim();
        if (lb.Length > 0 || vl.Length > 0 || tl.Length > 0 || tx.Length > 0) return true;
      }
      return false;
    }

    private void AddSelectedPresetToQueue()
    {
      if (lstPresets.SelectedIndex < 0 || lstPresets.SelectedIndex >= visiblePresets.Count) return;
      Preset p = visiblePresets[lstPresets.SelectedIndex];
      if (p.t == "diy" && !DiyHasItems(p))
      {
        MessageBox.Show("该 DIY 预设还没有条目：请点「编辑」补充自定义条目后再入队；\n或先在右侧编辑区（自由填写 → DIY 自定义行）填写内容，用「+ 加入队列」加入。", "提示",
          MessageBoxButtons.OK, MessageBoxIcon.Information);
        return;
      }
      // 如果当前正在编辑这个预设，用编辑区的值；否则用默认值
      if (d.mode == "preset" && d.activePresetId == p.id)
      {
        CollectEditor();
        AddQueueItem(MakeQueueItem(p, d.presetState.Clone(), 1));
        return;
      }
      AddQueueItem(MakeQueueItem(p, DefaultValuesFor(p), 1));
    }

    private void AddFilteredToQueue()
    {
      List<Preset> list = FilteredPresets();
      if (list.Count == 0) { MessageBox.Show("当前筛选结果为空", "提示"); return; }
      if (MessageBox.Show("把当前筛选的 " + list.Count + " 个预设全部加入队列？", "确认",
        MessageBoxButtons.YesNo) != DialogResult.Yes) return;
      foreach (Preset p in list) AddSelectedPresetByObject(p);
      Status("已批量加入 " + list.Count + " 项");
    }

    private void AddSelectedPresetByObject(Preset p)
    {
      if (p.t == "diy" && !DiyHasItems(p)) return;   // 无条目的 DIY 空白标签不入队，有条目照常入队
      AddQueueItem(MakeQueueItem(p, DefaultValuesFor(p), p.qty));
    }

    private void AddListToQueue()
    {
      LabelList l = ActiveList();
      if (l == null) { MessageBox.Show("请先选择清单", "提示"); return; }
      int added = 0;
      foreach (ListItem it in l.items)
      {
        if (!it.on) continue;
        Preset p = LabelBuilder.FindPresetByName(d, it.name);
        if (p == null || (p.t == "diy" && !DiyHasItems(p))) continue;   // 无条目 DIY 跳过，有条目照常入清单
        AddQueueItem(MakeQueueItem(p, DefaultValuesFor(p), it.qty));
        added++;
      }
      Status("清单「" + l.name + "」已加入 " + added + " 项");
    }

    private void QueueCellClick(object sender, DataGridViewCellEventArgs e)
    {
      if (e.RowIndex < 0 || e.RowIndex >= d.queue.Count) return;
      string col = dgvQueue.Columns[e.ColumnIndex].Name;
      QueueItem q = d.queue[e.RowIndex];
      if (col == "Plus" || col == "Minus")
      {
        int next = q.qty + (col == "Plus" ? 1 : -1);
        q.qty = Math.Max(1, Math.Min(99, next));
        // 只更新本行份数单元格与合计，不整表重建（整表重建会闪烁）
        bool prevUpd = updating; updating = true;
        dgvQueue.Rows[e.RowIndex].Cells["Qty"].Value = q.qty;
        updating = prevUpd;
        UpdateQueueTotals(); RefreshPreview(); Save(); return;
      }
      if (col == "Del")
      {
        d.queue.RemoveAt(e.RowIndex); RefreshQueue(); RefreshPreview(); Save(); return;
      }
      if (col == "Name")
      {
        LoadQueueItemToEditor(e.RowIndex);
      }
    }

    private void LoadQueueItemToEditor(int index)
    {
      if (index < 0 || index >= d.queue.Count) return;
      QueueItem q = d.queue[index];
      CollectEditor();
      if (q.kind == "free")
      {
        d.mode = "free";
        if (q.free != null) d.draft = q.free.Clone();
      }
      else
      {
        d.mode = "preset";
        Preset p = LabelBuilder.FindPresetByName(d, q.name);
        if (p != null) d.activePresetId = p.id;
        if (q.values != null) d.presetState = q.values.Clone();
        lastPresetId = d.activePresetId;
      }
      d.draft.qty = Math.Max(1, Math.Min(99, q.qty));
      BindEditor(); RefreshPresetList(); RefreshDiyGrid(); RefreshPreview(); Save();
      Status("已载入队列项：" + q.name);
    }

    private LabelJob Rebuild(QueueItem q)
    {
      return LabelBuilder.RebuildQueueJob(d.layout, q, d.draft.scale);
    }

    // ---- 授权（离线机器码注册 + 试用期，见 License.cs）----

    private License.LicenseState licState;

    private void InitializeLicense()
    {
      // 试用期起点：数据文件（随 exe 目录）+ 注册表 + %APPDATA% 文件三处备份，取最早者
      // （换目录/换版本安装、注册表写入被安全软件拦截时，试用期都不会重置，用户实测反馈）
      string today = License.Today().ToString("yyyy-MM-dd");
      string file = d.trialFirstRun;
      string reg = License.RegGet(License.RegFirstRun);
      string ad = License.FileGet();
      if (string.IsNullOrEmpty(file) && string.IsNullOrEmpty(reg) && string.IsNullOrEmpty(ad))
      {
        d.trialFirstRun = today;
        License.RegSet(License.RegFirstRun, today);
        License.FileSet(today);
        Save();
      }
      else
      {
        string earliest = EarliestYmd(EarliestYmd(file, reg), ad);
        d.trialFirstRun = earliest;
        if (reg != earliest) License.RegSet(License.RegFirstRun, earliest);
        if (ad != earliest) License.FileSet(earliest);
      }
      // 注册码：数据文件为准，文件丢失时从注册表恢复
      if (string.IsNullOrEmpty(d.licCode))
      {
        string rc = License.RegGet(License.RegLicCode);
        if (!string.IsNullOrEmpty(rc)) d.licCode = rc;
      }
      RefreshLicense();
      UpdateLicenseTitle();
      // 到期前 3 天：每次打开程序提醒一次免费换发（挂在 Shown：窗口已显示，弹窗不会被主窗挡住）
      this.Shown += delegate { RemindExpirySoon(); };
    }

    // 两处试用起点备份中取更早的一个（空值视为无穷晚）；格式 yyyy-MM-dd
    private static string EarliestYmd(string a, string b)
    {
      if (string.IsNullOrEmpty(a)) return b ?? "";
      if (string.IsNullOrEmpty(b)) return a;
      return string.CompareOrdinal(a, b) < 0 ? a : b;
    }

    private DateTime TrialStart()
    {
      DateTime t;
      if (DateTime.TryParseExact(d.trialFirstRun, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out t)) return t;
      return License.Today();
    }

    private void RefreshLicense()
    {
      licState = License.Evaluate(d.licCode, TrialStart());
    }

    private void UpdateLicenseTitle()
    {
      if (licState != null && licState.licensed) return;   // 已授权：标题不加提示
      if (licState != null && licState.codeExpired)
        Text = "星野集标签打印 · 40×30mm · GDI 矢量文字（注册码已过期，请续期）";
      else if (licState != null && !licState.trialExpired && licState.trialLeft <= 7)
        Text = "星野集标签打印 · 40×30mm · GDI 矢量文字（试用剩余 " + licState.trialLeft + " 天）";
    }

    // 到期前 3 天免费换发提醒：每次启动都提示一次（无"不再提示"开关，按需求防止影响后续使用）
    private void RemindExpirySoon()
    {
      if (licState == null || !licState.licensed || licState.expiry.Length != 8) return;
      DateTime exp;
      if (!License.TryParseExpiry(licState.expiry, out exp)) return;
      int left = (int)(exp.Date - License.Today()).TotalDays;
      if (left > 3 || left < 0) return;   // 过期态由打印门禁的 codeExpired 分支处理
      string when = left == 0 ? "今天" : (left + " 天后");
      if (MessageBox.Show(this,
        "你的注册码将于 " + when + "（" + exp.ToString("yyyy-MM-dd") + "）过期。\n" +
        "可免费申请换发新码：" + License.QQGroup + "发机器码给群主，或打开官网申请页。\n\n" +
        "现在打开授权窗口（可一键跳转官网申请页）？",
        "注册码即将过期", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
        OpenLicenseDialog();
    }

    // 打印门禁：已授权或试用未过期放行；过期弹注册窗（含 QQ 群/官网续期渠道），注册成功放行
    private bool EnsureCanPrint()
    {
      RefreshLicense();
      if (licState.licensed || !licState.trialExpired) return true;
      MessageBox.Show(this, licState.codeExpired
        ? "注册码已过有效期（一年）。可免费申请换发新码：" + License.QQGroup + "，或官网申请页提交机器码。\n点「确定」打开授权窗口（可一键跳转官网申请页）。"
        : "试用期已结束，打印功能需注册解锁。\n注册码免费申请：" + License.QQGroup + "，或官网 www.xingyeji.com/label 页。\n点「确定」打开注册窗口。",
        "授权", MessageBoxButtons.OK, MessageBoxIcon.Information);
      return OpenLicenseDialog();
    }

    private bool OpenLicenseDialog()
    {
      RefreshLicense();
      bool ok = false;
      using (LicenseForm lf = new LicenseForm(licState, TrialStart()))
      {
        if (lf.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(lf.ResultCode))
        {
          d.licCode = lf.ResultCode;
          License.RegSet(License.RegLicCode, lf.ResultCode);
          Save();
          RefreshLicense();
          UpdateLicenseTitle();
          ok = licState.licensed;
          Status(ok ? "授权成功，感谢支持！" : "授权状态未生效，请重新核对注册码。");
        }
      }
      return ok;
    }

    private void PrintAll()
    {
      if (!EnsureCanPrint()) return;
      CollectEditorSilent();
      List<LabelJob> jobs = new List<LabelJob>();
      foreach (QueueItem q in d.queue)
      {
        if (q.qty < 1) continue;
        LabelJob job = Rebuild(q);
        if (job == null) continue;
        for (int i = 0; i < q.qty; i++) jobs.Add(job.Clone());
      }
      if (jobs.Count == 0)
      {
        MessageBox.Show("打印队列为空。请先把预设加入队列。", "提示");
        return;
      }
      try
      {
        PrintService.Print(jobs, d.layout.printerName, d.layout.paperW, d.layout.paperH);
        HistoryEntry h = new HistoryEntry();
        h.time = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        h.name = d.queue.Count == 1 ? d.queue[0].name : (d.queue[0].name + " 等 " + d.queue.Count + " 项");
        h.qty = jobs.Count;
        foreach (QueueItem q in d.queue) h.items.Add(q.Clone());
        d.history.Insert(0, h);
        while (d.history.Count > 50) d.history.RemoveAt(d.history.Count - 1);
        RefreshHistory(); Save();
        Status("已打印 " + jobs.Count + " 张（Windows GDI 矢量文字）");
      }
      catch (Exception ex)
      {
        MessageBox.Show("打印失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        Status("打印失败：" + ex.Message);
      }
    }

    private void PrintWithDialog()
    {
      if (!EnsureCanPrint()) return;
      CollectEditorSilent();
      List<LabelJob> jobs = new List<LabelJob>();
      foreach (QueueItem q in d.queue)
      {
        LabelJob job = Rebuild(q);
        if (job == null) continue;
        for (int i = 0; i < q.qty; i++) jobs.Add(job.Clone());
      }
      if (jobs.Count == 0) { MessageBox.Show("打印队列为空", "提示"); return; }
      try
      {
        if (PrintService.ShowDialog(jobs, d.layout.printerName, d.layout.paperW, d.layout.paperH))
        {
          d.layout.printerName = "";
          BindLayout();
          Status("已打印 " + jobs.Count + " 张");
        }
      }
      catch (Exception ex) { MessageBox.Show("打印失败：" + ex.Message, "错误"); }
    }

    private void PrintCalibration()
    {
      if (!EnsureCanPrint()) return;
      try
      {
        PrintService.Print(new List<LabelJob> { PrintService.CalibrationJob(d.layout) }, d.layout.printerName, d.layout.paperW, d.layout.paperH);
        Status("已打印校准页");
      }
      catch (Exception ex) { MessageBox.Show("打印校准页失败：" + ex.Message, "错误"); }
    }

    private void ReloadHistory()
    {
      if (lstHistory.SelectedIndex < 0 || lstHistory.SelectedIndex >= d.history.Count) return;
      HistoryEntry h = d.history[lstHistory.SelectedIndex];
      if (MessageBox.Show("把这次打印的 " + h.items.Count + " 项重新载入队列？", "确认",
        MessageBoxButtons.YesNo) != DialogResult.Yes) return;
      List<QueueItem> copy = new List<QueueItem>();
      foreach (QueueItem q in h.items)
      {
        QueueItem n = q.Clone();
        n.id = Guid.NewGuid().ToString("N");
        copy.Add(n);
      }
      d.queue = copy;
      RefreshQueue(); Save();
      Status("已重新载入历史队列");
    }

    // ---------------- 预设 / 清单管理 ----------------

    private void NewPreset()
    {
      if (!EnsureUnlocked()) return;
      // 二级菜单：先选标签类型，再弹该类型的专属新增界面（隐藏类型切换行、窗口按类型适配大小）
      if (btnNewPreset == null) { NewPresetOfType("prod"); return; }
      ContextMenuStrip menu = new ContextMenuStrip();
      menu.ShowImageMargin = false;
      menu.Font = new Font("Microsoft YaHei UI", 9F);
      string[] defs = { "生产标签|prod", "开封标签|open", "DIY 自定义标签|diy" };
      foreach (string def in defs)
      {
        int sep = def.IndexOf('|');
        string t = def.Substring(sep + 1);
        ToolStripMenuItem mi = new ToolStripMenuItem(def.Substring(0, sep));
        mi.Click += delegate { NewPresetOfType(t); };
        menu.Items.Add(mi);
      }
      // 按钮位于窗口底部：菜单应在按钮上方展开（底边贴按钮顶边），避免挤向屏幕下缘。
      // 在 Opening 里改锚不可靠——Show 的定位参数在其后生效会覆盖 Location；
      // 先正常弹出，随即按菜单实际高度移到按钮上方（同步完成，先于首帧绘制，肉眼无闪动）
      menu.Show(btnNewPreset, new Point(0, btnNewPreset.Height + 2));
      Point scr = btnNewPreset.PointToScreen(new Point(0, 0));
      menu.Location = new Point(scr.X, Math.Max(0, scr.Y - menu.Height - 2));
    }

    // 按菜单选定的类型新增：弹固定类型的专属表单（不再在表单里切换类型）
    private void NewPresetOfType(string t)
    {
      if (!EnsureUnlocked()) return;
      string ordProd, ordOpen;
      Preset p = PresetEditForm.AskNew(this, t, AllGroups(), d, out ordProd, out ordOpen);
      if (p == null) return;
      ApplyDialogFieldOrder(ordProd, ordOpen);
      if (LabelBuilder.FindPresetByName(d, p.name) != null)
      { MessageBox.Show("已有同名预设", "提示"); return; }
      if (string.IsNullOrEmpty(p.id)) p.id = "p" + Guid.NewGuid().ToString("N").Substring(0, 10);
      d.presets.Add(p);
      d.activePresetId = p.id;
      // DIY 预设：整份带入自由填写草稿（含横版/竖版），否则新增后预览/编辑区
      // 仍是旧草稿，用户会以为「横竖版没保存生效」
      if (p.t == "diy") SyncDiyPresetToDraft(p);
      lastPresetId = "";
      RefreshPresetList(); BindEditor(); RefreshPreview(); Save();
    }

    // 分组全集：独立分组实体 ∪ 预设实际用到的分组（编辑标签的下拉选项）
    private List<string> AllGroups()
    {
      List<string> gs = new List<string>();
      foreach (string g in d.groups)
        if (!string.IsNullOrEmpty(g) && gs.IndexOf(g) < 0) gs.Add(g);
      foreach (Preset p in d.presets)
        if (!string.IsNullOrEmpty(p.group) && gs.IndexOf(p.group) < 0) gs.Add(p.group);
      gs.Sort(string.CompareOrdinal);
      return gs;
    }

    // 从编辑区「7 天 / 3 个月 / 1 年」解析保质期数值与单位（更新/另存预设用）
    private static bool ParseShelf(string txt, out int n, out string unit)
    {
      n = 0; unit = "day";
      if (string.IsNullOrEmpty(txt)) return false;
      int i = 0;
      while (i < txt.Length && txt[i] >= '0' && txt[i] <= '9') i++;
      if (i == 0 || !int.TryParse(txt.Substring(0, i), out n)) return false;
      string rest = txt.Substring(i);
      if (rest.IndexOf("月") >= 0) unit = "month";
      else if (rest.IndexOf("年") >= 0) unit = "year";
      return n > 0;
    }

    // 编辑区改过内容后，把当前填写值写回当前生产/开封预设（DIY 预设走弹窗编辑）
    private void UpdateCurrentPreset()
    {
      if (!EnsureUnlocked()) return;
      Preset p = d.mode == "preset" ? LabelBuilder.FindPreset(d, d.activePresetId) : null;
      if (p == null || p.t == "diy") return;
      CollectEditor();
      string newName = d.presetState.title.Trim();
      if (newName.Length == 0)
      { MessageBox.Show("品名不能为空", "提示"); return; }
      if (newName != p.name && LabelBuilder.FindPresetByName(d, newName) != null)
      { MessageBox.Show("已有同名预设", "提示"); return; }
      if (newName != p.name)
        foreach (QueueItem q in d.queue)
          if (q.kind == "preset" && q.name == p.name) q.name = newName;
      p.name = newName;
      p.storage = d.presetState.storage;
      p.by = d.presetState.by;
      int sn; string su;
      if (ParseShelf(d.presetState.shelf, out sn, out su)) { p.shelf = sn; p.unit = su; }
      // 开封保质期单独设置也要落盘：此前只存保质期，重新选中预设时开封保质期
      // 被重置回保质期值，表现为「右下角改了开封保质期、更新预设后再看还是原来的」
      int osn; string osu;
      if (ParseShelf(d.presetState.openShelf, out osn, out osu)) { p.openShelf = osn; p.openUnit = osu; }
      editorDirty = false;
      RefreshPresetList(); BindEditor(); RefreshPreview(); Save();
      Status("已更新预设「" + p.name + "」");
    }

    // 快捷另存：弹窗只让改品名标题，把编辑区当前内容克隆为一个新预设并选中
    private void SaveCurrentAsPreset()
    {
      if (!EnsureUnlocked()) return;
      CollectEditor();
      string defaultTitle = d.mode == "preset" ? d.presetState.title.Trim()
        : (d.draft.freeLayout == "diy" ? d.draft.diyTitle.Trim() : d.draft.name.Trim());
      string newName = null;
      using (Form f = new Form())
      {
        f.Text = "存为预设";
        f.Font = Font;
        f.FormBorderStyle = FormBorderStyle.FixedDialog;
        f.StartPosition = FormStartPosition.CenterParent;
        f.MinimizeBox = false; f.MaximizeBox = false;
        f.ClientSize = new Size(370, 132);
        Label l = new Label { Text = "新预设名称（品名 / 标题）：", Location = new Point(16, 16), AutoSize = true };
        TextBox tb = new TextBox { Location = new Point(16, 42), Width = 338, Text = defaultTitle };
        Button ok = new Button { Text = "保存", DialogResult = DialogResult.OK, Location = new Point(186, 88), Size = new Size(78, 28) };
        Button cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Location = new Point(276, 88), Size = new Size(78, 28) };
        f.Controls.Add(l); f.Controls.Add(tb); f.Controls.Add(ok); f.Controls.Add(cancel);
        f.AcceptButton = ok; f.CancelButton = cancel;
        if (f.ShowDialog(this) != DialogResult.OK) return;
        newName = tb.Text.Trim();
      }
      if (newName.Length == 0) { MessageBox.Show("请填写预设名称", "提示"); return; }
      if (LabelBuilder.FindPresetByName(d, newName) != null)
      { MessageBox.Show("已有同名预设", "提示"); return; }

      Preset np = new Preset();
      np.id = "p" + Guid.NewGuid().ToString("N").Substring(0, 10);
      np.name = newName;
      if (d.mode == "preset")
      {
        Preset src = LabelBuilder.FindPreset(d, d.activePresetId);
        if (src != null)
        {
          np.t = src.t; np.group = src.group; np.shelf = src.shelf; np.unit = src.unit;
          np.openShelf = src.openShelf; np.openUnit = src.openUnit;   // 开封保质期独立设置随预设走
          np.qty = src.qty; np.storage = src.storage; np.by = src.by;
          np.diyCenter = src.diyCenter; np.diyVCenter = src.diyVCenter;
          np.diyVert = src.diyVert; np.diyBold = src.diyBold;
          np.diyMm = src.diyMm; np.diyTitleShow = src.diyTitleShow;
          np.diyOrient = src.diyOrient;   // 横版/竖版随预设带走
          foreach (DiyRow dr in src.diyItems) np.diyItems.Add(dr.Clone());
        }
        np.storage = d.presetState.storage;
        np.by = d.presetState.by;
        int sn; string su;
        if (ParseShelf(d.presetState.shelf, out sn, out su)) { np.shelf = sn; np.unit = su; }
      }
      else if (d.draft.freeLayout == "diy")
      {
        np.t = "diy"; np.shelf = 7; np.unit = "day";
        np.diyTitleShow = d.draft.diyTitleShow;
        np.diyCenter = d.draft.diyCenter;
        np.diyVCenter = d.draft.diyVCenter;
        np.diyVert = d.draft.diyVert;
        np.diyBold = d.draft.diyBold;
        np.diyMm = d.draft.diyMm;
        np.diyOrient = d.draft.diyOrient;   // 横版/竖版随草稿带走
        foreach (DiyRow dr in d.draft.diyRows) np.diyItems.Add(dr.Clone());
      }
      else
      {
        // 经典自由填写 → 按可见字段拼成 DIY 条目，避免另存后内容丢失
        np.t = "diy"; np.shelf = 7; np.unit = "day"; np.diyTitleShow = true;
        FreeData f0 = d.draft;
        string[][] pairs = new string[][] {
          new string[] { "品名", f0.name }, new string[] { "型号", f0.model },
          new string[] { "规格", f0.spec }, new string[] { "价格", f0.price },
          new string[] { "日期", f0.date }, new string[] { "备注", f0.note }
        };
        bool[] shows = new bool[] { true, f0.show.model, f0.show.spec, f0.show.price, f0.show.date, f0.show.note };
        for (int i = 0; i < pairs.Length; i++)
          if (shows[i] && !string.IsNullOrEmpty(pairs[i][1]))
            np.diyItems.Add(new DiyRow { text = pairs[i][0] + "：" + pairs[i][1] });
      }
      d.presets.Add(np);
      d.mode = "preset";
      d.activePresetId = np.id;
      lastPresetId = "";
      editorDirty = false;
      RefreshPresetList(); BindEditor(); RefreshPreview(); Save();
      Status("已存为新预设「" + newName + "」");
    }

    private void EditPreset()
    {
      if (!EnsureUnlocked()) return;
      Preset p = LabelBuilder.FindPreset(d, d.activePresetId);
      if (p == null) { MessageBox.Show("请先选择预设", "提示"); return; }
      string ordProd, ordOpen;
      Preset edited = PresetEditForm.Ask(this, p, AllGroups(), d, out ordProd, out ordOpen);
      if (edited == null) return;
      ApplyDialogFieldOrder(ordProd, ordOpen);
      if (edited.name != p.name && LabelBuilder.FindPresetByName(d, edited.name) != null)
      { MessageBox.Show("已有同名预设", "提示"); return; }
      if (edited.name != p.name)
        foreach (QueueItem q in d.queue)
          if (q.kind == "preset" && q.name == p.name) q.name = edited.name;
      p.name = edited.name; p.t = edited.t; p.storage = edited.storage;
      p.group = edited.group; p.by = edited.by;
      p.shelf = edited.shelf; p.unit = edited.unit; p.qty = edited.qty;
      // DIY 字段必须一并回写：此前只拷基础字段，编辑 DIY 预设保存后 diyItems/样式全被丢弃，
      // 表现为「第一次新增能保存，之后再编辑保存一直是新增时的旧值」
      p.diyItems = edited.diyItems;
      p.diyCenter = edited.diyCenter;
      p.diyVCenter = edited.diyVCenter;
      p.diyVert = edited.diyVert;
      p.diyBold = edited.diyBold;
      p.diyMm = edited.diyMm;
      p.diyTitleShow = edited.diyTitleShow;
      p.diyOrient = edited.diyOrient;   // 横版/竖版也要回写，否则编辑保存后方向永远不变
      if (d.activePresetId == p.id) SyncDiyPresetToDraft(p);
      lastPresetId = "";
      RefreshPresetList(); BindEditor(); RefreshPreview(); Save();
    }

    private void DeletePreset()
    {
      if (!EnsureUnlocked()) return;
      Preset p = LabelBuilder.FindPreset(d, d.activePresetId);
      if (p == null) return;
      if (MessageBox.Show("删除预设「" + p.name + "」？\n该操作不可恢复，队列中相关标签也会移除。", "确认删除", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
      d.presets.Remove(p);
      List<QueueItem> keep = new List<QueueItem>();
      foreach (QueueItem q in d.queue) if (q.name != p.name) keep.Add(q);
      d.queue = keep;
      d.activePresetId = d.presets.Count > 0 ? d.presets[0].id : "";
      lastPresetId = "";
      Preset now = LabelBuilder.FindPreset(d, d.activePresetId);
      if (now != null && now.t == "diy") SyncDiyPresetToDraft(now);
      else if (now == null) d.mode = "free";
      RefreshPresetList(); RefreshQueue(); BindEditor(); RefreshPreview(); Save();
    }

    // 分组管理：重命名 / 删除分组（作用于所有带该分组的预设），解锁后可用
    private void ManageGroups()
    {
      if (!EnsureUnlocked()) return;
      // 分组来源 = 独立分组实体(d.groups) ∪ 预设实际用到的分组；允许空列表进入窗体（为了能新建）
      List<string> groups = new List<string>();
      foreach (string g in d.groups)
        if (!string.IsNullOrEmpty(g) && groups.IndexOf(g) < 0) groups.Add(g);
      foreach (Preset p in d.presets)
        if (!string.IsNullOrEmpty(p.group) && groups.IndexOf(p.group) < 0) groups.Add(p.group);
      groups.Sort(string.CompareOrdinal);
      bool changed = GroupManageForm.Ask(this, groups, d.presets, delegate(string oldName, string newName)
      {
        foreach (Preset p in d.presets)
          if (p.group == oldName) p.group = newName;
        // 同步独立分组实体：重命名改条目，删除移除条目
        int gi = d.groups.IndexOf(oldName);
        if (newName.Length > 0) { if (gi < 0) d.groups.Add(newName); else d.groups[gi] = newName; }
        else if (gi >= 0) d.groups.RemoveAt(gi);
      });
      if (changed)
      {
        BindGroupFilter();
        RefreshPresetList(); Save();
        Status("分组已更新");
      }
    }

    // 新增/编辑标签弹窗里 ↑↓ 调过的字段顺序写回数据并注入打印引擎（null = 没动过排序）
    private void ApplyDialogFieldOrder(string ordProd, string ordOpen)
    {
      bool changed = false;
      if (ordProd != null) { d.fieldOrderProd = ordProd; LabelBuilder.FieldOrderProd = ordProd; changed = true; }
      if (ordOpen != null) { d.fieldOrderOpen = ordOpen; LabelBuilder.FieldOrderOpen = ordOpen; changed = true; }
      if (changed)
      {
        // 主窗编辑区的行序也要跟着变：此前只更新打印配置，用户看到「编辑区不动、
        // 只有预览图变了」。两组表按各自类型的保存顺序重排。
        ArrangeEditorRows(false);
        ArrangeEditorRows(true);
        RefreshPreview(); Save();
        Status("字段顺序已更新");
      }
    }

    // 主窗编辑面板的字段行按已保存的打印顺序排位（与弹窗 ArrangeDialogRows 同一策略）：
    // 启动时、字段顺序对话框确认后、弹窗带出顺序时调用，保证「所见行序 = 打印行序」。
    // 无键行（品名/标题）不参与排序，锚定原位。
    private void ArrangeEditorRows(bool open)
    {
      Panel host = open ? panelOpenFields : panelProdFields;
      TableLayoutPanel t = host == null || host.Controls.Count == 0 ? null : host.Controls[0] as TableLayoutPanel;
      if (t == null) return;
      List<Control> bars = new List<Control>();
      foreach (Control c in t.Controls) if (t.GetColumn(c) == 2) bars.Add(c);
      // 只排有键的行（Tag = 打印键串；品名行 Tag 为空 = 固定行）
      List<Control> keyed = new List<Control>();
      foreach (Control b in bars)
      {
        string ks = (b.Tag as string) ?? "";
        if (ks.Trim().Length > 0) keyed.Add(b);
      }
      if (keyed.Count == 0) return;
      string cfg = open ? d.fieldOrderOpen : d.fieldOrderProd;
      List<Control> seq = new List<Control>();
      if (!string.IsNullOrEmpty(cfg))
        foreach (string raw in cfg.Split(','))
        {
          string k = raw == null ? "" : raw.Trim();
          if (k.Length == 0) continue;
          Control b = FindEditorBar(keyed, k);
          if (b != null && !seq.Contains(b)) seq.Add(b);
        }
      // 默认键序补齐未覆盖的字段行
      foreach (string k in LabelBuilder.OrderKeys(open))
      {
        Control b = FindEditorBar(keyed, k);
        if (b != null && !seq.Contains(b)) seq.Add(b);
      }
      foreach (Control b in keyed) if (!seq.Contains(b)) seq.Add(b);
      // 有键行现在占用的行号按升序收成槽位，依次分配给目标顺序（固定行不动）
      List<int> slots = new List<int>();
      foreach (Control b in keyed) { int rr = t.GetRow(b); if (!slots.Contains(rr)) slots.Add(rr); }
      slots.Sort();
      t.SuspendLayout();
      try
      {
        for (int n = 0; n < seq.Count && n < slots.Count; n++)
        {
          Control b = seq[n];
          int target = slots[n];
          int cur = t.GetRow(b);
          if (cur == target) continue;
          for (int col = 0; col < 3; col++)
          {
            Control ctl = t.GetControlFromPosition(col, cur);
            Control other = t.GetControlFromPosition(col, target);
            if (ctl != null) t.SetRow(ctl, target);
            if (other != null) t.SetRow(other, cur);
          }
        }
      }
      finally
      {
        t.ResumeLayout(false);
        t.PerformLayout();
      }
    }

    private static Control FindEditorBar(List<Control> bars, string key)
    {
      foreach (Control b in bars)
      {
        string ks = (b.Tag as string) ?? "";
        foreach (string raw in ks.Split(','))
          if (raw.Trim() == key) return b;
      }
      return null;
    }

    // 字段顺序：生产/开封两组独立排序，保存在本机数据，打印引擎按序渲染
    private void ShowFieldOrder()
    {      using (FieldOrderForm f = new FieldOrderForm(d.fieldOrderProd, d.fieldOrderOpen))
      {
        if (f.ShowDialog(this) != DialogResult.OK) return;
        d.fieldOrderProd = f.OrderProd;
        d.fieldOrderOpen = f.OrderOpen;
        LabelBuilder.FieldOrderProd = d.fieldOrderProd;
        LabelBuilder.FieldOrderOpen = d.fieldOrderOpen;
        ArrangeEditorRows(false);
        ArrangeEditorRows(true);
        RefreshPreview(); Save();
        Status("字段顺序已更新");
      }
    }

    private void ImportPresets()
    {
      OpenFileDialog ofd = new OpenFileDialog();
      ofd.Filter = "JSON 文件|*.json|所有文件|*.*";
      if (ofd.ShowDialog(this) != DialogResult.OK) return;
      try
      {
        List<Preset> list = DataStore.ImportPresets(ofd.FileName);
        if (MessageBox.Show("导入 " + list.Count + " 个预设，替换当前预设库？清单和队列会保留。", "确认",
          MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        d.presets = list;
        d.activePresetId = list.Count > 0 ? list[0].id : "";
        lastPresetId = "";
        RefreshPresetList(); BindEditor(); RefreshPreview(); Save();
        Status("已导入 " + list.Count + " 个预设");
      }
      catch (Exception ex) { MessageBox.Show("导入失败：" + ex.Message, "错误"); }
    }

    private void RestoreBuiltin()
    {
      if (!EnsureUnlocked()) return;
      if (MessageBox.Show("恢复 3 个示例标签？自定义或导入的预设会被移除，清单库恢复为「日常清单」。\n该操作不可恢复。",
        "确认恢复", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
      d.presets = AppData.BuiltinPresets();
      d.lists = AppData.DefaultListLibrary();
      d.activeListId = "list_daily";
      d.activePresetId = d.presets.Count > 0 ? d.presets[0].id : "";
      lastPresetId = "";
      List<QueueItem> keep = new List<QueueItem>();
      foreach (QueueItem q in d.queue)
        if (LabelBuilder.FindPresetByName(d, q.name) != null) keep.Add(q);
      d.queue = keep;
      BindAll(); RefreshPreview(); Save();
    }

    private void NewList()
    {
      if (!EnsureUnlocked()) return;
      LabelList l = ListEditForm.Ask(this, null, d.presets);
      if (l == null) return;
      d.lists.Add(l);
      d.activeListId = l.id;
      RefreshLists(); RefreshListItems(); Save();
    }

    private void EditList()
    {
      if (!EnsureUnlocked()) return;
      LabelList l = ActiveList();
      if (l == null) return;
      LabelList edited = ListEditForm.Ask(this, l, d.presets);
      if (edited == null) return;
      int idx = -1;
      for (int i = 0; i < d.lists.Count; i++) if (d.lists[i].id == l.id) idx = i;
      if (idx >= 0) d.lists[idx] = edited;
      RefreshLists(); RefreshListItems(); Save();
    }

    private void DeleteList()
    {
      if (!EnsureUnlocked()) return;
      LabelList l = ActiveList();
      if (l == null) return;
      if (MessageBox.Show("删除清单「" + l.name + "」？\n该操作不可恢复。", "确认删除", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
      d.lists.Remove(l);
      d.activeListId = d.lists.Count > 0 ? d.lists[0].id : "";
      RefreshLists(); RefreshListItems(); Save();
    }

    // ---------------- 数据 ----------------

    private void Save()
    {
      try { DataStore.Save(d); if (statusPath != null) statusPath.Text = "数据：" + DataStore.DataPath; }
      catch (Exception ex) { Status("保存失败：" + ex.Message); }
    }

    // 构造函数早期（BuildStatus 之前）也可能被 Save() 调到这里，空守卫防止空引用
    private void Status(string s) { if (statusText != null) statusText.Text = s; }

    private void ExportData()
    {
      SaveFileDialog sfd = new SaveFileDialog();
      sfd.Filter = "JSON 备份|*.json";
      sfd.FileName = "XingYeJiLabel-backup-" + DateTime.Now.ToString("yyyyMMdd") + ".json";
      if (sfd.ShowDialog(this) != DialogResult.OK) return;
      try
      {
        // DataStore.Export 序列化整个 AppData（含 lists / activeListId / presets / queue 等）
        File.WriteAllText(sfd.FileName, DataStore.Export(d));
        Status("备份已导出（含 " + d.lists.Count + " 个清单）：" + sfd.FileName);
      }
      catch (Exception ex) { MessageBox.Show("导出失败：" + ex.Message, "错误"); }
    }

    private void ImportData()
    {
      OpenFileDialog ofd = new OpenFileDialog();
      ofd.Filter = "JSON 备份|*.json";
      if (ofd.ShowDialog(this) != DialogResult.OK) return;
      try
      {
        AppData loaded = FromBackup(ofd.FileName);
        if (MessageBox.Show("从备份恢复会覆盖当前预设、排版和队列；\n清单将按名称合并导入（同名时询问覆盖 / 重命名 / 跳过）。确定吗？", "确认",
          MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        List<LabelList> merged = new List<LabelList>();
        foreach (LabelList l in d.lists) merged.Add(l.Clone());
        foreach (LabelList inc in loaded.lists)
        {
          LabelList exists = null;
          foreach (LabelList m in merged) if (m.name == inc.name) { exists = m; break; }
          if (exists == null) { merged.Add(inc.Clone()); continue; }
          DialogResult choice = AskListConflict(this, inc.name, exists.items.Count, inc.items.Count);
          if (choice == DialogResult.Yes)   // 覆盖原清单（保留原 id，激活态不丢）
          {
            LabelList rep = inc.Clone();
            rep.id = exists.id;
            merged[merged.IndexOf(exists)] = rep;
          }
          else if (choice == DialogResult.No)   // 重命名导入为新清单
          {
            LabelList ren = inc.Clone();
            ren.id = "list_" + Guid.NewGuid().ToString("N").Substring(0, 10);
            ren.name = UniqueListName(merged, inc.name);
            merged.Add(ren);
          }
          // Cancel = 跳过该同名清单
        }
        d = loaded;
        d.lists = merged;
        bool activeOk = false;
        foreach (LabelList l in d.lists) if (l.id == d.activeListId) { activeOk = true; break; }
        if (!activeOk) d.activeListId = d.lists.Count > 0 ? d.lists[0].id : "";
        lastPresetId = "";
        BindAll(); RefreshPreview(); Save();
        Status("已从备份恢复（含 " + d.lists.Count + " 个清单）：" + ofd.FileName);
      }
      catch (Exception ex) { MessageBox.Show("恢复失败：" + ex.Message, "错误"); }
    }

    // 同名清单冲突询问：是=覆盖 / 否=重命名导入 / 取消=跳过
    private static DialogResult AskListConflict(IWin32Window owner, string listName, int oldCount, int newCount)
    {
      Form f = new Form();
      f.Text = "清单同名冲突";
      f.FormBorderStyle = FormBorderStyle.FixedDialog;
      f.StartPosition = FormStartPosition.CenterParent;
      f.MaximizeBox = false; f.MinimizeBox = false;
      f.ClientSize = new Size(430, 160);
      f.Font = new Font("Microsoft YaHei", 9F);
      Label msg = new Label
      {
        Dock = DockStyle.Top, Height = 72, Padding = new Padding(14, 14, 14, 0),
        Text = "备份中的清单「" + listName + "」与当前清单同名：\n" +
               "当前 " + oldCount + " 项，备份 " + newCount + " 项。请选择导入方式："
      };
      FlowLayoutPanel bar = new FlowLayoutPanel
      {
        Dock = DockStyle.Bottom, Height = 48, FlowDirection = FlowDirection.RightToLeft,
        Padding = new Padding(10, 8, 10, 8)
      };
      Button skip = new Button { Text = "跳过", DialogResult = DialogResult.Cancel, Width = 76, Height = 30 };
      Button rename = new Button { Text = "重命名导入", DialogResult = DialogResult.No, Width = 96, Height = 30, Margin = new Padding(8, 0, 0, 0) };
      Button overwrite = new Button { Text = "覆盖原清单", DialogResult = DialogResult.Yes, Width = 96, Height = 30, Margin = new Padding(8, 0, 0, 0) };
      bar.Controls.Add(skip);
      bar.Controls.Add(rename);
      bar.Controls.Add(overwrite);
      f.Controls.Add(msg);
      f.Controls.Add(bar);
      f.CancelButton = skip;
      using (f) { return f.ShowDialog(owner); }
    }

    private static string UniqueListName(List<LabelList> lists, string baseName)
    {
      string candidate = baseName + "（导入）";
      int n = 2;
      while (true)
      {
        bool exists = false;
        foreach (LabelList l in lists) if (l.name == candidate) { exists = true; break; }
        if (!exists) return candidate;
        candidate = baseName + "（导入" + n + ")";
        n++;
      }
    }

    private static AppData FromBackup(string file)
    {
      // 备份格式与本程序数据文件一致；用 DataStore 的解析逻辑读取临时路径
      string text = File.ReadAllText(file);
      object raw = Json.Parse(text);
      // 直接复用 DataStore 的解析与兼容迁移逻辑
      System.Reflection.MethodInfo mi = typeof(DataStore).GetMethod("FromObject",
        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
      AppData d = (AppData)mi.Invoke(null, new object[] { raw });
      System.Reflection.MethodInfo ni = typeof(DataStore).GetMethod("Normalize",
        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
      ni.Invoke(null, new object[] { d });
      return d;
    }

    // 把随包内置手写字体安装到系统（不装也能用——程序启动已用 PrivateFontCollection
    // 直接加载 exe 旁 fonts/ 下的字体）。分两级：
    //   ① 用户级（Win10 1803+ 免管理员）：拷到 %LOCALAPPDATA%\Microsoft\Windows\Fonts + HKCU 字体注册表；
    //   ② 全机级回退（Win7 等老系统无用户字体注册表）：拷到 %WINDIR%\Fonts + HKLM，需管理员；
    //      无管理员权限时打开字体文件所在目录，引导用户右键「安装」。
    // 旧实现两处必炸（用户实测）：a) 重复安装时 File.Copy(overwrite) 撞上系统字体缓存
    // 锁定 →「正由另一进程使用」——文件已在被系统加载，覆盖根本没必要；
    // b) Win7 无 HKCU\...\Fonts 键，OpenSubKey(writable) 返回 null → 旧版直接报「打不开用户字体注册表」。
    private void InstallHandwritingFont()
    {
      string src = PrivateFonts.FontPath;
      if (!System.IO.File.Exists(src))
      {
        MessageBox.Show(this, "未找到内置手写字体文件：\n" + src + "\n\n请确认下载了完整发行包且保留了 fonts 文件夹。", "提示");
        return;
      }
      const string regName = "Ma Shan Zheng (TrueType)";
      try
      {
        // ---- ① 用户级安装（Win10 1803+ / Win11，无需管理员）----
        string userFonts = System.IO.Path.Combine(
          Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
          @"Microsoft\Windows\Fonts");
        if (!System.IO.Directory.Exists(userFonts)) System.IO.Directory.CreateDirectory(userFonts);
        string dst = System.IO.Path.Combine(userFonts, PrivateFonts.FileName);
        if (!System.IO.File.Exists(dst))
          System.IO.File.Copy(src, dst, false);
        else
        {
          // 字体已被系统加载时文件被锁，「正由另一进程使用」= 之前已装好，跳过覆盖即可
          try { System.IO.File.Copy(src, dst, true); }
          catch (System.IO.IOException) { /* 已在用：视为已安装，继续写注册表 */ }
        }
        using (Microsoft.Win32.RegistryKey rk = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
          "Software\\Microsoft\\Windows NT\\CurrentVersion\\Fonts", true))
        {
          if (rk != null)
          {
            rk.SetValue(regName, dst);
            FontCatalog.Reset();
            MessageBox.Show(this, "手写字体「马善政毛笔楷书（Ma Shan Zheng）」已安装到当前用户，无需管理员权限。\n" +
              "重启程序后，在字体列表选「手写体（内置）」或「Ma Shan Zheng」即可；其他软件也能使用。", "安装完成");
            return;
          }
        }

        // ---- ② 回退：Win7/老系统没有用户字体注册表 → 尝试全机安装（需管理员）----
        string winFonts = System.IO.Path.Combine(
          System.IO.Path.GetDirectoryName(Environment.SystemDirectory), "Fonts");
        string dst2 = System.IO.Path.Combine(winFonts, PrivateFonts.FileName);
        try
        {
          if (!System.IO.File.Exists(dst2))
            System.IO.File.Copy(src, dst2, false);
          else
          {
            try { System.IO.File.Copy(src, dst2, true); }
            catch (System.IO.IOException) { /* 已被系统加载：视为已安装 */ }
          }
          using (Microsoft.Win32.RegistryKey lm = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
            "Software\\Microsoft\\Windows NT\\CurrentVersion\\Fonts", true))
          {
            if (lm == null) throw new Exception("无法打开系统字体注册表");
            lm.SetValue(regName, PrivateFonts.FileName);   // 系统字体注册表值 = 文件名（相对 %WINDIR%\Fonts）
          }
          FontCatalog.Reset();
          MessageBox.Show(this, "手写字体「马善政毛笔楷书（Ma Shan Zheng）」已安装到本机（所有用户可用）。\n" +
            "重启程序后，在字体列表选「手写体（内置）」或「Ma Shan Zheng」即可。", "安装完成");
          return;
        }
        catch (UnauthorizedAccessException) { /* 无管理员权限 → 走引导 */ }
        catch (System.Security.SecurityException) { /* 同上 */ }

        // ---- ③ 两级都不可行（如 Win7 未以管理员运行）：引导手动安装 ----
        MessageBox.Show(this,
          "当前系统需要管理员权限才能把字体装给所有软件使用（程序内已可直接使用内置手写体，无需安装）。\n\n" +
          "如需给其他软件使用，二选一：\n" +
          "  · 右键「以管理员身份运行」本程序后再点一次「安装手写体到系统」；\n" +
          "  · 或在接下来打开的文件夹里，右键字体文件 →「安装」。",
          "需要管理员权限");
        try { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + src + "\""); } catch { }
      }
      catch (Exception ex) { MessageBox.Show(this, "安装字体失败：" + ex.Message, "错误"); }
    }

    private void OpenDataFolder()
    {
      try
      {
        string path = DataStore.DataPath;
        string dir = Path.GetDirectoryName(path);
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + path + "\"");
      }
      catch (Exception ex) { MessageBox.Show("打开失败：" + ex.Message, "错误"); }
    }



    protected override void OnKeyDown(KeyEventArgs e)
    {
      base.OnKeyDown(e);
      if (e.Control && (e.KeyCode == Keys.P || e.KeyCode == Keys.Enter))
      { e.Handled = true; PrintAll(); }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
      try { CollectEditorSilent(); Save(); }
      catch { }
      base.OnFormClosing(e);
    }
  }

  // ---------------- 小弹窗 ----------------

  internal class PresetEditForm : Form
  {
    private TextBox name, dateField;
    private ComboBox group;
    private ComboBox type, unitCmb, storage;
    private NumericUpDown shelf, qty;
    private Label autoExpiry;
    private TextBox by;
    private Label dateLbl, autoLbl, origLbl, origHint;
    private Label nameLbl, groupLbl, shelfLbl, byLbl, storageLbl, qtyLbl;
    private Label typeRowLbl;   // 「类型」行标签：二级菜单新增时整行隐藏
    private Control shelfRowCtl;
    private int dateRow, autoRow, origRow;
    // DIY 自由流条目编辑器（卡片，替代 DataGridView 表格）
    private DiyCards diyCards;
    private CheckBox chkDiyCenter, chkDiyVCenter, chkDiyVert, chkDiyBold;
    private ComboBox cmbDiyOrient;   // DIY 横版/竖版排版
    private CheckBox chkDiyTitleShow;   // DIY 预设打印标题开关（名称兼作打印标题）
    private NumericUpDown numDiyMm;
    private Control diyEditorCtl;
    // 字段行的行内排序按钮栏（新增/编辑标签弹窗与主窗右侧编辑面板同一套交互）
    private Control dateBar, autoBar, origBar, shelfBar, byBar, storageBar;
    // 弹窗内排序后的字段顺序（null = 用户没动过排序）；Ask 的 out 参数交给 MainForm 持久化
    public string OrderProdOut;
    public string OrderOpenOut;
    // 每个字段行在两种类型下各自的打印键（与 LabelBuilder 的 ProdKeys/OpenKeys 对齐；
    // open 为空 = 该行在开封标签不参与打印排序，如「储存方式」）
    private class RowKeys { public string prod, open; }
    private TableLayoutPanel formTable;   // 主表：类型切换后要按其新高度重算窗口高度
    private FlowLayoutPanel formBar;
    // ApplyTypeRows 预存的类型目标宽度：FitDialogHeight 把宽+高合成一次 ClientSize 落地（防抖）
    private int fitW = -1;
    // DIY 条目编辑区基准高度：FitDialogHeight 把窗口余量全部加到这一行，消除底部空白
    private const int DiyCardRowBase = 174;
    public Preset Value { get { return result; } }
    private Preset result;
    private Preset source;                // 编辑时的原预设（回写 id 用）
    private AppData d;                    // 预览渲染用的排版设置/缩放
    private PictureBox picPrev;           // 右侧实时标签预览
    private bool dialogRotate = false;    // 弹窗预览旋转 90°（仅显示，不影响保存/打印）

    public static Preset Ask(IWin32Window owner, Preset p, List<string> groupNames)
    {
      string ordProd, ordOpen;
      return Ask(owner, p, groupNames, null, out ordProd, out ordOpen);
    }

    // orderProd/orderOpen：用户在弹窗里用 ↑↓ 调过字段顺序时返回新顺序，没调过为 null
    public static Preset Ask(IWin32Window owner, Preset p, List<string> groupNames, AppData app,
      out string orderProd, out string orderOpen)
    {
      orderProd = null; orderOpen = null;
      using (PresetEditForm f = new PresetEditForm(p, groupNames, null, app))
      {
        DialogResult dr = f.ShowDialog(owner);
        orderProd = f.OrderProdOut;
        orderOpen = f.OrderOpenOut;
        if (dr != DialogResult.OK) return null;
        return f.Value;
      }
    }

    // 二级菜单「新增」入口：固定类型的专属新增界面（隐藏类型切换行、窗口按类型适配大小）
    public static Preset AskNew(IWin32Window owner, string fixedType, List<string> groupNames, AppData app,
      out string orderProd, out string orderOpen)
    {
      orderProd = null; orderOpen = null;
      using (PresetEditForm f = new PresetEditForm(null, groupNames, fixedType, app))
      {
        DialogResult dr = f.ShowDialog(owner);
        orderProd = f.OrderProdOut;
        orderOpen = f.OrderOpenOut;
        if (dr != DialogResult.OK) return null;
        return f.Value;
      }
    }

    private PresetEditForm(Preset p, List<string> groupNames)
      : this(p, groupNames, null, null) { }

    // fixedType：二级菜单「新增」专用——固定标签类型、隐藏类型切换行、窗口按类型适配大小
    private PresetEditForm(Preset p, List<string> groupNames, string fixedType, AppData app)
    {
      d = app;
      source = p;
      // 整个构造期挂起布局：此窗体有 11 行 TLP + 嵌套条目编辑器 + 16 个 chips 按钮，
      // 逐个 Controls.Add 时若实时布局，会产生上百次 preferred-size 测量（用户感知为「要等好久才弹出」）。
      SuspendLayout();
      Text = p == null ? "新增标签" : "编辑标签";
      if (p == null && fixedType != null)
        Text = fixedType == "open" ? "新增开封标签" : (fixedType == "diy" ? "新增 DIY 标签" : "新增生产标签");
      StartPosition = FormStartPosition.CenterParent;
      FormBorderStyle = FormBorderStyle.FixedDialog;
      MaximizeBox = false; MinimizeBox = false;
      // DPI-aware 进程 + 关闭自动缩放：控件保持设计像素，125% 下不整窗放大（同 MainForm）
      AutoScaleMode = AutoScaleMode.None;
      Font = new Font("Microsoft YaHei UI", 9F);
      // 按类型适配窗口：开封行最多最宽，生产次之，DIY 只有品名+条目编辑器最紧凑
      //（高度随后由 FitDialogHeight() 按实际内容收敛，这里定的是各类型的合适宽度与初值；
      // 固定类型收窄宽度：标签列 120 + 排序列 44 之外输入列不致被拉太长；
      // 编辑既有标签也与各类型新增界面同步宽度）
      // 各类型宽度均含右侧 190px 实时预览栏（用户反馈弹窗里看不到标签效果，加预览实时显示）
      int w = 900, h = 640;
      if (fixedType == "diy") { w = 890; h = 540; }
      else if (fixedType == "open") { w = 750; h = 660; }
      else if (fixedType == "prod") { w = 710; h = 580; }
      else if (p != null) w = p.t == "open" ? 750 : (p.t == "diy" ? 890 : 710);
      MinimumSize = new Size(700, 300);   // 高度不设下限：开封等行数少的类型按内容自适应
      ClientSize = new Size(w, h);

      TableLayoutPanel t = new TableLayoutPanel();
      t.Dock = DockStyle.Top;
      t.AutoSize = true;
      t.AutoSizeMode = AutoSizeMode.GrowAndShrink;
      t.ColumnCount = 3;   // 第 3 列：字段行的 ↑↓ 排序按钮栏（非字段行此格留空）
      t.Padding = new Padding(14, 14, 14, 8);
      t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
      t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
      t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44));
      // 主表构造期挂起自己的布局：窗体级 SuspendLayout 管不到子容器，
      // 否则每个 Controls.Add / 行隐藏切换都会让主表全量重排——而它嵌套的
      // 条目编辑器里有 DataGridView，其 preferred-size 测量极贵（秒级卡顿的元凶）
      t.SuspendLayout();
      formTable = t;

      name = new TextBox { Dock = DockStyle.Fill };
      // 分组：下拉选择「分组管理」里建好的组（可编辑，允许顺手输入新组名，回车即存为该标签的分组）
      group = new WheelCombo { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDown };
      if (groupNames != null && groupNames.Count > 0) group.Items.AddRange(groupNames.ToArray());
      // 储存方式：可编辑下拉，预置常用选项；直接清空输入框 = 留空（标签上不打印该字段），不设「留空」选项
      storage = new WheelCombo { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDown };
      storage.Items.AddRange(new object[] { "常温", "冷藏", "冷冻", "阴凉干燥" });
      by = new TextBox { Dock = DockStyle.Fill };
      type = new WheelCombo { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
      type.Items.AddRange(new object[] { "生产标签", "开封标签", "DIY 空白标签（自由填写）" });
      unitCmb = new WheelCombo { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Width = 76 };
      unitCmb.Items.AddRange(new object[] { "天", "月", "年" });
      shelf = new WheelNumeric { Dock = DockStyle.Fill, Minimum = 1, Maximum = 3650 };
      qty = new WheelNumeric { Dock = DockStyle.Fill, Minimum = 1, Maximum = 99 };

      // 保质期行：数字 + 单位并排（嵌套 TableLayoutPanel 保证与其他行同高、垂直居中对齐；
      // 此前用 FlowLayoutPanel 且 unitCmb 带 Dock=Fill，行高被撑爆导致标签与表单错位）
      TableLayoutPanel shelfRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0) };
      shelfRow.ColumnCount = 2;
      shelfRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 104));
      shelfRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
      shelfRow.RowCount = 1;
      shelfRow.RowStyles.Add(new RowStyle(SizeType.AutoSize));
      shelf.Margin = new Padding(0, 2, 6, 2);
      shelf.Dock = DockStyle.Fill;
      unitCmb.Margin = new Padding(0, 2, 0, 0);
      unitCmb.Dock = DockStyle.Fill;
      shelfRow.Controls.Add(shelf, 0, 0);
      shelfRow.Controls.Add(unitCmb, 1, 0);

      name.Text = p == null ? "" : p.name;
      group.Text = p == null ? "" : p.group;
      storage.Text = p == null ? "冷冻" : p.storage;
      type.SelectedIndex = p == null
        ? (fixedType == "open" ? 1 : (fixedType == "diy" ? 2 : 0))
        : (p.t == "open" ? 1 : (p.t == "diy" ? 2 : 0));
      shelf.Value = p == null ? 7 : Math.Max(1, Math.Min(3650, p.shelf));
      unitCmb.SelectedIndex = DateUtil.NormUnit(p == null ? "day" : p.unit) == "month" ? 1 :
        (DateUtil.NormUnit(p == null ? "day" : p.unit) == "year" ? 2 : 0);
      qty.Value = p == null ? 1 : Math.Max(1, Math.Min(99, p.qty));

      // ---- 完整字段信息：日期默认今天，到期自动计算，让“标签上能看到的所有字段”都可见 ----
      string today = DateUtil.Today();
      dateField = new TextBox { Dock = DockStyle.Fill, Text = today };
      autoExpiry = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.DimGray };
      origHint = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.DimGray, Text = "可留空，打印后手写原材料上的信息（字段始终显示）" };
      RecalcAutoExpiry();
      shelf.ValueChanged += delegate { RecalcAutoExpiry(); };
      unitCmb.SelectedIndexChanged += delegate { RecalcAutoExpiry(); };
      dateField.TextChanged += delegate { RecalcAutoExpiry(); };

      // ---- 扁平单表布局：所有行共用同一标签列（96px），字段天然对齐；类型放第一项 ----
      int r = 0;
      typeRowLbl = AddRow(t, r++, "类型", type);
      // 类型行一律隐藏：新增时类型由二级菜单选定（fixedType），编辑时由被编辑标签决定。
      // 界面上放类型切换会让表单结构剧变（行增减+宽度变化）且容易误改标签种类；
      // combo 仍保留选中值供 CollectResult/ApplyTypeRows 使用（隐藏控件照常工作）。
      typeRowLbl.Visible = false;
      type.Visible = false;
      // 名称行右侧内嵌「打印标题」开关（DIY 专用）：新增/编辑 DIY 预设时一眼可见，
      // 与「自由填写 → DIY 标题」的打印标题开关行为一致（取消勾选 = 标题仅用于列表识别，不打印）
      // 用嵌套 TableLayoutPanel 与输入框同行并排（同 shelfRow 的对齐方案）：
      // 此前普通 Panel + Dock=Fill/Right 混排会把 AutoSize 行撑到 Panel 默认高度（~100px），
      // 且输入框贴顶、复选框贴底，造成「名称 / 输入框 / 打印标题」三者不在一条水平线上。
      TableLayoutPanel nameRow = new TableLayoutPanel {
        Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Margin = Padding.Empty, Padding = Padding.Empty, ColumnCount = 3, RowCount = 1
      };
      // 品名输入框定宽 280（列绝对宽）：此前列 Percent 100 会铺满整个字段列（~500px，
      // 用户实测「标题表单太长占了整行」）；余下宽度由第 3 列空白列吃掉，
      // 「打印标题」开关紧跟输入框右侧（非 DIY 类型开关隐藏，空白列塌 0 不影响）
      nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280));
      nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
      nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
      nameRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
      chkDiyTitleShow = new CheckBox { Text = "打印标题", AutoSize = true, Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(10, 0, 4, 0),
        Visible = type.SelectedIndex == 2 };
      name.Dock = DockStyle.Fill; name.Margin = new Padding(2, 4, 2, 4);
      nameRow.Controls.Add(name, 0, 0);
      nameRow.Controls.Add(chkDiyTitleShow, 1, 0);
      nameLbl = AddRow(t, r++, "品名", nameRow);
      groupLbl = AddRow(t, r++, "分组", group);
      dateRow = r; dateLbl = AddRow(t, r, "生产日期", dateField);
      dateBar = AddSortBar(t, r, "prodDate", "openDate"); r++;
      autoRow = r; autoLbl = AddRow(t, r, "到期日期（自动）", autoExpiry);
      autoBar = AddSortBar(t, r, "expiry", "openExpiry"); r++;
      origRow = r; origLbl = AddRow(t, r, "原始生产日期", origHint);
      origBar = AddSortBar(t, r, "origProdDate", "origProdDate,origShelf"); r++;
      shelfLbl = AddRow(t, r, "保质期", shelfRow);
      shelfBar = AddSortBar(t, r, "shelf", "openShelf"); r++;
      shelfRowCtl = shelfRow;
      byLbl = AddRow(t, r, "填写人", by);
      byBar = AddSortBar(t, r, "by", "by"); r++;
      storageLbl = AddRow(t, r, "储存方式", storage);
      storageBar = AddSortBar(t, r, "storage", "storage"); r++;
      qtyLbl = AddRow(t, r++, "默认份数", qty);
      t.RowCount = r;
      for (int i = 0; i < r; i++) t.RowStyles.Add(new RowStyle(SizeType.AutoSize));

      // DIY 真自由条目编辑器：字段名/值/行尾文字都可改，可增删与排序；样式全局设置
      // Dock=Top（不是 Fill）：Fill + AutoSize 在 AutoSize 的父 TLP 行里会产生额外 ~56px 的测量余量，
      // 导致「全局字号」下方留一大段空白；Top + AutoSize 让行高严格等于 5 行子控件之和
      TableLayoutPanel diyEditor = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0), ColumnCount = 1 };
      diyEditor.SuspendLayout();   // 嵌套表构造期同样挂起，理由同主表
      Label diyTip = new Label { Dock = DockStyle.Top, Height = 36, ForeColor = Color.DimGray, AutoEllipsis = true,
        Text = "行 = 一段文字＋可选行尾；段落 = 整段文字，超宽自动换行\n点「＋日期」在文本光标处插入 {today} 代号（打印时解析为实际日期）；行尾默认隐藏，点「＋行尾」出现" };
      // DIY 自由流条目编辑器（卡片，替代 DataGridView 表格）：像写网页一样自由输入——
      // {today} 日期代号在文本光标处插入并高亮；行尾区默认隐藏、点「＋行尾」出现。
      // 卡片实时写回绑定的 DiyRow 对象，保存时统一 Export（剔除全空条目），
      // 弹窗内不需要即时保存/预览，故不挂 Changed 事件
      diyCards = new DiyCards();
      // Dock=Fill + 所在 TLP 行为 Absolute：TLP 不再反复测量编辑器的 preferred size，
      // 高度固定 170（卡片多时内部自动出滚动条）
      diyCards.Dock = DockStyle.Fill;
      diyCards.Height = 170;
      // 条目预置库（参考网页版「积木式添加条目」）：每组一行 = 组名 + chips，点一下加一条预填卡片；
      // chips 容器：纵向 FlowLayoutPanel（TopDown）+ 每组一个横向 FlowLayoutPanel 行，全部 AutoSize。
      // 不再用 TableLayoutPanel：AutoSize 行遇到 Dock=Fill 且 WrapContents 的子控件时
      // preferred size 存在循环测量，实测「行尾」组行高被撑到 ~200px 且 chips 不渲染（中间一大块空白）
      FlowLayoutPanel chips = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };
      Action<string, Action<FlowLayoutPanel>> mkGroup = delegate(string grp, Action<FlowLayoutPanel> fill)
      {
        FlowLayoutPanel row = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0), Padding = new Padding(0, 1, 0, 2) };
        Label g = new Label { Text = grp, AutoSize = true, ForeColor = Color.Gray, Margin = new Padding(0, 7, 10, 0), Font = new Font("Microsoft YaHei UI", 8F) };
        FlowLayoutPanel fl = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Margin = new Padding(0) };
        fill(fl);
        row.Controls.Add(g);
        row.Controls.Add(fl);
        chips.Controls.Add(row);
      };
      // chips：点一下加一条预填文字的卡片；日期类预填 {today} 代号（打印时解析为实际日期），
      // 行尾组预填「行尾」条目（行尾区启用并填好值）
      Action<FlowLayoutPanel, string, string, string> mkChip = delegate(FlowLayoutPanel fl, string label, string text, string right)
      {
        Button b = new Button { Text = "＋" + label, AutoSize = true, FlatStyle = FlatStyle.Flat, Margin = new Padding(1), UseVisualStyleBackColor = true };
        b.Click += delegate { diyCards.AddPrefill(text, right); };
        fl.Controls.Add(b);
      };
      mkGroup("基础", delegate(FlowLayoutPanel fl)
      {
        mkChip(fl, "生产日期", "生产日期：{today}", "");
        mkChip(fl, "保质期", "保质期：7 天", "");
        mkChip(fl, "到期日期", "到期日期：{today+7}", "");
        mkChip(fl, "储存方式", "储存方式：常温", "");
        mkChip(fl, "填写人", "填写人：", "");
      });
      mkGroup("开封", delegate(FlowLayoutPanel fl)
      {
        mkChip(fl, "开封日期", "开封日期：{today}", "");
        mkChip(fl, "开封保质期", "开封保质期：15 天", "");
        mkChip(fl, "原始生产日期", "原始生产日期：", "");
      });
      mkGroup("自由", delegate(FlowLayoutPanel fl)
      {
        mkChip(fl, "净含量", "净含量：", "");
        mkChip(fl, "批次号", "批次号：", "");
        mkChip(fl, "产地", "产地：", "");
        mkChip(fl, "生产商", "生产商：", "");
        mkChip(fl, "电话", "电话：", "");
        mkChip(fl, "今天(自动)", "{today}", "");
        mkChip(fl, "7天后(自动)", "{today+7}", "");
      });
      mkGroup("行尾", delegate(FlowLayoutPanel fl)
      {
        mkChip(fl, "阴凉干燥", "", "阴凉干燥");
        mkChip(fl, "冷藏保存", "", "冷藏保存");
        mkChip(fl, "冷冻保存", "", "冷冻保存");
      });
      // chips 高度只测一次后固定：嵌套 AutoSize FlowLayoutPanel（TopDown 外层 → 组行 → WrapContents 内层
      // → 16 个 AutoSize 按钮）正是之前「中部大块空白」循环测量的同款结构，DIY 类型可见时每次布局都全量重测。
      // 注意不能对整棵树做一次 GetPreferredSize——实测偏小（「行尾」组被裁掉一半），逐组行求和才准确
      int chipsH = 8;
      foreach (Control row in chips.Controls)
        chipsH += row.GetPreferredSize(Size.Empty).Height + row.Padding.Top + row.Padding.Bottom;
      chips.AutoSize = false;
      chips.Height = Math.Max(60, chipsH);
      // 与主窗一致：「+ 自定义条目」弹出「行 / 段落」二选一（此前写死 AddEntry(false) 只能加行，无法加段落）
      ContextMenuStrip diyAddMenu = new ContextMenuStrip();
      diyAddMenu.Items.Add("行", null, delegate { diyCards.AddEntry(false); });
      diyAddMenu.Items.Add("键值对", null, delegate { diyCards.AddKv(); });
      diyAddMenu.Items.Add("段落", null, delegate { diyCards.AddEntry(true); });
      Button btnAddItem = new Button { Text = "+ 自定义条目 ▾", Width = 112, Height = 26 };
      btnAddItem.Click += delegate { diyAddMenu.Show(btnAddItem, new Point(0, btnAddItem.Height + 2)); };
      // 全局排版行：WrapContents=true 允许窄窗自动折行，不再把右侧字号框裁掉；
      // 字号说明文字放在输入框之后（此前说明在前、框在后，用户反馈「表单显示不全、说明应该在表单之后」）
      // 固定高 34：WrapContents=true + AutoSize 在 TLP AutoSize 行里会按 206px 窄宽测量
      // 折成 3 行（103px），实际 600px 宽只占 55px → 底部凭空多出 48px 空白（探针实测）
      FlowLayoutPanel diyOpts = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = false, Height = 34, WrapContents = true, Margin = new Padding(0), Padding = new Padding(2, 4, 2, 2) };
      cmbDiyOrient = new WheelCombo { DropDownStyle = ComboBoxStyle.DropDownList, Width = 68, Margin = new Padding(2, 0, 6, 0) };
      cmbDiyOrient.Items.AddRange(new object[] { "横版", "竖版" });
      cmbDiyOrient.SelectedIndex = 0;
      chkDiyCenter = new CheckBox { Text = "水平居中", AutoSize = true, Margin = new Padding(2, 3, 6, 0) };
      chkDiyVCenter = new CheckBox { Text = "垂直居中", AutoSize = true, Margin = new Padding(2, 3, 6, 0) };
      chkDiyVert = new CheckBox { Text = "垂直显示", AutoSize = true, Margin = new Padding(2, 3, 6, 0) };
      chkDiyBold = new CheckBox { Text = "加粗", AutoSize = true, Margin = new Padding(2, 3, 6, 0) };
      numDiyMm = new WheelNumeric { Minimum = 0, Maximum = 20, DecimalPlaces = 1, Value = 0, Width = 76, Margin = new Padding(2, 0, 4, 0) };
      Label mmTip = new Label { Text = "全局字号 mm（0=跟随排版）", AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(2, 5, 4, 0) };
      diyOpts.Controls.Add(cmbDiyOrient);
      diyOpts.Controls.Add(chkDiyCenter);
      diyOpts.Controls.Add(chkDiyVCenter);
      diyOpts.Controls.Add(chkDiyVert);
      diyOpts.Controls.Add(chkDiyBold);
      diyOpts.Controls.Add(numDiyMm);
      diyOpts.Controls.Add(mmTip);
      diyEditor.Controls.Add(diyTip);
      diyEditor.Controls.Add(chips);
      diyEditor.Controls.Add(diyCards);
      diyEditor.Controls.Add(btnAddItem);
      diyEditor.Controls.Add(diyOpts);
      diyEditor.RowCount = 5;
      diyEditor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
      diyEditor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
      diyEditor.RowStyles.Add(new RowStyle(SizeType.Absolute, chips.Height + 4));   // chips 行：绝对（高度已在上面测量固定）
      diyEditor.RowStyles.Add(new RowStyle(SizeType.Absolute, DiyCardRowBase));   // 卡片编辑器行：基准高度，FitDialogHeight 按窗口余量扩展
      diyEditor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
      diyEditor.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));   // diyOpts 固定高，杜绝窄宽测量造成的底部空白
      diyEditorCtl = diyEditor;

      // 回填（编辑已有 DIY 预设）：克隆一份绑定给卡片编辑器（取消不污染原预设）
      List<DiyRow> diySeed = new List<DiyRow>();
      if (p != null && p.diyItems != null)
        foreach (DiyRow dr in p.diyItems)
          diySeed.Add(dr.Clone());
      diyCards.SetData(diySeed);
      chkDiyCenter.Checked = p != null && p.diyCenter;
      chkDiyVCenter.Checked = p != null && p.diyVCenter;
      chkDiyVert.Checked = p != null && p.diyVert;
      chkDiyBold.Checked = p != null && p.diyBold;
      chkDiyTitleShow.Checked = p == null || p.diyTitleShow;   // 新建默认开（用户通常要标题），旧数据无键=false 保持不打印
      cmbDiyOrient.SelectedIndex = p != null && p.diyOrient == "portrait" ? 1 : 0;
      numDiyMm.Value = p != null ? (decimal)p.diyMm : 0;

      // 条目编辑器跨两列铺满：此前只挂第 2 列，左侧被标签列顶出 120px 空白（用户截图反馈）
      t.Controls.Add(diyEditor, 0, r);
      t.SetColumnSpan(diyEditor, 2);
      t.RowCount = r + 1;
      t.RowStyles.Add(new RowStyle(SizeType.AutoSize));

      type.SelectedIndexChanged += delegate { ApplyTypeRows(); FitDialogHeight(); RefreshDialogPreview(); };
      ApplyTypeRows();
      Theme.Apply(this);

      FlowLayoutPanel bar = new FlowLayoutPanel();
      bar.Dock = DockStyle.Bottom;
      bar.AutoSize = true;
      bar.AutoSizeMode = AutoSizeMode.GrowAndShrink;
      bar.FlowDirection = FlowDirection.RightToLeft;
      bar.Padding = new Padding(10, 8, 10, 10);
      Button cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Width = 90, Height = 30 };
      Button ok = new Button { Text = "保存", Width = 90, Height = 30, Margin = new Padding(8, 3, 0, 3) };
      ok.Click += delegate
      {
        // 卡片编辑器实时写回绑定行，无需先「提交未落盘编辑」（DataGridView 时代的 EndEdit 已不需要）
        result = CollectResult();
        if (result == null)
        {
          MessageBox.Show("请填写品名", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
          this.DialogResult = DialogResult.None;
          name.Focus();
          return;
        }
        this.DialogResult = DialogResult.OK;
        this.Close();
      };
      bar.Controls.Add(cancel);
      bar.Controls.Add(ok);

      Panel body = new Panel();
      body.Dock = DockStyle.Fill;
      body.AutoScroll = true;
      body.Controls.Add(t);

      // ---- 右侧实时标签预览栏（用户反馈弹窗里看不到标签效果）----
      // Dock 顺序（索引低的后停靠）：bar 先占满底边 → previewPane 占右边 → body 填剩余
      Panel previewPane = new Panel { Dock = DockStyle.Right, Width = 190, BackColor = Theme.Header };
      previewPane.Padding = new Padding(10, 8, 12, 10);
      // 标题行 + 「旋转 90°」按钮同排（竖版设计时整纸横放，文字随转，屏幕上需逆转 90° 正读）
      Panel topRow = new Panel { Dock = DockStyle.Top, Height = 26 };
      Label prevLbl = new Label { Text = "标签预览", Dock = DockStyle.Fill, ForeColor = Color.DimGray, TextAlign = ContentAlignment.MiddleLeft };
      Button btnPrevRotate = new Button { Text = "旋转 90°", Dock = DockStyle.Right, Width = 72, Height = 24 };
      topRow.Controls.Add(prevLbl);
      topRow.Controls.Add(btnPrevRotate);
      // 不 Dock=Fill：此前铺满 190px 竖栏，Zoom 把整纸缩成顶部一小条、四周大片空白，
      // 看起来「比例不对」；改为按纸张真实宽高比设 Size 并居中（同主窗 LayoutPreviewBox）
      picPrev = new PictureBox { BackColor = Color.White, SizeMode = PictureBoxSizeMode.Zoom, BorderStyle = BorderStyle.FixedSingle };
      previewPane.Controls.Add(picPrev);
      previewPane.Controls.Add(topRow);
      previewPane.Resize += delegate { LayoutDialogPreview(); };
      btnPrevRotate.Click += delegate { dialogRotate = !dialogRotate; RefreshDialogPreview(); };
      Controls.Add(body);
      Controls.Add(previewPane);
      Controls.Add(bar);

      // 预览实时刷新：任何影响标签输出的输入都触发（日期/保质期/储存/填写人/条目卡片/对齐字号等）
      EventHandler pvRefresh = delegate { RefreshDialogPreview(); };
      name.TextChanged += pvRefresh;
      dateField.TextChanged += pvRefresh;
      storage.TextChanged += pvRefresh;
      by.TextChanged += pvRefresh;
      shelf.ValueChanged += pvRefresh;
      unitCmb.SelectedIndexChanged += pvRefresh;
      diyCards.Changed += pvRefresh;
      chkDiyCenter.CheckedChanged += pvRefresh;
      chkDiyVCenter.CheckedChanged += pvRefresh;
      chkDiyVert.CheckedChanged += pvRefresh;
      chkDiyBold.CheckedChanged += pvRefresh;
      chkDiyTitleShow.CheckedChanged += pvRefresh;
      numDiyMm.ValueChanged += pvRefresh;
      cmbDiyOrient.SelectedIndexChanged += pvRefresh;

      AcceptButton = ok;
      CancelButton = cancel;
      formBar = bar;

      // Load（窗口尚未显示）一次性收敛到最终尺寸：FitDialogHeight → chips 按真实宽度收高 → 再 FitDialogHeight。
      // chips 预留行构造期在 TLP 挂起 + 默认 200px 宽下测量，偏大 ~16px（卡片编辑器上方留一条空白）。
      // 原先这笔收高放在 Shown（窗体已可见后改尺寸 + 重居中），打开弹窗时可见地跳两轮 = 抖动。
      // 移到 Load 后 CenterParent 按最终大小一次定位，首帧即最终界面，不再有「显示后跳动」。
      this.Load += delegate
      {
        LayoutLabels();
        FitDialogHeight();          // 先按内容收敛高度（顺带消除初始滚动条对 chips 测量宽度的干扰）
        chips.PerformLayout();      // chips 组行在真实宽度下重排，再读实际底缘
        int realChipsH = 8;
        foreach (Control row in chips.Controls)
        {
          int b = row.Top + row.Height + row.Margin.Bottom;
          if (b > realChipsH) realChipsH = b;
        }
        if (Math.Abs(chips.Height - realChipsH) > 2)
        {
          chips.Height = realChipsH;
          diyEditor.RowStyles[1].Height = realChipsH + 4;
        }
        FitDialogHeight();
      };
      this.Shown += delegate { RefreshDialogPreview(); };
      t.ResumeLayout(false);          // 主表一次布局
      diyEditor.ResumeLayout(false);  // 条目编辑器一次布局
      ResumeLayout(false);   // 构造期所有控件一次性布局，首帧直接呈现最终界面
    }

    // 从弹窗当前输入收集 Preset（保存与实时预览共用）。品名空（非 DIY）返回 null
    private Preset CollectResult() { return CollectResult(false); }

    // forPreview=true：允许品名留空——新增界面还没填品名时，日期/保质期/储存/填写人
    // 等调节也应立刻在预览里看到效果（此前 CollectResult 直接返回 null，预览始终空白）
    private Preset CollectResult(bool forPreview)
    {
      if (!forPreview && type.SelectedIndex != 2 && name.Text.Trim().Length == 0) return null;
      Preset tmp = new Preset();
      if (source != null) tmp.id = source.id;
      // 弹窗没有开封保质期输入项：编辑保存时保留原预设的独立开封保质期设置（否则被重置回跟随保质期）
      if (source != null) { tmp.openShelf = source.openShelf; tmp.openUnit = source.openUnit; }
      tmp.name = type.SelectedIndex == 2 && name.Text.Trim().Length == 0
        ? "DIY 空白标签" : name.Text.Trim();
      tmp.t = type.SelectedIndex == 1 ? "open" : (type.SelectedIndex == 2 ? "diy" : "prod");
      tmp.group = group.Text.Trim();
      tmp.storage = storage.Text.Trim();
      tmp.by = by.Text.Trim();
      tmp.shelf = (int)shelf.Value;
      tmp.unit = unitCmb.SelectedIndex == 1 ? "month" : (unitCmb.SelectedIndex == 2 ? "year" : "day");
      tmp.qty = (int)qty.Value;
      if (tmp.t == "diy")
      {
        // DIY 自由流卡片：实时写回绑定行，导出时剔除全空条目（text/right 全空不保存）
        tmp.diyItems = diyCards.Export();
        tmp.diyCenter = chkDiyCenter.Checked;
        tmp.diyVCenter = chkDiyVCenter.Checked;
        tmp.diyVert = chkDiyVert.Checked;
        tmp.diyBold = chkDiyBold.Checked;
        tmp.diyMm = (double)numDiyMm.Value;
        tmp.diyTitleShow = chkDiyTitleShow.Checked;
        tmp.diyOrient = cmbDiyOrient.SelectedIndex == 1 ? "portrait" : "landscape";
      }
      return tmp;
    }

    // 实时预览：用当前输入拼 PresetValues 渲染单张标签（低 dpi 保证逐键流畅）
    private void RefreshDialogPreview()
    {
      if (picPrev == null || !IsHandleCreated || d == null || d.layout == null) return;
      Preset tmp = CollectResult(true);
      if (tmp == null) { picPrev.Image = null; return; }
      PresetValues v = new PresetValues();
      int n = (int)shelf.Value;
      string u = unitCmb.SelectedIndex == 1 ? "month" : (unitCmb.SelectedIndex == 2 ? "year" : "day");
      string shelfTxt = n + (u == "month" ? " 个月" : (u == "year" ? " 年" : " 天"));
      string dt = dateField.Text.Trim();
      string expiry = DateUtil.AddSpan(dt, n, u);
      if (tmp.t == "open")
      {
        v.title = tmp.name; v.openDate = dt; v.openShelf = shelfTxt; v.openExpiry = expiry;
        v.by = tmp.by; v.storage = tmp.storage;
      }
      else
      {
        v.title = tmp.name; v.prodDate = dt; v.shelf = shelfTxt; v.expiry = expiry;
        v.storage = tmp.storage; v.by = tmp.by;
      }
      double scale = d.draft != null && d.draft.scale > 0 ? d.draft.scale : 1;
      LabelJob job = LabelBuilder.BuildPreset(d.layout, tmp, v, scale);
      List<LabelJob> jobs = new List<LabelJob>();
      jobs.Add(job);
      Image img = GdiEngine.RenderPreview(d.layout, jobs, 6.0);
      // 竖版输出时设计稿被顺时针转 90° 落到横向标签上，屏幕预览需逆时针转回正读
      //（同主窗：Rotate270，与竖版旋转方向一致，否则文字上下颠倒）
      if (dialogRotate)
      {
        Image rot = (Image)img.Clone();
        rot.RotateFlip(RotateFlipType.Rotate270FlipNone);
        img.Dispose();
        img = rot;
      }
      Image old = picPrev.Image;
      picPrev.Image = img;
      if (old != null) old.Dispose();
      LayoutDialogPreview();
    }

    // 预览框严格按纸张真实宽高比并居中于右侧栏（同主窗 LayoutPreviewBox）：
    // 避免 Dock=Fill + Zoom 在窄竖栏里把整纸缩成一小条、比例看着不对
    private void LayoutDialogPreview()
    {
      if (picPrev == null || picPrev.Parent == null || d == null || d.layout == null) return;
      Panel pane = (Panel)picPrev.Parent;
      int availW = Math.Max(40, pane.ClientSize.Width - pane.Padding.Left - pane.Padding.Right);
      int availH = Math.Max(40, pane.ClientSize.Height - pane.Padding.Top - pane.Padding.Bottom - 26); // 26 = 标题行高 + 边距
      double pw = d.layout.paperW > 0 ? d.layout.paperW : 40;
      double ph = d.layout.paperH > 0 ? d.layout.paperH : 30;
      if (dialogRotate) { double swap = pw; pw = ph; ph = swap; }   // 旋转后预览框宽高互换
      double fit = Math.Min(availW / pw, availH / ph);
      if (fit <= 0.01) fit = 0.01;
      int w = Math.Max(20, (int)Math.Round(pw * fit));
      int h = Math.Max(20, (int)Math.Round(ph * fit));
      picPrev.SizeMode = PictureBoxSizeMode.Zoom;
      if (picPrev.Width != w || picPrev.Height != h) picPrev.Size = new Size(w, h);
      Point loc = new Point(
        pane.Padding.Left + Math.Max(0, (availW - w) / 2),
        pane.Padding.Top + 26 + Math.Max(0, (availH - h) / 2));
      if (picPrev.Location != loc) picPrev.Location = loc;
    }

    private void RecalcAutoExpiry()
    {
      int n = (int)shelf.Value;
      string u = unitCmb.SelectedIndex == 1 ? "month" : (unitCmb.SelectedIndex == 2 ? "year" : "day");
      string unitLabel = u == "month" ? " 个月" : (u == "year" ? " 年" : " 天");
      bool open = type != null && type.SelectedIndex == 1;
      autoExpiry.Text = DateUtil.AddSpan(dateField.Text.Trim(), n, u) +
        (open ? "" : "（" + n + unitLabel + "）");
    }

    // 弹窗高度 = 内容高度 + 按钮栏 + 余量，封顶屏幕工作区 90%。
    // 类型切换后必须重算：切到 DIY 时条目编辑器显示，内容变高但 ClientSize 不变会出现滚动条
    // （Win7 截图反馈：新增标签切 DIY 后右侧/底部各多一条滚动条）。
    private void FitDialogHeight()
    {
      if (formTable == null || formBar == null || !IsHandleCreated) return;
      TableLayoutPanel t = formTable;
      FlowLayoutPanel bar = formBar;
      TableLayoutPanel diyGrid = diyEditorCtl as TableLayoutPanel;
      bool diy = diyGrid != null && diyGrid.Visible && diyGrid.RowStyles.Count > 2;
      // 先复位 DIY 卡片行到基准高度再测内容高，避免每次 Fit 反复累加余量
      if (diy) diyGrid.RowStyles[2].Height = DiyCardRowBase;
      // 先让主表把 Visible 变化（行塌缩/展开）反映到实际高度，再读 t.Height
      formTable.PerformLayout(this, "Visible");
      int contentH = t.Height + bar.PreferredSize.Height + 14;
      int maxH = (Screen.FromControl(this).WorkingArea.Height * 90) / 100;
      int preferred = Math.Max(360, Math.Min(contentH, maxH));
      // DIY 弹窗：把窗口可用余量（最多 160px，且不超屏幕 90%）让给条目编辑区，
      // 此前「全局字号」下方留一大段空白，现在直接变成卡片编辑高度；扩展后 t.Height 同步增加，
      // ClientSize 恰好被内容填满，不再出现底部空白。
      if (diy)
      {
        int extra = (preferred - contentH) + Math.Min(160, Math.Max(0, maxH - preferred));
        if (extra > 0)
        {
          diyGrid.RowStyles[2].Height = DiyCardRowBase + extra;
          preferred += extra;
        }
      }
      // 宽+高合成一次 ClientSize：ApplyTypeRows 只把目标宽度存进 fitW，这里统一落地，
      // 避免「先改宽（一次重排+重绘）→ 再改高（又一次）」的两段式可见跳动
      int w = fitW > 0 ? fitW : ClientSize.Width;
      fitW = -1;
      if (ClientSize.Width != w || ClientSize.Height != preferred) ClientSize = new Size(w, preferred);
      // CenterParent 只在首次显示时定位：Load/Shown 里收敛高度时顶部仍锚在原位，高度变化后整窗偏上；
      // 类型切换（编辑态）增减行同理。这里按 owner 重新居中一次。
      if (Visible && Owner != null)
      {
        Rectangle rb = Owner.Bounds;
        int cx = rb.Left + (rb.Width - Width) / 2;
        int cy = rb.Top + (rb.Height - Height) / 2;
        if (cx != Left || cy != Top) Location = new Point(cx, cy);
      }
    }

    // 标签列宽 = 所有标签「主标题」的最大实测宽度 + 右侧留白，保持左对齐且紧贴输入框；
    // 「（自动）」等说明由 FormLabel.Layout 换行到第二行，TLP AutoSize 行自动增高，
    // TextAlign=MiddleLeft 让两行整体与表单垂直居中对齐。含隐藏行：切换类型后不跳宽。
    private void LayoutLabels()
    {
      if (formTable == null) return;
      List<FormLabel> labels = new List<FormLabel>();
      foreach (Control c in formTable.Controls)
      {
        FormLabel fl = c as FormLabel;
        if (fl != null) labels.Add(fl);
      }
      // 上限 150：125% DPI 下「开封到期日期」实测 ~130px，120 的旧上限会把首行再折一次
      // 变成 3 行（用户截图实锤）；100% DPI 下实测宽度 ~104 远够不着上限，紧凑度不变
      int colW = FormLabel.CompactWidth(labels, 150);
      formTable.ColumnStyles[0] = new ColumnStyle(SizeType.Absolute, colW);
      foreach (FormLabel fl in labels) fl.Layout(colW);
    }

    private static void SetLabelText(Label l, string text)
    {
      if (l == null) return;
      l.Text = text;
      FormLabel fl = l as FormLabel;
      if (fl != null) fl.FullText = text;
    }

    // 类型切换：显示/隐藏对应行（TLP AutoSize 行的两个单元格控件都隐藏时行高塌缩为 0）
    private void ApplyTypeRows()
    {
      bool prod = type.SelectedIndex == 0;
      bool open = type.SelectedIndex == 1;
      bool diy = type.SelectedIndex == 2;
      SetLabelText(nameLbl, diy ? "名称" : "品名");
      if (chkDiyTitleShow != null) chkDiyTitleShow.Visible = diy;
      SetLabelText(dateLbl, open ? "开封日期" : "生产日期");
      SetLabelText(autoLbl, open ? "开封到期日期（自动）" : "到期日期（自动）");
      SetLabelText(origLbl, open ? "原始生产日期/原始保质期" : "原始生产日期");
      ArrangeDialogRows();   // 字段行按当前类型已保存的打印顺序排位（与打印输出一致）
      LayoutLabels();
      ShowRow(dateLbl, dateField, dateBar, prod || open);
      ShowRow(autoLbl, autoExpiry, autoBar, prod || open);
      ShowRow(origLbl, origHint, origBar, open);
      // DIY 真自由（参考网页版「自由填写」）：只留 类型/名称 + 条目编辑器，
      // 分组/保质期/填写人/储存方式/默认份数等生产字段全部隐藏
      ShowRow(groupLbl, group, !diy);
      ShowRow(shelfLbl, shelfRowCtl, shelfBar, !diy);
      ShowRow(byLbl, by, byBar, !diy);
      ShowRow(storageLbl, storage, storageBar, !diy);
      ShowRow(qtyLbl, qty, !diy);
      diyEditorCtl.Visible = diy;
      if (diy && diyCards.Count == 0) diyCards.AddEntry(false);
      // 宽度与各类型新增界面同步（含右侧 190px 预览栏）：prod 710 / open 750 / diy 890（编辑态切换类型即时跟手）。
      // 不直接改 ClientSize：此前「先改宽 → FitDialogHeight 再改高 → 重居中」分三步落地，
      // 窗口可见地跳三下 = 类型切换抖动的主源。fitW 只预存目标宽度，由随后的 FitDialogHeight()
      // 把宽+高合成一次 ClientSize 落地，再重居中一次。
      fitW = diy ? 890 : (open ? 750 : 710);
      RefreshDialogPreview();
      RecalcAutoExpiry();
    }

    // ---- 字段行 ↑↓ 行内排序（与主窗右侧编辑面板同一套键位配置） ----

    // 第 3 列放 ↑↓ 按钮栏；Tag 记录该行在生产/开封两种类型下的打印键。
    // 按钮用固定尺寸 + FlowLayoutPanel(AutoSize)：此前是嵌套 Percent TLP + Dock=Fill 塞进
    // AutoSize 行，行高与按钮高度互相反馈，行被撑到 ~120px、按钮巨大（用户截图实锤）
    private Control AddSortBar(TableLayoutPanel t, int row, string prodKeys, string openKeys)
    {
      FlowLayoutPanel bar = new FlowLayoutPanel
      {
        AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        WrapContents = false, Margin = new Padding(0, 4, 0, 4),
        Tag = new RowKeys { prod = prodKeys, open = openKeys }
      };
      Font f = new Font("Microsoft YaHei UI", 8F);
      Button up = new Button { Text = "↑", AutoSize = false, Size = new Size(20, 24), Margin = new Padding(0), Font = f, FlatStyle = FlatStyle.Flat };
      Button down = new Button { Text = "↓", AutoSize = false, Size = new Size(20, 24), Margin = new Padding(1, 0, 0, 0), Font = f, FlatStyle = FlatStyle.Flat };
      up.Click += delegate { MoveDialogFieldRow(bar, -1); };
      down.Click += delegate { MoveDialogFieldRow(bar, 1); };
      bar.Controls.Add(up);
      bar.Controls.Add(down);
      t.Controls.Add(bar, 2, row);
      return bar;
    }

    private void MoveDialogFieldRow(Control bar, int delta)
    {
      TableLayoutPanel t = formTable;
      if (t == null) return;
      int i = t.GetRow(bar), j = i + delta;
      if (i < 0 || j < 0 || j >= t.RowCount) return;
      // 相邻行没有可见排序栏 = 类型/分组/品名/份数等固定行，或该行在当前类型下隐藏 → 不交换
      Control nb = t.GetControlFromPosition(2, j);
      if (nb == null || !nb.Visible) return;
      t.SuspendLayout();
      try
      {
        for (int col = 0; col < 3; col++)
        {
          Control a = t.GetControlFromPosition(col, i);
          Control b = t.GetControlFromPosition(col, j);
          if (a != null) t.SetRow(a, j);
          if (b != null) t.SetRow(b, i);
        }
      }
      finally { t.ResumeLayout(false); }
      // 显式重排 + 重绘：ResumeLayout(false) 只解除挂起不触发布局，SetRow 的行位变化
      // 不会立刻上屏（用户反馈：弹窗里点 ↑↓「看不到变化」，只有保存后预览图顺序变了）
      t.PerformLayout();
      t.Invalidate(true);
      t.Update();
      bool open = type.SelectedIndex == 1;
      string order = RebuildDialogOrder(t, open);
      if (open) { LabelBuilder.FieldOrderOpen = order; OrderOpenOut = order; }
      else { LabelBuilder.FieldOrderProd = order; OrderProdOut = order; }
      // ↑↓ 调序后预览要立刻跟着变（此前只在保存后主窗预览才更新，弹窗里「调节看不到效果」）
      RefreshDialogPreview();
    }

    // 从字段行当前视觉位置反推打印顺序；缺省键按引擎默认序补齐在末尾
    private static string RebuildDialogOrder(TableLayoutPanel t, bool open)
    {
      List<string> keys = new List<string>();
      for (int r = 0; r < t.RowCount; r++)
      {
        Control bar = t.GetControlFromPosition(2, r);
        if (bar == null || !bar.Visible) continue;   // 隐藏行不参与当前类型的顺序
        RowKeys rk = bar.Tag as RowKeys;
        string ks = rk == null ? "" : ((open ? rk.open : rk.prod) ?? "");
        foreach (string raw in ks.Split(','))
        {
          string k = raw.Trim();
          if (k.Length > 0 && !keys.Contains(k)) keys.Add(k);
        }
      }
      foreach (string k in LabelBuilder.OrderKeys(open)) if (!keys.Contains(k)) keys.Add(k);
      return string.Join(",", keys.ToArray());
    }

    // 按当前类型已保存的打印顺序重排 6 个字段行（类型/分组/品名/份数等固定行不动），
    // 保证「所见行序 = 打印行序」；类型切换时两种类型各自的位置互不串扰。
    private void ArrangeDialogRows()
    {
      bool open = type.SelectedIndex == 1;
      TableLayoutPanel t = formTable;
      if (t == null) return;
      List<Control> bars = new List<Control>();
      foreach (Control c in t.Controls) if (t.GetColumn(c) == 2) bars.Add(c);
      if (bars.Count == 0) return;
      string cfg = open ? LabelBuilder.FieldOrderOpen : LabelBuilder.FieldOrderProd;
      List<Control> seq = new List<Control>();
      // 1) 已保存顺序里的键 → 对应行
      if (!string.IsNullOrEmpty(cfg))
        foreach (string raw in cfg.Split(','))
        {
          string k = raw == null ? "" : raw.Trim();
          if (k.Length == 0) continue;
          Control b = FindDialogBar(bars, k, open);
          if (b != null && !seq.Contains(b)) seq.Add(b);
        }
      // 2) 默认键序补齐未覆盖的字段行
      foreach (string k in LabelBuilder.OrderKeys(open))
      {
        Control b = FindDialogBar(bars, k, open);
        if (b != null && !seq.Contains(b)) seq.Add(b);
      }
      // 3) 无键行（如开封类型的「储存方式」）垫底
      foreach (Control b in bars) if (!seq.Contains(b)) seq.Add(b);
      // 4) 字段行现在占用的行号按升序收成槽位，依次分配给目标顺序
      List<int> slots = new List<int>();
      foreach (Control b in bars) { int rr = t.GetRow(b); if (!slots.Contains(rr)) slots.Add(rr); }
      slots.Sort();
      t.SuspendLayout();
      try
      {
        for (int n = 0; n < seq.Count && n < slots.Count; n++)
        {
          Control b = seq[n];
          int target = slots[n];
          int cur = t.GetRow(b);
          if (cur == target) continue;
          for (int col = 0; col < 3; col++)
          {
            Control ctl = t.GetControlFromPosition(col, cur);
            Control other = t.GetControlFromPosition(col, target);
            if (ctl != null) t.SetRow(ctl, target);
            if (other != null) t.SetRow(other, cur);
          }
        }
      }
      finally { t.ResumeLayout(false); }
    }

    private static Control FindDialogBar(List<Control> bars, string key, bool open)
    {
      foreach (Control b in bars)
      {
        RowKeys rk = b.Tag as RowKeys;
        if (rk == null) continue;
        string ks = (open ? rk.open : rk.prod) ?? "";
        foreach (string raw in ks.Split(','))
          if (raw.Trim() == key) return b;
      }
      return null;
    }


    private static void ShowRow(Control lbl, Control ctl, bool visible)
    {
      lbl.Visible = visible;
      ctl.Visible = visible;
    }

    // 字段行 = 标签 + 输入控件 + 排序按钮栏，三格一起显隐（行高才能塌缩为 0）
    private static void ShowRow(Control lbl, Control ctl, Control bar, bool visible)
    {
      if (lbl != null) lbl.Visible = visible;
      if (ctl != null) ctl.Visible = visible;
      if (bar != null) bar.Visible = visible;
    }

    // ---------------- 分组管理 ----------------


    private static Label AddRow(TableLayoutPanel t, int row, string label, Control c)
    {
      FormLabel l = new FormLabel { Text = label, Dock = DockStyle.Fill, Padding = new Padding(0, 0, 8, 0) };
      l.FullText = label;
      t.Controls.Add(l, 0, row);
      c.Margin = new Padding(2, 4, 2, 4);
      c.Dock = DockStyle.Fill;
      t.Controls.Add(c, 1, row);
      return l;
    }
  }

  // 表单标签：普通左对齐（不再两端对齐），与输入框保持紧凑间距；
  // 标题过长（如「开封到期日期（自动）」「到期日期（自动）」）时把「（…）」或「/」后的说明
  // 换到第二行，TextAlign=MiddleLeft 让两行左端对齐且整体相对表单垂直居中。
  internal sealed class FormLabel : Label
  {
    private string fullText;
    public FormLabel() { AutoEllipsis = false; TextAlign = ContentAlignment.MiddleLeft; }
    public string FullText
    {
      get { return fullText == null ? Text : fullText; }
      set { fullText = value; }
    }
    // 主标题：去掉「（自动）」括号说明与「/」并列后缀，用于测量标签列的紧凑宽度
    public static string Head(string full)
    {
      if (string.IsNullOrEmpty(full)) return "";
      int cut = full.Length;
      int p = full.IndexOf('（');
      if (p > 0) cut = Math.Min(cut, p);
      int sl = full.IndexOf('/');
      if (sl > 0) cut = Math.Min(cut, sl);
      return full.Substring(0, cut).TrimEnd();
    }
    public static int MeasureHead(string full, Font font)
    {
      return TextRenderer.MeasureText(Head(full), font, new Size(4096, 4096),
        TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
    }
    public static int TwoLineHeight(Font font)
    {
      return TextRenderer.MeasureText("测\n测", font, new Size(4096, 4096),
        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height + 8;
    }
    // 紧凑列宽 = 最长主标题实测宽度 + 右侧留白，避免标签与输入框相距过远
    public static int CompactWidth(IEnumerable<FormLabel> labels, int maxCap)
    {
      int w = 56;
      foreach (FormLabel fl in labels)
      {
        if (fl == null || string.IsNullOrEmpty(fl.FullText)) continue;
        int n = MeasureHead(fl.FullText, fl.Font) + fl.Padding.Horizontal + 2;
        if (n > w) w = n;
      }
      return Math.Min(w, maxCap);
    }
    public void Layout(int width)
    {
      string full = FullText;
      if (string.IsNullOrEmpty(full)) { Text = ""; return; }
      int avail = Math.Max(24, width - Padding.Horizontal);
      TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
      if (TextRenderer.MeasureText(full, Font, new Size(4096, 4096), flags).Width <= avail)
      { Text = full; return; }
      int p = full.IndexOf('（');
      if (p > 0 && full.EndsWith("）"))
      { Text = full.Substring(0, p).TrimEnd() + "\n" + full.Substring(p); return; }
      int sl = full.IndexOf('/');
      if (sl > 0 && sl < full.Length - 1)
      { Text = full.Substring(0, sl).TrimEnd() + "/\n" + full.Substring(sl + 1).TrimStart(); return; }
      Text = full;
    }
  }

  // 分组管理对话框：列表选中分组 → 重命名 / 删除，作用于该组全部预设
  // 字段顺序对话框：生产/开封两组字段各自上移/下移排序
  internal class FieldOrderForm : Form
  {
    private ListBox lstProd, lstOpen;
    public string OrderProd { get { return KeysOf(lstProd); } }
    public string OrderOpen { get { return KeysOf(lstOpen); } }
    // 键表与名称表直接取自打印引擎，避免两处重复维护
    private static string[] Keys(bool open) { return LabelBuilder.OrderKeys(open); }
    private static string[] Names(bool open) { return LabelBuilder.OrderNames(open); }

    public FieldOrderForm(string cfgProd, string cfgOpen)
    {
      Text = "字段顺序";
      StartPosition = FormStartPosition.CenterParent;
      FormBorderStyle = FormBorderStyle.FixedDialog;
      MaximizeBox = false; MinimizeBox = false;
      // DPI-aware 进程 + 关闭自动缩放：控件保持设计像素，125% 下不整窗放大（同 MainForm）
      AutoScaleMode = AutoScaleMode.None;
      Font = new Font("Microsoft YaHei UI", 9F);
      // 窗口放大利用底部空白：此前 560×320 列表区只有 ~180px 高（生产 5 项、开封 7 项
      // 要滚动才能看全）；加高加宽后两侧列表一屏看全，↑↓ 调整更从容
      ClientSize = new Size(620, 460);

      Label tip = new Label { Dock = DockStyle.Top, Height = 26, ForeColor = Color.DimGray,
        Text = "选中字段后用 ↑ / ↓ 调整打印顺序；标签行按此顺序从上到下输出。" };

      TableLayoutPanel t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(10) };
      t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
      t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
      t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

      lstProd = BuildList(InitialKeys(cfgProd, Keys(false)), false);
      lstOpen = BuildList(InitialKeys(cfgOpen, Keys(true)), true);
      GroupBox g1 = WrapGroup("生产标签", lstProd, false);
      GroupBox g2 = WrapGroup("开封标签", lstOpen, true);
      t.Controls.Add(g1, 0, 0);
      t.Controls.Add(g2, 1, 0);

      FlowLayoutPanel bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(10, 6, 10, 10) };
      Button cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Width = 90, Height = 30 };
      Button ok = new Button { Text = "保存", Width = 90, Height = 30, Margin = new Padding(8, 3, 0, 3) };
      ok.Click += delegate { DialogResult = DialogResult.OK; };
      bar.Controls.Add(cancel);
      bar.Controls.Add(ok);
      CancelButton = cancel;
      AcceptButton = ok;

      Controls.Add(t);
      Controls.Add(tip);
      Controls.Add(bar);
      Theme.Apply(this);
    }

    private ListBox BuildList(string[] keys, bool open)
    {
      ListBox lb = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, ItemHeight = 20 };
      string[] names = Names(open);
      foreach (string k in keys)
      {
        int idx = Array.IndexOf(Keys(open), k);
        lb.Items.Add(new OrderItem(k, idx >= 0 ? names[idx] : k));
      }
      return lb;
    }

    private static string[] InitialKeys(string cfg, string[] defKeys)
    {
      List<string> keys = new List<string>(defKeys);
      if (!string.IsNullOrEmpty(cfg))
      {
        List<string> outK = new List<string>();
        foreach (string raw in cfg.Split(','))
        {
          string k = raw == null ? "" : raw.Trim();
          if (Array.IndexOf(defKeys, k) >= 0 && outK.IndexOf(k) < 0) outK.Add(k);
        }
        foreach (string k in keys) if (outK.IndexOf(k) < 0) outK.Add(k);
        return outK.ToArray();
      }
      return keys.ToArray();
    }

    private GroupBox WrapGroup(string title, ListBox lb, bool open)
    {
      GroupBox g = new GroupBox { Text = title, Dock = DockStyle.Fill, Padding = new Padding(8) };
      TableLayoutPanel t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3 };
      t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
      t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 56));
      t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
      t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
      t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
      lb.Margin = new Padding(0, 0, 6, 0);
      t.Controls.Add(lb, 0, 0);
      t.SetRowSpan(lb, 3);
      Button up = new Button { Text = "↑", Width = 48, Height = 26, Margin = new Padding(0, 2, 0, 2) };
      Button down = new Button { Text = "↓", Width = 48, Height = 26, Margin = new Padding(0, 2, 0, 2) };
      Button reset = new Button { Text = "默认", Width = 48, Height = 26, Margin = new Padding(0, 2, 0, 2) };
      up.Click += delegate { MoveItem(lb, -1); };
      down.Click += delegate { MoveItem(lb, 1); };
      reset.Click += delegate { ResetList(lb, open); };
      t.Controls.Add(up, 1, 1);
      t.Controls.Add(down, 1, 2);
      t.Controls.Add(reset, 1, 0);
      g.Controls.Add(t);
      return g;
    }

    private void MoveItem(ListBox lb, int delta)
    {
      int i = lb.SelectedIndex;
      if (i < 0) return;
      int j = i + delta;
      if (j < 0 || j >= lb.Items.Count) return;
      object item = lb.Items[i];
      // BeginUpdate/EndUpdate：RemoveAt + Insert 若各自重绘一次，↑↓ 调序会闪一下旧列表
      lb.BeginUpdate();
      try
      {
        lb.Items.RemoveAt(i);
        lb.Items.Insert(j, item);
        lb.SelectedIndex = j;
      }
      finally { lb.EndUpdate(); }
      lb.Invalidate();
      lb.Update();
    }

    private void ResetList(ListBox lb, bool open)
    {
      string[] defKeys = Keys(open);
      string[] names = Names(open);
      lb.Items.Clear();
      foreach (string k in defKeys)
        lb.Items.Add(new OrderItem(k, names[Array.IndexOf(defKeys, k)]));
    }

    private static string KeysOf(ListBox lb)
    {
      List<string> keys = new List<string>();
      foreach (object it in lb.Items)
      {
        OrderItem o = it as OrderItem;
        if (o != null) keys.Add(o.key);
      }
      return string.Join(",", keys.ToArray());
    }

    private class OrderItem
    {
      public readonly string key, name;
      public OrderItem(string key, string name) { this.key = key; this.name = name; }
      public override string ToString() { return name; }
    }
  }

  internal class GroupManageForm : Form
  {
    private ListBox lst;                 // 左栏：全部预设 / 未分组 / 各分组
    private DataGridView grid;           // 右栏：当前分组下的预设（勾选批量移动）
    private ComboBox cmbTarget;          // 批量移动目标分组
    private List<string> groups;
    private List<Preset> presets;
    private Action<string, string> apply;
    private Action markChanged;
    private const string AllKey = "全部预设";
    private const string NoneKey = "未分组";

    public static bool Ask(IWin32Window owner, List<string> groups, List<Preset> presets,
      Action<string, string> apply)
    {
      bool changed = false;
      using (GroupManageForm f = new GroupManageForm(groups, presets, apply, delegate { changed = true; }))
      {
        f.ShowDialog(owner);
      }
      return changed;
    }

    private GroupManageForm(List<string> groupNames, List<Preset> allPresets,
      Action<string, string> applyFn, Action markChanged)
    {
      groups = groupNames; presets = allPresets; apply = applyFn; this.markChanged = markChanged;
      Text = "分组管理";
      StartPosition = FormStartPosition.CenterParent;
      FormBorderStyle = FormBorderStyle.FixedDialog;
      MaximizeBox = false; MinimizeBox = false;
      Font = new Font("Microsoft YaHei UI", 9F);
      // DPI-aware 进程 + 关闭自动缩放：控件保持设计像素，125% 下不整窗放大（同 MainForm）
      AutoScaleMode = AutoScaleMode.None;
      ClientSize = new Size(860, 560);
      MinimumSize = new Size(760, 480);

      Label hint = new Label
      {
        Text = "左栏选分组 → 右栏显示该组标签；勾选多个标签可批量移到目标分组。分组本身可新增/重命名/删除。",
        ForeColor = Color.DimGray,
        Dock = DockStyle.Top,
        Height = 40,
        Padding = new Padding(10, 8, 10, 0)
      };

      // ---- 左栏：分组列表 ----
      lst = new ListBox();
      lst.Dock = DockStyle.Fill;
      lst.IntegralHeight = false;
      lst.Items.Add(AllKey);
      lst.Items.Add(NoneKey);
      foreach (string g in groups) lst.Items.Add(g);
      lst.SelectedIndex = 0;

      // ---- 右栏：当前分组下的预设（勾选批量移动）----
      grid = new DataGridView();
      grid.Dock = DockStyle.Fill;
      grid.AutoGenerateColumns = false;
      grid.AllowUserToAddRows = false;
      grid.AllowUserToDeleteRows = false;
      grid.RowHeadersVisible = false;
      grid.AllowUserToResizeRows = false;
      grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
      grid.RowTemplate.Height = 26;
      grid.BackgroundColor = Color.White;
      grid.BorderStyle = BorderStyle.FixedSingle;
      grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
      grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Sel", HeaderText = "选", Width = 36 });
      grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "PName", HeaderText = "标签名称", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, ReadOnly = true });
      grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "PType", HeaderText = "类型", Width = 60, ReadOnly = true });
      grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "PGroup", HeaderText = "当前分组", Width = 110, ReadOnly = true });
      Label capGrid = new Label
      {
        Text = "组内标签（勾选后点「移到分组」批量调整）",
        Dock = DockStyle.Top, Height = 26, ForeColor = Color.DimGray, Padding = new Padding(4, 6, 0, 0)
      };
      Panel rightHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(4) };
      rightHost.Controls.Add(grid);
      rightHost.Controls.Add(capGrid);

      SplitContainer sc = new SplitContainer
      {
        Dock = DockStyle.Fill, Orientation = Orientation.Vertical, SplitterWidth = 6
      };
      sc.Panel1.Controls.Add(lst);
      sc.Panel2.Controls.Add(rightHost);
      this.Load += delegate
      {
        sc.SplitterDistance = 240;
        sc.Panel1MinSize = 160;
        sc.Panel2MinSize = 360;
      };

      // ---- 批量操作栏（右栏底部）----
      FlowLayoutPanel batchBar = new FlowLayoutPanel
      {
        Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.LeftToRight,
        WrapContents = false, Padding = new Padding(6, 6, 6, 6)
      };
      Button btnAll = new Button { Text = "全选", Width = 64, Height = 30, Margin = new Padding(0, 0, 6, 0) };
      Button btnNone = new Button { Text = "全不选", Width = 68, Height = 30, Margin = new Padding(0, 0, 6, 0) };
      cmbTarget = new WheelCombo { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150, Margin = new Padding(0, 2, 6, 0) };
      Button btnMove = new Button { Text = "移到分组", Width = 92, Height = 30, Margin = new Padding(0, 0, 6, 0) };
      btnAll.Click += delegate { SetAllCheck(true); };
      btnNone.Click += delegate { SetAllCheck(false); };
      btnMove.Click += delegate { MoveChecked(); };
      batchBar.Controls.Add(btnAll);
      batchBar.Controls.Add(btnNone);
      batchBar.Controls.Add(cmbTarget);
      batchBar.Controls.Add(btnMove);
      rightHost.Controls.Add(batchBar);

      // ---- 分组操作栏（窗体底部）----
      FlowLayoutPanel bar = new FlowLayoutPanel();
      bar.Dock = DockStyle.Bottom;
      bar.FlowDirection = FlowDirection.LeftToRight;
      bar.Padding = new Padding(10, 8, 10, 10);
      TextBox txtNew = new TextBox { Width = 130, Margin = new Padding(3, 7, 0, 3) };
      Button btnAdd = new Button { Text = "新增分组", Width = 80, Height = 30, Margin = new Padding(8, 3, 0, 3) };
      Button btnRename = new Button { Text = "重命名", Width = 80, Height = 30, Margin = new Padding(8, 3, 0, 3) };
      Button btnDel = new Button { Text = "删除分组", Width = 80, Height = 30, Margin = new Padding(8, 3, 0, 3) };
      Button btnClose = new Button { Text = "关闭", Width = 80, Height = 30, Margin = new Padding(8, 3, 0, 3), DialogResult = DialogResult.Cancel };

      btnAdd.Click += delegate
      {
        string nn = txtNew.Text.Trim();
        if (nn.Length == 0) { MessageBox.Show(this, "请填写分组名称。", "分组管理"); return; }
        if (nn == AllKey || nn == NoneKey) { MessageBox.Show(this, "分组名不能与系统项重名。", "分组管理"); return; }
        if (groups.IndexOf(nn) >= 0) { MessageBox.Show(this, "分组「" + nn + "」已存在。", "分组管理"); return; }
        groups.Add(nn);
        lst.Items.Add(nn);
        txtNew.Text = "";
        RebuildTargets(nn);
        markChanged();
      };
      btnRename.Click += delegate
      {
        string old = SelectedGroup();
        if (old == null) { MessageBox.Show(this, "请先在左栏选中一个分组。", "分组管理"); return; }
        string nn = PromptInput(this, "把分组「" + old + "」重命名为：", old);
        if (nn == null || nn.Trim().Length == 0 || nn.Trim() == old) return;
        nn = nn.Trim();
        if (nn == AllKey || nn == NoneKey) { MessageBox.Show(this, "分组名不能与系统项重名。", "分组管理"); return; }
        if (groups.IndexOf(nn) >= 0) { MessageBox.Show(this, "分组「" + nn + "」已存在。", "分组管理"); return; }
        apply(old, nn);
        groups[lst.SelectedIndex - 2] = nn;
        lst.Items[lst.SelectedIndex] = nn;
        RebuildTargets(null);
        RefreshGrid();
        markChanged();
      };
      btnDel.Click += delegate
      {
        string old = SelectedGroup();
        if (old == null) { MessageBox.Show(this, "请先在左栏选中一个分组。", "分组管理"); return; }
        if (MessageBox.Show(this, "删除分组「" + old + "」？\n该组标签会移到「未分组」，标签本身不删除。",
          "确认删除", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        apply(old, "");
        groups.RemoveAt(lst.SelectedIndex - 2);
        lst.Items.RemoveAt(lst.SelectedIndex);
        lst.SelectedIndex = 1;   // 切到未分组
        RebuildTargets(null);
        RefreshGrid();
        markChanged();
      };
      lst.SelectedIndexChanged += delegate { RefreshGrid(); };

      bar.Controls.Add(txtNew);
      bar.Controls.Add(btnAdd);
      bar.Controls.Add(btnRename);
      bar.Controls.Add(btnDel);
      bar.Controls.Add(btnClose);
      CancelButton = btnClose;

      Controls.Add(sc);
      Controls.Add(hint);
      Controls.Add(bar);
      RebuildTargets(null);
      RefreshGrid();
      Theme.Apply(this);
    }

    // 左栏选中项对应的真实分组名；系统项（全部/未分组）返回 null
    private string SelectedGroup()
    {
      int i = lst.SelectedIndex;
      if (i < 2) return null;
      return groups[i - 2];
    }

    // 重建「移到分组」下拉项：未分组 + 各分组，尽量保持选中
    private void RebuildTargets(string keep)
    {
      string cur = keep != null ? keep : (cmbTarget.SelectedIndex >= 0 && cmbTarget.SelectedIndex < cmbTarget.Items.Count
        ? (string)cmbTarget.Items[cmbTarget.SelectedIndex] : null);
      cmbTarget.Items.Clear();
      cmbTarget.Items.Add(NoneKey);
      foreach (string g in groups) cmbTarget.Items.Add(g);
      int idx = cur == null ? -1 : cmbTarget.Items.IndexOf(cur);
      cmbTarget.SelectedIndex = idx >= 0 ? idx : 0;
    }

    // 按左栏选中项刷新右栏标签列表
    private List<Preset> visible = new List<Preset>();
    private void RefreshGrid()
    {
      int i = lst.SelectedIndex;
      string filter = i == 1 ? "" : (i >= 2 ? groups[i - 2] : null);   // null=全部
      visible.Clear();
      foreach (Preset p in presets)
      {
        string pg = p.group == null ? "" : p.group;
        if (filter != null && pg != filter) continue;
        visible.Add(p);
      }
      grid.Rows.Clear();
      foreach (Preset p in visible)
      {
        string t = p.t == "open" ? "开封" : (p.t == "diy" ? "DIY" : "生产");
        grid.Rows.Add(new object[] { false, p.name, t, p.group == null ? "" : p.group });
      }
    }

    private void SetAllCheck(bool on)
    {
      for (int i = 0; i < grid.Rows.Count; i++)
        grid.Rows[i].Cells["Sel"].Value = on;
    }

    // 把勾选的标签批量移到目标分组
    private void MoveChecked()
    {
      if (cmbTarget.SelectedIndex < 0) { MessageBox.Show(this, "请先选择目标分组。", "分组管理"); return; }
      string target = (string)cmbTarget.Items[cmbTarget.SelectedIndex];
      if (target == NoneKey) target = "";
      List<Preset> moved = new List<Preset>();
      for (int i = 0; i < grid.Rows.Count && i < visible.Count; i++)
      {
        object v = grid.Rows[i].Cells["Sel"].Value;
        if (v != null && (bool)v) moved.Add(visible[i]);
      }
      if (moved.Count == 0) { MessageBox.Show(this, "请先勾选要移动的标签。", "分组管理"); return; }
      foreach (Preset p in moved) p.group = target;
      markChanged();
      RefreshGrid();
      StatusMoved(moved.Count, target == "" ? NoneKey : target);
    }

    private void StatusMoved(int n, string target)
    {
      MessageBox.Show(this, "已把 " + n + " 个标签移到「" + target + "」。", "分组管理");
    }

    // 轻量输入对话框（返回 null 表示取消）
    private static string PromptInput(IWin32Window owner, string prompt, string initial)
    {
      Form f = new Form();
      f.Text = "重命名分组";
      f.FormBorderStyle = FormBorderStyle.FixedDialog;
      f.StartPosition = FormStartPosition.CenterParent;
      f.MaximizeBox = false; f.MinimizeBox = false;
      f.ClientSize = new Size(320, 130);
      f.Font = new Font("Microsoft YaHei UI", 9F);
      Label l = new Label { Text = prompt, Dock = DockStyle.Top, Height = 32, Padding = new Padding(10, 8, 10, 0) };
      TextBox tb = new TextBox { Dock = DockStyle.Top, Text = initial, Margin = new Padding(10, 4, 10, 0) };
      FlowLayoutPanel p = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(10, 8, 10, 10) };
      Button ok = new Button { Text = "确定", Width = 76, Height = 28, DialogResult = DialogResult.OK };
      Button cancel = new Button { Text = "取消", Width = 76, Height = 28, Margin = new Padding(8, 0, 0, 0), DialogResult = DialogResult.Cancel };
      p.Controls.Add(ok);
      p.Controls.Add(cancel);
      f.Controls.Add(tb);
      f.Controls.Add(l);
      f.Controls.Add(p);
      f.AcceptButton = ok;
      f.CancelButton = cancel;
      using (f)
      {
        tb.SelectAll();
        if (f.ShowDialog(owner) != DialogResult.OK) return null;
        return tb.Text;
      }
    }
  }

  // 编辑清单：左栏=清单条目（− / 份数 / + / ×），右栏=预设库双击添加，已在清单中不可重复添加
  internal class ListEditForm : Form
  {
    private TextBox name;
    private TextBox presetSearch;              // 预设库搜索框（名称/全拼/首字母）
    private DataGridView grid;
    private ListBox lstPresets;
    private List<Preset> presets;
    private List<Preset> visiblePresets = new List<Preset>();  // 当前过滤结果，ListBox 索引按它取
    private List<ListItem> items = new List<ListItem>();
    private LabelList result;

    public static LabelList Ask(IWin32Window owner, LabelList l, List<Preset> presets)
    {
      using (ListEditForm f = new ListEditForm(l, presets))
      {
        if (f.ShowDialog(owner) != DialogResult.OK) return null;
        return f.result;
      }
    }

    private ListEditForm(LabelList l, List<Preset> presets)
    {
      this.presets = presets;
      Text = l == null ? "新建清单" : "编辑清单";
      try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location); }
      catch { }
      ClientSize = new Size(680, 480);
      MinimumSize = new Size(620, 430);
      // DPI-aware 进程 + 关闭自动缩放：控件保持设计像素，125% 下不整窗放大（同 MainForm）
      AutoScaleMode = AutoScaleMode.None;
      StartPosition = FormStartPosition.CenterParent;

      if (l != null)
        foreach (ListItem it in l.items) items.Add(new ListItem(it.name, it.qty, true));

      // 清单名称与输入框同一行，输入框定宽 280 不铺满整行（与新建标签弹窗品名行一致）
      TableLayoutPanel nameRow = new TableLayoutPanel {
        Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Margin = Padding.Empty, Padding = new Padding(8, 4, 8, 6), ColumnCount = 3, RowCount = 1
      };
      nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
      nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280));
      nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
      nameRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
      Label cap = new Label { Text = "清单名称", AutoSize = true, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 3, 8, 0) };
      name = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0, 1, 0, 0) };
      name.Text = l == null ? "" : l.name;
      nameRow.Controls.Add(cap, 0, 0);
      nameRow.Controls.Add(name, 1, 0);

      // ---- 左栏：清单条目 ----
      Label capL = new Label
      {
        Text = "清单条目（× 删除；改内容 = 删除后从右侧重新添加）",
        Dock = DockStyle.Top, Height = 24, Padding = new Padding(4, 6, 0, 0), ForeColor = Color.DimGray
      };
      grid = new DataGridView();
      grid.Dock = DockStyle.Fill;
      grid.AutoGenerateColumns = false;
      grid.AllowUserToAddRows = false;
      grid.AllowUserToDeleteRows = false;
      grid.RowHeadersVisible = false;
      // 行高固定：不允许鼠标拖动改变（用户明确不要这个功能），也不因内容自动撑高
      grid.AllowUserToResizeRows = false;
      grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
      grid.RowTemplate.Height = 24;
      grid.BackgroundColor = Color.White;
      grid.BorderStyle = BorderStyle.FixedSingle;
      grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
      grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "品名", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, ReadOnly = true });
      grid.Columns.Add(new DataGridViewButtonColumn { Name = "Minus", HeaderText = "−", Width = 30, FlatStyle = FlatStyle.Flat });
      grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Qty", HeaderText = "份数", Width = 52, ReadOnly = true });
      grid.Columns["Qty"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
      grid.Columns.Add(new DataGridViewButtonColumn { Name = "Plus", HeaderText = "+", Width = 30, FlatStyle = FlatStyle.Flat });
      grid.Columns.Add(new DataGridViewButtonColumn { Name = "Del", HeaderText = "×", Width = 32, FlatStyle = FlatStyle.Flat });
      Theme.StyleGridButtons(grid);
      grid.CellClick += delegate(object sender, DataGridViewCellEventArgs e)
      {
        if (e.RowIndex < 0 || e.RowIndex >= items.Count) return;
        string col = grid.Columns[e.ColumnIndex].Name;
        if (col == "Plus" || col == "Minus")
        {
          items[e.RowIndex].qty = Math.Max(1, Math.Min(99, items[e.RowIndex].qty + (col == "Plus" ? 1 : -1)));
          grid.Rows[e.RowIndex].Cells["Qty"].Value = items[e.RowIndex].qty;
        }
        else if (col == "Del")
        {
          items.RemoveAt(e.RowIndex);
          RefreshLeft(); RefreshRight();
        }
      };
      Panel leftHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(4) };
      leftHost.Controls.Add(grid);
      leftHost.Controls.Add(capL);

      // ---- 右栏：预设库 ----
      Label capR = new Label
      {
        Text = "预设库（双击或 Ctrl/Shift 多选后点「添加」加入左侧；搜索可按名称/拼音筛选）",
        Dock = DockStyle.Top, Height = 24, Padding = new Padding(4, 6, 0, 0), ForeColor = Color.DimGray
      };
      lstPresets = new ListBox();
      lstPresets.Dock = DockStyle.Fill;
      lstPresets.IntegralHeight = false;
      // 表格化：固定行高 + 交替底色 + 横竖分隔线 + 类型色条/徽标，替代原来的一列纯文本
      lstPresets.Font = new Font("Microsoft YaHei", 9f);
      lstPresets.DrawMode = DrawMode.OwnerDrawFixed;
      lstPresets.ItemHeight = 24;
      lstPresets.SelectionMode = SelectionMode.MultiExtended;   // 支持 Ctrl/Shift 多选后一次加入清单
      lstPresets.DrawItem += delegate(object s, DrawItemEventArgs e)
      {
        if (e.Index < 0 || e.Index >= lstPresets.Items.Count) return;
        Rectangle r = e.Bounds;
        bool sel = (e.State & DrawItemState.Selected) != DrawItemState.None;
        using (SolidBrush bg = new SolidBrush(sel ? Theme.AccentSoft : (e.Index % 2 == 0 ? Theme.Surface : Theme.Stripe)))
          e.Graphics.FillRectangle(bg, r);
        Preset p = e.Index < visiblePresets.Count ? visiblePresets[e.Index] : null;
        Color typeColor = p == null ? Theme.Muted :
          (p.t == "open" ? Color.FromArgb(217, 119, 6) : (p.t == "diy" ? Color.FromArgb(124, 58, 237) : Theme.Accent));
        string tag = p == null ? "" : (p.t == "open" ? "开封" : (p.t == "diy" ? "DIY" : "生产"));
        int typeW = PresetTypeColWidth(r.Height);
        int barW = Math.Max(2, (int)(3f * r.Height / 24f));
        using (SolidBrush typeBar = new SolidBrush(typeColor))
          e.Graphics.FillRectangle(typeBar, r.X, r.Y, barW, r.Height);
        using (Pen line = new Pen(Theme.GridLine))
        {
          e.Graphics.DrawLine(line, r.X, r.Bottom - 1, r.Right - 1, r.Bottom - 1);
          e.Graphics.DrawLine(line, r.X + typeW, r.Y, r.X + typeW, r.Bottom);
        }
        TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix |
                                TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
        using (Font fTag = new Font("Microsoft YaHei", 8.5f, FontStyle.Bold))
        using (Font fName = new Font("Microsoft YaHei", 9f))
        {
          TextRenderer.DrawText(e.Graphics, tag, fTag,
            new Rectangle(r.X + barW + 3, r.Y, typeW - barW - 6, r.Height), typeColor, flags);
          bool inList = p != null && InList(p.name);
          TextRenderer.DrawText(e.Graphics, Convert.ToString(lstPresets.Items[e.Index]), fName,
            new Rectangle(r.X + typeW + 7, r.Y, Math.Max(10, r.Width - typeW - 12), r.Height),
            inList ? Theme.Muted : Theme.Text, flags);
        }
        if (sel) e.DrawFocusRectangle();
      };
      lstPresets.DoubleClick += delegate { AddSelectedPresets(); };
      // 单击「添加」按钮与双击等价：支持 Ctrl/Shift 多选一次加入，且保持预设库原位置
      Button btnAddPreset = new Button { Text = "＋ 添加到清单（可多选）", Dock = DockStyle.Bottom, Height = 34 };
      new ToolTip().SetToolTip(btnAddPreset, "按住 Ctrl / Shift 在预设库中多选，单击一次全部加入；也可双击预设行");
      btnAddPreset.Click += delegate { AddSelectedPresets(); };
      // 表头：与行内类型列同宽（按行高比例），DPI 缩放下分隔线始终对齐
      Panel presetHead = new Panel { Dock = DockStyle.Top, Height = 24, BackColor = Theme.Header };
      Label hName = new Label
      {
        Text = "预设名称", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
        Padding = new Padding(6, 0, 0, 0), ForeColor = Theme.Muted, BackColor = Theme.Header,
        Font = new Font("Microsoft YaHei", 8.5f, FontStyle.Bold)
      };
      Label hType = new Label
      {
        Text = "类型", Dock = DockStyle.Left, Width = PresetTypeColWidth(presetHead.Height),
        TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.Muted, BackColor = Theme.Header,
        Font = new Font("Microsoft YaHei", 8.5f, FontStyle.Bold)
      };
      presetHead.Controls.Add(hName);
      presetHead.Controls.Add(hType);
      presetHead.Paint += delegate(object s, PaintEventArgs pe)
      {
        using (Pen pen = new Pen(Theme.Border))
        {
          pe.Graphics.DrawLine(pen, 0, presetHead.Height - 1, presetHead.Width, presetHead.Height - 1);
          int x = PresetTypeColWidth(presetHead.Height);
          pe.Graphics.DrawLine(pen, x, 0, x, presetHead.Height);
        }
      };
      // 预设库搜索框：Dock=Top 后添加者更靠上，所以插入顺序 lstPresets→presetHead→presetSearch→capR，
      // 视觉从上到下为 标题→搜索→表头→列表。
      presetSearch = new TextBox { Dock = DockStyle.Top, Height = 26, Margin = new Padding(0), ForeColor = Theme.Text };
      presetSearch.TextChanged += delegate { RefreshRight(true); };
      Panel rightHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(4) };
      rightHost.Controls.Add(btnAddPreset);
      rightHost.Controls.Add(lstPresets);
      rightHost.Controls.Add(presetHead);
      rightHost.Controls.Add(presetSearch);
      rightHost.Controls.Add(capR);

      SplitContainer sc = new SplitContainer
      {
        Dock = DockStyle.Fill,
        Orientation = Orientation.Vertical,
        SplitterWidth = 6
        // 注意：Panel1MinSize/Panel2MinSize 不能在这里设——控件初始宽度只有 150px、
        // SplitterDistance 默认 50px，先设 MinSize 会触发 .NET 内部挪分隔条而抛
        // InvalidOperationException（表现为“点编辑清单就弹错误”）。统一放到 Load 里设。
      };
      sc.Panel1.Controls.Add(leftHost);
      sc.Panel2.Controls.Add(rightHost);
      Load += delegate
      {
        sc.SplitterDistance = Math.Max(300, Math.Min(340, sc.Width - 260 - sc.SplitterWidth));
        sc.Panel1MinSize = 220;
        sc.Panel2MinSize = 200;
      };

      // ---- 底部按钮 ----
      FlowLayoutPanel bar = new FlowLayoutPanel
      {
        Dock = DockStyle.Bottom,
        Height = 44,
        FlowDirection = FlowDirection.RightToLeft,
        WrapContents = false,
        Padding = new Padding(0, 4, 4, 4)
      };
      Button cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Width = 80 };
      Button ok = new Button { Text = "保存", DialogResult = DialogResult.OK, Width = 80 };
      ok.Click += delegate
      {
        if (name.Text.Trim().Length == 0) { MessageBox.Show("请填写清单名称"); return; }
        result = new LabelList();
        result.id = l == null ? ("list_" + Guid.NewGuid().ToString("N").Substring(0, 10)) : l.id;
        result.name = name.Text.Trim();
        foreach (ListItem it in items)
          result.items.Add(new ListItem(it.name, Math.Max(1, Math.Min(99, it.qty)), true));
      };
      bar.Controls.Add(cancel);
      bar.Controls.Add(ok);

      Controls.Add(sc);
      Controls.Add(bar);
      Controls.Add(nameRow);
      AcceptButton = ok; CancelButton = cancel;

      RefreshLeft(); RefreshRight();
      Theme.Apply(this);
    }

    // 类型列宽按行高比例，保证表头与行内竖分隔线在 100%/125%/150% 缩放下都对齐
    private static int PresetTypeColWidth(float rowHeight)
    {
      return Math.Max(42, (int)(rowHeight * 2.2f));
    }

    private void RefreshLeft()
    {
      grid.Rows.Clear();
      foreach (ListItem it in items)
        grid.Rows.Add(new object[] { it.name, "−", it.qty, "+", "×" });
    }

    // 双击或点「添加」把所有选中预设一次加入左侧清单（支持 Ctrl/Shift 多选）；
    // 不改预设库选中项与滚动位置，自动跳过已在清单中的重名项
    private void AddSelectedPresets()
    {
      int[] idxs = new int[lstPresets.SelectedIndices.Count];
      lstPresets.SelectedIndices.CopyTo(idxs, 0);
      List<string> add = new List<string>();
      foreach (int i in idxs)
      {
        if (i < 0 || i >= visiblePresets.Count) continue;
        string pname = visiblePresets[i].name;
        if (InList(pname) || add.Contains(pname)) continue;
        add.Add(pname);
      }
      if (add.Count == 0) return;
      foreach (string pname in add) items.Add(new ListItem(pname, 1, true));
      RefreshLeft(); RefreshRight();
      // 自动选中最后加入的行，方便接着点份数（右侧预设库的选中位置由 RefreshRight 保持）
      if (grid.Rows.Count > 0) grid.CurrentCell = grid.Rows[grid.Rows.Count - 1].Cells["Name"];
    }

    private void RefreshRight() { RefreshRight(false); }

    private void RefreshRight(bool resetPosition)
    {
      // 按搜索框过滤（复用主界面同一套 WebLikeSearch：名称/全拼/首字母/字母子序列），
      // 结果同步进 visiblePresets，ListBox 的索引与它一一对应，绘制/双击都按它取。
      // 添加/删除清单条目后只刷新「（已在清单中）」标记，必须保留原选中项与 TopIndex，
      // 否则 Items.Clear() 会把选中与滚动重置到第一个（用户反馈的「双击添加后跳回第一个」）。
      int keepSel = resetPosition ? -1 : lstPresets.SelectedIndex;
      int keepTop = resetPosition ? 0 : lstPresets.TopIndex;
      string q = presetSearch == null ? "" : presetSearch.Text.Trim().ToLowerInvariant();
      visiblePresets.Clear();
      foreach (Preset p in presets)
        if (MainForm.WebLikeSearch(p, q)) visiblePresets.Add(p);
      lstPresets.BeginUpdate();
      lstPresets.Items.Clear();
      foreach (Preset p in visiblePresets)
        lstPresets.Items.Add(InList(p.name) ? p.name + "（已在清单中）" : p.name);
      if (keepSel >= visiblePresets.Count) keepSel = visiblePresets.Count - 1;
      lstPresets.EndUpdate();
      if (keepSel >= 0) lstPresets.SelectedIndex = keepSel;
      if (visiblePresets.Count > 0) lstPresets.TopIndex = Math.Max(0, Math.Min(keepTop, visiblePresets.Count - 1));
    }

    private bool InList(string pname)
    {
      foreach (ListItem it in items) if (it.name == pname) return true;
      return false;
    }
  }
}
