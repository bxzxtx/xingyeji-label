// 弹窗 DIY 区几何探针：复现用户截图「添加条目上方空白 / 工具条与输入框之间空白」
// 打开 PresetEditForm（非模态），逐卡测量 header/ed/kvPanel/card 边界，找出空白来源
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using XingYeJiLabel;

internal static class DlgGeoProbe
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
    throw new Exception("NO FIELD " + name);
  }

  // 控件相对某个祖先的坐标
  private static Point RelTo(Control c, Control ancestor)
  {
    Point p = c.Location;
    Control w = c.Parent;
    while (w != null && w != ancestor) { p = new Point(p.X + w.Location.X, p.Y + w.Location.Y); w = w.Parent; }
    return p;
  }

  [STAThread]
  private static void Main()
  {
    Application.EnableVisualStyles();
    // 不创建 MainForm：此前主窗 Show 后 DoEvents 偶发卡住，探针只需 AppData 做预览渲染
    AppData d = AppData.CreateDefault();

    // 造一个与用户截图同构的 DIY 预设：行 / 键值对 / 段落
    Preset p = new Preset("geo_probe", "玉米馅", "diy", "常温", 7, "day", 1);
    p.diyTitleShow = true;
    p.diyItems.Add(new DiyRow { kind = "row", text = "茂麟沙拉酱：150g" });
    DiyRow kv = new DiyRow { kind = "kv", label = "净含量", value = "125g" };
    kv.SyncKvText();
    p.diyItems.Add(kv);
    p.diyItems.Add(new DiyRow { kind = "row", text = "玉 米 粒：125g" });
    p.diyItems.Add(new DiyRow { kind = "para", text = "这是一段很长的段落文字用于探针测量段落卡片的高度与空白，超宽会自动折行。" });

    List<string> groups = new List<string>();
    Console.WriteLine("TRACE before create form"); Console.Out.Flush();
    object form = Activator.CreateInstance(typeof(PresetEditForm),
      BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
      null, new object[] { p, groups, "diy", d }, null);
    Form f = (Form)form;
    f.StartPosition = FormStartPosition.Manual;
    // 模拟真实打开：不预设 Bounds，让弹窗按自身 ClientSize/FitDialogHeight 逻辑上屏
    f.Location = new Point(60, 40);
    Console.WriteLine("TRACE before show"); Console.Out.Flush();
    f.Show();
    Console.WriteLine("TRACE after show"); Console.Out.Flush();
    Application.DoEvents();
    Application.DoEvents();

    DiyCards diy = (DiyCards)Fld(form, "diyCards");
    Console.WriteLine("INFO form=" + f.ClientSize + " diy.ReadOnly=" + diy.ReadOnly);
    Control stack = (Control)Fld(diy, "stack");
    Control btnAdd = null, chips = null;
    foreach (Control c in f.Controls.Find("diyEditor", true)) { /* placeholder */ }
    // diyEditor 是私有局部变量，通过 diyCards 的父链找按钮与 chips
    Control parentChain = diy;
    Console.WriteLine("INFO diyCards bounds=" + diy.Bounds + " clientH=" + diy.ClientSize.Height +
      " in=" + (diy.Parent != null ? diy.Parent.GetType().Name : "null"));
    Console.WriteLine("INFO stack bounds=" + stack.Bounds + " stackClientH=" + stack.ClientSize.Height);

    // chips 与按钮：diyOpts 是 Dock=Top 的 FlowLayoutPanel，真正的 chips 是 TopDown 那个
    Control diyEditor = diy.Parent;   // Dock=Fill 挂在 diyEditor(TLP) 里
    foreach (Control c in diyEditor.Controls)
    {
      Button b = c as Button;
      if (b != null && b.Text.IndexOf("自定义条目") >= 0) btnAdd = c;
      FlowLayoutPanel fl = c as FlowLayoutPanel;
      if (fl != null && fl.FlowDirection == FlowDirection.TopDown) chips = fl;
    }
    if (chips != null)
    {
      int realBottom = 0;
      foreach (Control rc in chips.Controls)
      {
        int b = rc.Top + rc.Height + rc.Margin.Bottom;
        if (b > realBottom) realBottom = b;
      }
      Console.WriteLine("INFO chips bounds=" + chips.Bounds + " realContentH=" + realBottom +
        " reservedH=" + chips.Height);
    }
    if (btnAdd != null) Console.WriteLine("INFO btnAdd bounds=" + btnAdd.Bounds + " top(rel diyEditor)=" + RelTo(btnAdd, diyEditor).Y);
    foreach (Control top in f.Controls)
    {
      Console.WriteLine("TOP " + top.GetType().Name + " name=" + top.Name + " bounds=" + top.Bounds +
        " relFormY=" + RelTo(top, f).Y + " bottom=" + (RelTo(top, f).Y + top.Height));
      Console.Out.Flush();
    }
    TableLayoutPanel det = diyEditor as TableLayoutPanel;
    if (det != null)
    {
      int[] drh = det.GetRowHeights();
      Console.WriteLine("DIYEDITOR h=" + det.Height + " pref=" + det.GetPreferredSize(Size.Empty) + " rows=" + det.RowCount);
      for (int ri = 0; ri < drh.Length; ri++)
        Console.WriteLine("  DIYROW" + ri + " style=" + det.RowStyles[ri].SizeType + " set=" + det.RowStyles[ri].Height + " actual=" + drh[ri]);
    }
    foreach (Control c in diyEditor.Controls)
    {
      Console.WriteLine("DIYOPT " + c.GetType().Name + " row=" + det.GetRow(c) +
        " text=" + (c.Text == null ? "" : c.Text.Replace("\n", " ")) +
        " relEditorY=" + RelTo(c, diyEditor).Y + " bottom=" + (RelTo(c, diyEditor).Y + c.Height) +
        " relFormBottom=" + (RelTo(c, f).Y + c.Height) +
        " pref=" + c.GetPreferredSize(Size.Empty));
      Console.Out.Flush();
    }
    foreach (Control c in f.Controls)
      if (c is Panel && ((Panel)c).AutoScroll)
        foreach (Control cc in c.Controls)
        {
          Console.WriteLine("BODYCHILD " + cc.GetType().Name + " relFormY=" + RelTo(cc, f).Y +
            " h=" + cc.Height + " bottom=" + (RelTo(cc, f).Y + cc.Height));
          TableLayoutPanel tt = cc as TableLayoutPanel;
          if (tt != null)
          {
            Console.WriteLine("T rows=" + tt.RowCount + " padding=" + tt.Padding + " h=" + tt.Height);
            int[] rhs = tt.GetRowHeights();
            for (int ri = 0; ri < tt.RowStyles.Count; ri++)
              Console.WriteLine("  TROW" + ri + " type=" + tt.RowStyles[ri].SizeType + " h=" + tt.RowStyles[ri].Height +
                " actual=" + (ri < rhs.Length ? rhs[ri] : -1));
            foreach (Control rc in tt.Controls)
              Console.WriteLine("  TCELL " + rc.GetType().Name + " row=" + tt.GetRow(rc) + " col=" + tt.GetColumn(rc) +
                " y=" + RelTo(rc, f).Y + " h=" + rc.Height + " bottom=" + (RelTo(rc, f).Y + rc.Height) +
                " vis=" + rc.Visible + " margin=" + rc.Margin);
          }
          Console.Out.Flush();
        }

    int i = 0;
    foreach (Control c in stack.Controls)
    {
      DiyCard card = c as DiyCard;
      if (card == null) continue;
      DiyRow row = (DiyRow)Fld(card, "Row");
      Control header = (Control)Fld(card, "header");
      RichTextBox ed = (RichTextBox)Fld(card, "ed");
      object kvPanelObj = null;
      try { kvPanelObj = Fld(card, "kvPanel"); } catch { }
      RichTextBox edKey = null;
      try { edKey = (RichTextBox)Fld(card, "edKey"); } catch { }
      Panel kvPanel = kvPanelObj as Panel;
      Point hp = RelTo(header, stack), ep = RelTo(ed, stack);
      int gapHeaderEd = ep.Y - (hp.Y + header.Height);
      string info = "kind=" + row.kind +
        " card[y=" + RelTo(card, stack).Y + " h=" + card.Height + "]" +
        " header[y=" + hp.Y + " h=" + header.Height + " w=" + header.Width + "]" +
        " ed[y=" + ep.Y + " h=" + ed.Height + " w=" + ed.Width + "]";
      if (kvPanel != null)
      {
        Point kp = RelTo(kvPanel, stack);
        info += " kvPanel[y=" + kp.Y + " h=" + kvPanel.Height + "]";
        if (edKey != null) info += " edKey[y=" + RelTo(edKey, stack).Y + " h=" + edKey.Height + "]";
      }
      Console.WriteLine("CARD" + i + " " + info + " gapHeaderToEd=" + gapHeaderEd +
        " headerVis=" + header.Visible);
      i++;
    }
    // 卡片底缘 vs diyCards 可视高：判断「添加条目上方空白」
    if (stack.Controls.Count > 0)
    {
      Control last = stack.Controls[stack.Controls.Count - 1];
      int lastBottom = RelTo(last, diy).Y + last.Height;
      Console.WriteLine("INFO lastCardBottom(rel diy)=" + lastBottom + " diyClientH=" + diy.ClientSize.Height +
        " scroll=" + diy.AutoScrollPosition.Y + " stackH=" + stack.Height);
    }

    // ---- 模拟用户操作：加键值对 → 立即测 → 加段落 → 改窗口高度 → 再测 ----
    Console.WriteLine("---- after AddKv (immediately) ----");
    diy.AddKv();
    Application.DoEvents();
    Control lastCard = stack.Controls[stack.Controls.Count - 1];
    {
      Control header = (Control)Fld(lastCard, "header");
      Console.WriteLine("NEWCARD header h=" + header.Height + " w=" + header.Width +
        " cardW=" + lastCard.Width + " diyW=" + diy.ClientSize.Width + " stackW=" + stack.Width);
    }

    Console.WriteLine("---- after AddEntry(para) ----");
    diy.AddEntry(true);
    Application.DoEvents();
    lastCard = stack.Controls[stack.Controls.Count - 1];
    {
      Control header = (Control)Fld(lastCard, "header");
      Console.WriteLine("NEWCARD2 header h=" + header.Height + " w=" + header.Width +
        " cardW=" + lastCard.Width);
    }

    Console.WriteLine("---- after form height change ----");
    f.ClientSize = new Size(f.ClientSize.Width, f.ClientSize.Height + 80);   // FitDialogHeight 增高场景
    Application.DoEvents();
    Application.DoEvents();

    i = 0;
    foreach (Control c in stack.Controls)
    {
      DiyCard card = c as DiyCard;
      if (card == null) continue;
      DiyRow row = (DiyRow)Fld(card, "Row");
      Control header = (Control)Fld(card, "header");
      RichTextBox ed = (RichTextBox)Fld(card, "ed");
      Panel kvPanel = null;
      try { kvPanel = (Panel)Fld(card, "kvPanel"); } catch { }
      Point hp = RelTo(header, stack), ep = RelTo(ed, stack);
      int gapHeaderEd = ep.Y - (hp.Y + header.Height);
      Console.WriteLine("CARD" + i + " kind=" + row.kind +
        " card[y=" + RelTo(card, stack).Y + " h=" + card.Height + "]" +
        " header[y=" + hp.Y + " h=" + header.Height + " w=" + header.Width + " vis=" + header.Visible + "]" +
        " ed[y=" + ep.Y + " h=" + ed.Height + " w=" + ed.Width + "]" +
        (kvPanel != null ? " kvPanel[y=" + RelTo(kvPanel, stack).Y + " h=" + kvPanel.Height + "]" : "") +
        " gap=" + gapHeaderEd);
      i++;
    }
    Console.WriteLine("INFO scroll=" + diy.AutoScrollPosition.Y + " stackH=" + stack.Height +
      " diyClientH=" + diy.ClientSize.Height);

    f.Close();
  }
}
