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

    // 编辑/删除按钮的统一开关（菜单入口在方法内另有守卫，双保险）
    private void ApplyLock()
    {
      foreach (Control c in editGated) c.Enabled = !editLocked;
      if (miUnlock != null)
        miUnlock.Text = editLocked ? "解锁编辑（当前已锁定）" : "锁定编辑";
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
      lstPresets.SelectedIndexChanged += delegate
      {
        if (updating || lstPresets.SelectedIndex < 0 || lstPresets.SelectedIndex >= visiblePresets.Count) return;
        Preset p = visiblePresets[lstPresets.SelectedIndex];
        if (p.id == d.activePresetId) return;
        // 先收集旧预设的编辑值，再切换，避免旧值写进新预设状态
        CollectEditor();
        d.activePresetId = p.id;
        if (p.t == "diy")
        {
          if (p.diyItems != null && p.diyItems.Count > 0)
          {
            // 真自由 DIY：预设自带条目 → 保持预设模式，预览/打印走 DIY 渲染
            d.mode = "preset";
          }
          else
          {
            // 空白 DIY：切到自由填写（DIY 行），从零开始
            d.mode = "free";
            d.draft.freeLayout = "diy";
            d.draft.diyRows.Clear();
            d.draft.diyTitle = p.name;
            d.draft.qty = Math.Max(1, Math.Min(99, p.qty));
          }
        }
        else
        {
          d.mode = "preset";
        }
        lastPresetId = "";
        BindEditor();
        RefreshPreview();
        Save();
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
        c.TextChanged += delegate
        {
          if (updating || mirrorSyncing) return;
          SyncMirrors();
          CollectEditor();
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
          RefreshPreview();
        };
      }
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
        if (mirrorTitle != null && mirrorTitle.Text != txtTitle.Text) mirrorTitle.Text = txtTitle.Text;
        if (mirrorStorage != null && mirrorStorage.Text != txtStorage.Text) mirrorStorage.Text = txtStorage.Text;
        if (mirrorBy != null && mirrorBy.Text != txtBy.Text) mirrorBy.Text = txtBy.Text;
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
      TableLayoutPanel stack = panelPreset.Parent as TableLayoutPanel;
      Control content = stack == null ? null : stack.Parent;
      if (content != null) content.SuspendLayout();
      if (stack != null) stack.SuspendLayout();
      try
      {
        panelPreset.Visible = d.mode != "free";
        panelFree.Visible = d.mode == "free";
        UpdatePresetFieldVisibility(LabelBuilder.FindPreset(d, d.activePresetId));
      }
      finally
      {
        if (stack != null) stack.ResumeLayout(false);
        if (content != null) content.ResumeLayout(false);
      }
      if (content != null)
      {
        content.PerformLayout();
        content.Invalidate(true);
        content.Update();
      }
      updating = prev;
      RefreshPreview();
      Save();
    }

    private void ApplyFreeLayout()
    {
      panelClassic.Visible = d.draft.freeLayout != "diy";
      panelDiy.Visible = d.draft.freeLayout == "diy";
      RefreshDiyGrid();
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
      v.title = p.name;
      v.prodDate = today;
      v.shelf = shelfText;
      v.expiry = DateUtil.AddSpan(today, p.shelf, p.unit);
      v.storage = p.storage;
      v.by = p.by;
      v.openDate = today;
      v.openShelf = shelfText;
      v.openExpiry = DateUtil.AddSpan(today, p.shelf, p.unit);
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
      v.title = p.name; v.prodDate = today; v.shelf = shelfText;
      v.expiry = DateUtil.AddSpan(today, p.shelf, p.unit);
      v.storage = p.storage; v.by = p.by;
      v.openDate = today; v.openShelf = shelfText;
      v.openExpiry = DateUtil.AddSpan(today, p.shelf, p.unit);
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
      int headY = e.Bounds.Y + Math.Max(1, (int)(2 * s));
      int headH = e.Bounds.Height / 2 - Math.Max(1, (int)(2 * s));
      int infoY = e.Bounds.Y + e.Bounds.Height / 2;
      int infoH = e.Bounds.Height / 2 - Math.Max(1, (int)(3 * s));
      using (Font fTag = new Font("Microsoft YaHei UI", 8f, FontStyle.Bold))
      using (Font fHead = new Font("Microsoft YaHei", 9f, FontStyle.Bold))
      using (Font fInfo = new Font("Microsoft YaHei", 8.5f))
      {
        // 按实际字体测量标签宽度：写死 32*s 在 125% DPI 下装不下「生产 / 开封 / DIY」，
        // 实测只剩首字+省略号（Win7 截图反馈）。下面按真实渲染宽度 + 余量分配，随 DPI 自适应。
        int tagW = TextRenderer.MeasureText(tag, fTag, new Size(int.MaxValue, headH), flags).Width
                   + Math.Max(6, (int)(10 * s));
        if (tagW > e.Bounds.Width / 2) tagW = e.Bounds.Width / 2;   // 极窄栏兜底，保证品名还有空间
        TextRenderer.DrawText(e.Graphics, tag, fTag,
          new Rectangle(e.Bounds.X + pad, headY, tagW, headH), typeColor, flags);
        TextRenderer.DrawText(e.Graphics, head, fHead,
          new Rectangle(e.Bounds.X + pad + tagW + Math.Max(2, (int)(4 * s)), headY,
                        Math.Max(10, e.Bounds.Width - pad * 2 - tagW), headH), sel ? Theme.Accent : Theme.Text, flags);
        TextRenderer.DrawText(e.Graphics, info, fInfo,
          new Rectangle(e.Bounds.X + pad, infoY, e.Bounds.Width - pad * 2, infoH), Theme.Muted, flags);
      }
      if (sel) e.DrawFocusRectangle();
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
      if (dgvDiy == null) return;
      bool prevUpdating = updating;
      updating = true;
      dgvDiy.SuspendLayout();
      dgvDiy.Rows.Clear();
      foreach (DiyRow r in d.draft.diyRows)
        dgvDiy.Rows.Add(new object[] { r.kind, r.label, r.value, r.right,
          r.mm > 0 ? (object)r.mm.ToString("0.0") : "", r.align, r.bold, r.show, r.id });
      dgvDiy.ResumeLayout(false);
      updating = prevUpdating;
    }

    private void CollectDiy()
    {
      if (dgvDiy == null || updating) return;
      List<DiyRow> rows = new List<DiyRow>();
      foreach (DataGridViewRow row in dgvDiy.Rows)
      {
        if (row.IsNewRow) continue;
        DiyRow r = new DiyRow();
        r.id = Convert.ToString(row.Cells["Id"].Value);
        if (string.IsNullOrEmpty(r.id)) r.id = "dr_" + Guid.NewGuid().ToString("N").Substring(0, 8);
        r.kind = Convert.ToString(row.Cells["Kind"].Value) == "para" ? "para" : "row";
        r.label = Convert.ToString(row.Cells["Label"].Value);
        r.value = Convert.ToString(row.Cells["Value"].Value);
        r.right = Convert.ToString(row.Cells["Right"].Value);
        double mm;
        double.TryParse(Convert.ToString(row.Cells["Mm"].Value), out mm);
        r.mm = mm;
        r.bold = Convert.ToBoolean(row.Cells["Bold"].Value);
        r.show = row.Cells["Show"].Value is bool ? (bool)row.Cells["Show"].Value : true;
        r.align = row.Cells["Align"].Value is int ? (int)row.Cells["Align"].Value : 0;
        rows.Add(r);
      }
      d.draft.diyRows = rows;
    }

    // 对齐下拉的数据源（跟随=左 / 居中 / 右）
    private static DataTable AlignTable()
    {
      DataTable t = new DataTable();
      t.Columns.Add("cn", typeof(string));
      t.Columns.Add("val", typeof(int));
      t.Rows.Add("左", 0);
      t.Rows.Add("居中", 1);
      t.Rows.Add("右", 2);
      return t;
    }

    // 往指定网格行「内容」末尾插入日期代号（{today}/{today+N}），打印时解析为实际日期。
    // 用户场景：段落里先打「今天是」，点＋选「今天」→ 内容变成「今天是{today}」
    private void InsertDiyTokenMenu(DataGridView grid, int rowIndex)
    {
      grid.EndEdit();
      ContextMenuStrip m = new ContextMenuStrip();
      string[] items = { "今天  {today}", "明天  {today+1}", "后天  {today+2}", "7天后  {today+7}", "30天后  {today+30}" };
      string[] tokens = { "{today}", "{today+1}", "{today+2}", "{today+7}", "{today+30}" };
      for (int i = 0; i < items.Length; i++)
      {
        string tk = tokens[i];
        m.Items.Add(items[i], null, delegate
        {
          object cur = grid.Rows[rowIndex].Cells["Value"].Value;
          string txt = cur == null ? "" : cur.ToString();
          grid.Rows[rowIndex].Cells["Value"].Value = txt + tk;
          CollectDiy(); RefreshPreview(); Save();
        });
      }
      m.Show(Cursor.Position);   // 在「＋」按钮点击处弹出（单元格矩形坐标转换繁琐，鼠标位置最直观）
    }

    // 添加一条日期条目：label 前缀 + {today}/{today+N} 代号
    private void AddDiyTokenRow(string labelPrefix, string token)
    {
      CollectDiy();
      DiyRow r = new DiyRow();
      r.id = "dr_" + Guid.NewGuid().ToString("N").Substring(0, 8);
      r.kind = "row";
      r.label = labelPrefix;
      r.value = token;
      d.draft.diyRows.Add(r);
      RefreshDiyGrid(); RefreshPreview(); Save();
    }

    private void AddDiyRow(bool para)
    {
      CollectDiy();
      DiyRow r = new DiyRow();
      r.id = "dr_" + Guid.NewGuid().ToString("N").Substring(0, 8);
      r.kind = para ? "para" : "row";
      d.draft.diyRows.Add(r);
      RefreshDiyGrid(); RefreshPreview(); Save();
    }

    private void MoveDiy(int delta)
    {
      if (dgvDiy.CurrentRow == null || dgvDiy.CurrentRow.Index < 0) return;
      MoveDiyAt(dgvDiy.CurrentRow.Index, delta);
    }

    private void MoveDiyAt(int i, int delta)
    {
      dgvDiy.EndEdit();
      CollectDiy();
      int j = i + delta;
      if (i < 0 || j < 0 || i >= d.draft.diyRows.Count || j >= d.draft.diyRows.Count) return;
      DiyRow r = d.draft.diyRows[i];
      d.draft.diyRows.RemoveAt(i);
      d.draft.diyRows.Insert(j, r);
      RefreshDiyGrid();
      if (j < dgvDiy.Rows.Count) dgvDiy.CurrentCell = dgvDiy.Rows[j].Cells["Label"];
      RefreshPreview(); Save();
    }

    private void DeleteDiy()
    {
      if (dgvDiy.CurrentRow == null || dgvDiy.CurrentRow.Index < 0) return;
      int i = dgvDiy.CurrentRow.Index;
      CollectDiy();
      if (i >= d.draft.diyRows.Count) return;
      d.draft.diyRows.RemoveAt(i);
      RefreshDiyGrid(); RefreshPreview(); Save();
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
      picPreview.Image = GdiEngine.RenderPreview(d.layout, sheetJobs, renderPpm);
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

    private void ShowDotPreview()
    {
      CollectEditorSilent();
      LabelJob job = d.queue.Count > 0 ? Rebuild(d.queue[0]) : null;
      if (job == null) job = LabelBuilder.BuildCurrent(d);
      try
      {
        Bitmap bmp = GdiEngine.RenderDotPreview(job, d.layout.dotThreshold);
        using (Form f = new Form())
        {
          f.Text = "203dpi 点阵预览 · " + bmp.Width + "×" + bmp.Height +
            " 点 · 阈值 " + d.layout.dotThreshold.ToString("0") + "%";
          f.StartPosition = FormStartPosition.CenterParent;
          f.Size = new Size(720, 620);
          PictureBox pic = new PictureBox();
          pic.Dock = DockStyle.Fill; pic.SizeMode = PictureBoxSizeMode.Zoom;
          pic.Image = bmp; pic.BackColor = Color.White;
          f.Controls.Add(pic);
          Button close = new Button { Text = "关闭", Dock = DockStyle.Bottom, Height = 32 };
          close.Click += delegate { f.Close(); };
          f.Controls.Add(close);
          f.ShowDialog(this);
        }
        bmp.Dispose();
      }
      catch (Exception ex)
      {
        MessageBox.Show("生成点阵预览失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
        string lb = r.label == null ? "" : r.label.Trim();
        string vl = r.value == null ? "" : r.value.Trim();
        string tl = r.right == null ? "" : r.right.Trim();
        if (lb.Length > 0 || vl.Length > 0 || tl.Length > 0) return true;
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

    private void PrintAll()
    {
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
      Preset p = PresetEditForm.AskNew(this, t, AllGroups(), out ordProd, out ordOpen);
      if (p == null) return;
      ApplyDialogFieldOrder(ordProd, ordOpen);
      if (LabelBuilder.FindPresetByName(d, p.name) != null)
      { MessageBox.Show("已有同名预设", "提示"); return; }
      if (string.IsNullOrEmpty(p.id)) p.id = "p" + Guid.NewGuid().ToString("N").Substring(0, 10);
      d.presets.Add(p);
      d.activePresetId = p.id;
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

    private void EditPreset()
    {
      if (!EnsureUnlocked()) return;
      Preset p = LabelBuilder.FindPreset(d, d.activePresetId);
      if (p == null) { MessageBox.Show("请先选择预设", "提示"); return; }
      string ordProd, ordOpen;
      Preset edited = PresetEditForm.Ask(this, p, AllGroups(), out ordProd, out ordOpen);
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
      p.diyVert = edited.diyVert;
      p.diyBold = edited.diyBold;
      p.diyMm = edited.diyMm;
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
      if (MessageBox.Show("恢复内置 42 个预设？自定义或导入的预设会被移除，清单库恢复为「日常清单」。\n该操作不可恢复。",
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
      try { DataStore.Save(d); statusPath.Text = "数据：" + DataStore.DataPath; }
      catch (Exception ex) { Status("保存失败：" + ex.Message); }
    }

    private void Status(string s) { statusText.Text = s; }

    private void ExportData()
    {
      SaveFileDialog sfd = new SaveFileDialog();
      sfd.Filter = "JSON 备份|*.json";
      sfd.FileName = "XingYeJiLabel-backup-" + DateTime.Now.ToString("yyyyMMdd") + ".json";
      if (sfd.ShowDialog(this) != DialogResult.OK) return;
      try { File.WriteAllText(sfd.FileName, DataStore.Export(d)); Status("备份已导出：" + sfd.FileName); }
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
        if (MessageBox.Show("从备份恢复会覆盖当前预设、清单、排版和队列，确定吗？", "确认",
          MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        d = loaded;
        lastPresetId = "";
        BindAll(); RefreshPreview(); Save();
        Status("已从备份恢复：" + ofd.FileName);
      }
      catch (Exception ex) { MessageBox.Show("恢复失败：" + ex.Message, "错误"); }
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
    // DIY 真自由条目编辑器
    private DataGridView diyGrid;
    private CheckBox chkDiyCenter, chkDiyVert, chkDiyBold;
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
    private bool diyBusy;   // 值格联动重算的防递归标志
    public Preset Value { get { return result; } }
    private Preset result;

    public static Preset Ask(IWin32Window owner, Preset p, List<string> groupNames)
    {
      string ordProd, ordOpen;
      return Ask(owner, p, groupNames, out ordProd, out ordOpen);
    }

    // orderProd/orderOpen：用户在弹窗里用 ↑↓ 调过字段顺序时返回新顺序，没调过为 null
    public static Preset Ask(IWin32Window owner, Preset p, List<string> groupNames,
      out string orderProd, out string orderOpen)
    {
      orderProd = null; orderOpen = null;
      using (PresetEditForm f = new PresetEditForm(p, groupNames))
      {
        DialogResult dr = f.ShowDialog(owner);
        orderProd = f.OrderProdOut;
        orderOpen = f.OrderOpenOut;
        if (dr != DialogResult.OK) return null;
        return f.Value;
      }
    }

    // 二级菜单「新增」入口：固定类型的专属新增界面（隐藏类型切换行、窗口按类型适配大小）
    public static Preset AskNew(IWin32Window owner, string fixedType, List<string> groupNames,
      out string orderProd, out string orderOpen)
    {
      orderProd = null; orderOpen = null;
      using (PresetEditForm f = new PresetEditForm(null, groupNames, fixedType))
      {
        DialogResult dr = f.ShowDialog(owner);
        orderProd = f.OrderProdOut;
        orderOpen = f.OrderOpenOut;
        if (dr != DialogResult.OK) return null;
        return f.Value;
      }
    }

    private PresetEditForm(Preset p, List<string> groupNames)
      : this(p, groupNames, null) { }

    // fixedType：二级菜单「新增」专用——固定标签类型、隐藏类型切换行、窗口按类型适配大小
    private PresetEditForm(Preset p, List<string> groupNames, string fixedType)
    {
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
      int w = 720, h = 640;   // 条目网格的「值」列是 Fill 模式，窗口加宽它跟着加宽
      if (fixedType == "diy") { w = 700; h = 540; }
      else if (fixedType == "open") { w = 560; h = 660; }
      else if (fixedType == "prod") { w = 520; h = 580; }
      else if (p != null) w = p.t == "open" ? 560 : (p.t == "diy" ? 700 : 520);
      MinimumSize = new Size(700, 300);   // 高度不设下限：开封等行数少的类型按内容自适应（560 下限曾把 10 行内容撑出 ~120px 底部空白）
      if (w < 700) MinimumSize = new Size(520, 300);   // 窄窗（prod/open，新增与编辑同宽）不被 700 宽下限撑回；520 下限供编辑态切换类型再变窄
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
      // 二级菜单新增：类型已由菜单选定，隐藏切换行——该表单即此类型的专属新增界面
      if (fixedType != null) { typeRowLbl.Visible = false; type.Visible = false; }
      nameLbl = AddRow(t, r++, "品名", name);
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
      TableLayoutPanel diyEditor = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0), ColumnCount = 1 };
      diyEditor.SuspendLayout();   // 嵌套表构造期同样挂起，理由同主表
      Label diyTip = new Label { Dock = DockStyle.Top, Height = 36, ForeColor = Color.DimGray, AutoEllipsis = true,
        Text = "行 = 字段名：值＋行尾文字；段落 = 整行自由文字；↑↓ 排序，× 删除\n日期行双击值选日期；保质期双击改数字＋单位；储存方式下拉选；到期日期自动计算" };
      diyGrid = new DataGridView();
      // Dock=Fill + 所在 TLP 行为 Absolute：TLP 不再反复测量网格的 preferred size
      //（DataGridView 的测量要把全部行列尺寸算一遍，是 WinForms 里最贵的布局操作之一；
      // 高度由 UpdateDiyGridHeight 手动管理，绝对行完全等价且布局成本从 O(次数×全网格) 降为 O(1)）
      diyGrid.Dock = DockStyle.Fill;
      diyGrid.Height = 132;
      diyGrid.BackgroundColor = Color.White;
      diyGrid.BorderStyle = BorderStyle.FixedSingle;
      diyGrid.AllowUserToAddRows = false;
      diyGrid.AllowUserToResizeRows = false;
      diyGrid.RowHeadersVisible = false;
      // 显示表头与按钮文字，让「↑↓ 排序、× 删除」一眼可见（此前按钮列无文字，被当成空白格子）
      diyGrid.ColumnHeadersVisible = true;
      diyGrid.RowTemplate.Height = 26;
      diyGrid.SelectionMode = DataGridViewSelectionMode.CellSelect;
      // 单击即进入编辑（默认要先点一下选中、再点一下才能输入，太啰嗦）；
      // 复选框列单击即勾选，按钮列（↑↓×）不受影响
      diyGrid.EditMode = DataGridViewEditMode.EditOnEnter;
      diyGrid.Columns.Add("lb", "字段名");
      diyGrid.Columns[0].Width = 72;
      diyGrid.Columns.Add("vl", "值（可含 {today} 日期代号）");
      diyGrid.Columns[1].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
      diyGrid.Columns.Add("tl", "行尾");
      diyGrid.Columns[2].Width = 44;
      // 单条目排版：字号mm（上下调节 spinner，留空/0=跟随全局）+ 对齐 + 加粗 + 打印开关，与主窗自由填写面板一致
      DiySpinnerColumn cMm2 = new DiySpinnerColumn();
      cMm2.HeaderText = "字号"; cMm2.Width = 46;   // 窄列两位数足够；上下键/上下按钮调节
      cMm2.ToolTipText = "留空或 0 = 跟随下方全局字号；填写则本条目单独生效";
      diyGrid.Columns.Add(cMm2);
      DataGridViewComboBoxColumn cAlign2 = new DataGridViewComboBoxColumn();
      cAlign2.Name = "align"; cAlign2.HeaderText = "对齐"; cAlign2.Width = 50;
      DataTable alignTbl2 = new DataTable();
      alignTbl2.Columns.Add("cn", typeof(string));
      alignTbl2.Columns.Add("val", typeof(int));
      alignTbl2.Rows.Add("左", 0);
      alignTbl2.Rows.Add("居中", 1);
      alignTbl2.Rows.Add("右", 2);
      cAlign2.DataSource = alignTbl2; cAlign2.DisplayMember = "cn"; cAlign2.ValueMember = "val";
      cAlign2.FlatStyle = FlatStyle.Popup;
      diyGrid.Columns.Add(cAlign2);
      DataGridViewCheckBoxColumn cBold2 = new DataGridViewCheckBoxColumn();
      cBold2.HeaderText = "粗"; cBold2.Width = 26;
      diyGrid.Columns.Add(cBold2);
      DataGridViewCheckBoxColumn cShow2 = new DataGridViewCheckBoxColumn();
      cShow2.HeaderText = "印"; cShow2.Width = 26;
      cShow2.ToolTipText = "勾选 = 打印该条目；不勾 = 仅在编辑区保留，标签上不输出";
      diyGrid.Columns.Add(cShow2);
      DataGridViewButtonColumn cPlus2 = new DataGridViewButtonColumn { Width = 26, FlatStyle = FlatStyle.Popup };
      diyGrid.Columns.Add(cPlus2);
      DataGridViewButtonColumn cUp = new DataGridViewButtonColumn { Width = 24, FlatStyle = FlatStyle.Popup };
      DataGridViewButtonColumn cDown = new DataGridViewButtonColumn { Width = 24, FlatStyle = FlatStyle.Popup };
      DataGridViewButtonColumn cDel = new DataGridViewButtonColumn { Width = 24, FlatStyle = FlatStyle.Popup };
      diyGrid.Columns.Add(cUp); diyGrid.Columns.Add(cDown); diyGrid.Columns.Add(cDel);
      cUp.Name = "up"; cUp.HeaderText = "↑"; cUp.Text = "↑"; cUp.UseColumnTextForButtonValue = true;
      cDown.Name = "down"; cDown.HeaderText = "↓"; cDown.Text = "↓"; cDown.UseColumnTextForButtonValue = true;
      cDel.Name = "del"; cDel.HeaderText = "×"; cDel.Text = "×"; cDel.UseColumnTextForButtonValue = true;
      cPlus2.Name = "plus"; cPlus2.HeaderText = "＋"; cPlus2.Text = "＋"; cPlus2.UseColumnTextForButtonValue = true;
      cPlus2.ToolTipText = "往该条目内容末尾插入日期代号，打印时解析为实际日期";
      // 类型列（行/段落）与右侧「编辑标签」面板一致：段落 = 整行自由文字（无冒号）。
      // FlatStyle 用 Popup：Flat 在启用视觉样式时下拉列表与单元格会渲染成黑块（右侧面板已踩过）
      DataTable diyKindTbl = new DataTable();
      diyKindTbl.Columns.Add("cn", typeof(string));
      diyKindTbl.Columns.Add("val", typeof(string));
      diyKindTbl.Rows.Add("行", "row");
      diyKindTbl.Rows.Add("段落", "para");
      DataGridViewComboBoxColumn cKind = new DataGridViewComboBoxColumn();
      cKind.Name = "Kind"; cKind.HeaderText = "类型"; cKind.Width = 66;   // 52px 在 125% DPI 下「段落」显示成「段...」
      cKind.DataSource = diyKindTbl; cKind.DisplayMember = "cn"; cKind.ValueMember = "val";
      cKind.FlatStyle = FlatStyle.Popup;
      diyGrid.Columns.Insert(0, cKind);
      // 即时提交未落盘的编辑（下拉刚改完就点保存、回车确认等场景，否则单元格值还在编辑控件里没写回）
      diyGrid.CurrentCellDirtyStateChanged += delegate
      {
        if (diyGrid.IsCurrentCellDirty) diyGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
      };
      diyGrid.CellClick += delegate(object s, DataGridViewCellEventArgs e)
      {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
        string cn = diyGrid.Columns[e.ColumnIndex].Name;
        if (cn == "up" && e.RowIndex > 0) { diyGrid.EndEdit(); SwapDiyRows(e.RowIndex, e.RowIndex - 1); }
        else if (cn == "down" && e.RowIndex < diyGrid.Rows.Count - 1) { diyGrid.EndEdit(); SwapDiyRows(e.RowIndex, e.RowIndex + 1); }
        else if (cn == "del") { diyGrid.EndEdit(); diyGrid.Rows.RemoveAt(e.RowIndex); UpdateDiyGridHeight(); }
        else if (cn == "plus")
        {
          // 往该条目内容末尾插入日期代号：段落里打「今天是」再点＋选「今天」→「今天是{today}」
          diyGrid.EndEdit();
          ContextMenuStrip tk = new ContextMenuStrip();
          string[] labels = { "今天  {today}", "明天  {today+1}", "后天  {today+2}", "7天后  {today+7}", "30天后  {today+30}" };
          string[] tokens = { "{today}", "{today+1}", "{today+2}", "{today+7}", "{today+30}" };
          int srcRow = e.RowIndex;
          for (int i = 0; i < labels.Length; i++)
          {
            string token = tokens[i];
            tk.Items.Add(labels[i], null, delegate
            {
              object cur = diyGrid.Rows[srcRow].Cells["vl"].Value;
              diyGrid.Rows[srcRow].Cells["vl"].Value = (cur == null ? "" : cur.ToString()) + token;
            });
          }
          tk.Show(Cursor.Position);   // 在「＋」按钮点击处弹出
        }
      };
      // 值格类型化编辑：字段名决定值控件——日期双击选日期、保质期双击改数字＋单位、
      // 储存方式=下拉、到期日期自动重算（= 开封/生产日期 + 开封/普通保质期 − 1）
      diyGrid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
      {
        if (e.RowIndex < 0 || e.ColumnIndex != 2) return;
        diyGrid.EndEdit();
        DataGridViewRow rw = diyGrid.Rows[e.RowIndex];
        string vt = DiyValueType(CellStr(rw.Cells[1]));
        if (vt == "date")
        {
          string picked = PickDiyDate();
          if (picked != null) rw.Cells[2].Value = picked;
        }
        else if (vt == "span")
        {
          string picked = PickDiySpan(CellStr(rw.Cells[2]));
          if (picked != null) rw.Cells[2].Value = picked;
        }
      };
      diyGrid.CellValueChanged += delegate(object s, DataGridViewCellEventArgs e)
      {
        if (diyBusy || e.RowIndex < 0) return;
        diyBusy = true;
        try
        {
          if (e.ColumnIndex == 1)
          {
            ApplyDiyValueCellType(diyGrid.Rows[e.RowIndex]);
            RecalcDiyExpiry();
          }
          else if (e.ColumnIndex == 2)
          {
            RecalcDiyExpiry();
          }
        }
        finally { diyBusy = false; }
      };

      // 条目预置库（参考网页版「积木式添加条目」）：每组一行 = 组名 + chips，点一下加一行；
      // 带类型化默认值：日期=今天、保质期=7 天（开封保质期 15 天）、储存方式=常温、到期日期=自动计算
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
      Action<FlowLayoutPanel, string, string, string> mkChip = delegate(FlowLayoutPanel fl, string label, string val, string right)
      {
        Button b = new Button { Text = "＋" + label, AutoSize = true, FlatStyle = FlatStyle.Popup, Margin = new Padding(1), UseVisualStyleBackColor = true };
        b.Click += delegate
        {
          diyGrid.EndEdit();
          int idx = diyGrid.Rows.Add("row", label, DiyDefaultFor(label, val), right, "", 0, false, true);
          UpdateDiyGridHeight();
          ApplyDiyValueCellType(diyGrid.Rows[idx]);
          RecalcDiyExpiry();
          diyGrid.CurrentCell = diyGrid.Rows[idx].Cells[1];
        };
        fl.Controls.Add(b);
      };
      mkGroup("基础", delegate(FlowLayoutPanel fl)
      {
        mkChip(fl, "生产日期", "", "");
        mkChip(fl, "保质期", "", "");
        mkChip(fl, "到期日期", "", "");
        mkChip(fl, "储存方式", "", "");
        mkChip(fl, "填写人", "", "");
      });
      mkGroup("开封", delegate(FlowLayoutPanel fl)
      {
        mkChip(fl, "开封日期", "", "");
        mkChip(fl, "开封保质期", "15 天", "");
        mkChip(fl, "原始生产日期", "", "");
      });
      mkGroup("自由", delegate(FlowLayoutPanel fl)
      {
        mkChip(fl, "净含量", "", "");
        mkChip(fl, "批次号", "", "");
        mkChip(fl, "产地", "", "");
        mkChip(fl, "生产商", "", "");
        mkChip(fl, "电话", "", "");
        // 日期代号条目：值存 {today}/{today+N}，打印时解析为实际日期（标签名避开「日期」精确匹配，防双击值格误触发日期选择器）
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
      Button btnAddItem = new Button { Text = "+ 自定义条目", Width = 96, Height = 26 };
      btnAddItem.Click += delegate
      {
        diyGrid.Rows.Add("row", "", "", "", "", 0, false, true);
        UpdateDiyGridHeight();
        diyGrid.CurrentCell = diyGrid.Rows[diyGrid.Rows.Count - 1].Cells[1];
      };
      FlowLayoutPanel diyOpts = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0), Padding = new Padding(0, 4, 0, 0) };
      chkDiyCenter = new CheckBox { Text = "水平居中", AutoSize = true };
      chkDiyVert = new CheckBox { Text = "垂直显示", AutoSize = true };
      chkDiyBold = new CheckBox { Text = "加粗", AutoSize = true };
      chkDiyTitleShow = new CheckBox { Text = "打印标题", AutoSize = true };
      numDiyMm = new WheelNumeric { Minimum = 0, Maximum = 20, DecimalPlaces = 1, Value = 0, Width = 56 };
      Label mmTip = new Label { Text = "字号mm（0=跟随排版）", AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(8, 8, 4, 0) };
      diyOpts.Controls.Add(chkDiyCenter);
      diyOpts.Controls.Add(chkDiyVert);
      diyOpts.Controls.Add(chkDiyBold);
      diyOpts.Controls.Add(chkDiyTitleShow);
      diyOpts.Controls.Add(mmTip);
      diyOpts.Controls.Add(numDiyMm);
      diyEditor.Controls.Add(diyTip);
      diyEditor.Controls.Add(chips);
      diyEditor.Controls.Add(diyGrid);
      diyEditor.Controls.Add(btnAddItem);
      diyEditor.Controls.Add(diyOpts);
      diyEditor.RowCount = 5;
      diyEditor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
      diyEditor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
      diyEditor.RowStyles.Add(new RowStyle(SizeType.Absolute, chips.Height + 4));   // chips 行：绝对（高度已在上面测量固定）
      diyEditor.RowStyles.Add(new RowStyle(SizeType.Absolute, 140));   // 网格行：绝对高度（UpdateDiyGridHeight 维护），TLP 不测量网格
      diyEditor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
      diyEditor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
      diyEditorCtl = diyEditor;

      // 回填（编辑已有 DIY 预设）：类型/字段名/值/行尾/字号/对齐/粗/印
      diyGrid.SuspendLayout();
      if (p != null && p.diyItems != null)
        foreach (DiyRow dr in p.diyItems)
          diyGrid.Rows.Add(dr.kind == "para" ? "para" : "row",
            dr.label == null ? "" : dr.label, dr.value == null ? "" : dr.value, dr.right == null ? "" : dr.right,
            dr.mm > 0 ? dr.mm.ToString() : "", dr.align, dr.bold, dr.show);
      diyGrid.ResumeLayout(false);
      UpdateDiyGridHeight();
      chkDiyCenter.Checked = p != null && p.diyCenter;
      chkDiyVert.Checked = p != null && p.diyVert;
      chkDiyBold.Checked = p != null && p.diyBold;
      chkDiyTitleShow.Checked = p == null || p.diyTitleShow;   // 新建默认开（用户通常要标题），旧数据无键=false 保持不打印
      numDiyMm.Value = p != null ? (decimal)p.diyMm : 0;

      // 条目编辑器跨两列铺满：此前只挂第 2 列，左侧被标签列顶出 120px 空白（用户截图反馈）
      t.Controls.Add(diyEditor, 0, r);
      t.SetColumnSpan(diyEditor, 2);
      t.RowCount = r + 1;
      t.RowStyles.Add(new RowStyle(SizeType.AutoSize));

      type.SelectedIndexChanged += delegate { ApplyTypeRows(); FitDialogHeight(); };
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
        // 提交网格中尚未落盘的编辑：按回车（AcceptButton）或直接点保存时，
        // DataGridView 不会自动结束当前单元格编辑，漏掉这步会把整行当空行丢弃（=「内容不保存」）
        diyGrid.EndEdit();
        if (type.SelectedIndex != 2 && name.Text.Trim().Length == 0)
        {
          MessageBox.Show("请填写品名", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
          this.DialogResult = DialogResult.None;
          name.Focus();
          return;
        }
        result = new Preset();
        if (p != null) result.id = p.id;
        result.name = type.SelectedIndex == 2 && name.Text.Trim().Length == 0
          ? "DIY 空白标签" : name.Text.Trim();
        result.t = type.SelectedIndex == 1 ? "open" : (type.SelectedIndex == 2 ? "diy" : "prod");
        result.group = group.Text.Trim();
        result.storage = storage.Text.Trim();
        result.by = by.Text.Trim();
        result.shelf = (int)shelf.Value;
        result.unit = unitCmb.SelectedIndex == 1 ? "month" : (unitCmb.SelectedIndex == 2 ? "year" : "day");
        result.qty = (int)qty.Value;
        if (result.t == "diy")
        {
          // DIY 真自由：条目=字段名/值/行尾文字；值留空 = 整行自由文字
          result.diyItems = new List<DiyRow>();
          foreach (DataGridViewRow row in diyGrid.Rows)
          {
            if (row.IsNewRow) continue;
            string kd = Convert.ToString(row.Cells[0].Value == null ? "" : row.Cells[0].Value);
            string lb = Convert.ToString(row.Cells[1].Value == null ? "" : row.Cells[1].Value).Trim();
            string vl = Convert.ToString(row.Cells[2].Value == null ? "" : row.Cells[2].Value).Trim();
            string tl = Convert.ToString(row.Cells[3].Value == null ? "" : row.Cells[3].Value).Trim();
            if (lb.Length == 0 && vl.Length == 0 && tl.Length == 0) continue;
            double mmd = 0;
            double.TryParse(Convert.ToString(row.Cells[4].Value == null ? "" : row.Cells[4].Value).Trim(), out mmd);
            if (mmd < 0) mmd = 0;
            if (mmd > 20) mmd = 20;
            bool bd = row.Cells[6].Value is bool && (bool)row.Cells[6].Value;
            bool sh = !(row.Cells[7].Value is bool) || (bool)row.Cells[7].Value;   // 缺省 = 打印
            int al = row.Cells[5].Value is int ? (int)row.Cells[5].Value : 0;
            DiyRow dr = new DiyRow { label = lb, value = vl, right = tl, kind = kd == "para" ? "para" : "row", mm = mmd, bold = bd, show = sh, align = al };
            result.diyItems.Add(dr);
          }
          result.diyCenter = chkDiyCenter.Checked;
          result.diyVert = chkDiyVert.Checked;
          result.diyBold = chkDiyBold.Checked;
          result.diyMm = (double)numDiyMm.Value;
          result.diyTitleShow = chkDiyTitleShow.Checked;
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

      Controls.Add(body);
      Controls.Add(bar);
      AcceptButton = ok;
      CancelButton = cancel;
      formBar = bar;

      this.Load += delegate
      {
        LayoutLabels();
        FitDialogHeight();
      };
      // Shown（CenterParent 已定位、窗体已可见）再收敛一次并重居中，消除「界面偏上」
      this.Shown += delegate { FitDialogHeight(); };
      t.ResumeLayout(false);          // 主表一次布局
      diyEditor.ResumeLayout(false);  // 条目编辑器一次布局
      ResumeLayout(false);   // 构造期所有控件一次性布局，首帧直接呈现最终界面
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
      // 先让主表把 Visible 变化（行塌缩/展开）反映到实际高度，再读 t.Height
      formTable.PerformLayout(this, "Visible");
      TableLayoutPanel t = formTable;
      FlowLayoutPanel bar = formBar;
      int preferred = t.Height + bar.PreferredSize.Height + 14;
      int maxH = (Screen.FromControl(this).WorkingArea.Height * 90) / 100;
      if (preferred < 360) preferred = 360;
      if (preferred > maxH) preferred = maxH;
      if (ClientSize.Height != preferred) ClientSize = new Size(ClientSize.Width, preferred);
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
      if (diy && diyGrid.Rows.Count == 0) { diyGrid.Rows.Add("row", "", "", "", "", 0, false, true); UpdateDiyGridHeight(); }
      // 宽度与各类型新增界面同步：prod 520 / open 560 / diy 700（编辑态切换类型即时跟手）
      ClientSize = new Size(diy ? 700 : (open ? 560 : 520), ClientSize.Height);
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
      Button up = new Button { Text = "↑", AutoSize = false, Size = new Size(20, 24), Margin = new Padding(0), Font = f, FlatStyle = FlatStyle.Popup };
      Button down = new Button { Text = "↓", AutoSize = false, Size = new Size(20, 24), Margin = new Padding(1, 0, 0, 0), Font = f, FlatStyle = FlatStyle.Popup };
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

    // 条目网格高度随条目数自适应（此前固定 132px，1 条时下方大片留白、多行时被裁切）
    private void UpdateDiyGridHeight()
    {
      int rows = Math.Max(diyGrid.Rows.Count, 1);
      // 用网格当前实际行高（125%/150% 缩放下行高已被放大，RowTemplate 还是设计值 26）
      int rowH = diyGrid.Rows.Count > 0 ? diyGrid.Rows[0].Height : diyGrid.RowTemplate.Height;
      int h = diyGrid.ColumnHeadersHeight + rows * rowH + 2;
      if (h < 64) h = 64;
      if (h > 320) h = 320;
      diyGrid.Height = h;
      // 网格所在行是绝对行：同步行高，TLP 无需测量网格 preferred size
      TableLayoutPanel ed = diyEditorCtl as TableLayoutPanel;
      if (ed != null && ed.RowStyles.Count > 2 && ed.RowStyles[2].SizeType == SizeType.Absolute)
        ed.RowStyles[2].Height = h + 8;
    }

    private void SwapDiyRows(int i, int j)
    {
      if (i < 0 || j < 0 || i >= diyGrid.Rows.Count || j >= diyGrid.Rows.Count) return;
      // 前 6 列都是数据列（类型/字段名/值/行尾/字号/粗），必须整体交换；
      // 此前只交换 3 列，加类型列后 ↑↓ 会把类型与内容错位
      for (int c = 0; c < 6; c++)
      {
        object tmp = diyGrid.Rows[i].Cells[c].Value;
        diyGrid.Rows[i].Cells[c].Value = diyGrid.Rows[j].Cells[c].Value;
        diyGrid.Rows[j].Cells[c].Value = tmp;
      }
      diyGrid.CurrentCell = diyGrid.Rows[j].Cells[1];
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

    // ---------------- DIY 值格类型化 ----------------

    // 字段名 → 值控件类型：date=日期（双击选，默认今天）；span=数字＋单位（双击改）；
    // storage=固定下拉（常温/冷藏/冷冻/阴凉干燥）；calc=到期日期（自动重算）
    private static string DiyValueType(string label)
    {
      if (label == "生产日期" || label == "开封日期" || label == "原始生产日期") return "date";
      if (label == "保质期" || label == "开封保质期") return "span";
      if (label == "储存方式") return "storage";
      if (label == "到期日期") return "calc";
      return "";
    }

    private static string DiyDefaultFor(string label, string val)
    {
      if (!string.IsNullOrEmpty(val)) return val;
      string t = DiyValueType(label);
      if (t == "date") return DateUtil.Today();
      if (t == "span") return label == "开封保质期" ? "15 天" : "7 天";
      if (t == "storage") return "常温";
      return "";
    }

    // "15 天" / "3 个月" / "1 年" → 数字 + day/month/year
    private static void ParseSpan(string s, out int n, out string u)
    {
      n = 0; u = "day";
      s = (s == null ? "" : s.Trim());
      if (s.EndsWith("年")) { u = "year"; s = s.Substring(0, s.Length - 1).Trim(); }
      else if (s.EndsWith("个月")) { u = "month"; s = s.Substring(0, s.Length - 2).Trim(); }
      else if (s.EndsWith("月")) { u = "month"; s = s.Substring(0, s.Length - 1).Trim(); }
      else if (s.EndsWith("天")) { u = "day"; s = s.Substring(0, s.Length - 1).Trim(); }
      int.TryParse(s, out n);
      if (n < 0) n = 0;
      if (n > 3650) n = 3650;
    }

    private static string CellStr(DataGridViewCell c)
    {
      return Convert.ToString(c.Value == null ? "" : c.Value).Trim();
    }

    // 字段名变化后同步值格控件类型：储存方式↔下拉；日期行空值预填今天
    private void ApplyDiyValueCellType(DataGridViewRow rw)
    {
      string t = DiyValueType(CellStr(rw.Cells[1]));
      if (t == "storage")
      {
        if (!(rw.Cells[2] is DataGridViewComboBoxCell))
        {
          DataGridViewComboBoxCell vc = new DataGridViewComboBoxCell();
          vc.Items.AddRange(new object[] { "常温", "冷藏", "冷冻", "阴凉干燥" });
          vc.FlatStyle = FlatStyle.Popup;
          string cur = CellStr(rw.Cells[2]);
          rw.Cells[2] = vc;
          rw.Cells[2].Value = vc.Items.Contains(cur) ? cur : "常温";
        }
      }
      else if (rw.Cells[2] is DataGridViewComboBoxCell)
      {
        rw.Cells[2] = new DataGridViewTextBoxCell();
      }
      if (t == "date" && CellStr(rw.Cells[2]).Length == 0)
        rw.Cells[2].Value = DateUtil.Today();
    }

    // 到期日期 = 开封日期（无则生产日期）+ 开封保质期（无则保质期）− 1（DateUtil.AddSpan 内部减）
    private void RecalcDiyExpiry()
    {
      string prodDate = "", openDate = "", shelf = "", openShelf = "";
      foreach (DataGridViewRow row in diyGrid.Rows)
      {
        if (row.IsNewRow) continue;
        string lbl = CellStr(row.Cells[1]);
        string vl = CellStr(row.Cells[2]);
        if (lbl == "生产日期" && prodDate.Length == 0) prodDate = vl;
        else if (lbl == "开封日期" && openDate.Length == 0) openDate = vl;
        else if (lbl == "保质期" && shelf.Length == 0) shelf = vl;
        else if (lbl == "开封保质期" && openShelf.Length == 0) openShelf = vl;
      }
      string baseDate, spanStr;
      if (openDate.Length > 0) { baseDate = openDate; spanStr = openShelf.Length > 0 ? openShelf : shelf; }
      else { baseDate = prodDate; spanStr = shelf; }
      if (baseDate.Length == 0 || spanStr.Length == 0) return;
      int n; string u;
      ParseSpan(spanStr, out n, out u);
      if (n <= 0) return;
      string exp = DateUtil.AddSpan(baseDate, n, u);
      if (exp == null || exp.Length == 0) return;
      foreach (DataGridViewRow row in diyGrid.Rows)
      {
        if (row.IsNewRow) continue;
        if (CellStr(row.Cells[1]) == "到期日期")
          row.Cells[2].Value = exp;
      }
    }

    // 迷你日期选择：MonthCalendar 点选即取
    private string PickDiyDate()
    {
      using (Form f = new Form())
      {
        f.Text = "选择日期";
        f.FormBorderStyle = FormBorderStyle.FixedDialog;
        f.StartPosition = FormStartPosition.CenterParent;
        f.MinimizeBox = false; f.MaximizeBox = false;
        f.ClientSize = new Size(250, 180);
        MonthCalendar cal = new MonthCalendar { Dock = DockStyle.Top };
        string picked = null;
        cal.DateSelected += delegate
        {
          picked = cal.SelectionStart.ToString("yyyy-MM-dd");
          f.DialogResult = DialogResult.OK;
          f.Close();
        };
        f.Controls.Add(cal);
        f.ShowDialog(this);
        return picked;
      }
    }

    // 迷你保质期选择：数字＋单位（天/个月/年），存成 "15 天" 文本
    private string PickDiySpan(string cur)
    {
      int n; string u;
      ParseSpan(cur, out n, out u);
      using (Form f = new Form())
      {
        f.Text = "保质期";
        f.FormBorderStyle = FormBorderStyle.FixedDialog;
        f.StartPosition = FormStartPosition.CenterParent;
        f.MinimizeBox = false; f.MaximizeBox = false;
        f.ClientSize = new Size(280, 120);
        TableLayoutPanel t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(10, 12, 10, 0) };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 84));
        t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        WheelNumeric num = new WheelNumeric { Minimum = 1, Maximum = 3650, Dock = DockStyle.Fill, Margin = new Padding(0, 2, 6, 2) };
        WheelCombo unit = new WheelCombo { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(0) };
        unit.Items.AddRange(new object[] { "天", "个月", "年" });
        num.Value = n <= 0 ? 7 : n;
        unit.SelectedIndex = u == "year" ? 2 : (u == "month" ? 1 : 0);
        Button ok = new Button { Text = "确定", DialogResult = DialogResult.OK, Width = 70, Height = 26, Margin = new Padding(0, 6, 10, 0) };
        FlowLayoutPanel bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 2, 0, 0) };
        bar.Controls.Add(ok);
        t.Controls.Add(num, 0, 0);
        t.Controls.Add(unit, 1, 0);
        f.Controls.Add(t);
        f.Controls.Add(bar);
        f.AcceptButton = ok;
        string picked = null;
        ok.Click += delegate
        {
          picked = (int)num.Value + " " + unit.Text;
        };
        f.ShowDialog(this);
        return picked;
      }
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
      lb.Items.RemoveAt(i);
      lb.Items.Insert(j, item);
      lb.SelectedIndex = j;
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

      Label cap = new Label { Text = "清单名称", Dock = DockStyle.Top, Height = 24, Padding = new Padding(8, 4, 0, 0) };
      name = new TextBox { Dock = DockStyle.Top, Margin = new Padding(8, 0, 8, 6) };
      name.Text = l == null ? "" : l.name;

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
      grid.Columns.Add(new DataGridViewButtonColumn { Name = "Minus", HeaderText = "−", Width = 30, FlatStyle = FlatStyle.Popup });
      grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Qty", HeaderText = "份数", Width = 52, ReadOnly = true });
      grid.Columns["Qty"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
      grid.Columns.Add(new DataGridViewButtonColumn { Name = "Plus", HeaderText = "+", Width = 30, FlatStyle = FlatStyle.Popup });
      grid.Columns.Add(new DataGridViewButtonColumn { Name = "Del", HeaderText = "×", Width = 32, FlatStyle = FlatStyle.Popup });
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
        Text = "预设库（搜索框可按名称/拼音筛选；双击添加到左侧）",
        Dock = DockStyle.Top, Height = 24, Padding = new Padding(4, 6, 0, 0), ForeColor = Color.DimGray
      };
      lstPresets = new ListBox();
      lstPresets.Dock = DockStyle.Fill;
      lstPresets.IntegralHeight = false;
      // 表格化：固定行高 + 交替底色 + 横竖分隔线 + 类型色条/徽标，替代原来的一列纯文本
      lstPresets.Font = new Font("Microsoft YaHei", 9f);
      lstPresets.DrawMode = DrawMode.OwnerDrawFixed;
      lstPresets.ItemHeight = 24;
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
      lstPresets.DoubleClick += delegate
      {
        int i = lstPresets.SelectedIndex;
        if (i < 0 || i >= visiblePresets.Count) return;
        string pname = visiblePresets[i].name;
        foreach (ListItem it in items)
          if (it.name == pname) return;   // 已在清单中：忽略，防重复
        items.Add(new ListItem(pname, 1, true));
        RefreshLeft(); RefreshRight();
        // 自动选中刚加的行，方便接着点份数
        if (grid.Rows.Count > 0) grid.CurrentCell = grid.Rows[grid.Rows.Count - 1].Cells["Name"];
      };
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
      presetSearch.TextChanged += delegate { RefreshRight(); };
      Panel rightHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(4) };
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
      Controls.Add(name);
      Controls.Add(cap);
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

    private void RefreshRight()
    {
      // 按搜索框过滤（复用主界面同一套 WebLikeSearch：名称/全拼/首字母/字母子序列），
      // 结果同步进 visiblePresets，ListBox 的索引与它一一对应，绘制/双击都按它取。
      string q = presetSearch == null ? "" : presetSearch.Text.Trim().ToLowerInvariant();
      visiblePresets.Clear();
      foreach (Preset p in presets)
        if (MainForm.WebLikeSearch(p, q)) visiblePresets.Add(p);
      lstPresets.BeginUpdate();
      lstPresets.Items.Clear();
      foreach (Preset p in visiblePresets)
        lstPresets.Items.Add(InList(p.name) ? p.name + "（已在清单中）" : p.name);
      lstPresets.EndUpdate();
    }

    private bool InList(string pname)
    {
      foreach (ListItem it in items) if (it.name == pname) return true;
      return false;
    }
  }
}
