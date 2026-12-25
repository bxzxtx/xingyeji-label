// 运行时探针：键值对 DIY 条目 + 内置示例精简 + 编辑清单名称行定宽 + 右下角品名标题
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using XingYeJiLabel;

internal static class Ui5Probe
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

  private static void Check(string name, bool ok, string info)
  {
    Console.WriteLine((ok ? "PASS " : "FAIL ") + name + " :: " + info);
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

    Check("内置标签清空只保留 3 个示例", AppData.BuiltinPresets().Count == 3,
      "count=" + AppData.BuiltinPresets().Count +
      " names=" + AppData.BuiltinPresets()[0].name + "/" + AppData.BuiltinPresets()[1].name + "/" + AppData.BuiltinPresets()[2].name);

    // 解锁编辑并切到自由 DIY 条目
    typeof(MainForm).GetField("editLocked", F).SetValue(main, false);
    main.GetType().GetMethod("ApplyLock", F).Invoke(main, null);
    DiyCards diy = (DiyCards)Fld(main, "diyCards");
    diy.ReadOnly = false;
    int before = diy.Count;
    diy.AddKv();
    Application.DoEvents();
    Check("菜单「键值对」可新增一张卡片", diy.Count == before + 1, "before=" + before + " after=" + diy.Count);

    Control stack = (Control)Fld(diy, "stack");
    Control card = stack.Controls[stack.Controls.Count - 1];
    DiyRow row = (DiyRow)Fld(card, "Row");
    RichTextBox edKey = (RichTextBox)Fld(card, "edKey");
    RichTextBox ed = (RichTextBox)Fld(card, "ed");
    Panel kvPanel = (Panel)Fld(card, "kvPanel");
    Check("键值对卡片有字段/值双框且单行", row.kind == "kv" && edKey != null && ed != null &&
      !edKey.Multiline && !ed.Multiline && !ed.WordWrap && kvPanel.Height <= 30,
      "kind=" + row.kind + " edKey=" + (edKey == null ? "null" : edKey.Width.ToString()) +
      " ed=" + (ed == null ? "null" : ed.Width.ToString()) + " kvPanelH=" + kvPanel.Height);
    Check("字段框与值框在同一行（Top 相同）", edKey.Top == ed.Top, "keyTop=" + edKey.Top + " valTop=" + ed.Top);

    edKey.Text = "保质期";
    ed.Text = "7 天";
    Application.DoEvents();
    Check("输入字段与值合成单行 \u201c字段：值\u201d", row.text == "保质期：7 天" && row.label == "保质期" && row.value == "7 天",
      "text=" + row.text + " label=" + row.label + " value=" + row.value);

    ed.Text = "a\r\nb";
    Application.DoEvents();
    bool single = row.text.IndexOf('\n') < 0 && row.text.IndexOf('\r') < 0 && row.text == "保质期：" + ed.Text;
    Check("粘贴换行后仍为单行（控件拒绝多行输入）", single, "text=" + row.text + " ed=" + ed.Text);
    ed.Text = "7 天";
    Application.DoEvents();

    // 打印渲染链：键值对合成 text 后与「行」条目走同一条 BuildDiy
    Preset p = new Preset("kv_probe", "kv", "diy", "", 0, "", 1);
    p.diyItems.Add(row.Clone());
    LabelJob job = LabelBuilder.BuildPreset(new XingYeJiLabel.LayoutSettings(), p, null, 1);
    bool got = false;
    foreach (LabelElement e in job.elements) if (e.text != null && e.text.IndexOf("保质期：7 天") >= 0) got = true;
    Check("打印渲染输出单行 \u201c字段：值\u201d", got, "elements=" + job.elements.Count);

    // 编辑清单名称输入框定宽（不铺满整行）
    Type let = typeof(MainForm).Assembly.GetType("XingYeJiLabel.ListEditForm");
    ConstructorInfo ci = let.GetConstructor(F, null, new Type[] { typeof(LabelList), typeof(List<Preset>) }, null);
    Form lf = (Form)ci.Invoke(new object[] { null, AppData.BuiltinPresets() });
    TextBox name = (TextBox)Fld(lf, "name");
    Check("编辑清单名称输入框定宽不铺满", name.Width >= 250 && name.Width <= 285,
      "nameW=" + name.Width + " formW=" + lf.ClientSize.Width);
    lf.Close();

    main.Close();
  }
}
