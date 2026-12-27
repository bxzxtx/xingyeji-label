using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

// 轻量现代主题：零依赖、无资源文件、无第三方 DLL，纯 WinForms 原生样式。
// 设计约束：Win7 SP1 + .NET 3.5 可编译；不动业务逻辑；既有 96DPI 基线缩放照常生效。
// 用法：窗体控件构建完成后调用 Theme.Apply(this)。
public static class Theme
{
  // 中性浅灰底 + 蓝色强调色；不引入深色模式，避免 GDI+ 自绘与 Win7 兼容风险
  public static readonly Color Page = Color.FromArgb(247, 249, 252);
  public static readonly Color Surface = Color.White;
  public static readonly Color Border = Color.FromArgb(220, 227, 235);
  public static readonly Color Text = Color.FromArgb(31, 41, 55);
  public static readonly Color Muted = Color.FromArgb(107, 119, 133);
  public static readonly Color Accent = Color.FromArgb(37, 99, 235);
  public static readonly Color AccentHover = Color.FromArgb(29, 78, 216);
  public static readonly Color AccentSoft = Color.FromArgb(232, 240, 254);
  // 悬停配色：浅蓝底 + 深蓝字（对比度约 5:1），边框保持恒定，不再出现「左/上边框消失」
  public static readonly Color HoverBg = Color.FromArgb(219, 234, 254);
  public static readonly Color HoverText = Color.FromArgb(29, 78, 216);
  public static readonly Color PressBg = Color.FromArgb(191, 219, 254);
  // 网格线：此前 #E5EAF0 太淡，Win7 上几乎看不见；加深到 #B9C4D0，横竖线都清晰可辨
  public static readonly Color GridLine = Color.FromArgb(185, 196, 208);
  public static readonly Color Stripe = Color.FromArgb(250, 252, 254);
  public static readonly Color Header = Color.FromArgb(241, 245, 249);

  private static bool rendererSet;

  // 递归给窗体及子控件套用主题。带 Tag 的按钮都是筛选 chip（由 Update*ChipStyles 单独着色），
  // 这里跳过以免把选中态冲掉。
  public static void Apply(Control root)
  {
    if (root == null) return;
    Form f = root as Form;
    if (f != null)
    {
      f.BackColor = Page;
      if (!rendererSet)
      {
        try { ToolStripManager.Renderer = new ToolStripProfessionalRenderer(new ThemeColorTable()); }
        catch { }
        rendererSet = true;
      }
    }
    Panel p = root as Panel;
    if (p != null && p.BackColor == SystemColors.Control) p.BackColor = Surface;
    FlowLayoutPanel fl = root as FlowLayoutPanel;
    if (fl != null && fl.BackColor == SystemColors.Control) fl.BackColor = Surface;
    TabControl tc = root as TabControl;
    if (tc != null)
    {
      tc.BackColor = Surface;
      foreach (TabPage tp in tc.TabPages) tp.BackColor = Surface;
    }
    DataGridView g = root as DataGridView;
    if (g != null) StyleGrid(g);
    ListBox lb = root as ListBox;
    if (lb != null && lb.DrawMode == DrawMode.OwnerDrawFixed)
    {
      lb.BackColor = Surface;
      lb.BorderStyle = BorderStyle.None;
    }
    Button b = root as Button;
    if (b != null && b.Tag == null) StyleButton(b);
    foreach (Control c in root.Controls) Apply(c);
  }

  private static bool IsPrimary(Button b)
  {
    if (b == null || b.Text == null) return false;
    string t = b.Text;
    return t.StartsWith("打印全部") || t == "+ 加入队列" || t == "全部加入" ||
           t == "保存" || t == "确定";
  }

  private static readonly System.Collections.Generic.Dictionary<Button, Font> baseFonts =
    new System.Collections.Generic.Dictionary<Button, Font>();
  private static bool fittingFont;

  // Dock=Fill 的按钮不能靠加宽解决（宽度由父容器决定），改为按实测文字宽度自动缩字号，
  // 保证 Win7 125%/150% DPI + 缺失「Microsoft YaHei UI」字体回退时 4 个汉字仍完整显示
  //（用户截图：「加入队列 / 更新预设 / 编辑预设 / 存为预设 / 删除预设」都被截成 3 个字）。
  public static void FitButtonFont(Button b)
  {
    if (fittingFont || b == null || b.Dock == DockStyle.None || b.Text == null || b.Text.Length == 0) return;
    fittingFont = true;
    try
    {
      Font baseFont;
      if (!baseFonts.TryGetValue(b, out baseFont))
      {
        baseFont = b.Font;
        baseFonts[b] = baseFont;
        b.Resize += delegate(object s, EventArgs e) { FitButtonFont(s as Button); };
        b.Disposed += delegate(object s, EventArgs e) { baseFonts.Remove(s as Button); };
      }
      int avail = b.ClientSize.Width - 10;
      if (avail <= 0) return;
      float size = baseFont.Size;
      while (size > 6.0f)
      {
        using (Font f = new Font(baseFont.FontFamily, size, baseFont.Style, baseFont.Unit))
          if (TextRenderer.MeasureText(b.Text, f).Width <= avail) break;
        size -= 0.5f;
      }
      // 不用 Font.Equals（不同实例可能判不等导致反复赋值→Resize→重入死循环）
      if (Math.Abs(b.Font.Size - size) > 0.01f)
        using (Font fit = new Font(baseFont.FontFamily, size, baseFont.Style, baseFont.Unit))
          b.Font = fit;
    }
    finally { fittingFont = false; }
  }

