// 复现用户反馈：1) 解锁编辑后 DIY 条目只显示文本框、工具条不出现（最大化后才刷出）
// 2) 最大化/还原时 DIY 区逐条闪动（重绘/布局次数过多）
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using XingYeJiLabel;

internal static class Ui4Probe
{
  private const BindingFlags F = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

  private static object Fld(object o, string name)
  {
    Type t = o.GetType();
    while (t != null)
    {
      FieldInfo fi = t.GetField(name, F);
      if (fi != null) return fi.GetValue(o);
      PropertyInfo pi = t.GetProperty(name, F);
      if (pi != null) return pi.GetValue(o, null);
      t = t.BaseType;
    }
    throw new Exception("NO MEMBER " + name);
  }

  private static void Call(object o, string method, params object[] args)
  {
    o.GetType().GetMethod(method, F).Invoke(o, args);
  }

  private static string Dump(DiyCards diy, string tag)
  {
    Control stack = (Control)Fld(diy, "stack");
    Console.WriteLine("[" + tag + "] readOnly=" + diy.ReadOnly + " cards=" + stack.Controls.Count +
      " client=" + diy.ClientSize + " stack=" + stack.Bounds);
    for (int i = 0; i < stack.Controls.Count; i++)
    {
      Control c = stack.Controls[i];
      Control header = (Control)Fld(c, "header");
      Control ed = (Control)Fld(c, "ed");
      Console.WriteLine("  card" + i + " h=" + c.Height + " header(vis=" + header.Visible +
        ",h=" + header.Height + ") ed.Top=" + ed.Top + " ed.H=" + ed.Height);
    }
    return tag;
  }

  [STAThread]
  private static void Main()
  {
    Application.EnableVisualStyles();
    MainForm main = new MainForm();
    main.StartPosition = FormStartPosition.Manual;
    main.Bounds = new Rectangle(0, 0, 1000, 660);
    main.Show();
    Application.DoEvents();
    AppData app = (AppData)Fld(main, "d");

    Preset p = new Preset();
    p.id = "probe_diy_4"; p.name = "探针DIY4"; p.t = "diy"; p.qty = 1;
    p.diyItems.Add(new DiyRow { id = "r1", kind = "row", text = "品名：碱水结" });
    p.diyItems.Add(new DiyRow { id = "r2", kind = "row", text = "配料：小麦粉" });
    app.presets.Add(p);
    app.activePresetId = p.id;
    Call(main, "SyncDiyPresetToDraft", p);
    Call(main, "BindEditor");
    Call(main, "RefreshDiyGrid");
    Application.DoEvents();

    DiyCards diy = (DiyCards)Fld(main, "diyCards");
    Control stack = (Control)Fld(diy, "stack");
    Dump(diy, "locked");

    bool lockedOk = true;
    foreach (Control c in stack.Controls)
    {
      Control header = (Control)Fld(c, "header");
      if (header.Visible) lockedOk = false;
    }
    Console.WriteLine((lockedOk ? "PASS " : "FAIL ") + "锁定态工具栏隐藏");

    // 解锁编辑（与菜单「编辑 → 解锁编辑」同一入口 ApplyLock）
    typeof(MainForm).GetField("editLocked", F).SetValue(main, false);
    Call(main, "ApplyLock");
    Application.DoEvents();
    Dump(diy, "unlocked");

    int bad = 0;
    foreach (Control c in stack.Controls)
    {
      Control header = (Control)Fld(c, "header");
      Control ed = (Control)Fld(c, "ed");
      if (!header.Visible || header.Height < 24 || ed.Top < header.Height) bad++;
    }
    Console.WriteLine((bad == 0 ? "PASS " : "FAIL ") +
      "解锁编辑后每张卡片工具栏自动显示且高度正确 (bad=" + bad + "/" + stack.Controls.Count + ")");

    // 统计最大化 / 还原期间各层 Paint 次数（越多越闪）
    int paintDiy = 0, paintStack = 0, paintCard = 0, paintHeader = 0;
    diy.Paint += delegate { paintDiy++; };
    stack.Paint += delegate { paintStack++; };
    foreach (Control c in stack.Controls)
    {
      c.Paint += delegate { paintCard++; };
      ((Control)Fld(c, "header")).Paint += delegate { paintHeader++; };
    }
    main.WindowState = FormWindowState.Maximized;
    Application.DoEvents(); Application.DoEvents();
    Console.WriteLine("[max paints] diy=" + paintDiy + " stack=" + paintStack +
      " card=" + paintCard + " header=" + paintHeader);
    int pm = paintHeader;
    main.WindowState = FormWindowState.Normal;
    Application.DoEvents(); Application.DoEvents();
    Console.WriteLine("[restore paints] diy=" + paintDiy + " stack=" + paintStack +
      " card=" + paintCard + " header=" + paintHeader +
      " (header delta=" + (paintHeader - pm) + ")");
    Dump(diy, "after roundtrip");

    main.Close();
  }
}
