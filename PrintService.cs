using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Windows.Forms;

namespace XingYeJiLabel
{
  // Windows GDI 打印：文字以 GDI/TrueType 轮廓交给驱动，和 WPS 打印同一条路径。
  public class LabelPrintDocument : PrintDocument
  {
    private readonly List<LabelJob> jobs;
    private int index;
    private readonly double paperW, paperH;

    public LabelPrintDocument(List<LabelJob> jobs, string printerName, double paperW, double paperH)
    {
      this.jobs = jobs;
      this.paperW = paperW > 0 ? paperW : (jobs.Count > 0 ? jobs[0].paperW : 40);
      this.paperH = paperH > 0 ? paperH : (jobs.Count > 0 ? jobs[0].paperH : 30);
      if (!string.IsNullOrEmpty(printerName))
      {
        // 枚举打印机依赖 spooler 服务；虚拟机里服务没开时这里抛「RPC 服务器不可用」，
        // 降级为保持 PrinterName 为空（= 系统默认打印机），不让打印路径直接崩
        try
        {
          foreach (string name in PrinterSettings.InstalledPrinters)
          {
            if (string.Equals(name, printerName, StringComparison.OrdinalIgnoreCase))
            {
              PrinterSettings.PrinterName = name;
              break;
            }
          }
        }
        catch { /* 找不到目标打印机：交给系统默认 */ }
      }
      PrintController = new StandardPrintController();   // 不弹进度窗，静默出纸
      if (jobs.Count > 0) ApplyPaper(jobs[0]);
    }

    private void ApplyPaper(LabelJob job)
    {
      int w = (int)Math.Round(paperW / 25.4 * 100);
      int h = (int)Math.Round(paperH / 25.4 * 100);
      PaperSize paper = null;
      bool swappedMedia = false;   // true：介质纵向尺寸与纸面宽高相反，需要驱动横向旋转
      try
      {
        // 第一优先：介质纵向就等于纸面宽高（如 40x30 标签纸、83x30 自定义）→ 不旋转
        foreach (PaperSize candidate in PrinterSettings.PaperSizes)
        {
          if (Math.Abs(candidate.Width - w) <= 20 && Math.Abs(candidate.Height - h) <= 20)
          { paper = candidate; swappedMedia = false; break; }
        }
        // 其次：介质是纸面的宽高互换（如 A4 介质 210x297 打 297x210 横版）→ Landscape 旋转
        if (paper == null && w != h)
        {
          foreach (PaperSize candidate in PrinterSettings.PaperSizes)
          {
            if (Math.Abs(candidate.Width - h) <= 20 && Math.Abs(candidate.Height - w) <= 20)
            { paper = candidate; swappedMedia = true; break; }
          }
        }
      }
      catch { /* 打印机未就绪时用自定义纸张 */ }
      if (paper == null)
      {
        // 自定义纸张按纸面方向直接声明宽高，绝不旋转
        int kind = PaperKindFor(paperW, paperH);
        if (kind > 0)
          paper = new PaperSize("Label " + paperW.ToString("0") + "x" + paperH.ToString("0"), w, h) { RawKind = kind };
        else
          paper = new PaperSize("Label " + paperW.ToString("0") + "x" + paperH.ToString("0"), w, h) { RawKind = 256 };
        swappedMedia = false;
      }
      DefaultPageSettings.PaperSize = paper;
      DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);
      // 关键：Landscape 只在“介质方向与纸面相反”时才为 true。
      // 旧逻辑无条件 Landscape = paperW > paperH，对已按纸面方向匹配的介质二次交换：
      // 83x30 纸被驱动换成 30mm 宽的页 → 40mm 校准框被裁成 30x30 正方形。
      DefaultPageSettings.Landscape = swappedMedia;
      PrinterSettings.Copies = 1;   // 多份由队列页数控制，避免驱动再乘一次
    }

    private static int PaperKindFor(double w, double h)
    {
      // A4: 210x297 / A5: 148x210 / A6: 105x148（容差 2mm，横竖都认）
      if (Near(w, 210) && Near(h, 297) || Near(w, 297) && Near(h, 210)) return (int)PaperKind.A4;
      if (Near(w, 148) && Near(h, 210) || Near(w, 210) && Near(h, 148)) return (int)PaperKind.A5;
      if (Near(w, 105) && Near(h, 148) || Near(w, 148) && Near(h, 105)) return (int)PaperKind.A6;
      return 0;
    }
    private static bool Near(double a, double b) { return Math.Abs(a - b) <= 2; }

