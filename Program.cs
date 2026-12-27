using System;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace XingYeJiLabel
{
  internal static class Program
  {
    [DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    // 未知机型上的偶发异常（如 Win7「参数无效」）需要调用栈才能定位：
    // 弹窗附前 4 行堆栈 + 完整堆栈落盘到 exe 同目录日志，方便远程报障取证。
    private static void Report(Exception ex)
    {
      try
      {
        File.AppendAllText(
          Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "XingYeJiLabel-error.log"),
          DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n" + ex + "\r\n\r\n");
      }
      catch { }
      string st = ex.StackTrace == null ? "" : ex.StackTrace;
      string[] lines = st.Split(new char[] { '\n' });
      int n = Math.Min(lines.Length, 4);
      string top = "";
      for (int i = 0; i < n; i++) top += lines[i].Trim() + "\n";
      MessageBox.Show("程序出错：" + ex.Message + (top.Length > 0 ? "\n\n" + top : ""), "错误",
        MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    [STAThread]
    private static void Main()
    {
      // 声明进程 DPI-aware：系统不再把整窗位图放大 1.25 倍（模糊+控件虚胖），
      // 字体按真实 DPI 渲染保持清晰；配合各窗体 AutoScaleMode.None 让控件尺寸
      // 保持设计像素，125% 下可用空间不再缩水。必须在创建任何窗口/控件前调用。
      try { SetProcessDPIAware(); } catch { }
      Application.EnableVisualStyles();
      Application.SetCompatibleTextRenderingDefault(false);
      XingYeJiLabel.PrivateFonts.Load();   // 加载随包内置手写字体（fonts/MaShanZheng-Regular.ttf）
      Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
      {
        Report(e.Exception);
      };
      AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
      {
        Exception ex = e.ExceptionObject as Exception;
        if (ex != null) Report(ex);
      };
      Application.Run(new MainForm());
    }
  }
}
