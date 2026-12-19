using System;
using System.Reflection;
using System.Windows.Forms;

namespace XingYeJiLabel
{
  // 禁用鼠标滚轮改选中项的下拉框：未展开时滚轮转发给父容器滚动页面，
  // 避免滚到字体/纸张/粗细下拉上时参数被悄悄改掉。
  // 展开状态下保留 ComboBox 自身行为，让用户仍可用滚轮在列表里挑选。
  public class WheelCombo : ComboBox
  {
    private const int WM_MOUSEWHEEL = 0x020A;

    protected override void WndProc(ref Message m)
    {
      if (m.Msg == WM_MOUSEWHEEL && !DroppedDown)
      {
        Control p = Parent;
        while (p != null)
        {
          ScrollableControl sc = p as ScrollableControl;
          if (sc != null && sc.AutoScroll)
          {
            try
            {
              MethodInfo mi = typeof(Control).GetMethod("WndProc",
                BindingFlags.Instance | BindingFlags.NonPublic);
              if (mi != null)
              {
                object[] args = new object[] { m };
                mi.Invoke(sc, args);
                m = (Message)args[0];
              }
            }
            catch { /* 反射失败就吞掉滚轮，绝不改选中项 */ }
            return;
          }
          p = p.Parent;
        }
        return;
      }
      base.WndProc(ref m);
    }
  }
}
