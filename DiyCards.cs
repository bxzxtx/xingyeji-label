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
      BackColor = CanvasColor;
      // 无边框：主窗右下角与新增/编辑弹窗共用本控件，统一去掉外框线（用户反馈「diy 界面取消边框」）。
      // 容器辨识改用色阶而不是线：灰蓝画布上的浅灰蓝卡片一眼可辨（用户反馈「容器要有明显的占用」）
      BorderStyle = BorderStyle.None;
      stack = new CardStack();
      Controls.Add(stack);
      Resize += delegate { LayoutCards(false, false); };
    }

    // WS_EX_COMPOSITED：让 DIY 卡片树（含工具栏/下拉框/文本框）在窗口尺寸变化时
    // 由系统一次性合成上屏，消除「一条条线慢慢闪动」的逐子控件重绘（用户实测）。
    protected override CreateParams CreateParams
    {
      get
      {
        CreateParams cp = base.CreateParams;
        cp.ExStyle |= 0x02000000;   // WS_EX_COMPOSITED
        return cp;
      }
    }

    // 三层色阶（无边框线但有明确层次）：画布灰蓝 → 卡片浅灰蓝 → 输入区纯白。
    // 上轮去掉描边后卡片与画布同白，「容器看不出来、两个条目看不出是两条」（用户截图反馈）；
    // 用户同时明确不要边框线 → 改用背景色差呈现容器占用。
    internal static readonly Color CanvasColor = Color.FromArgb(226, 232, 241);   // 画布：灰蓝
    internal static readonly Color CardColor = Color.FromArgb(243, 246, 250);     // 卡片：浅灰蓝
    internal static readonly Color HeaderBand = Color.FromArgb(223, 231, 243);    // 工具条色带：比卡片深一档

    // 卡片承载层同样双缓冲：↑↓ 排序/增删时整块一次重绘。
    private class CardStack : Panel
    {
      public CardStack()
      {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        BackColor = CanvasColor;
      }
    }

    public int Count { get { return rows.Count; } }
    public List<DiyRow> Rows { get { return rows; } }

    // 只读态（主窗编辑锁生效时）：隐藏每张卡片的工具栏、文本编辑器改 ReadOnly，
    // 只呈现标签信息；解锁后恢复工具栏与边框，进入编辑模式。
    private bool readOnly;
    public bool ReadOnly
    {
      get { return readOnly; }
      set
      {
        if (readOnly == value) return;
        readOnly = value;
        foreach (Control c in stack.Controls)
        {
          DiyCard card = c as DiyCard;
          if (card != null) card.SetReadOnly(readOnly);
        }
        // 工具栏显隐会改变每张卡片高度：必须立即整体重排并合成重绘。
        // 此前只切 header.Visible 不重排，解锁后 header 高度仍是 0（只看到文本框），
        // 要等最大化触发 Resize 才把工具栏刷出来（用户实测）。
        LayoutCards(false, true);
      }
    }

    // 绑定数据并重建卡片（编辑既有预设/草稿时用；传副本，弹窗取消不污染原数据）
    public void SetData(List<DiyRow> data)
    {
      rows = data == null ? new List<DiyRow>() : data;
      Rebuild();
    }

    // 卡片是否仍与 data 逐位对应（同一 List 且每张卡绑定的 row 对象 == 列表元素）。
    // 外部原地改列表（示例/选中 DIY 预设：Clear+Add 换新 row 对象）会打破对应关系，
    // 宿主据此决定要不要 SetData 重建——只比 List 引用会漏掉这类改动。
    public bool MatchesDraft(List<DiyRow> data)
    {
      if (!object.ReferenceEquals(rows, data)) return false;
      if (stack.Controls.Count != rows.Count) return false;
      for (int i = 0; i < rows.Count; i++)
      {
        DiyCard c = stack.Controls[i] as DiyCard;
        if (c == null || !object.ReferenceEquals(c.Row, rows[i])) return false;
      }
      return true;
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

    // 键值对条目：同一行分别输入「字段」与「值」，打印/预览合成单行「字段：值」
    public void AddKv()
    {
      DiyRow r = new DiyRow();
      r.id = "dr_" + Guid.NewGuid().ToString("N").Substring(0, 8);
      r.kind = "kv";
      DiyCard card = AppendCard(r);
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
      if (readOnly) card.SetReadOnly(true);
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
      {
        DiyCard card = new DiyCard(r, this);
        if (readOnly) card.SetReadOnly(true);   // SetData/Rebuild 重建卡片时同样保持只读态
        stack.Controls.Add(card);
      }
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
        int barW = SystemInformation.VerticalScrollBarWidth;
        // 左 8px 边距 + 右贴到滚动条边界（仅留 2px 呼吸缝）：
        // 此前 w 多减了 8 且卡片贴 x=0，表现为「右侧空一截、左侧反而不留边距」（用户截图反馈）
        int left = 8;
        int w = ClientSize.Width - barW - left - 2;
        if (w < 200) w = 200;
        int y = 2;
        foreach (Control c in stack.Controls)
        {
          DiyCard card = c as DiyCard;
          if (card == null) continue;
          card.LayoutCard(w);
          c.Top = y;
          c.Left = left;
          y += c.Height + 10;   // 间距 10px：灰蓝画布透出更宽缝隙，两条目一眼分开（用户反馈）
        }
        // 内容底缘不计最后一张卡后的 7px 间距：否则卡片明明放得下（底缘 ≤ 可视高）
        // 却因为 y+2 超出 5px 而常驻一条多余的滚动条
        int contentBottom = stack.Controls.Count > 0 ? y - 8 : y;   // 不计最后一张卡后的 10px 间距（减 2px 顶部 y=2 起）
        int sh = Math.Max(contentBottom, ClientSize.Height);
        // stack 宽度永远预留垂直滚动条宽度：stack 一旦比可用宽度宽哪怕 1px，AutoScroll
        // 会先弹横向滚动条（又吃掉 17px 高度），横/竖滚动状态互相打架，最终卡在
        // 「条目超出可视区、却只有横向滚动条没有垂直滚动条」的坏状态
        // （用户实测「点示例后条目超出界面，没有自动显示滚动条」）。
        // 宽度恒定预留后卡片宽也不再随滚动条显隐变化（w 同源），最大化/还原不跳动。
        int sw = ClientSize.Width - barW;
        if (sw < 200) sw = 200;
        // 尺寸未变时不赋值：避免 AutoScroll 容器反复触发布局回环
        if (stack.Width != sw || stack.Height != sh)
          stack.SetBounds(0, 0, sw, sh);
      }
      finally
      {
        stack.ResumeLayout(false);
        // ResumeLayout(true)（而不是 false）：改 stack 尺寸发生在 SuspendLayout 期间，
        // false 不触发收尾布局，AutoScroll 的滚动条显隐就不重算——内容已超高却不出
        // 滚动条（用户实测「条目超出界面，没有自动显示滚动条」的另一半根因）
        ResumeLayout(true);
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
    private RichTextBox ed;        // 主文本（kv 时作「值」输入框）
    private RichTextBox edKey;     // kv 时的「字段」输入框
    private Panel kvPanel;         // kv 单行容器：字段 + ： + 值
    private Label kvColon;
    private RichTextBox edTail;    // 行尾
    private Panel tailPanel;
    private ComboBox cmbAlign, cmbFont;
    private WheelNumeric numMm;
    private CheckBox chkBold, chkShow;
    private Button btnTail;
    private RichTextBox lastFocus; // 最近聚焦的编辑器：＋日期插到它的光标处
    private bool busy;             // 着色/回填防递归
    private int headerW = -1;      // 工具栏高度缓存：宽度/显隐未变时跳过 400px 实排往返
    private bool headerVis = true;
    private int headerH;

    public DiyCard(DiyRow row, DiyCards owner)
    {
      this.owner = owner;
      this.Row = row;
      BackColor = DiyCards.CardColor;
      // 无描边线：容器占用靠「灰蓝画布上的浅灰蓝卡片 + 白色输入区」三层色阶呈现（用户反馈）
      SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);

      // ---- 工具栏：徽标 / 字号 / 粗 / 对齐 / 印 / ↑ ↓ × / ＋日期 / ＋行尾 ----
      // AutoSize 必须关：AutoSize 容器的 GetPreferredSize 不按父容器宽度换行（实测返回单行 381px），
      // 会一直保持一行宽、超出卡片宽度的按钮全部被裁掉（用户实测「好多东西不见了」）。
      // 改为宽度由 LayoutCard 指定、行数由 MeasureHeaderHeight 手工测量。
      header = new FlowLayoutPanel { WrapContents = true, AutoSize = false, Margin = new Padding(0), Padding = new Padding(0) };
      // 工具栏色带铺满卡片整行（含右侧空位，视觉上工具条区域完整），深一档与卡底区分
      header.BackColor = DiyCards.HeaderBand;
      Label badge = new Label
      {
        Text = row.kind == "para" ? "段落" : (row.kind == "kv" ? "键值" : "行"),
        AutoSize = true,
        BackColor = Color.FromArgb(232, 240, 254),
        ForeColor = Color.FromArgb(0, 102, 180),
        Padding = new Padding(3, 2, 3, 1),
        Margin = new Padding(0, 2, 4, 0)
      };
      header.Controls.Add(badge);

      ToolTip tip = new ToolTip();
      // 条目字体下拉：与排版页共用 FontCatalog（含「华文行楷」手写体）；「默认字体」= 用排版页全局字体
      cmbFont = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 106, Margin = new Padding(2, 2, 2, 0) };
      cmbFont.Items.Add("默认字体");
      cmbFont.Items.AddRange(FontCatalog.Installed());
      int fi = string.IsNullOrEmpty(row.font) ? 0 : cmbFont.Items.IndexOf(row.font);
      if (fi < 0) { cmbFont.Items.Add(row.font); fi = cmbFont.Items.Count - 1; }  // 兼容旧数据/手填字体
      cmbFont.SelectedIndex = fi;
      tip.SetToolTip(cmbFont, "条目字体（默认字体 = 用排版页全局字体；「手写体（内置）」随程序附带，Win7 无需安装即可用）");
      cmbFont.SelectedIndexChanged += delegate
      {
        Row.font = cmbFont.SelectedIndex == 0 ? "" : (string)cmbFont.SelectedItem;
        ApplyEditorFont();
        owner.NotifyChanged();
      };
      header.Controls.Add(cmbFont);

      // 62px：56px 在 125%/150% DPI 下「0.0」仍被上下调节按钮压住显示不全（用户截图实测）
      numMm = new WheelNumeric { Minimum = 0, Maximum = 20, DecimalPlaces = 1, Increment = 0.5M, Value = (decimal)(row.mm > 0 ? row.mm : 0), Width = 62, Margin = new Padding(0, 2, 2, 0) };
      tip.SetToolTip(numMm, "字号 mm，0 = 跟随全局字号");
      numMm.ValueChanged += delegate { Row.mm = (double)numMm.Value; owner.NotifyChanged(); };
      header.Controls.Add(numMm);

      chkBold = new CheckBox { Text = "粗", AutoSize = true, Checked = row.bold, Margin = new Padding(2, 5, 0, 0) };
      chkBold.CheckedChanged += delegate { Row.bold = chkBold.Checked; owner.NotifyChanged(); };
      header.Controls.Add(chkBold);

      // 92px：78px 在 Win7 125%/150% DPI 下「默认对齐」仍被裁成「默认对」（用户截图实测）
      cmbAlign = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 92, Margin = new Padding(2, 2, 2, 0) };
      cmbAlign.Items.AddRange(new object[] { "默认对齐", "居中", "右" });
      cmbAlign.SelectedIndex = row.align < 0 || row.align > 2 ? 0 : row.align;
      tip.SetToolTip(cmbAlign, "默认对齐 = 按全局「水平居中」设置；居中 / 右 = 本条单独指定");
      cmbAlign.SelectedIndexChanged += delegate { Row.align = cmbAlign.SelectedIndex; owner.NotifyChanged(); };
      header.Controls.Add(cmbAlign);

      chkShow = new CheckBox { Text = "印", AutoSize = true, Checked = row.show, Margin = new Padding(2, 5, 2, 0) };
      tip.SetToolTip(chkShow, "勾选 = 打印该条目；不勾 = 仅编辑区保留，标签上不输出");
      chkShow.CheckedChanged += delegate { Row.show = chkShow.Checked; owner.NotifyChanged(); };
      header.Controls.Add(chkShow);

      Font small = new Font("Microsoft YaHei UI", 8.5F);

      Button btnDate = new Button { Text = "＋日期", Width = 48, Height = 23, FlatStyle = FlatStyle.Flat, Margin = new Padding(3, 2, 2, 0), Font = small, Tag = "ui" };
      Theme.ToolButton(btnDate);
      tip.SetToolTip(btnDate, "在文本光标处插入日期代号（{today}/{today+N}），打印时解析为实际日期");
      btnDate.Click += delegate { ShowTokenMenu(btnDate); };
      header.Controls.Add(btnDate);

      if (row.kind != "para")
      {
        btnTail = new Button { Text = row.rightOn || HasTail(row) ? "移除行尾" : "＋行尾", Width = row.rightOn || HasTail(row) ? 66 : 50, Height = 23, FlatStyle = FlatStyle.Flat, Margin = new Padding(2, 2, 0, 0), Font = small, Tag = "ui" };
        Theme.ToolButton(btnTail);
        tip.SetToolTip(btnTail, "行尾文字右对齐贴标签行尾（如储存条件）。默认隐藏，点此显示/移除");
        btnTail.Click += delegate { ToggleTail(); };
        header.Controls.Add(btnTail);
      }

      // ↑↓× 排到最末：高频的文字设置（字体/字号/粗/对齐/印）在左，低频的排序删除在右，
      // 减少误点排序删除按钮（用户实测容易点错）
      header.Controls.Add(IconBtn("↑", small, delegate { owner.MoveCard(this, -1); }));
      header.Controls.Add(IconBtn("↓", small, delegate { owner.MoveCard(this, 1); }));
      header.Controls.Add(IconBtn("×", small, delegate { owner.RemoveCard(this); }));

      Controls.Add(header);

      // ---- 主文本编辑器 ----
      // 行条目压成单行高：RichTextBox 默认高度是 96px，不压缩的话每个行条目白白占三倍高度
      // 编辑态带 FixedSingle 边框 + 纯白底：输入区一眼可辨（用户反馈「输入框不明显、
      // 键值对两个输入框看不出来是两个表单」）；只读态仍无边框融卡底（SetReadOnly 切换）
      ed = new RichTextBox
      {
        BorderStyle = BorderStyle.FixedSingle,
        Font = new Font("Microsoft YaHei UI", 10F),
        Multiline = row.kind == "para",
        WordWrap = row.kind == "para",
        BackColor = Color.White
      };
      if (row.kind != "para") ed.Height = ed.Font.Height + 12;   // FixedSingle 边框占位，比无边框多留 3px
      HookEditor(ed);
      ed.GotFocus += delegate { lastFocus = ed; };
      if (row.kind == "kv")
      {
        // 键值对：字段与值同排一行，输入内容合成单行「字段：值」（行改为单行，内容为一行）
        // 容器回到卡底色：两个带边框白底输入框 + 冒号，一眼看出是两个表单
        kvPanel = new Panel { BackColor = DiyCards.CardColor };
        edKey = new RichTextBox
        {
          BorderStyle = BorderStyle.FixedSingle,
          Font = new Font("Microsoft YaHei UI", 10F),
          Multiline = false, WordWrap = false,
          BackColor = Color.White,
          Left = 0, Top = 1, Width = 100, Height = ed.Height - 2
        };
        kvColon = new Label { Text = "：", AutoSize = true, Left = 104, Top = 2, ForeColor = Color.DimGray };
        HookEditor(edKey);
        edKey.GotFocus += delegate { lastFocus = edKey; };
        kvPanel.Controls.Add(edKey);
        kvPanel.Controls.Add(kvColon);
        kvPanel.Controls.Add(ed);
        Controls.Add(kvPanel);
      }
      else Controls.Add(ed);

      // ---- 行尾编辑器（默认隐藏）----
      tailPanel = new Panel { BackColor = DiyCards.CardColor, Visible = false };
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
        Height = 23
      };
      tailPanel.Controls.Add(edTail);
      HookEditor(edTail);
      edTail.GotFocus += delegate { lastFocus = edTail; };
      Controls.Add(tailPanel);

      // 回填（busy 防递归：TextChanged 写回同值无害，但触发 Changed 会打扰宿主）
      busy = true;
      if (row.kind == "kv")
      {
        // 兼容旧数据/外部 JSON：只有 text 时按首个冒号拆回字段与值，避免双框空白
        if (string.IsNullOrEmpty(row.label) && string.IsNullOrEmpty(row.value) && !string.IsNullOrEmpty(row.text))
        {
          int cp = row.text.IndexOf('：');
          if (cp < 0) cp = row.text.IndexOf(':');
          if (cp >= 0) { row.label = row.text.Substring(0, cp); row.value = row.text.Substring(cp + 1); }
          else row.value = row.text;
        }
        edKey.Text = row.label == null ? "" : row.label;
        ed.Text = row.value == null ? "" : row.value;
        Recolor(edKey);
      }
      else ed.Text = row.text == null ? "" : row.text;
      edTail.Text = row.right == null ? "" : row.right;
      Recolor(ed);
      Recolor(edTail);
      busy = false;
      if (row.kind == "para") GrowEditor();
      bool tailOn = row.rightOn || HasTail(row);
      tailPanel.Visible = tailOn;
      if (btnTail != null) btnTail.Text = tailOn ? "移除行尾" : "＋行尾";
      if (!string.IsNullOrEmpty(row.font)) ApplyEditorFont();
    }

    // 按条目字体同步编辑区预览（所见即所得）：空 = 跟随默认 UI 字体；
    // 打印时由 Engine.BuildDiy/BuildFree 用同一 Row.font 覆盖 j.fontName。
    private void ApplyEditorFont()
    {
      string fam = FontCatalog.FamilyOf(string.IsNullOrEmpty(Row.font) ? "Microsoft YaHei UI" : Row.font);
      ApplyBoxFont(ed, fam);
      if (edKey != null) ApplyBoxFont(edKey, fam);
      ApplyBoxFont(edTail, fam);
      if (edKey != null) Recolor(edKey);
      Recolor(ed);
      Recolor(edTail);
      if (Row.kind == "para") { GrowEditor(); owner.LayoutCards(); }
    }

    private static void ApplyBoxFont(RichTextBox box, string family)
    {
      Font f = null;
      try
      {
        System.Drawing.FontFamily pf = PrivateFonts.Find(family);
        f = pf != null ? new Font(pf, 10F) : new Font(family, 10F);
      }
      catch { f = new Font("Microsoft YaHei UI", 10F); }
      Font old = box.Font;
      box.Font = f;
      if (old != null) old.Dispose();
    }

    private static bool HasTail(DiyRow r) { return r.right != null && r.right.Trim().Length > 0; }

    private Button IconBtn(string text, Font f, EventHandler onClick)
    {
      Button b = new Button { Text = text, Size = new Size(19, 23), FlatStyle = FlatStyle.Flat, Margin = new Padding(1, 2, 1, 0), Font = f, Tag = "ui" };
      Theme.ToolButton(b);
      b.Click += onClick;
      return b;
    }

    public void FocusEditor()
    {
      RichTextBox focus = edKey != null ? edKey : ed;   // 键值对先聚焦「字段」输入框
      focus.SelectionStart = focus.TextLength;
      focus.Focus();
    }

    // 只读显示：工具栏隐藏、文本无边框融卡底（像纯信息展示）；
    // 解锁后恢复编辑态 = FixedSingle 边框 + 纯白输入区（用户反馈「输入框不明显」）
    internal void SetReadOnly(bool on)
    {
      header.Visible = !on;
      ed.ReadOnly = on;
      ed.BorderStyle = on ? BorderStyle.None : BorderStyle.FixedSingle;
      ed.BackColor = on ? DiyCards.CardColor : Color.White;
      if (edKey != null)
      {
        edKey.ReadOnly = on;
        edKey.BorderStyle = on ? BorderStyle.None : BorderStyle.FixedSingle;
        edKey.BackColor = on ? DiyCards.CardColor : Color.White;
      }
      if (kvColon != null) kvColon.ForeColor = on ? Color.FromArgb(40, 40, 40) : Color.DimGray;
      edTail.ReadOnly = on;
      edTail.BorderStyle = on ? BorderStyle.None : BorderStyle.FixedSingle;
      edTail.BackColor = on ? DiyCards.CardColor : Color.White;
      tailPanel.BackColor = on ? DiyCards.CardColor : DiyCards.HeaderBand;   // 编辑态深一档与白输入区区分
    }

    // 挂接文本编辑器：实时写回绑定行 + 代号高亮 + 段落自动增高
    private void HookEditor(RichTextBox box)
    {
      box.TextChanged += delegate
      {
        if (busy) return;
        busy = true;
        if (box == edKey) Row.label = box.Text;
        else if (box == ed && Row.kind == "kv") Row.value = box.Text;
        else if (box == ed) Row.text = box.Text;
        else Row.right = box.Text;
        if (Row.kind == "kv") Row.SyncKvText();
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

    // 段落自动增高：按末字符的绘制位置 + 行高估算实际占高，2 行起步。
    // 宽度太窄（<60px，多半是构造后尚未排版）时测量会折出夸张行数 → 巨大空白编辑框，
    // 此时直接取 2 行最小高度，等 LayoutCard 给足真实宽度后再重算。
    private void GrowEditor()
    {
      int lineH = ed.Font.Height;
      int h;
      if (ed.Width < 60)
      {
        h = lineH * 2 + 8;
      }
      else
      {
        h = ed.GetPositionFromCharIndex(Math.Max(0, ed.TextLength - 1)).Y + lineH + 8;
        if (h < lineH * 2 + 8) h = lineH * 2 + 8;
        // 折行估算的硬上限：测量异常时最多 40 行，防止把编辑区撑成整屏空白
        if (h > lineH * 40 + 8) h = lineH * 40 + 8;
      }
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

    // 卡片布局：工具栏（可换行）在上，主文本 + 可选行尾同行；高度按内容。
    // 子控件整体内缩 1px 给描边留线，否则编辑器/工具栏会压住边线（描边只画一半）
    internal void LayoutCard(int w)
    {
      SuspendLayout();
      try
      {
        Width = w;   // 卡片自身宽度必须跟随容器：漏设则保持默认 200px，超宽的工具栏/编辑框全被裁掉
        int iw = w - 2;
        // 工具栏高度不能用 GetPreferredSize 预测：它对「给定宽度下换行需要多高」的预测
        // 与引擎实排对不上（两个方向都偏过：预测 54/实排 28、预测 2 行/实排 1 行）。
        // 改为先给足高度让 FlowLayoutPanel 真实排版，再按子控件实际底缘收高——与引擎零误差。
        // 仅在宽度/显隐变化时重测：最大化/还原时宽度常不变，跳过 400px 高→收高的往返，
        // 消除逐卡重排与「一条条线慢慢闪动」（用户实测）。
        if (headerW != iw || headerVis != header.Visible)
        {
          headerW = iw;
          headerVis = header.Visible;
          headerH = 0;
          // 关键：此处绝不能 SuspendLayout——挂起状态下 PerformLayout 是空操作，
          // 读到的是子控件上一次排版的旧位置。运行中新加的卡片（chips/＋键值对/＋段落）
          // 的 header 还停留在默认 200px 宽的 3~4 行旧排布 → headerH 被缓存成 ~102px，
          // 工具栏按钮下方出现 ~75px 空白（用户实测截图）；构造期卡片因 Show 布局风暴
          // 恰好重排过才侥幸正确。测量期间卡片自身 SuspendLayout + 双缓冲，不会闪。
          header.SetBounds(1, 1, iw, 400);
          header.PerformLayout();
          int hh = 0;
          if (header.Visible)
          {
            foreach (Control c in header.Controls)
              if (c.Visible && c.Bottom + c.Margin.Bottom > hh) hh = c.Bottom + c.Margin.Bottom;
            if (hh < 24) hh = 24;
          }
          headerH = hh + header.Padding.Bottom;
          header.SetBounds(1, 1, iw, headerH);
        }
        int tailH = 24;
        bool tailOn = tailPanel.Visible;
        int tailW = tailOn ? Math.Min(170, Math.Max(120, iw / 3)) : 0;
        int edW = iw - (tailW > 0 ? tailW + 4 : 0);
        // 段落高度必须按「当前真实宽度」重算：构造/输入时容器可能还是窄宽度（RichTextBox
        // 默认 100px），GrowEditor 按窄宽度折行测出巨大的高度；LayoutCard 若只沿用旧高度，
        // 卡片会带一大截空白编辑区（用户实测「最大化后 diy 区大片空白」，宽窄切换后不消失）。
        if (Row.kind != "kv" && ed.Width != edW) ed.Width = edW;
        if (Row.kind == "para") GrowEditor();
        int eh = ed.Height;
        int h = Math.Max(eh, tailOn ? tailH : 0);
        int contentTop = headerH + 2;   // 1px 描边 + 1px 与工具栏的间隔
        if (Row.kind == "kv")
        {
          // 键值对：字段 + 冒号 + 值同排单行，输入内容合成单行「字段：值」
          kvPanel.SetBounds(1, contentTop, edW, eh);
          edKey.SetBounds(0, 1, 100, eh - 2);
          kvColon.Left = 104;
          ed.SetBounds(128, 1, Math.Max(40, edW - 128), eh - 2);
        }
        else ed.SetBounds(1, contentTop, edW, eh);
        if (tailOn)
        {
          tailPanel.SetBounds(1 + iw - tailW, contentTop, tailW, tailH);
          edTail.Width = tailW - 44;
        }
        Height = contentTop + h + 2;
      }
      finally { ResumeLayout(false); }
    }
  }
}
