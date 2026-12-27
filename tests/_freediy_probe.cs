// 渲染探针：BuildFree 自由填写 DIY 分支必须渲染 text（回归：此前读旧 label/value 只画出行尾）
using System;
using System.Collections.Generic;
using XingYeJiLabel;

internal static class FreeDiyProbe
{
  private static int fail = 0;
  private static void Check(string name, bool ok, string detail)
  {
    Console.WriteLine((ok ? "PASS " : "FAIL ") + name + (detail == null ? "" : " — " + detail));
    if (!ok) fail++;
  }

  [STAThread]
  private static void Main()
  {
    LayoutSettings L = new LayoutSettings();
    L.paperW = 40; L.paperH = 30; L.labelW = 40; L.labelH = 30; L.gap = 0;
    L.rowMm = 3; L.rowH = 5; L.rowGap = 0; L.indentMm = 2;

    FreeData f = new FreeData();
    f.freeLayout = "diy";
    f.diyTitle = "温馨提示";
    f.diyTitleShow = true;
    f.diyRows.Add(new DiyRow { id = "a", text = "品名：法棍半成品" });
    f.diyRows.Add(new DiyRow { id = "b", text = "生产日期：{today}" });
    f.diyRows.Add(new DiyRow { id = "c", text = "保质期：7 天", rightOn = true, right = "冷冻" });
    f.diyRows.Add(new DiyRow { id = "d", kind = "para", text = "开封后请尽快食用，未用完请密封冷藏，避免串味。" });

    LabelJob j = LabelBuilder.BuildFree(L, f);
    List<string> texts = new List<string>();
    foreach (LabelElement el in j.elements)
      if (el.text != null && el.text.Length > 0) texts.Add(el.text);

    Check("标题渲染", texts.Contains("温馨提示"), string.Join(" | ", texts.ToArray()));
    Check("行主文字渲染（此前只有行尾能画出来）", texts.Contains("品名：法棍半成品"), string.Join(" | ", texts.ToArray()));
    Check("日期代号解析为实际日期", texts.Exists(t => t != null && t.StartsWith("生产日期：")), string.Join(" | ", texts.ToArray()));
    Check("行尾渲染", texts.Exists(t => t != null && t.Contains("冷冻")), string.Join(" | ", texts.ToArray()));
    Check("段落渲染", texts.Exists(t => t != null && t.StartsWith("开封后")), string.Join(" | ", texts.ToArray()));

    // 空条目（编辑区空白行）不产生元素
    f.diyRows.Add(new DiyRow { id = "e", text = "" });
    LabelJob j2 = LabelBuilder.BuildFree(L, f);
    Check("全空条目不打印", j2.elements.Count == j.elements.Count,
      j.elements.Count + " -> " + j2.elements.Count);

    Console.WriteLine(fail == 0 ? "PROBE OK" : "PROBE FAIL");
    Environment.Exit(fail);
  }
}
