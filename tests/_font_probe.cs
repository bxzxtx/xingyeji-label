// 统一字库 + DIY 条目字体 UI/持久化运行时探针
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using XingYeJiLabel;

internal static class FontProbe
{
  private const BindingFlags F = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

  private static object Fld(object o, string name)
  {
    Type t = o.GetType();
    while (t != null)
    {
      FieldInfo fi = t.GetField(name, F);
      if (fi != null) return fi.GetValue(o);
      t = t.BaseType;
    }
    throw new Exception("NO FIELD " + name);
  }

  private static void Check(string name, bool ok, string detail)
  {
    Console.WriteLine((ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " :: " + detail : ""));
    if (!ok) Environment.ExitCode = 1;
  }

  [STAThread]
  private static void Main()
  {
    Application.EnableVisualStyles();
    PrivateFonts.Load();   // 正常入口在 Program.Main；探针直调窗体需显式加载
    Check("内置手写体免安装加载（PrivateFontCollection）",
      PrivateFonts.Available && PrivateFonts.Find(PrivateFonts.Family) != null,
      "available=" + PrivateFonts.Available + " path=" + PrivateFonts.FontPath);
    using (Font privFont = GdiEngine.MakeFont(PrivateFonts.Label, 3.0, false, 11.8))
      Check("GdiEngine 用内置手写体渲染（无系统安装也能出字）",
        privFont.FontFamily.Name == PrivateFonts.Family, "family=" + privFont.FontFamily.Name);
    AppData backup = AppData.CreateDefault();
    backup.lists.Add(new LabelList("list_probe", "测试清单", new List<ListItem> { new ListItem("玉米馅", 2, true) }));
    string backupJson = DataStore.Export(backup);
    Check("导出备份包含清单列表", backupJson.Contains("\"lists\"") && backupJson.Contains("测试清单"),
      "len=" + backupJson.Length);

    MainForm f = new MainForm();
    f.StartPosition = FormStartPosition.Manual;
    f.Bounds = new Rectangle(0, 0, 1200, 800);
    f.Show();
    // DoEvents 在本机沙箱环境会阻塞（外部钩子注入消息处理），同步赋值/PerformClick 不依赖消息泵

    ComboBox globalFont = (ComboBox)Fld(f, "cmbFont");
    bool hasHand = false;
    foreach (object it in globalFont.Items) if ((string)it == FontCatalog.Handwriting) hasHand = true;
    Check("排版页字库含手写体「华文行楷」", hasHand && globalFont.Items.Count == FontCatalog.Installed().Length,
      "count=" + globalFont.Items.Count);

    DiyCards diy = (DiyCards)Fld(f, "diyCards");
    diy.AddEntry(false);
    Panel stack = (Panel)Fld(diy, "stack");
    Control card = stack.Controls[0];
    ComboBox itemFont = (ComboBox)Fld(card, "cmbFont");
    RichTextBox ed = (RichTextBox)Fld(card, "ed");
    DiyRow row = (DiyRow)card.GetType().GetProperty("Row", F).GetValue(card, null);

    bool itemHasHand = false;
    foreach (object it in itemFont.Items) if ((string)it == FontCatalog.Handwriting) itemHasHand = true;
    Check("DIY 条目字体下拉与排版页同源（默认字体 + 字库）",
      itemHasHand && itemFont.Items.Count == FontCatalog.Installed().Length + 1 &&
      (string)itemFont.Items[0] == "默认字体", "count=" + itemFont.Items.Count);

    itemFont.SelectedItem = FontCatalog.Handwriting;
    // DoEvents 在本机沙箱环境会阻塞（外部钩子注入消息处理），同步赋值/PerformClick 不依赖消息泵
    Check("选择手写体后写回 DiyRow.font 并同步编辑区预览",
      row.font == FontCatalog.Handwriting && ed.Font.Name == FontCatalog.Handwriting,
      "row.font=" + row.font + " ed.Font=" + ed.Font.Name);

    DiyRow clone = row.Clone();
    Check("DiyRow.Clone 保留条目字体", clone.font == FontCatalog.Handwriting, "clone.font=" + clone.font);

    Preset p = new Preset("p1", "手写", "diy", "", 7, "day", 1);
    p.diyItems.Add(clone);
    string js = Json.Stringify(p);
    MethodInfo pf = typeof(DataStore).GetMethod("PresetFrom", F);
    Preset back = (Preset)pf.Invoke(null, new object[] { Json.Parse(js) });
    Check("JSON 持久化往返保留条目字体",
      back != null && back.diyItems.Count == 1 && back.diyItems[0].font == FontCatalog.Handwriting,
      "json=" + js.Contains("\"font\":\"华文行楷\"") + " back=" + (back != null && back.diyItems.Count > 0 ? back.diyItems[0].font : "none"));

    itemFont.SelectedIndex = 0;
    // DoEvents 在本机沙箱环境会阻塞（外部钩子注入消息处理），同步赋值/PerformClick 不依赖消息泵
    Check("选「默认字体」后条目字体清空", row.font == "", "row.font=[" + row.font + "]");

    f.Close();
  }
}