    protected override void OnBeginPrint(PrintEventArgs e)
    {
      index = 0;
      base.OnBeginPrint(e);
    }

    protected override void OnPrintPage(PrintPageEventArgs e)
    {
      base.OnPrintPage(e);
      if (index >= jobs.Count) { e.HasMorePages = false; return; }
      // 关键：GDI+ 打印 Graphics 默认 PageUnit=Display(1/100 英寸)，不是 Pixel。
      // 不显式设成 Pixel，下面按 dpi/25.4 算出的坐标会被当成 1/100 英寸，
      // 40mm 标签会被放大到约 144mm（dpi=360）——即“A4 上标签打出来十几公分”。
      e.Graphics.PageUnit = GraphicsUnit.Pixel;
      double dpi = e.Graphics.DpiX > 0 ? e.Graphics.DpiX : GdiEngine.RefDpi;
      double s = GdiEngine.PrintPxPerMm(dpi, e.Graphics.PageUnit);
      int cols, rows;
      if (PerSheet > 1)
      {
        // 一页拼版多个标签
        int take = Math.Min(PerSheet, jobs.Count - index);
        List<LabelJob> page = jobs.GetRange(index, take);
        GdiEngine.DrawSheet(e.Graphics, paperW, paperH, page, s, true, out cols, out rows);
        index += take;
      }
      else
      {
        GdiEngine.DrawJob(e.Graphics, jobs[index], s, true);
        index += 1;
      }
      e.HasMorePages = index < jobs.Count;
    }

    private int PerSheet
    {
      get
      {
        if (jobs.Count == 0) return 1;
        LabelJob j = jobs[0];
        double gl = Math.Max(0, j.gap);
        int c = Math.Max(1, (int)Math.Floor((paperW - j.marginLeft + gl + 0.001) / (Math.Max(1, j.labelW) + gl)));
        int r = Math.Max(1, (int)Math.Floor((paperH - j.marginTop + gl + 0.001) / (Math.Max(1, j.labelH) + gl)));
        return c * r;
      }
    }
  }

  public static class PrintService
  {
    public static void Print(List<LabelJob> jobs, string printerName, double paperW, double paperH)
    {
      if (jobs == null || jobs.Count == 0) throw new Exception("没有可打印的标签");
      using (LabelPrintDocument doc = new LabelPrintDocument(jobs, printerName, paperW, paperH))
      {
        if (!doc.PrinterSettings.IsValid)
          throw new Exception("打印机不可用：" + doc.PrinterSettings.PrinterName);
        doc.Print();
      }
    }

    public static bool ShowDialog(List<LabelJob> jobs, string printerName, double paperW, double paperH)
    {
      if (jobs == null || jobs.Count == 0) return false;
      using (LabelPrintDocument doc = new LabelPrintDocument(jobs, printerName, paperW, paperH))
      using (PrintDialog dlg = new PrintDialog())
      {
        dlg.Document = doc;
        dlg.AllowSomePages = false;
        if (dlg.ShowDialog() != DialogResult.OK) return false;
        PrintService.Print(jobs, doc.PrinterSettings.PrinterName, paperW, paperH);
        return true;
      }
    }

    public static LabelJob CalibrationJob(LayoutSettings L)
    {
      LabelJob j = new LabelJob();
      j.paperW = L.paperW; j.paperH = L.paperH;
      j.labelW = L.labelW; j.labelH = L.labelH;
      j.border = true;
      j.orientation = L.orientation;
      j.fontName = L.fontName;
      LabelElement square = new LabelElement();
      square.kind = "fill"; square.x = 2; square.y = 2; square.w = 10; square.h = 10;
      j.elements.Add(square);
      LabelElement txt = new LabelElement();
      txt.kind = "text"; txt.x = 2; txt.y = 14; txt.w = j.labelW - 4; txt.h = 4;
      // 文字随实际标签尺寸变化，不再写死 "40 x 30"，避免设置改动后校准页自相矛盾
      txt.text = string.Format("{0:0.#} x {1:0.#} mm 校准", j.labelW, j.labelH);
      txt.size = 2.6; txt.bold = true; txt.align = 0;
      j.elements.Add(txt);
      return j;
    }
  }
}