  public static void StyleButton(Button b)
  {
    if (b == null) return;
    // DPI-aware 后字体按真实 DPI 渲染变大（125% 下 9pt≈15px），硬编码宽度装不下中文按钮
    // （「保存/取消/新增分组」等）。按实测字体宽度补足（只增不减），保证文字不被截。
    if (!b.AutoSize && b.Text != null && b.Text.Length > 0 && b.Dock == DockStyle.None)
    {
      int needW = TextRenderer.MeasureText(b.Text, b.Font).Width + 16;
      int needH = TextRenderer.MeasureText(b.Text, b.Font).Height + 10;
      if (b.Width < needW) b.Width = needW;
      if (b.Height < needH) b.Height = needH;
    }
    FitButtonFont(b);
    bool primary = IsPrimary(b);
    b.FlatStyle = FlatStyle.Flat;
    b.FlatAppearance.BorderSize = 1;
    b.FlatAppearance.BorderColor = primary ? Accent : Border;
    b.FlatAppearance.MouseOverBackColor = primary ? AccentHover : HoverBg;
    b.FlatAppearance.MouseDownBackColor = primary ? AccentHover : PressBg;
    b.BackColor = primary ? Accent : Surface;
    b.ForeColor = primary ? Color.White : Text;
    b.UseVisualStyleBackColor = false;
    // 悬停只改背景色与文字色，四边边框保持恒定（此前改 BorderColor / Popup 立体效果
    // 会让 Win7 上「左边和上边线消失」，用户实测反馈）
    b.MouseEnter += delegate(object s, EventArgs e)
    {
      Button x = s as Button;
      if (x == null || !x.Enabled) return;
      bool pm = IsPrimary(x);
      x.BackColor = pm ? AccentHover : HoverBg;
      x.ForeColor = pm ? Color.White : HoverText;
    };
    b.MouseLeave += delegate(object s, EventArgs e)
    {
      Button x = s as Button;
      if (x == null) return;
      bool pm = IsPrimary(x);
      x.BackColor = pm ? Accent : Surface;
      x.ForeColor = pm ? Color.White : Text;
    };
  }

  // DIY 条目工具按钮 / 排序小按钮：Flat + 恒定 1px 边框 + 悬停浅蓝底深蓝字（不再用 Popup）
  public static void ToolButton(Button b)
  {
    if (b == null) return;
    b.FlatStyle = FlatStyle.Flat;
    b.FlatAppearance.BorderSize = 1;
    b.FlatAppearance.BorderColor = Border;
    b.FlatAppearance.MouseOverBackColor = HoverBg;
    b.FlatAppearance.MouseDownBackColor = PressBg;
    b.BackColor = Surface;
    b.ForeColor = Text;
    b.UseVisualStyleBackColor = false;
    b.MouseEnter += delegate(object s, EventArgs e)
    {
      Button x = s as Button;
      if (x != null && x.Enabled) { x.BackColor = HoverBg; x.ForeColor = HoverText; }
    };
    b.MouseLeave += delegate(object s, EventArgs e)
    {
      Button x = s as Button;
      if (x != null) { x.BackColor = Surface; x.ForeColor = Text; }
    };
  }

