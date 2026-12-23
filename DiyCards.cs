using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace XingYeJiLabel
{
  // DIY 自由流条目编辑器（替代 DataGridView 表格）：
  // 每个条目一张卡片，像写网页一样自由输入文字——
  //   · {today}/{today+N} 日期代号在「文本光标处」插入（不是追加到末尾），
  //     「今天是{today},明天是{today+2}」= 输文字 → 点＋日期 → 继续输 → 再点＋ 的连续动作；
  //   · 代号在编辑区以高亮色显示，一眼与普通文字区分，打印时解析为实际日期；
  //   · 行条目的「行尾」区默认隐藏，点「＋行尾」才出现（右对齐贴行尾），「移除行尾」收掉；
  //   · 段落条目多行自动增高；条目可改字号/粗体/对齐/印、上移下移、删除。
  // 卡片直接改绑定的 DiyRow 对象（实时写回），宿主只负责排布与重建。
  public class DiyCards : Panel
  {
    public event EventHandler Changed;
    private List<DiyRow> rows = new List<DiyRow>();
    private Panel stack;
    private bool building;   // 重建期间卡片事件不回灌 Changed（否则 SetData 触发保存/预览递归）

    public DiyCards()
    {
      // 双缓冲：容器重排时先合成到后台位图再一次性上屏，避免逐卡片擦白造成闪烁
      SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
      AutoScroll = true;
      BackColor = Color.White;
      BorderStyle = BorderStyle.FixedSingle;
      stack = new CardStack();
      Controls.Add(stack);
      Resize += delegate { LayoutCards(false, false); };
    }

    // 卡片承载层同样双缓冲：↑↓ 排序/增删时整块一次重绘
    private class CardStack : Panel
    {
      public CardStack()
      {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Color.White;
      }
    }

    public int Count { get { return rows.Count; } }
    public List<DiyRow> Rows { get { return rows; } }

    // 绑定数据并重建卡片（编辑既有预设/草稿时用；传副本，弹窗取消不污染原数据）
    public void SetData(List<DiyRow> data)
    {
      rows = data == null ? new List<DiyRow>() : data;
      Rebuild();
    }

    // 导出：剔除全空条目（text/right 全空），供保存用
    public List<DiyRow> Export()
    {
      List<DiyRow> outRows = new List<DiyRow>();
      foreach (DiyRow r in rows)
      {
        string tx = r.text == null ? "" : r.text.Trim();
        string tl = r.right == null ? "" : r.right.Trim();
        if (tx.Length == 0 && tl.Length == 0) continue;
        outRows.Add(r);
      }
      return outRows;
    }

    public void AddEntry(bool para)
    {
      DiyRow r = new DiyRow();
      r.id = "dr_" + Guid.NewGuid().ToString("N").Substring(0, 8);
      r.kind = para ? "para" : "row";
      DiyCard card = AppendCard(r);
      // 聚焦新卡片输入框，光标落在末尾，直接开打
      if (card != null) card.FocusEditor();
    }

    // 快速添加预填文字的条目（条目预置库 chips 用）：right 非空 = 行尾条目
    public void AddPrefill(string text, string right)
    {
      DiyRow r = new DiyRow();
      r.id = "dr_" + Guid.NewGuid().ToString("N").Substring(0, 8);
      r.kind = "row";
      r.text = text == null ? "" : text;
      if (right != null && right.Length > 0) { r.rightOn = true; r.right = right; }
      DiyCard card = AppendCard(r);
      if (card != null) card.FocusEditor();
    }

    // 增量追加一张卡片：此前每次添加都 Rebuild() 全量销毁重建所有 RichTextBox/按钮，
    // 多条目时既闪又会把视图打回顶部。现在只新建这一张并整体重排一次。
    private DiyCard AppendCard(DiyRow r)
    {
      rows.Add(r);
      if (stack.Controls.Count != rows.Count - 1)
      {
        Rebuild();
        NotifyChanged();
        return null;
      }
      DiyCard card = new DiyCard(r, this);
      stack.Controls.Add(card);
      LayoutCards(false, true);
      ScrollControlIntoView(card);
      NotifyChanged();
      return card;
    }

    internal void RemoveCard(DiyCard card)
    {
      int i = rows.IndexOf(card.Row);
      if (i < 0) return;
      rows.RemoveAt(i);
      if (stack.Controls.Count == i + 1 && stack.Controls[i] == card)
      {
        stack.Controls.Remove(card);
        card.Dispose();
        LayoutCards(false, true);
      }
      else Rebuild();
      NotifyChanged();
    }

    // ↑↓ 排序：复用已有卡片控件，只移动 stack 内的索引并整体重排一次坐标。
    // 此前 Rebuild() 把所有 RichTextBox/ComboBox/Button 句柄销毁重建，
    // 点一次 ↑↓ 会整屏闪白并伴随滚动跳动（用户实测抖动）。
    internal void MoveCard(DiyCard card, int delta)
    {
      int i = rows.IndexOf(card.Row);
      int j = i + delta;
      if (i < 0 || j < 0 || j >= rows.Count) return;
      rows.RemoveAt(i);
      rows.Insert(j, card.Row);
      if (stack.Controls.Count == rows.Count && stack.Controls[i] == card)
      {
        stack.Controls.SetChildIndex(card, j);
        LayoutCards(false, true);
      }
      else Rebuild();
      NotifyChanged();
    }

    internal void NotifyChanged()
    {
      if (building) return;
      if (Changed != null) Changed(this, EventArgs.Empty);
    }

    private void Rebuild()
    {
      bool prev = building;
      building = true;
      Point sp = AutoScrollPosition;   // 重建（绑定新数据）会把滚动位置打回顶部，先记下
      SuspendLayout();
      stack.SuspendLayout();
      stack.Controls.Clear();
      foreach (DiyRow r in rows)
        stack.Controls.Add(new DiyCard(r, this));
      stack.ResumeLayout(false);
      ResumeLayout(false);
      // 一次布局 + 一次合成重绘（此前 ResumeLayout(true) 先排一遍、LayoutCards 又排一遍）
      LayoutCards(false, true, sp);
      building = prev;
    }

    // 恢复滚动位置；revealActive=true 时把正在输入的卡片滚回视口——
    // 多条目时在下方卡片输入内容，任何中途的重排都不允许把视图打回顶部（用户实测反馈）；
    // ↑↓ 排序/增删传 false，避免把被点按钮的卡片强行滚一下造成视图跳动。
    private void RestoreScroll(Point sp, bool revealActive)
    {
      Point cur = AutoScrollPosition;
      if (cur.X != sp.X || cur.Y != sp.Y)
        AutoScrollPosition = new Point(Math.Abs(sp.X), Math.Abs(sp.Y));
      if (!revealActive) return;
      Form form = FindForm();
      Control ac = form != null ? form.ActiveControl : null;
      if (ac == null) return;
      Control walk = ac;
      while (walk != null && !(walk is DiyCard)) walk = walk.Parent;
      if (walk != null && walk.Parent == stack) ScrollControlIntoView(walk);
    }

    // 卡片纵向排布：宽度跟随容器（留滚动条余量），高度按各卡内容；
    // 内容变化（段落增高/行尾显隐）后由卡片回调此方法整体重排
    internal void LayoutCards() { LayoutCards(true, false); }
    internal void LayoutCards(bool revealActive, bool repaint) { LayoutCards(revealActive, repaint, AutoScrollPosition); }

    private void LayoutCards(bool revealActive, bool repaint, Point sp)
    {
      SuspendLayout();
      stack.SuspendLayout();
      try
      {
        int w = ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 8;
        if (w < 200) w = 200;
        int y = 2;
        foreach (Control c in stack.Controls)
        {
          DiyCard card = c as DiyCard;
          if (card == null) continue;
          card.LayoutCard(w - 4);
          c.Top = y;
          y += c.Height + 3;
        }
        int sh = Math.Max(y + 2, ClientSize.Height);
        // 尺寸未变时不赋值：避免 AutoScroll 容器反复触发布局回环
        if (stack.Width != ClientSize.Width || stack.Height != sh)
          stack.SetBounds(0, 0, ClientSize.Width, sh);
      }
      finally
      {
        stack.ResumeLayout(false);
        ResumeLayout(false);
      }
      RestoreScroll(sp, revealActive);
      if (repaint) { Invalidate(true); Update(); }
    }
  }

  // 单个条目卡片：类型徽标 + 工具栏 + 自由文本编辑器（RichTextBox，代号高亮）+ 可选行尾编辑区
  public class DiyCard : Panel
  {
    private static readonly Regex RxToday = new Regex(@"\{today(?:[+-]\d{1,3})?\}");
    private static readonly Color TokenColor = Color.FromArgb(0, 102, 180);
    private static readonly Color TextColor = Color.FromArgb(40, 40, 40);

    public DiyRow Row { get; private set; }
    private DiyCards owner;
    private FlowLayoutPanel header;
    private RichTextBox ed;        // 主文本
    private RichTextBox edTail;    // 行尾
    private Panel tailPanel;
    private ComboBox cmbAlign;
    private WheelNumeric numMm;
    private CheckBox chkBold, chkShow;
    private Button btnTail;
    private RichTextBox lastFocus; // 最近聚焦的编辑器：＋日期插到它的光标处
    private bool busy;             // 着色/回填防递归

    public DiyCard(DiyRow row, DiyCards owner)
    {
      this.owner = owner;
      this.Row = row;
      BackColor = Color.White;

      // ---- 工具栏：徽标 / 字号 / 粗 / 对齐 / 印 / ↑ ↓ × / ＋日期 / ＋行尾 ----
      // AutoSize 必须关：AutoSize 容器的 GetPreferredSize 不按父容器宽度换行（实测返回单行 381px），
      // 会一直保持一行宽、超出卡片宽度的按钮全部被裁掉（用户实测「好多东西不见了」）。
      // 改为宽度由 LayoutCard 指定、行数由 MeasureHeaderHeight 手工测量。
      header = new FlowLayoutPanel { WrapContents = true, AutoSize = false, Margin = new Padding(0), Padding = new Padding(0) };
      Label badge = new Label
      {
        Text = row.kind == "para" ? "段落" : "行",
        AutoSize = true,
        BackColor = Color.FromArgb(232, 240, 254),
        ForeColor = Color.FromArgb(0, 102, 180),
        Padding = new Padding(3, 2, 3, 1),
        Margin = new Padding(0, 2, 4, 0)
      };
      header.Controls.Add(badge);

      numMm = new WheelNumeric { Minimum = 0, Maximum = 20, DecimalPlaces = 1, Increment = 0.5M, Value = (decimal)(row.mm > 0 ? row.mm : 0), Width = 40, Margin = new Padding(0, 2, 2, 0) };
      ToolTip tip = new ToolTip();
      tip.SetToolTip(numMm, "字号 mm，0 = 跟随全局字号");
      numMm.ValueChanged += delegate { Row.mm = (double)numMm.Value; owner.NotifyChanged(); };
      header.Controls.Add(numMm);

      chkBold = new CheckBox { Text = "粗", AutoSize = true, Checked = row.bold, Margin = new Padding(2, 5, 0, 0) };
      chkBold.CheckedChanged += delegate { Row.bold = chkBold.Checked; owner.NotifyChanged(); };
      header.Controls.Add(chkBold);

      cmbAlign = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 46, Margin = new Padding(2, 2, 2, 0) };
      cmbAlign.Items.AddRange(new object[] { "跟随", "居中", "右" });
      cmbAlign.SelectedIndex = row.align < 0 || row.align > 2 ? 0 : row.align;
      cmbAlign.SelectedIndexChanged += delegate { Row.align = cmbAlign.SelectedIndex; owner.NotifyChanged(); };
      header.Controls.Add(cmbAlign);

      chkShow = new CheckBox { Text = "印", AutoSize = true, Checked = row.show, Margin = new Padding(2, 5, 2, 0) };
      tip.SetToolTip(chkShow, "勾选 = 打印该条目；不勾 = 仅编辑区保留，标签上不输出");
      chkShow.CheckedChanged += delegate { Row.show = chkShow.Checked; owner.NotifyChanged(); };
      header.Controls.Add(chkShow);

      Font small = new Font("Microsoft YaHei UI", 8.5F);
      header.Controls.Add(IconBtn("↑", small, delegate { owner.MoveCard(this, -1); }));
      header.Controls.Add(IconBtn("↓", small, delegate { owner.MoveCard(this, 1); }));
      header.Controls.Add(IconBtn("×", small, delegate { owner.RemoveCard(this); }));

      Button btnDate = new Button { Text = "＋日期", Width = 48, Height = 23, FlatStyle = FlatStyle.Popup, Margin = new Padding(3, 2, 2, 0), Font = small, Tag = "ui" };
      tip.SetToolTip(btnDate, "在文本光标处插入日期代号（{today}/{today+N}），打印时解析为实际日期");
      btnDate.Click += delegate { ShowTokenMenu(btnDate); };
      header.Controls.Add(btnDate);

      if (row.kind != "para")
      {
        btnTail = new Button { Text = row.rightOn || HasTail(row) ? "移除行尾" : "＋行尾", Width = row.rightOn || HasTail(row) ? 66 : 50, Height = 23, FlatStyle = FlatStyle.Popup, Margin = new Padding(2, 2, 0, 0), Font = small, Tag = "ui" };
        tip.SetToolTip(btnTail, "行尾文字右对齐贴标签行尾（如储存条件）。默认隐藏，点此显示/移除");
        btnTail.Click += delegate { ToggleTail(); };
        header.Controls.Add(btnTail);
      }

      Controls.Add(header);

      // ---- 主文本编辑器 ----
      // 行条目压成单行高：RichTextBox 默认高度是 96px，不压缩的话每个行条目白白占三倍高度
      ed = new RichTextBox
      {
        BorderStyle = BorderStyle.FixedSingle,
        Font = new Font("Microsoft YaHei UI", 10F),
        Multiline = row.kind == "para",
        WordWrap = row.kind == "para",
        BackColor = Color.White
      };
      if (row.kind != "para") ed.Height = ed.Font.Height + 9;
      HookEditor(ed);
      ed.GotFocus += delegate { lastFocus = ed; };
      Controls.Add(ed);

      // ---- 行尾编辑器（默认隐藏）----
      tailPanel = new Panel { BackColor = Color.FromArgb(247, 247, 247), Visible = false };
      Label tailLbl = new Label { Text = "行尾", AutoSize = true, ForeColor = Color.DimGray, Font = small, Left = 4, Top = 4 };
      tailPanel.Controls.Add(tailLbl);
      edTail = new RichTextBox
      {
        BorderStyle = BorderStyle.FixedSingle,
        Font = new Font("Microsoft YaHei UI", 10F),
        Multiline = false,
        WordWrap = false,
        BackColor = Color.White,
        Left = 38, Top = 1,
        Height = 21
      };
      tailPanel.Controls.Add(edTail);
      HookEditor(edTail);
      edTail.GotFocus += delegate { lastFocus = edTail; };
      Controls.Add(tailPanel);

      // 回填（busy 防递归：TextChanged 写回同值无害，但触发 Changed 会打扰宿主）
      busy = true;
      ed.Text = row.text == null ? "" : row.text;
      edTail.Text = row.right == null ? "" : row.right;
      Recolor(ed);
      Recolor(edTail);
      busy = false;
      if (row.kind == "para") GrowEditor();
      bool tailOn = row.rightOn || HasTail(row);
      tailPanel.Visible = tailOn;
      if (btnTail != null) btnTail.Text = tailOn ? "移除行尾" : "＋行尾";
    }

    private static bool HasTail(DiyRow r) { return r.right != null && r.right.Trim().Length > 0; }

    private Button IconBtn(string text, Font f, EventHandler onClick)
    {
      Button b = new Button { Text = text, Size = new Size(19, 23), FlatStyle = FlatStyle.Popup, Margin = new Padding(1, 2, 1, 0), Font = f, Tag = "ui" };
      b.Click += onClick;
      return b;
    }

    public void FocusEditor()
    {
      ed.SelectionStart = ed.TextLength;
      ed.Focus();
    }

    // 挂接文本编辑器：实时写回绑定行 + 代号高亮 + 段落自动增高
    private void HookEditor(RichTextBox box)
    {
      box.TextChanged += delegate
      {
        if (busy) return;
        busy = true;
        if (box == ed) Row.text = box.Text; else Row.right = box.Text;
        Recolor(box);
        if (box == ed && Row.kind == "para") GrowEditor();
        busy = false;
        owner.NotifyChanged();
        if (box == ed && Row.kind != "para") owner.LayoutCards();   // 行尾显隐后重排
      };
    }

    // ＋日期：在最近聚焦的编辑器的光标处插入代号（替换选中内容）——
    // 这是「后续文字在哪」的答案：插在光标处，之后打字自然接在代号后面
    private void ShowTokenMenu(Button btn)
    {
      ContextMenuStrip m = new ContextMenuStrip();
      string[] items = { "今天  {today}", "明天  {today+1}", "后天  {today+2}", "7天后  {today+7}", "30天后  {today+30}" };
      string[] tokens = { "{today}", "{today+1}", "{today+2}", "{today+7}", "{today+30}" };
      for (int i = 0; i < items.Length; i++)
      {
        string tk = tokens[i];
        m.Items.Add(items[i], null, delegate
        {
          RichTextBox target = lastFocus != null ? lastFocus : ed;
          if (target == edTail && !tailPanel.Visible) target = ed;   // 行尾已移除时兜底插主文本
          target.SelectedText = tk;
        });
      }
      m.Show(btn, new Point(0, btn.Height + 2));
    }

    // 行尾区显隐：开 = 展示右侧行尾编辑区；关 = 清空行尾并收起
    private void ToggleTail()
    {
      bool on = !tailPanel.Visible;
      tailPanel.Visible = on;
      if (!on)
      {
        busy = true;
        edTail.Text = "";
        Row.right = "";
        busy = false;
      }
      Row.rightOn = on;
      btnTail.Text = on ? "移除行尾" : "＋行尾";
      btnTail.Width = on ? 66 : 50;   // 文本长度差一截，AutoSize 会把按钮撑到 75px 宽，改手动收窄
      if (on) { edTail.Focus(); edTail.SelectionStart = edTail.TextLength; }
      owner.LayoutCards(true, true);
      owner.NotifyChanged();
    }

    // 段落自动增高：按末字符的绘制位置 + 行高估算实际占高，2 行起步
    private void GrowEditor()
    {
      int lineH = ed.Font.Height;
      int h = ed.GetPositionFromCharIndex(Math.Max(0, ed.TextLength - 1)).Y + lineH + 8;
      if (h < lineH * 2 + 8) h = lineH * 2 + 8;
      if (ed.Height != h) ed.Height = h;
    }

    // {today}/{today+N} 代号高亮：默认深灰、代号蓝。整段重设颜色代价小（条目文本都很短）
    private static void Recolor(RichTextBox box)
    {
      if (box.TextLength == 0) return;
      int sel = box.SelectionStart;
      int len = box.SelectionLength;
      box.SelectAll();
      box.SelectionColor = TextColor;
      foreach (Match m in RxToday.Matches(box.Text))
      {
        box.Select(m.Index, m.Length);
        box.SelectionColor = TokenColor;
      }
      box.SelectionLength = 0;
      if (sel <= box.TextLength) box.SelectionStart = sel;
      if (len > 0 && sel + len <= box.TextLength) box.Select(sel, len);
      box.SelectionColor = TextColor;
    }

    // 卡片布局：工具栏（可换行）在上，主文本 + 可选行尾同行；高度按内容
    internal void LayoutCard(int w)
    {
      Width = w;   // 卡片自身宽度必须跟随容器：漏设则保持默认 200px，超宽的工具栏/编辑框全被裁掉
      // 工具栏高度不能用 GetPreferredSize 预测：它对「给定宽度下换行需要多高」的预测
      // 与引擎实排对不上（两个方向都偏过：预测 54/实排 28、预测 2 行/实排 1 行）。
      // 改为先给足高度让 FlowLayoutPanel 真实排版，再按子控件实际底缘收高——与引擎零误差。
      header.SetBounds(0, 0, w, 400);
      header.PerformLayout();
      int hh = 0;
      foreach (Control c in header.Controls)
        if (c.Visible && c.Bottom + c.Margin.Bottom > hh) hh = c.Bottom + c.Margin.Bottom;
      if (hh < 24) hh = 24;
      header.SetBounds(0, 0, w, hh + header.Padding.Bottom);
      int tailH = 24;
      bool tailOn = tailPanel.Visible;
      int tailW = tailOn ? Math.Min(170, Math.Max(120, w / 3)) : 0;
      int eh = ed.Height;
      int h = Math.Max(eh, tailOn ? tailH : 0);
      ed.SetBounds(0, hh + header.Padding.Bottom + 1, w - (tailW > 0 ? tailW + 4 : 0), eh);
      if (tailOn)
      {
        tailPanel.SetBounds(w - tailW, hh + header.Padding.Bottom + 1, tailW, tailH);
        edTail.Width = tailW - 44;
      }
      Height = hh + header.Padding.Bottom + 1 + h + 2;
    }
  }
}
