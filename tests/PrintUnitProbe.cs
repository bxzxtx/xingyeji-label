using System;
using System.Drawing;
using System.Drawing.Printing;

// 验证 GDI+ 打印 Graphics 的默认 PageUnit：
// 若默认是 Display(1/100 英寸)，按 px=mm*(dpi/25.4) 画的 40mm 会变成约 4 英寸(10cm+)，
// 正好解释“标签打出来十几公分”。显式 PageUnit=Pixel 后尺寸才对。
internal static class PrintUnitProbe
{
  private static GraphicsUnit observed;
  private static double observedDpi;

  private static void Main()
  {
    PrintDocument doc = new PrintDocument();
    PrinterSettings ps = new PrinterSettings();
    doc.PrinterSettings.PrinterName = ps.PrinterName;
    doc.PrintController = new StandardPrintController();
    doc.PrintPage += delegate(object sender, PrintPageEventArgs e)
    {
      observed = e.Graphics.PageUnit;
      observedDpi = e.Graphics.DpiX;
      e.HasMorePages = false;
    };
    try { doc.Print(); }
    catch (Exception ex)
    {
      Console.WriteLine("PRINT PROBE ERROR: " + ex.Message);
      return;
    }
    Console.WriteLine("DEFAULT_PAGEUNIT=" + observed);
    Console.WriteLine("DPI=" + observedDpi.ToString("0.0"));
    double pxPerMmWrong = observedDpi / 25.4;
    double mmIfDisplay = (40 * pxPerMmWrong) / (100.0 / 25.4);
    Console.WriteLine("40mm label -> " + mmIfDisplay.ToString("0.0") + "mm if default unit treated as pixels");
  }
}
