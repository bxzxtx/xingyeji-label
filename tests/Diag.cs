using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using XingYeJiLabel;

internal static class Diag
{
  [STAThread]
  private static void Main()
  {
    // 场景1：A4 纸 + 40x30 标签，应自动拼出多列多行
    LayoutSettings L = new LayoutSettings();
    L.paper = "a4"; L.paperW = 210; L.paperH = 297;
    L.labelW = 40; L.labelH = 30; L.gap = 2; L.marginLeft = 5; L.marginTop = 5;
    L.titleMm = 3.2; L.rowMm = 2.7; L.rowH = 5.0; L.border = true;
    L.fontName = "宋体"; L.titleWeight = 700; L.rowWeight = 400;

    List<LabelJob> jobs = new List<LabelJob>();
    for (int i = 0; i < 40; i++)
    {
      Preset p = new Preset("d" + i, "法棍半成品 " + (i + 1), "prod", "冷冻", 7, "day", 1);
      PresetValues v = new PresetValues();
      v.title = p.name; v.prodDate = DateUtil.Today();
      v.shelf = "7 天"; v.expiry = "2026.12.24"; v.storage = "冷冻"; v.by = "张三";
      jobs.Add(LabelBuilder.BuildPreset(L, p, v, 1));
    }

    // 用新 API 渲染整纸（含拼版），位图尺寸应等于纸张比例
    using (Bitmap sheet = GdiEngine.RenderPreview(L, jobs, 4))
    {
      sheet.Save("diag_a4_sheet.png", ImageFormat.Png);
      Console.WriteLine("A4 sheet bitmap=" + sheet.Width + "x" + sheet.Height +
        " (expect 840x1188, aspect 0.707)");
      LabelJob probe = jobs[0];
      Console.WriteLine("cols=" + probe.Cols + " rows=" + probe.Rows + " perSheet=" + probe.PerSheet);
    }

    // 场景2：40x30 标签纸，单标签，文字不应越界
    LayoutSettings S = new LayoutSettings();
    S.paper = "label4030"; S.paperW = 40; S.paperH = 30; S.labelW = 40; S.labelH = 30;
    S.titleMm = 3.2; S.rowMm = 2.7; S.rowH = 5.0; S.border = true; S.fontName = "宋体";
    Preset sp = new Preset("s1", "法棍半成品名称较长测试", "prod", "冷冻", 7, "day", 1);
    PresetValues sv = new PresetValues();
    sv.title = sp.name; sv.prodDate = DateUtil.Today();
    sv.shelf = "7 天"; sv.expiry = "2026.12.24"; sv.storage = "冷冻"; sv.by = "张三";
    LabelJob sj = LabelBuilder.BuildPreset(S, sp, sv, 1);
    using (Bitmap one = GdiEngine.RenderPreview(S, new List<LabelJob> { sj }, 10))
    {
      one.Save("diag_single.png", ImageFormat.Png);
      double maxRight = 0;
      foreach (LabelElement e in sj.elements)
        if (e.kind == "text") maxRight = Math.Max(maxRight, (e.x + e.w) * 10);
      Console.WriteLine("single bitmap=" + one.Width + "x" + one.Height +
        " textRightPx=" + maxRight.ToString("0") + " labelRightPx=400");
    }
  }
}
