using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Collections.Generic;

namespace XingYeJiLabel
{
  // 唯一的排版 + GDI 渲染引擎：屏幕预览、203dpi 点阵预览和 Windows 打印驱动
  // 全部使用这里的 LabelJob / DrawJob，保证所见即所得。
  public static class GdiEngine
  {
    public const double RefDpi = 203.0;
    public static readonly double RefPxPerMm = RefDpi / 25.4;

    private static Bitmap refBitmap;
    private static Graphics refGraphics;

    public static Graphics RefGraphics
    {
      get
      {
        if (refGraphics == null)
        {
          refBitmap = new Bitmap(2, 2, PixelFormat.Format32bppArgb);
          refGraphics = Graphics.FromImage(refBitmap);
          refGraphics.PageUnit = GraphicsUnit.Pixel;
          refGraphics.TextRenderingHint = TextRenderingHint.AntiAlias;
        }
        return refGraphics;
      }
    }

    public static FontStyle StyleOf(bool bold)
    {
      return bold ? FontStyle.Bold : FontStyle.Regular;
    }

    // 打印坐标系换算：Graphics.PageUnit 必须显式设为 Pixel，坐标才是“像素”。
    // GDI+ 打印 Graphics 默认 PageUnit=Display(1/100 英寸)，此时 d = dpi/25.4 当像素用
    // 会把 40mm 画成约 144mm（dpi=360 时放大 3.6 倍）——这是“标签打出来十几公分”的根因。
    // 该函数把这条不变量写成可测形式：Pixel 单位下 px/mm = dpi/25.4。
    public static double PrintPxPerMm(double dpi, GraphicsUnit unit)
    {
      double d = dpi > 0 ? dpi : RefDpi;
      if (unit == GraphicsUnit.Pixel) return d / 25.4;
      // Display 单位：1 单位 = 1/100 英寸 => 每 mm 只对应 100/25.4 个单位
      return 100.0 / 25.4;
    }

    public static Font MakeFont(string name, double sizeMm, bool bold, double pxPerMm)
    {
      string family = FontCatalog.FamilyOf(string.IsNullOrEmpty(name) ? "宋体" : name);
      float px = (float)(sizeMm * pxPerMm);
      if (px < 1) px = 1;
      try
      {
        // 内置手写体：直接从 PrivateFontCollection 构造 Font，Win7 未安装也能渲染/打印
        System.Drawing.FontFamily pf = PrivateFonts.Find(family);
        if (pf != null) return new Font(pf, px, StyleOf(bold), GraphicsUnit.Pixel);
        return new Font(family, px, StyleOf(bold), GraphicsUnit.Pixel);
      }
      catch { return new Font("SimSun", px, StyleOf(bold), GraphicsUnit.Pixel); }
    }

    public static double MeasureWidthMm(string text, string fontName, double sizeMm, bool bold)
    {
      if (string.IsNullOrEmpty(text) || sizeMm <= 0) return 0;
      using (Font f = MakeFont(fontName, sizeMm, bold, RefPxPerMm))
      {
        SizeF s = RefGraphics.MeasureString(text, f);
        return s.Width / RefPxPerMm;
      }
    }

    // 绘制单个标签的内容。ox/oy 为该标签左上角在纸面上的坐标（mm），不负责清屏/旋转。
    // marginLeft/marginTop 由调用方计入 ox/oy，避免拼版时重复叠加。
    public static void DrawLabelAt(Graphics g, LabelJob job, double s, bool forPrint,
      double ox, double oy, bool includeMargin)
    {
      double mx = includeMargin ? job.marginLeft : 0;
      double my = includeMargin ? job.marginTop : 0;
      if (job.border)
      {
        using (Pen pen = new Pen(Color.Black, (float)(0.2 * s)))
        {
          g.DrawRectangle(pen,
            (float)((ox + mx) * s), (float)((oy + my) * s),
            (float)(job.labelW * s), (float)(job.labelH * s));
        }
      }

      foreach (LabelElement el in job.elements)
      {
        if (el.kind == "fill")
        {
          g.FillRectangle(Brushes.Black,
            (float)((ox + mx + el.x) * s), (float)((oy + my + el.y) * s),
            (float)(el.w * s), (float)(el.h * s));
          continue;
        }
        if (string.IsNullOrEmpty(el.text) || el.size <= 0) continue;

        using (Font font = MakeFont(string.IsNullOrEmpty(el.font) ? job.fontName : el.font,
          el.size, el.bold, s))
        using (StringFormat sf = new StringFormat())
        {
          sf.Alignment = el.align == 1 ? StringAlignment.Center : (el.align == 2 ? StringAlignment.Far : StringAlignment.Near);
          sf.LineAlignment = el.para ? StringAlignment.Near : StringAlignment.Center;
          // NoClip：防止宋体等 ascent 大于字身时，字形上下超出矩形被 GDI+ 裁掉（标题顶部截断的根因）
          sf.FormatFlags = el.para ? StringFormatFlags.NoClip : (StringFormatFlags.NoWrap | StringFormatFlags.NoClip);
          if (!el.para) sf.Trimming = StringTrimming.None;

          RectangleF rect = new RectangleF(
            (float)((ox + mx + el.x) * s), (float)((oy + my + el.y) * s),
            (float)(el.w * s), (float)(el.h * s));

          GraphicsState txt = g.Save();
          try
          {
            // 竖版 DIY 排版：元素坐标已整体旋转 90°，这里把文字也旋转 90° 并互换排版框宽高，
            // 等效于「把设计好的竖版标签整个旋转 90°」输出（预览/打印/拼版一致）。
            float cx = rect.Left + rect.Width / 2;
            float cy = rect.Top + rect.Height / 2;
            bool rot = el.rotate != 0;
            if (rot || Math.Abs(el.xScale - 1) > 0.001)
            {
              g.TranslateTransform(cx, cy);
              if (rot) g.RotateTransform(el.rotate);
              if (Math.Abs(el.xScale - 1) > 0.001) g.ScaleTransform((float)el.xScale, 1);
              RectangleF local = rot
                ? new RectangleF(-rect.Height / 2, -rect.Width / 2, rect.Height, rect.Width)
                : new RectangleF(-rect.Width / 2, -rect.Height / 2, rect.Width, rect.Height);
              g.DrawString(el.text, font, Brushes.Black, local, sf);
            }
            else g.DrawString(el.text, font, Brushes.Black, rect, sf);
          }
          finally { g.Restore(txt); }
        }
      }
    }