  // DataGridView 按钮列悬停着色：.NET 3.5 的 DataGridViewButtonCell 没有 FlatAppearance，
  // 用 FlatStyle.Flat（四边恒定，不用 Popup 立体效果）+ 悬停追踪改 CellStyle 背景/文字色。
  public static void StyleGridButtons(DataGridView g)
  {
    if (g == null) return;
    int hoverRow = -1, hoverCol = -1;
    foreach (DataGridViewColumn c in g.Columns)
    {
      DataGridViewButtonColumn bc = c as DataGridViewButtonColumn;
      if (bc != null) bc.FlatStyle = FlatStyle.Flat;
    }
    g.CellMouseEnter += delegate(object s, DataGridViewCellEventArgs e)
    {
      if (e.RowIndex < 0 || !(g.Columns[e.ColumnIndex] is DataGridViewButtonColumn)) return;
      hoverRow = e.RowIndex; hoverCol = e.ColumnIndex;
      g.InvalidateCell(e.ColumnIndex, e.RowIndex);
    };
    g.CellMouseLeave += delegate(object s, DataGridViewCellEventArgs e)
    {
      int r = hoverRow, c = hoverCol;
      hoverRow = -1; hoverCol = -1;
      if (r >= 0 && c >= 0 && r < g.RowCount && c < g.ColumnCount) g.InvalidateCell(c, r);
    };
    g.CellFormatting += delegate(object s, DataGridViewCellFormattingEventArgs e)
    {
      if (e.RowIndex == hoverRow && e.ColumnIndex == hoverCol &&
          e.ColumnIndex < g.Columns.Count && g.Columns[e.ColumnIndex] is DataGridViewButtonColumn)
      {
        e.CellStyle.BackColor = HoverBg;
        e.CellStyle.ForeColor = HoverText;
        e.CellStyle.SelectionBackColor = HoverBg;
        e.CellStyle.SelectionForeColor = HoverText;
      }
    };
  }

  // 筛选 chip：选中态用浅蓝底 + 蓝字 + 蓝边，未选中白底灰字（替代原 SystemColors.Control 灰块）
  public static void Chip(Button b, bool on)
  {
    if (b == null) return;
    b.FlatStyle = FlatStyle.Flat;
    b.FlatAppearance.BorderSize = 1;
    b.FlatAppearance.BorderColor = on ? Accent : Border;
    b.FlatAppearance.MouseOverBackColor = HoverBg;
    b.FlatAppearance.MouseDownBackColor = PressBg;
    b.BackColor = on ? AccentSoft : Surface;
    b.ForeColor = on ? Accent : Text;
    b.UseVisualStyleBackColor = false;
  }

  public static void StyleGrid(DataGridView g)
  {
    if (g == null) return;
    // 双缓冲：DataGridView 默认不缓冲，行多时逐行重绘会"一页页翻"；反射设置（属性为 protected）
    try
    {
      PropertyInfo db = typeof(Control).GetProperty("DoubleBuffered",
        BindingFlags.Instance | BindingFlags.NonPublic);
      if (db != null) db.SetValue(g, true, null);
    }
    catch { }
    g.BackgroundColor = Surface;
    g.GridColor = GridLine;
    g.BorderStyle = BorderStyle.None;
    g.RowHeadersVisible = false;
    // 横竖线都画：此前 SingleHorizontal 只留横线、竖线全无，且颜色极淡，
    // 导致「有的网格线看得清、有的看不清」（部分网格未套主题仍是系统默认全网格）。
    // 统一 Single + 加深 GridColor，所有 DataGridView 网格线清晰一致。
    g.CellBorderStyle = DataGridViewCellBorderStyle.Single;
    g.EnableHeadersVisualStyles = false;
    DataGridViewCellStyle h = g.ColumnHeadersDefaultCellStyle;
    h.BackColor = Header;
    h.ForeColor = Color.FromArgb(51, 65, 85);
    h.Font = new Font(g.Font, FontStyle.Bold);
    h.SelectionBackColor = Header;
    DataGridViewCellStyle d = g.DefaultCellStyle;
    d.BackColor = Surface;
    d.ForeColor = Text;
    d.SelectionBackColor = AccentSoft;
    d.SelectionForeColor = Text;
    g.AlternatingRowsDefaultCellStyle.BackColor = Stripe;
  }

  // Win7 下菜单 / 工具条用原生 Professional 渲染器换色表，避免系统灰蓝色块；
  // 不改布局与字体，缩放仍由窗体 AutoScale 负责。
  private sealed class ThemeColorTable : ProfessionalColorTable
  {
    public override Color MenuStripGradientBegin { get { return Surface; } }
    public override Color MenuStripGradientEnd { get { return Surface; } }
    public override Color ToolStripGradientBegin { get { return Surface; } }
    public override Color ToolStripGradientMiddle { get { return Surface; } }
    public override Color ToolStripGradientEnd { get { return Surface; } }
    public override Color ToolStripBorder { get { return Border; } }
    public override Color MenuItemBorder { get { return Accent; } }
    public override Color MenuItemSelectedGradientBegin { get { return AccentSoft; } }
    public override Color MenuItemSelectedGradientEnd { get { return AccentSoft; } }
    public override Color MenuItemPressedGradientBegin { get { return Surface; } }
    public override Color MenuItemPressedGradientEnd { get { return Surface; } }
    public override Color SeparatorDark { get { return Border; } }
    public override Color SeparatorLight { get { return Surface; } }
    public override Color ButtonSelectedHighlight { get { return AccentSoft; } }
    public override Color ButtonSelectedHighlightBorder { get { return Accent; } }
    public override Color ButtonPressedHighlight { get { return AccentSoft; } }
    public override Color ButtonPressedHighlightBorder { get { return Accent; } }
  }
}
