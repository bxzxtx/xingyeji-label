using System;
using System.Windows.Forms;

namespace XingYeJiLabel
{
  // 禁用鼠标滚轮改值的 NumericUpDown：滚轮事件转发给最近的 ScrollableControl 父容器，
  // 让“滚页面”就是滚页面，而不是误改鼠标指向的参数（数值只能点击/键盘改）。
  public class WheelNumeric : NumericUpDown
  {
    private const int WM_MOUSEWHEEL = 0x020A;

    protected override void WndProc(ref Message m)
    {
      if (m.Msg == WM_MOUSEWHEEL)
      {
        Control p = Parent;
        while (p != null)
        {
          ScrollableControl sc = p as ScrollableControl;
          if (sc != null && sc.AutoScroll)
          {
            // 反射调用父容器的 WndProc，把滚轮交给它滚动
            try
            {
              var mi = typeof(Control).GetMethod("WndProc",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
              if (mi != null)
              {
                object[] args = new object[] { m };
                mi.Invoke(sc, args);
                m = (Message)args[0];
              }
            }
            catch { /* 反射失败则吞掉滚轮，绝不让数值被改 */ }
            return;
          }
          p = p.Parent;
        }
        return; // 无可滚动父容器：吞掉，不改值
      }
      base.WndProc(ref m);
    }
  }
}
