// 编辑清单保持原位置 + 单击添加按钮 + Dock=Fill 按钮字号自适应 运行时探针
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using XingYeJiLabel;

internal static class ListEditProbe
{
  private const BindingFlags F = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
  private static int fails = 0;
  private static void Check(string name, bool ok, string detail)
  {
    Console.WriteLine((ok ? "PASS " : "FAIL ") + name + " — " + detail);
    if (!ok) fails++;
  }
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

  private static Button FindAddButton(Control parent)
  {
    Button b = parent as Button;
    if (b != null && b.Text.IndexOf("添加到清单") >= 0) return b;
    foreach (Control c in parent.Controls)
    {
      Button found = FindAddButton(c);
      if (found != null) return found;
    }
    return null;
  }

  [STAThread]
  private static void Main()
  {
    Application.EnableVisualStyles();
    Console.WriteLine("TRACE 1 start"); Console.Out.Flush();
    AppData d = DataStore.Load();
    Console.WriteLine("TRACE 2 loaded presets=" + d.presets.Count); Console.Out.Flush();
    ConstructorInfo ci = typeof(ListEditForm).GetConstructor(F, null,
      new Type[] { typeof(LabelList), typeof(List<Preset>) }, null);
    ListEditForm f = (ListEditForm)ci.Invoke(new object[] { null, d.presets });
    Console.WriteLine("TRACE 2b ctor done"); Console.Out.Flush();
    f.StartPosition = FormStartPosition.Manual;
    f.Bounds = new Rectangle(0, 0, 900, 600);
    Console.WriteLine("TRACE 2c before show"); Console.Out.Flush();
    f.Show();
    Console.WriteLine("TRACE 2d after show"); Console.Out.Flush();
    Application.DoEvents();
    Console.WriteLine("TRACE 3 form shown lb=" + ((ListBox)Fld(f, "lstPresets")).Items.Count); Console.Out.Flush();

    ListBox lb = (ListBox)Fld(f, "lstPresets");
    DataGridView grid = (DataGridView)Fld(f, "grid");
    Button addBtn = FindAddButton(f);
    Check("编辑清单存在「＋ 添加到清单」按钮", addBtn != null && addBtn.Enabled,
      addBtn == null ? "missing" : addBtn.Text);

    int startIdx = Math.Min(12, lb.Items.Count - 1);
    lb.SelectedIndex = startIdx;
    lb.TopIndex = Math.Max(0, startIdx - 3);
    Application.DoEvents();
    int sel0 = lb.SelectedIndex, top0 = lb.TopIndex;
    string pname = Convert.ToString(lb.Items[sel0]).Replace("（已在清单中）", "");

    MethodInfo add = typeof(ListEditForm).GetMethod("AddSelectedPresets", F);
    add.Invoke(f, null);
    Application.DoEvents();
    Check("双击等价入口添加后预设库保持原选中/滚动位置",
      lb.SelectedIndex == sel0 && lb.TopIndex == top0 && grid.Rows.Count == 1,
      "sel=" + sel0 + "->" + lb.SelectedIndex + " top=" + top0 + "->" + lb.TopIndex + " rows=" + grid.Rows.Count);

    // 单击「添加」按钮：选一个与已添加项不同名的预设（夹具里存在重名预设），验证按钮触发且位置不变
    int nextIdx = -1;
    for (int k = 0; k < lb.Items.Count; k++)
      if (Convert.ToString(lb.Items[k]).Replace("（已在清单中）", "") != pname) { nextIdx = k; break; }
    lb.SelectedIndex = nextIdx;
    lb.TopIndex = Math.Max(0, nextIdx - 3);
    Application.DoEvents();
    int sel1 = lb.SelectedIndex, top1 = lb.TopIndex;
    Console.WriteLine("TRACE 4 before click btn=" + addBtn.Text + " enabled=" + addBtn.Enabled +
      " sel=" + lb.SelectedIndex + " vis=" + ((List<Preset>)Fld(f, "visiblePresets")).Count +
      " items=" + ((List<ListItem>)Fld(f, "items")).Count +
      " item0=" + Convert.ToString(lb.Items[sel0]) + " item1=" + Convert.ToString(lb.Items[sel1]));
    addBtn.PerformClick();
    Application.DoEvents();
    Console.WriteLine("TRACE 5 after click items=" + ((List<ListItem>)Fld(f, "items")).Count);
    Check("单击「添加」按钮加入清单且保持原位置",
      lb.SelectedIndex == sel1 && lb.TopIndex == top1 && grid.Rows.Count == 2,
      "sel=" + sel1 + "->" + lb.SelectedIndex + " top=" + top1 + "->" + lb.TopIndex + " rows=" + grid.Rows.Count);

    // 已在清单中的项重复添加不产生重复行
    lb.SelectedIndex = sel0;
    Application.DoEvents();
    addBtn.PerformClick();
    Application.DoEvents();
    Check("重复添加同一预设被忽略", grid.Rows.Count == 2, "rows=" + grid.Rows.Count);

    // 多选一次加入：选 3 个不同名预设，单击「添加」应一次新增 3 行
    Check("预设库支持 MultiExtended 多选", lb.SelectionMode == SelectionMode.MultiExtended,
      "mode=" + lb.SelectionMode);
    lb.ClearSelected();
    List<string> picked = new List<string>();
    List<int> pickedIdx = new List<int>();
    for (int k = 0; k < lb.Items.Count && pickedIdx.Count < 3; k++)
    {
      string nm = Convert.ToString(lb.Items[k]);
      if (nm.IndexOf("（已在清单中）") >= 0) continue;
      if (picked.Contains(nm)) continue;
      picked.Add(nm); pickedIdx.Add(k);
      lb.SetSelected(k, true);
    }
    Application.DoEvents();
    int rowsBefore = grid.Rows.Count;
    addBtn.PerformClick();
    Application.DoEvents();
    Check("Ctrl/Shift 多选后一次全部加入清单",
      pickedIdx.Count == 3 && grid.Rows.Count == rowsBefore + pickedIdx.Count,
      "picked=" + pickedIdx.Count + " rows=" + rowsBefore + "->" + grid.Rows.Count);

    // Dock=Fill 按钮字号自适应（放进 48px 窄容器模拟 Win7 窄按钮）
    Form tf = new Form();
    Panel narrowHost = new Panel { Dock = DockStyle.Left, Width = 48 };
    Button narrow = new Button { Text = "加入队列", Dock = DockStyle.Fill };
    narrowHost.Controls.Add(narrow);
    tf.Controls.Add(narrowHost);
    tf.Show();
    Application.DoEvents();
    float before = narrow.Font.Size;
    Theme.FitButtonFont(narrow);
    float after = narrow.Font.Size;
    int textW = TextRenderer.MeasureText(narrow.Text, narrow.Font).Width;
    Check("窄 Dock=Fill 按钮自动缩字号使 4 字完整显示",
      after < before && textW <= narrow.ClientSize.Width - 10,
      "w=" + narrow.ClientSize.Width + " font=" + before + "->" + after + " textW=" + textW);

    // 首次运行授权初始化：statusText 尚未创建时 Save()→Status() 不能抛空引用
    // 把 DataStore 缓存路径重定向到临时文件，绝不触碰用户真实数据文件
    string probeData = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "_xyj_firstrun_probe.json");
    if (System.IO.File.Exists(probeData)) System.IO.File.Delete(probeData);
    typeof(DataStore).GetField("cachedPath", F).SetValue(null, probeData);
    MainForm m = new MainForm();
    AppData fresh = AppData.CreateDefault();
    fresh.trialFirstRun = "";
    typeof(MainForm).GetField("d", F).SetValue(m, fresh);
    MethodInfo initLic = typeof(MainForm).GetMethod("InitializeLicense", F);
    bool licOk = true;
    try { initLic.Invoke(m, null); }
    catch (Exception ex) { licOk = false; Console.WriteLine("  init license threw: " + ex.InnerException); }
    Check("首次运行授权初始化（trialFirstRun 为空 + Save）不抛空引用",
      licOk && !string.IsNullOrEmpty(fresh.trialFirstRun),
      "trialFirstRun=" + fresh.trialFirstRun);
    m.Close();
    if (System.IO.File.Exists(probeData)) System.IO.File.Delete(probeData);

    f.Close(); tf.Close();
    Console.WriteLine(fails == 0 ? "LISTEDIT PROBE ALL PASS" : "LISTEDIT PROBE FAILED " + fails);
    Environment.Exit(fails == 0 ? 0 : 1);
  }
}