    // 绘制一张标签（单标签整纸）：清屏 + 在页边距处绘制。
    // 纸张方向完全由 paperW/paperH 表达，不再做二次旋转（拼版/预览/打印保持一致）。
    public static void DrawJob(Graphics g, LabelJob job, double pxPerMm, bool forPrint)
    {
      double s = pxPerMm;
      g.Clear(Color.White);
      g.SmoothingMode = SmoothingMode.HighQuality;
      g.TextRenderingHint = forPrint ? TextRenderingHint.AntiAlias : TextRenderingHint.AntiAliasGridFit;
      DrawLabelAt(g, job, s, forPrint, 0, 0, true);
    }

    // 拼版：一张纸上按 cols×rows 平铺多个标签。labels 不足时留空，超出时截断。
    // 纸张尺寸 paperW×paperH 直接按用户设定（竖向纸张用显式宽高的预设表示），不再二次旋转。
    // 返回本页实际绘制的标签数量。
    public static int DrawSheet(Graphics g, double paperW, double paperH,
      List<LabelJob> labels, double s, bool forPrint, out int cols, out int rows)
    {
      g.Clear(Color.White);
      g.SmoothingMode = SmoothingMode.HighQuality;
      g.TextRenderingHint = forPrint ? TextRenderingHint.AntiAlias : TextRenderingHint.AntiAliasGridFit;

      LabelJob first = labels.Count > 0 ? labels[0] : null;
      double gl = first != null ? Math.Max(0, first.gap) : 0;
      double lw = first != null ? Math.Max(1, first.labelW) : paperW;
      double lh = first != null ? Math.Max(1, first.labelH) : paperH;
      double ml = first != null ? first.marginLeft : 0;
      double mt = first != null ? first.marginTop : 0;
      cols = Math.Max(1, (int)Math.Floor((paperW - ml + gl + 0.001) / (lw + gl)));
      rows = Math.Max(1, (int)Math.Floor((paperH - mt + gl + 0.001) / (lh + gl)));

      int drawn = 0;
      for (int r = 0; r < rows; r++)
      {
        for (int c = 0; c < cols; c++)
        {
          if (drawn >= labels.Count) break;
          // ox/oy 已含页边距 + 单元格偏移；includeMargin=false 避免重复叠加
          double ox = ml + c * (lw + gl);
          double oy = mt + r * (lh + gl);
          DrawLabelAt(g, labels[drawn], s, forPrint, ox, oy, false);
          drawn++;
        }
      }
      return drawn;
    }

    // 预览用：按真实纸张尺寸生成整纸位图（含拼版），保证宽高比正确、不裁切
    public static Bitmap RenderPreview(LayoutSettings L, List<LabelJob> labels, double pxPerMm)
    {
      double pw = L.paperW > 0 ? L.paperW : 40;
      double ph = L.paperH > 0 ? L.paperH : 30;
      int w = Math.Max(1, (int)Math.Round(pw * pxPerMm));
      int h = Math.Max(1, (int)Math.Round(ph * pxPerMm));
      Bitmap bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
      using (Graphics g = Graphics.FromImage(bmp))
      {
        int cols, rows;
        DrawSheet(g, pw, ph, labels, pxPerMm, false, out cols, out rows);
      }
      return bmp;
    }

    // 兼容旧调用：单标签整纸渲染
    public static Bitmap RenderPreview(LabelJob job, double pxPerMm)
    {
      int w = Math.Max(1, (int)Math.Round(job.paperW * pxPerMm));
      int h = Math.Max(1, (int)Math.Round(job.paperH * pxPerMm));
      Bitmap bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
      using (Graphics g = Graphics.FromImage(bmp)) DrawJob(g, job, pxPerMm, false);
      return bmp;
    }

