// 运行时探针：DIY 横版/竖版排版 + 预览旋转显示 + 数据持久化往返
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using XingYeJiLabel;

internal static class OrientProbe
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

  private static void Check(string name, bool ok, string info)
  {
    Console.WriteLine((ok ? "PASS " : "FAIL ") + name + " :: " + info);
  }

  [STAThread]
  private static void Main()
  {
    Application.EnableVisualStyles();
    XingYeJiLabel.LayoutSettings L = AppData.CreateDefault().layout;
    L.labelW = 40; L.labelH = 30; L.rowMm = 3; L.rowH = 4.2; L.titleMm = 3.1;
    Preset p = new Preset("o1", "竖版示例", "diy", "", 0, "", 1);
    p.diyTitleShow = true;
    p.diyItems.Add(new DiyRow { kind = "row", text = "品名：碱水结" });
    p.diyItems.Add(new DiyRow { kind = "kv", label = "保质期", value = "7 天", text = "保质期：7 天" });

    p.diyOrient = "landscape";
    LabelJob land = LabelBuilder.BuildPreset(L, p, null, 1);
    bool landOk = land.elements.Count >= 3;
    foreach (LabelElement e in land.elements) if (e.rotate != 0) landOk = false;
    Check("横版输出文字不旋转", landOk, "elements=" + land.elements.Count + " label=" + land.labelW + "x" + land.labelH);

    p.diyOrient = "portrait";
    LabelJob port = LabelBuilder.BuildPreset(L, p, null, 1);
    bool portRot = port.elements.Count == land.elements.Count;
    bool inLabel = true;
    foreach (LabelElement e in port.elements)
    {
      if (e.rotate != 90) portRot = false;
      if (e.x < -0.01 || e.y < -0.01 || e.x + e.w > port.labelW + 0.01 || e.y + e.h > port.labelH + 0.01) inLabel = false;
    }
    Check("竖版输出所有元素与文字整体旋转 90°", portRot, "elements=" + port.elements.Count);
    Check("竖版旋转后元素完整落在横向标签内", inLabel, "label=" + port.labelW + "x" + port.labelH);
    // 顺时针 90°：设计阶段顶部（标题 y 最小）→ 输出阶段右侧（x 最大）
    LabelElement landTitle = land.elements[0], portTitle = port.elements[0];
    Check("竖版标题从顶部旋转到右侧（顺时针 90°）",
      portTitle.x > port.labelW * 0.5 && Math.Abs(portTitle.w - landTitle.h) < 0.01,
      "titleX=" + portTitle.x.ToString("F2") + " titleW=" + portTitle.w.ToString("F2") +
      " landH=" + landTitle.h.ToString("F2"));
    // 元素宽高互换：与「未旋转的竖版设计态」逐元素对比（同一设计尺寸，排除 FitSize 影响）
    LabelJob dj = (LabelJob)typeof(LabelBuilder).GetMethod("NewJob", F).Invoke(null, new object[] { L });
    dj.labelW = L.labelH; dj.labelH = L.labelW;
    typeof(LabelBuilder).GetMethod("BuildDiyCore", F).Invoke(null, new object[] { dj, L, p, 1 });
    bool swapOk = dj.elements.Count == port.elements.Count;
    for (int i = 0; swapOk && i < dj.elements.Count; i++)
      if (Math.Abs(port.elements[i].w - dj.elements[i].h) > 0.01 ||
          Math.Abs(port.elements[i].h - dj.elements[i].w) > 0.01) swapOk = false;
    Check("竖版旋转后元素宽高与设计尺寸互换", swapOk, "count=" + dj.elements.Count);

    // 自由填写 DIY 与预设 DIY 走同一条竖版渲染链
    FreeData f = new FreeData();
    f.freeLayout = "diy"; f.diyOrient = "portrait"; f.diyTitle = p.name; f.diyTitleShow = true;
    foreach (DiyRow r in p.diyItems) f.diyRows.Add(r.Clone());
    LabelJob fj = LabelBuilder.BuildFree(L, f);
    bool same = fj.elements.Count == port.elements.Count;
    for (int i = 0; same && i < fj.elements.Count; i++)
      if (Math.Abs(fj.elements[i].x - port.elements[i].x) > 0.01 ||
          Math.Abs(fj.elements[i].y - port.elements[i].y) > 0.01 ||
          fj.elements[i].rotate != 90) same = false;
    Check("自由填写 DIY 竖版与预设 DIY 渲染一致", same, "elements=" + fj.elements.Count);

    // 预览旋转显示开关：只旋转屏幕位图，不影响打印 job
    MainForm main = new MainForm();
    main.StartPosition = FormStartPosition.Manual;
    main.Bounds = new Rectangle(0, 0, 1000, 660);
    main.Show();
    Application.DoEvents();
    PictureBox pic = (PictureBox)Fld(main, "picPreview");
    int w0 = pic.Image == null ? 0 : pic.Image.Width;
    int h0 = pic.Image == null ? 0 : pic.Image.Height;
    Call(main, "TogglePreviewRotate");
    Application.DoEvents();
    int w1 = pic.Image == null ? 0 : pic.Image.Width;
    int h1 = pic.Image == null ? 0 : pic.Image.Height;
    Check("预览旋转 90° 后屏幕位图宽高互换", w0 > 0 && w1 == h0 && h1 == w0,
      "before=" + w0 + "x" + h0 + " after=" + w1 + "x" + h1);
    Call(main, "TogglePreviewRotate");
    Application.DoEvents();
    int w2 = pic.Image == null ? 0 : pic.Image.Width;
    int h2 = pic.Image == null ? 0 : pic.Image.Height;
    Check("再点一次旋转恢复原始预览", w2 == w0 && h2 == h0, "after=" + w2 + "x" + h2);

    // 数据持久化往返
    AppData d = AppData.CreateDefault();
    d.presets[0].diyOrient = "portrait";
    d.draft.diyOrient = "portrait";
    object raw = Json.Parse(Json.Stringify(d));
    AppData back = (AppData)typeof(DataStore).GetMethod("FromObject", F).Invoke(null, new object[] { raw });
    Check("diyOrient JSON 持久化往返（预设 + 自由草稿）",
      back.presets[0].diyOrient == "portrait" && back.draft.diyOrient == "portrait",
      "preset=" + back.presets[0].diyOrient + " draft=" + back.draft.diyOrient);

    main.Close();
  }
}
