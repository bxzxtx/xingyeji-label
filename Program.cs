using System;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace XingYeJiLabel
{
  internal static class Program
  {
    [DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    [STAThread]
    private static void Main()
    {
      // 声明进程 DPI-aware：系统不再把整窗位图放大 1.25 倍（模糊+控件虚胖），
      // 字体按真实 DPI 渲染保持清晰；配合各窗体 AutoScaleMode.None 让控件尺寸
      // 保持设计像素，125% 下可用空间不再缩水。必须在创建任何窗口/控件前调用。
      try { SetProcessDPIAware(); } catch { }
      Application.EnableVisualStyles();
      Application.SetCompatibleTextRenderingDefault(false);
      Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
      {
        MessageBox.Show("程序出错：" + e.Exception.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
      };
      AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
      {
        Exception ex = e.ExceptionObject as Exception;
        if (ex != null)
          MessageBox.Show("程序出错：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
      };
      Application.Run(new MainForm());
    }
  }
}
