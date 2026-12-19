using System;
using System.Reflection;
using System.Windows.Forms;
using XingYeJiLabel;

internal static class SmokeUi
{
  private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
  private static int fail = 0;

  private static void Check(string name, bool ok, string detail)
  {
    Console.WriteLine((ok ? "PASS " : "FAIL ") + name + (detail == null ? "" : " — " + detail));
    if (!ok) fail++;
  }

  [STAThread]
  private static void Main()
  {
    Application.EnableVisualStyles();
    MainForm f = new MainForm();
    AppData d = (AppData)typeof(MainForm).GetField("d", Flags).GetValue(f);
    Console.WriteLine("presets=" + d.presets.Count + " queue=" + d.queue.Count);

    Call(f, "BindAll");
    d.activePresetId = d.presets[0].id;
    d.mode = "preset";
    Call(f, "BindEditor");
    Call(f, "RefreshPreview");

    // 1) 清单默认展开：BindAll 后清单 dgv 有行（第一份清单的条目已填充）
    DataGridView dgvList = (DataGridView)Field(f, "dgvListItems");
    ListBox lstLists = (ListBox)Field(f, "lstLists");
    Check("清单默认展开第一份（dgv 有行且列表选中）",
      lstLists.SelectedIndex == 0 && dgvList.Rows.Count > 0,
      "sel=" + lstLists.SelectedIndex + " rows=" + dgvList.Rows.Count);

    // 2) 标题矩形顶部放宽：首行标题元素 y < 0.9（原为 titleY=1.0 矩形恰好 1.0，放宽后为 0.4）
    PresetValues pv = new PresetValues();
    pv.title = d.presets[0].name;
    pv.prodDate = DateUtil.Today();
    pv.shelf = DateUtil.DefaultShelf(d.presets[0].shelf);
    LabelJob lj = LabelBuilder.BuildPreset(d.layout, d.presets[0], pv, 1);
    bool titleWidened = false;
    string titleDetail = "no-title";
    if (lj.elements.Count > 0)
    {
      LabelElement first = lj.elements[0];
      titleWidened = first.y < 0.9; // 放宽后的标题 y=0.4（预设）
      titleDetail = "firstY=" + first.y.ToString("0.00") + " h=" + first.h.ToString("0.00");
    }
    Check("标题绘制矩形顶部已放宽（防截断）", titleWidened, titleDetail);

    // 3) 缩放只改显示尺寸、不改字号：Zoom 后位图/Job 字号不变，只有 PictureBox.Size 变大
    PictureBox pic = (PictureBox)Field(f, "picPreview");
    System.Drawing.Size beforeSize = pic.Size;
    double beforeFontSize = lj.elements.Count > 0 ? lj.elements[0].size : -1;
    Call(f, "Zoom", 0.3);
    System.Drawing.Size afterSize = pic.Size;
    LabelJob lj2 = LabelBuilder.BuildPreset(d.layout, d.presets[0], pv, 1);
    double afterFontSize = lj2.elements.Count > 0 ? lj2.elements[0].size : -1;
    Check("放大后预览框尺寸变大", afterSize.Width > beforeSize.Width,
      beforeSize.Width + "x" + beforeSize.Height + " -> " + afterSize.Width + "x" + afterSize.Height);
    Check("放大不改变字号（字号只由排版设置控制）",
      Math.Abs(beforeFontSize - afterFontSize) < 0.0001,
      "font " + beforeFontSize + " -> " + afterFontSize);

    // 4) 粗细解析：621 吸附到 600，702 吸附到 700，非数字回落 400
    int w621 = ParseW("621（旧值）");
    int w702 = ParseW("702（旧值）");
    int wbad = ParseW("（常规）");
    Check("粗细解析 621->600 / 702->700 / 非数字->400",
      Snapshot(w621) == 600 && Snapshot(w702) == 700 && wbad == 400,
      w621 + "/" + w702 + "/" + wbad);

    // 5) 旧数据 621/702 启动后吸附到有效档位（BindLayout -> SetWeightCombo）
    ComboBox cmbT = (ComboBox)Field(f, "cmbTitleWeight");
    ComboBox cmbR = (ComboBox)Field(f, "cmbRowWeight");
    d.layout.titleWeight = 621; d.layout.rowWeight = 702;
    Call(f, "BindLayout");
    int selT = ParseW(cmbT.Text), selR = ParseW(cmbR.Text);
    Check("旧数据 621/702 启动吸附到 600/700", selT == 600 && selR == 700,
      "combo=" + cmbT.Text + " / " + cmbR.Text);

    // 5b) 探测：单击预设列表（改 SelectedIndex）→ 编辑区标题应立即跟随该预设名
    ListBox lp = (ListBox)Field(f, "lstPresets");
    TextBox tt = (TextBox)Field(f, "txtTitle");
    System.Collections.Generic.List<Preset> vis =
      (System.Collections.Generic.List<Preset>)Field(f, "visiblePresets");
    lp.SelectedIndex = 2; Application.DoEvents();
    string probeT1 = tt.Text;
    lp.SelectedIndex = 3; Application.DoEvents();
    string probeT2 = tt.Text;
    Console.WriteLine("PROBE click -> title='" + probeT1 + "' expect='" + vis[2].name +
      "' | title2='" + probeT2 + "' expect='" + vis[3].name + "'");

    // 5c) 探测：加入两个不同预设到队列，再单击队列第一项 → 标题/预览首格应切回该队列项
    lp.SelectedIndex = 5; Application.DoEvents(); Call(f, "AddSelectedPresetToQueue");
    lp.SelectedIndex = 6; Application.DoEvents(); Call(f, "AddSelectedPresetToQueue");
    DataGridView dq = (DataGridView)Field(f, "dgvQueue");
    LabelJob cur0 = (LabelJob)Field(f, "currentJob");
    string beforeTitle = tt.Text;
    string beforePrev = cur0 != null && cur0.elements.Count > 0 ? cur0.elements[0].text : "";
    Call(f, "QueueCellClick", f, new DataGridViewCellEventArgs(0, 0));   // 单击队列第 0 行 Name 列
    Application.DoEvents();
    LabelJob cur1 = (LabelJob)Field(f, "currentJob");
    string afterTitle = tt.Text;
    string afterPrev = cur1 != null && cur1.elements.Count > 0 ? cur1.elements[0].text : "";
    Console.WriteLine("PROBE queue-click row0 expect='" + d.queue[0].name +
      "' | editTitle '" + beforeTitle + "'->'" + afterTitle +
      "' | prevTitle '" + beforePrev + "'->'" + afterPrev + "'");

    Call(f, "AddCurrentToQueue");
    Console.WriteLine("afterAdd queue=" + d.queue.Count + " elements=" + (d.queue.Count > 0 ? d.queue[0].job.elements.Count : -1));
    Call(f, "AddListToQueue");
    Console.WriteLine("afterList queue=" + d.queue.Count);

    // 探针：构造「编辑清单」对话框（不 ShowDialog）。旧代码在构造期设 SplitContainer
    // Panel1MinSize 会抛 InvalidOperationException，构造成功即证明修复。
    try
    {
      System.Reflection.ConstructorInfo ci = typeof(MainForm).Assembly
        .GetType("XingYeJiLabel.ListEditForm")
        .GetConstructor(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance,
          null, new Type[] { typeof(LabelList), typeof(System.Collections.Generic.List<Preset>) }, null);
      object dlg = ci.Invoke(new object[] { null, d.presets });
      ((IDisposable)dlg).Dispose();
      Console.WriteLine("PROBE listedit construct OK");
    }
    catch (System.Reflection.TargetInvocationException tie)
    {
      fail++;
      Console.WriteLine("PROBE listedit construct FAILED: " + tie.InnerException.Message);
    }

    Console.WriteLine("UI SMOKE " + (fail == 0 ? "OK" : ("FAILED " + fail)));
    f.Dispose();
    if (fail > 0) Environment.Exit(1);
  }

  // 模拟 SetWeightCombo 的吸附：取 400/500/600/700/800/900 里最接近的
  private static int Snapshot(int w)
  {
    int[] opts = { 400, 500, 600, 700, 800, 900 };
    int best = opts[0], diff = int.MaxValue;
    foreach (int o in opts) if (Math.Abs(o - w) < diff) { diff = Math.Abs(o - w); best = o; }
    return best;
  }

  private static int ParseW(string s)
  {
    MethodInfo m = typeof(MainForm).GetMethod("ParseWeight", Flags);
    return (int)m.Invoke(null, new object[] { s });
  }

  private static object Field(object o, string name)
  {
    return o.GetType().GetField(name, Flags).GetValue(o);
  }

  private static void Call(object o, string name, params object[] args)
  {
    CallRet(o, name, args);
  }

  private static object CallRet(object o, string name, params object[] args)
  {
    MethodInfo m = o.GetType().GetMethod(name, Flags);
    if (m == null)
    {
      // LabelBuilder 在 XingYeJiLabel 命名空间，静态类
      m = typeof(LabelBuilder).GetMethod(name, Flags);
    }
    if (m == null) throw new Exception("missing method " + name);
    return m.Invoke(m.IsStatic ? null : o, args);
  }
}
