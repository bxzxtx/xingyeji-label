using System;
using System.Windows.Forms;

namespace XingYeJiLabel
{
  internal static class Program
  {
    [STAThread]
    private static void Main()
    {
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