    // 203dpi 点阵预览：4 倍超采样 + 平均覆盖度阈值，输出实际打印点
    public static Bitmap RenderDotPreview(LabelJob job, double thresholdPercent)
    {
      int outW = Math.Max(1, (int)Math.Round(job.paperW * 8));
      int outH = Math.Max(1, (int)Math.Round(job.paperH * 8));
      const int ss = 4;
      Bitmap hi = new Bitmap(outW * ss, outH * ss, PixelFormat.Format24bppRgb);
      using (Graphics g = Graphics.FromImage(hi)) DrawJob(g, job, RefPxPerMm * ss, false);

      Bitmap result = new Bitmap(outW, outH, PixelFormat.Format24bppRgb);
      BitmapData src = hi.LockBits(new Rectangle(0, 0, hi.Width, hi.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
      int stride = src.Stride;
      IntPtr scan = src.Scan0;
      int limit = (int)(255.0 * thresholdPercent / 100.0);
      try
      {
        for (int y = 0; y < outH; y++)
        {
          for (int x = 0; x < outW; x++)
          {
            int dark = 0;
            for (int dy = 0; dy < ss; dy++)
            {
              int rowBase = (y * ss + dy) * stride + x * ss * 3;
              for (int dx = 0; dx < ss; dx++)
              {
                int off = rowBase + dx * 3;
                byte b = Marshal.ReadByte(scan, off);
                byte gr = Marshal.ReadByte(scan, off + 1);
                byte r = Marshal.ReadByte(scan, off + 2);
                dark += 255 - ((r + gr + b) / 3);
              }
            }
            int avg = dark / (ss * ss);
            result.SetPixel(x, y, avg >= limit ? Color.Black : Color.White);
          }
        }
      }
      finally { hi.UnlockBits(src); }
      hi.Dispose();
      return result;
    }
  }

  // 把界面数据转换成排版元素（mm），预览与打印共用同一结果
  public static class LabelBuilder
  {
    private static void AddText(LabelJob j, double x, double y, double w, double h,
      string text, double size, bool bold, int align, double xScale, bool para)
    {
      AddText(j, x, y, w, h, text, size, bold, align, xScale, para, null);
    }

    // 条目级字体：font 为空时用排版页全局字体 j.fontName；否则该条单独用指定字体
    private static void AddText(LabelJob j, double x, double y, double w, double h,
      string text, double size, bool bold, int align, double xScale, bool para, string font)
    {
      if (string.IsNullOrEmpty(text)) return;
      LabelElement e = new LabelElement();
      e.kind = "text"; e.x = x; e.y = y; e.w = w; e.h = h;
      e.text = text; e.size = size; e.bold = bold; e.align = align;
      e.xScale = xScale; e.para = para; e.font = string.IsNullOrEmpty(font) ? j.fontName : font;
      j.elements.Add(e);
    }

    private static LabelJob NewJob(LayoutSettings L)
    {
      LabelJob j = new LabelJob();
      j.paperW = L.paperW; j.paperH = L.paperH;
      j.marginLeft = L.marginLeft; j.marginTop = L.marginTop;
      j.labelW = L.labelW; j.labelH = L.labelH; j.gap = L.gap;
      j.border = L.border; j.orientation = L.orientation;
      j.fontName = string.IsNullOrEmpty(L.fontName) ? "宋体" : L.fontName;
      return j;
    }

    // 数值太长时逐级缩小字号，避免日期被截断
    private static double FitSize(string text, double size, double widthMm, string font, bool bold)
    {
      return FitSize(text, size, widthMm, font, bold, false);
    }

    // locked=true：用户显式设了字号，严格按该字号渲染，不因文字长短偷偷缩小
    // （超宽由段落换行/右对齐截断处理，字号是用户明确意图，必须保住）
    private static double FitSize(string text, double size, double widthMm, string font, bool bold, bool locked)
    {
      if (locked) return size;
      double s = size;
      for (int i = 0; i < 40 && s > 1.6; i++)
      {
        double w = GdiEngine.MeasureWidthMm(text, font, s, bold);
        if (w <= widthMm + 0.01) break;
        s -= 0.1;
      }
      return s;
    }

    public static LabelJob BuildPreset(LayoutSettings L, Preset p, PresetValues v, double scale)
    {
      LabelJob j = NewJob(L);
      if (p == null) return j;
      if (v == null) v = new PresetValues();
      // DIY 空白标签：条目全自由（字段名/值/行尾文字/增删排序），独立渲染，不走固定字段
      if (p.t == "diy") return BuildDiy(j, L, p, scale);

      double sx = L.xScale / 100.0;
      double pad = 2.0;
      double innerW = j.labelW - pad * 2;
      string title = string.IsNullOrEmpty(v.title) ? p.name : v.title;
      double titleSize = L.titleMm * scale;
      double titleH = titleSize * 1.05;

      double titleY = 1.0; // 顶部留白，避免标题上沿被裁切
      // 标题绘制矩形上下各放宽 0.6mm（矩形中心不变），给宋体 ascent 留余量，避免首行顶部被截断
      AddText(j, pad, titleY - 0.6, innerW, titleH + 1.2, title,
        FitSize(title, titleSize, innerW / Math.Max(0.2, sx), j.fontName, L.titleWeight >= 600),
        L.titleWeight >= 600, 1, sx, false);

      bool open = p.t == "open";
      // 动态构建标签行：只有「储存方式」留空才整行不打印；其余字段（含开封标签的
      // 原始生产日期/原始保质期，默认留空给手写）都是刚需，空值也打印「字段名：」行
      List<string[]> rowList = new List<string[]>();
      if (!open)
      {
        rowList.Add(new string[] { "生产日期", DateUtil.Format(v.prodDate, L.dateSep) });
        rowList.Add(new string[] { "保质期", v.shelf });
        rowList.Add(new string[] { "到期日期", DateUtil.Format(v.expiry, L.dateSep) });
        // 打印顺序与标签版面一致：储存方式在前、填写人在最后
        if (!string.IsNullOrEmpty(v.storage))
          rowList.Add(new string[] { "储存方式", v.storage });
        rowList.Add(new string[] { "填写人", v.by });
      }
      else
      {
        rowList.Add(new string[] { "开封日期", DateUtil.Format(v.openDate, L.dateSep) });
        rowList.Add(new string[] { "开封保质期", v.openShelf });
        rowList.Add(new string[] { "开封到期日期", DateUtil.Format(v.openExpiry, L.dateSep) });
        rowList.Add(new string[] { "原始生产日期", DateUtil.Format(v.origProdDate, L.dateSep) });
        rowList.Add(new string[] { "原始保质期", v.origShelf });
        // 开封标签：储存方式不单独占行、不显示「储存方式」字段名，作为填写人行的
        // 第三元（行尾右对齐文本）贴在整行最右边；储存方式留空则只打印填写人
        //（生产标签仍是储存方式单独一行在前）
        rowList.Add(new string[] { "填写人", v.by, string.IsNullOrEmpty(v.storage) ? "" : v.storage });
      }
      rowList = OrderRows(rowList, open);   // 按用户自定义顺序输出（空配置 = 默认序）

      double rowH = L.rowH * scale;
      double rowSize = L.rowMm * scale;
      double rowGap = Math.Max(0, L.rowGap) * scale;
      double rowStep = rowH + rowGap;   // 条目间距对预设版式同样生效（此前只有 DIY 版式用了 rowGap）
      double top = titleY + titleH + 0.6;
      double avail = j.labelH - top - 1.0;
      int count = rowList.Count;
      if (count > 0 && rowStep * count > avail)
      {
        // 放不下时只压缩行距；字号始终以「正文字号」设置为准，绝不被行距偷改
        // （此前 rowSize 被 rowH*0.72 钳制，调大正文字号看不出任何变化）
        double fitStep = Math.Max(2.0, avail / count);  // 均分可用高度的行距
        double needStep = rowSize * 1.15 + rowGap;      // 行距至少容纳文字，避免重叠
        rowStep = Math.Max(Math.Min(rowStep, fitStep), needStep);
        rowH = Math.Max(2.0, rowStep - rowGap);
      }

      double textW = innerW - L.indentMm;
      bool rowBold = L.rowWeight >= 600;
      // 统一正文字号：此前每行各自 FitSize，短行（保质期：7 天）保持 3.0mm、
      // 长行（到期日期：2027.01.01）被缩到 2.6mm，同一标签上数字笔画粗细不一
      //（用户实测「生产日期/保质期数字粗一点、到期日期数字细一点」）。
      // 改为按最长行定一个公共字号，全部行共用：具体数值仍完全由排版正文字号
      // 与行宽决定（不写死任何固定值），粗细统一由排版 rowWeight 决定。
      double unifiedSize = rowSize;
      foreach (string[] r in rowList)
      {
        string line = r[0] + "：" + (string.IsNullOrEmpty(r[1]) ? "" : r[1]);
        string tail = r.Length > 2 && !string.IsNullOrEmpty(r[2]) ? ("　" + r[2]) : "";
        double fit = FitSize(line + tail, rowSize, textW / Math.Max(0.2, sx), j.fontName, rowBold);
        if (fit < unifiedSize) unifiedSize = fit;
      }
      for (int i = 0; i < count; i++)
      {
        string label = rowList[i][0];
        string value = rowList[i][1];
        // 第三元 = 行尾右对齐文本（开封标签储存方式）：与左段同行、贴整行最右边
        string right = rowList[i].Length > 2 && !string.IsNullOrEmpty(rowList[i][2]) ? rowList[i][2] : null;
        string line = label + "：" + (string.IsNullOrEmpty(value) ? "" : value);
        double size = unifiedSize;
        double rightW = 0;
        if (right != null)
        {
          string tail = "　" + right;
          rightW = GdiEngine.MeasureWidthMm(tail, j.fontName, size, rowBold) * sx;
        }
        AddText(j, pad + L.indentMm, top + i * rowStep, textW, rowH, line,
          size, rowBold, 0, sx, false);
        if (right != null)
          AddText(j, pad + L.indentMm + textW - rightW, top + i * rowStep, rightW, rowH, "　" + right,
            size, rowBold, 0, sx, false);
      }
      return j;
    }

    // 字段打印顺序（逗号分隔键），由 MainForm 数据加载/保存后注入；空 = 默认序
    public static string FieldOrderProd = "";
    public static string FieldOrderOpen = "";

    // 生产标签字段键 → 标签行首文字
    private static readonly string[] ProdKeys = { "prodDate", "shelf", "expiry", "storage", "by" };
    private static readonly string[] ProdNames = { "生产日期", "保质期", "到期日期", "储存方式", "填写人" };
    // 开封标签字段键 → 标签行首文字（储存方式已并入填写人行输出，不再作为独立排序字段；
    // 旧配置里残留的 storage 键由 OrderRows 静默跳过，编辑区输入行仍在、兜底排填写人之后）
    private static readonly string[] OpenKeys = { "openDate", "openShelf", "openExpiry", "origProdDate", "origShelf", "by" };
    private static readonly string[] OpenNames = { "开封日期", "开封保质期", "开封到期日期", "原始生产日期", "原始保质期", "填写人" };

    // 按配置顺序输出字段行；配置缺失/无效的字段自动排在末尾（不会丢行）
    private static List<string[]> OrderRows(List<string[]> rowList, bool open)
    {
      if (rowList.Count == 0) return rowList;
      string cfg = open ? FieldOrderOpen : FieldOrderProd;
      if (string.IsNullOrEmpty(cfg)) return rowList;
      string[] keys = cfg.Split(',');
      List<string[]> ordered = new List<string[]>(rowList.Count);
      List<string[]> pool = new List<string[]>(rowList);
      foreach (string raw in keys)
      {
        string key = raw == null ? "" : raw.Trim();
        string label = KeyToLabel(key, open);
        if (label == null) continue;
        for (int i = 0; i < pool.Count; i++)
        {
          if (pool[i][0] == label) { ordered.Add(pool[i]); pool.RemoveAt(i); break; }
        }
      }
      foreach (string[] rest in pool) ordered.Add(rest);
      return ordered.Count == rowList.Count ? ordered : rowList;
    }

    private static string KeyToLabel(string key, bool open)
    {
      if (open)
      {
        for (int i = 0; i < OpenKeys.Length; i++) if (OpenKeys[i] == key) return OpenNames[i];
        return null;
      }
      for (int i = 0; i < ProdKeys.Length; i++) if (ProdKeys[i] == key) return ProdNames[i];
      return null;
    }

    // 供字段顺序对话框取默认序与键表
    public static string[] OrderKeys(bool open) { return open ? OpenKeys : ProdKeys; }
    public static string[] OrderNames(bool open) { return open ? OpenNames : ProdNames; }

    // 日期代号：{today}=打印当天，{today+N}/{today-N}=当天±N 天（如 {today+7} 做到期日）。
    // 编辑区显示代号，打印/预览时解析为实际日期（按用户日期分隔符格式化）
    private static readonly System.Text.RegularExpressions.Regex RxTodayToken =
      new System.Text.RegularExpressions.Regex(@"\{today(?:([+-])(\d{1,3}))?\}");

    internal static string ExpandDiyTokens(string text, string sep)
    {
      if (text == null || text.IndexOf("{today") < 0) return text;
      return RxTodayToken.Replace(text, delegate(System.Text.RegularExpressions.Match m)
      {
        int n = 0;
        if (m.Groups[1].Success)
        {
          int.TryParse(m.Groups[2].Value, out n);
          if (m.Groups[1].Value == "-") n = -n;
          if (n > 999) n = 999;
        }
        return DateUtil.Format(DateTime.Today.AddDays(n).ToString("yyyy-MM-dd"), sep);
      });
    }

    // 真自由 DIY 标签：条目 = 一段自由文字（text，可含 {today}/{today+N} 代号）+ 可选行尾文字（right，右对齐）；
    // 行=单行（行尾右对齐贴行尾），段落=整段可折行；
    // 支持水平居中 / 垂直居中（内容整体在标签正中）/ 垂直显示 / 加粗 / 字号（mm=0 跟随排版正文字号）；
    // 每条可设「印」=false 不打印（编辑区保留）；全空条目（text/right 全空）自动跳过

    // 全局「垂直居中」：把标题+所有条目作为整体在标签高度内垂直居中。
    // 内容超出标签时保持顶部起排（shift<=0 不动），避免把首行顶到纸外。
    private static void CenterDiyVertically(LabelJob j, bool on)
    {
      if (!on || j.elements.Count == 0) return;
      double minY = double.MaxValue, maxY = double.MinValue;
      foreach (LabelElement e in j.elements)
      {
        if (e.y < minY) minY = e.y;
        if (e.y + e.h > maxY) maxY = e.y + e.h;
      }
      if (minY == double.MaxValue) return;
      double shift = (j.labelH - (maxY - minY)) / 2 - minY;
      if (shift <= 0.01) return;
      foreach (LabelElement e in j.elements) e.y += shift;
    }
    // DIY 横版/竖版排版：竖版时按「宽高互换的竖版设计尺寸」排版，再把整个标签
    // （含所有文字与位置）顺时针旋转 90° 映射到输出横向标签——相当于把设计好的
    // 竖版标签整个放倒打印，文字也随之旋转 90°。预览/打印走同一份 LabelJob。
    private static LabelJob BuildDiy(LabelJob j, LayoutSettings L, Preset p, double scale)
    {
      if (p.diyOrient != "portrait") return BuildDiyCore(j, L, p, scale);
      double outW = j.labelW, outH = j.labelH;
      j.labelW = outH; j.labelH = outW;   // 竖版设计尺寸 = 输出标签的 H×W
      BuildDiyCore(j, L, p, scale);
      j.labelW = outW; j.labelH = outH;
      // 顺时针 90°：设计坐标 (x,y,w,h) → 输出 (Hd-(y+h), x, h, w)
      foreach (LabelElement e in j.elements)
      {
        double nx = outW - (e.y + e.h);   // Hd = outW
        double ny = e.x;
        double nw = e.h;
        double nh = e.w;
        e.x = nx; e.y = ny; e.w = nw; e.h = nh;
        e.rotate = 90;
      }
      return j;
    }

    private static LabelJob BuildDiyCore(LabelJob j, LayoutSettings L, Preset p, double scale)
    {
      double sx = L.xScale / 100.0;
      double pad = 2.0;
      double innerW = j.labelW - pad * 2;
      List<DiyRow> items = new List<DiyRow>();
      if (p.diyItems != null)
        foreach (DiyRow r in p.diyItems)
        {
          if (r == null) continue;
          if (!r.show) continue;   // 「印」关掉的条目只在编辑区保留，不打印
          string tx = ExpandDiyTokens(r.text == null ? "" : r.text.Trim(), L.dateSep);
          string tl = (r.rightOn && r.right != null ? ExpandDiyTokens(r.right.Trim(), L.dateSep) : "");
          if (tx.Length == 0 && tl.Length == 0) continue;   // 全空条目不打印、不占行高
          DiyRow c = new DiyRow();
          c.text = tx; c.right = tl; c.kind = r.kind == "para" ? "para" : "row";
          c.bold = r.bold || p.diyBold;
          c.mm = r.mm > 0 ? r.mm : p.diyMm;
          c.font = r.font;
          c.align = r.align;
          items.Add(c);
        }
      if (items.Count == 0)
      {
        // 兜底：没有任何条目 → 打印预设名（旧 DIY 行为）
        string title = p.name == null ? "" : p.name;
        if (title.Length > 0)
        {
          double ts = L.titleMm * scale;
          AddText(j, pad, 0.2, innerW, ts * 1.05 + 0.8, title,
            FitSize(title, ts, innerW / Math.Max(0.2, sx), j.fontName, L.titleWeight >= 600),
            L.titleWeight >= 600, 1, sx, false);
        }
        CenterDiyVertically(j, p.diyVCenter);
        return j;
      }

      double rowGap = Math.Max(0, L.rowGap) * scale;
      double top = 1.2;
      // 预设 DIY 的打印标题开关（p.diyTitleShow，默认关）：标题 = p.name（列表识别与打印标题同一处）
      if (p.diyTitleShow && p.name != null && p.name.Trim().Length > 0)
      {
        string ttl = p.name.Trim();
        double ts = L.titleMm * scale;
        double th = ts * 1.05;
        AddText(j, pad, 0.2, innerW, th + 0.8, ttl,
          FitSize(ttl, ts, innerW / Math.Max(0.2, sx), j.fontName, L.titleWeight >= 600),
          L.titleWeight >= 600, 1, sx, false);
        top = 0.2 + th + 0.6;
      }
      double availH = j.labelH - top - 0.6;

      // 每条独立字号：0=跟随全局 diyMm，仍为 0 才用排版正文字号。
      // 关键：不再用 items[0].mm 当全局字号——否则多条分别设字号时只有第一条生效。
      // explicit[i] 记录「用户是否显式设了字号」，用于决定 FitSize 是否允许压缩。
      bool[] explicitMm = new bool[items.Count];
      for (int i = 0; i < items.Count; i++)
      {
        explicitMm[i] = items[i].mm > 0;
        if (!explicitMm[i]) items[i].mm = L.rowMm;
      }

      if (p.diyVert)
      {
        // 垂直显示：每条一列，逐字从上到下，列序从右向左。
        // 每列独立字号 → 列宽/字高按各列字号；仅当整列超出标签高度时才统一等比压缩（保住相对大小关系）。
        double[] sz = new double[items.Count];
        double[] cw = new double[items.Count];
        int maxLen = 1;
        double maxStep = 0;
        for (int i = 0; i < items.Count; i++)
        {
          sz[i] = items[i].mm * scale;
          cw[i] = sz[i] * 1.35;
          maxStep = Math.Max(maxStep, sz[i] * 1.25);
          maxLen = Math.Max(maxLen, DiyText(items[i]).Length);
        }
        double factor = 1;
        if (maxStep * maxLen > availH) factor = Math.Max(0.35, availH / (maxStep * maxLen));
        double blockW = 0;
        for (int i = 0; i < items.Count; i++) { sz[i] *= factor; cw[i] *= factor; blockW += cw[i]; }
        double x0 = p.diyCenter ? pad + Math.Max(0, (innerW - blockW) / 2) : pad + innerW - blockW;
        double y0 = top + Math.Max(0, (availH - maxStep * factor * maxLen) / 2);
        double cx = x0;
        for (int i = 0; i < items.Count; i++)
        {
          string text = DiyText(items[i]);
          double stepI = sz[i] * 1.25;
          for (int c = 0; c < text.Length; c++)
            AddText(j, cx, y0 + c * stepI, cw[i], stepI, text[c].ToString(), sz[i], items[i].bold, 1, sx, false, items[i].font);
          cx += cw[i];   // 第一条在最右（传统竖排从右向左）
        }
        CenterDiyVertically(j, p.diyVCenter);
        return j;
      }

      // 横排：字段型（字段名：值 + 行尾右对齐）与段落型（纯文字，无冒号）
      // 每条用自己的字号算行高；显式设了字号(mm>0)时不再被 FitSize 按文字长度缩小——
      // 否则「同样设 4mm」的两行因文字长短不同被缩成不同大小，用户会以为字号设置无效。
      int n = items.Count;
      double[] rowSize = new double[n];
      double[] rowH = new double[n];
      for (int i = 0; i < n; i++)
      {
        rowSize[i] = items[i].mm * scale;
        rowH[i] = Math.Max(rowSize[i] * 1.3, L.rowH * scale);
      }
      // 总高超出标签时统一等比压缩（保住条目间的字号比例，而不是只压第一条）
      double fitAll = 1;
      double total = 0;
      for (int i = 0; i < n; i++) total += rowH[i] + (i > 0 ? rowGap : 0);
      if (total > availH) fitAll = Math.Max(0.35, availH / total);
      for (int i = 0; i < n; i++) { rowSize[i] *= fitAll; rowH[i] *= fitAll; }

      double y = top;
      for (int k = 0; k < n; k++)
      {
        DiyRow r = items[k];
        double size = rowSize[k];
        double h = rowH[k];
        string tx = r.text, tl = r.right;
        string rowFont = string.IsNullOrEmpty(r.font) ? j.fontName : r.font;
        if (r.kind == "para" && tl.Length == 0)
        {
          // 段落：整段自由文字输出（对齐：条目显式 > 全局居中），超宽自动换行；显式字号不压缩
          double s2 = FitSize(tx, size, innerW / Math.Max(0.2, sx), rowFont, r.bold, explicitMm[k]);
          double ph = Math.Max(h, s2 * 2.6);
          bool longPara = GdiEngine.MeasureWidthMm(tx, rowFont, s2, r.bold) > innerW;
          AddText(j, pad, y, innerW, ph, tx, s2, r.bold, r.align != 0 ? r.align : (p.diyCenter ? 1 : 0), sx, longPara, rowFont);
          y += ph + rowGap;
        }
        else
        {
          // 行：一段文字（冒号、分隔符都是文字本身的一部分）+ 可选行尾（右对齐贴行尾）
          string whole = tx + (tl.Length > 0 ? " " + tl : "");
          double s2 = FitSize(whole, size, innerW / Math.Max(0.2, sx), rowFont, r.bold, explicitMm[k]);
          int al = r.align != 0 ? r.align : (p.diyCenter ? 1 : 0);
          if (al != 0 || tl.Length == 0)
          {
            // 条目显式居中/右对齐（或无行尾）：整行作为整体输出
            AddText(j, pad + (tl.Length > 0 && al == 0 ? L.indentMm : 0), y,
              innerW - (tl.Length > 0 && al == 0 ? L.indentMm : 0), h, whole, s2, r.bold, al, sx, false, rowFont);
          }
          else
          {
            // 有行尾：主文本左对齐起排，行尾以 92% 字号右对齐贴行尾（与生产/开封标签行尾段一致）
            AddText(j, pad + L.indentMm, y, innerW - L.indentMm, h, tx, s2, r.bold, 0, sx, false, rowFont);
            AddText(j, pad, y, innerW, h, tl, s2 * 0.92, r.bold, 2, sx, false, rowFont);
          }
          y += h + rowGap;
        }
        if (y > j.labelH - 0.1) break;
      }
      CenterDiyVertically(j, p.diyVCenter);
      return j;
    }

    // 竖排用：条目单行文本（自由文字整体）
    private static string DiyText(DiyRow r)
    {
      string tx = r.text == null ? "" : r.text.Trim();
      return tx;
    }

    public static LabelJob BuildFree(LayoutSettings L, FreeData f)
    {
      LabelJob j = NewJob(L);
      if (f == null) return j;
      double scale = f.scale > 0 ? f.scale : 1;
      double sx = L.xScale / 100.0;
      double pad = 2.0;
      double innerW = j.labelW - pad * 2;
      bool rowBold = L.rowWeight >= 600;

      if (f.freeLayout == "diy")
      {
        // 自由填写 DIY 与预设 DIY 共用同一条 BuildDiy 渲染链：选中 DIY 预设切到自由填写后
        // 标题、条目、水平/垂直居中、竖排、加粗、字号、条目字体与打印结果完全一致，不再两套实现漂移。
        Preset fp = new Preset();
        fp.name = f.diyTitle;
        fp.t = "diy";
        fp.diyItems = f.diyRows;
        fp.diyCenter = f.diyCenter;
        fp.diyVCenter = f.diyVCenter;
        fp.diyVert = f.diyVert;
        fp.diyBold = f.diyBold;
        fp.diyMm = f.diyMm;
        fp.diyTitleShow = f.diyTitleShow;
        fp.diyOrient = f.diyOrient;
        return BuildDiy(j, L, fp, scale);
      }

      // 经典字段版式
      string name = (f.name == null ? "" : f.name.Trim());
      string model = f.show.model && f.model != null ? f.model.Trim() : "";
      string spec = f.show.spec && f.spec != null ? f.spec.Trim() : "";
      string note = f.show.note && f.note != null ? f.note.Trim() : "";
      string price = f.show.price ? FormatPrice(f.price) : "";
      string date = f.show.date ? DateUtil.Format(f.date, L.dateSep) : "";
      bool hasMeta = model.Length > 0 || spec.Length > 0;
      bool hasBody = name.Length > 0 || hasMeta || note.Length > 0 || price.Length > 0;
      bool showDate = date.Length > 0 && hasBody;

      double nameSize = L.titleMm * scale * 1.1;
      double nameH = nameSize * 1.05;
      double nameY = 1.0;
      AddText(j, pad, nameY - 0.6, innerW, nameH + 1.2, name,
        FitSize(name, nameSize, innerW / Math.Max(0.2, sx), j.fontName, true),
        true, 1, sx, false);

      double yPos = nameY + (name.Length > 0 ? nameH : 0) + 0.35;
      if (name.Length > 0 && (hasMeta || note.Length > 0 || price.Length > 0 || showDate))
      {
        LabelElement line = new LabelElement();
        line.kind = "fill"; line.x = pad; line.y = yPos; line.w = innerW; line.h = 0.12;
        j.elements.Add(line);
        yPos += 0.35;
      }
      double rowH = Math.Max(2.6, L.rowH * scale);
      double rowGap = Math.Max(0, L.rowGap) * scale;   // 条目间距对经典版式同样生效
      double rowSize = L.rowMm * scale;
      if (hasMeta)
      {
        string meta = (model.Length > 0 ? "型号 " + model : "") + (model.Length > 0 && spec.Length > 0 ? "    " : "") + (spec.Length > 0 ? "规格 " + spec : "");
        AddText(j, pad + L.indentMm, yPos, innerW - L.indentMm, rowH, meta,
          FitSize(meta, rowSize, innerW / Math.Max(0.2, sx), j.fontName, rowBold), rowBold, 0, sx, false);
        yPos += rowH + rowGap;
      }
      if (note.Length > 0)
      {
        AddText(j, pad + L.indentMm, yPos, innerW - L.indentMm, rowH, note,
          FitSize(note, rowSize, innerW / Math.Max(0.2, sx), j.fontName, rowBold), rowBold, 0, sx, false);
        yPos += rowH + rowGap;
      }
      if (price.Length > 0 || showDate)
      {
        double bottomH = Math.Max(3.4, rowH * 1.2);
        double py = Math.Max(yPos, j.labelH - bottomH - 0.4);
        double priceSize = 4.6;
        if (price.Length > 12) priceSize = 2.6;
        else if (price.Length > 10) priceSize = 3.0;
        else if (price.Length > 8) priceSize = 3.4;
        else if (price.Length > 6) priceSize = 4.0;
        if (price.Length > 0)
          AddText(j, pad, py, innerW, bottomH, "¥" + price,
            FitSize("¥" + price, priceSize * scale, innerW / Math.Max(0.2, sx), j.fontName, true),
            true, 2, sx, false);
        if (showDate)
          AddText(j, pad, py, innerW, bottomH, date,
            FitSize(date, rowSize, innerW / Math.Max(0.2, sx), j.fontName, rowBold),
            rowBold, 0, sx, false);
      }
      return j;
    }

    private static string FormatPrice(string raw)
    {
      string s = (raw == null ? "" : raw.Trim());
      if (s.Length == 0) return "";
      System.Text.StringBuilder sb = new System.Text.StringBuilder();
      for (int i = 0; i < s.Length; i++)
      {
        char c = s[i];
        if ((c >= '0' && c <= '9') || c == '-' || c == '.') sb.Append(c);
      }
      string v = sb.ToString();
      if (v.Length == 0 || v == "-" || v == "." || v == "-.") return "";
      double n;
      if (!double.TryParse(v, System.Globalization.NumberStyles.Any,
        System.Globalization.CultureInfo.InvariantCulture, out n)) return "";
      return n.ToString("F2", System.Globalization.CultureInfo.GetCultureInfo("zh-CN"));
    }

    // 队列项：内容用入队时的快照，排版始终按当前参数设置重建。
    // 不能直接用 q.job —— 那是入队瞬间的排版快照，改字号/字体/边距/标签尺寸后
    // 预览与打印都会继续用旧值（只有纸张宽高来自 layout 会变），表现为“参数改了没反应”。
    public static LabelJob RebuildQueueJob(LayoutSettings L, QueueItem q, double scale)
    {
      if (q == null) return null;
      LabelJob j = null;
      if (q.kind == "free")
      {
        if (q.free != null) j = BuildFree(L, q.free);
      }
      else
      {
        if (q.preset != null) j = BuildPreset(L, q.preset, q.values, scale);
      }
      if (j != null && j.elements.Count > 0) return j;
      // 兼容老数据：内容快照缺失时沿用入队时的 job，至少不空白
      return q.job;
    }

    // 预览拼版：第一格始终是当前正在编辑/选中的标签，后面才是队列里的标签。
    // 这样切换预设、改文字时预览会立即跟着变，同时保留整纸多列的拼版视图。
    public static List<LabelJob> BuildPreviewSheet(LayoutSettings L, LabelJob current,
      List<QueueItem> queue, double scale)
    {
      List<LabelJob> jobs = new List<LabelJob>();
      if (current != null && current.elements.Count > 0) jobs.Add(current.Clone());
      if (queue != null)
      {
        foreach (QueueItem q in queue)
        {
          if (q.qty < 1) continue;
          LabelJob j = RebuildQueueJob(L, q, scale);
          if (j == null) continue;
          for (int i = 0; i < q.qty; i++) jobs.Add(j.Clone());
        }
      }
      if (jobs.Count == 0 && current != null) jobs.Add(current.Clone());
      return jobs;
    }

    public static LabelJob BuildCurrent(AppData d)
    {
      if (d.mode == "free") return BuildFree(d.layout, d.draft);
      Preset p = FindPreset(d, d.activePresetId);
      if (p == null) return NewJob(d.layout);
      return BuildPreset(d.layout, p, d.presetState, d.draft.scale);
    }

    public static Preset FindPreset(AppData d, string id)
    {
      foreach (Preset p in d.presets) if (p.id == id) return p;
      return null;
    }

    public static Preset FindPresetByName(AppData d, string name)
    {
      foreach (Preset p in d.presets) if (p.name == name) return p;
      return null;
    }
  }
}
