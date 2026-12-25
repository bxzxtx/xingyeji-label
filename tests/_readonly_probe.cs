// 只读编辑区 + 五按钮状态 + 预览栏单行三按钮运行时探针
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using XingYeJiLabel;

internal static class ReadonlyProbe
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

  private static void Call(object o, string name, params object[] args)
  {
    MethodInfo m = o.GetType().GetMethod(name, F);
    if (m == null) throw new Exception("NO METHOD " + name);
    m.Invoke(o, args);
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
    MainForm f = new MainForm();
    f.StartPosition = FormStartPosition.Manual;
    f.Bounds = new Rectangle(0, 0, 1200, 800);
    f.Show();
    Application.DoEvents();

    List<Control> roGate = (List<Control>)Fld(f, "editorReadonlyGated");
    List<Control> enGate = (List<Control>)Fld(f, "editorEnableGated");
    DiyCards diy = (DiyCards)Fld(f, "diyCards");
    Button btnUpd = (Button)Fld(f, "btnUpdatePreset");
    Button btnEdit = (Button)Fld(f, "btnEditPreset2");
    Button btnSaveAs = (Button)Fld(f, "btnSaveAsPreset");
    Button btnDel = (Button)Fld(f, "btnDelPreset2");
    Label hint = (Label)Fld(f, "editorHint");

    bool roOk = roGate.Count > 0;
    bool enOk = enGate.Count > 0;
    foreach (Control c in roGate)
    {
      TextBox tb = c as TextBox;
      if (tb == null || !tb.ReadOnly || tb.BorderStyle != BorderStyle.None) roOk = false;
    }
    foreach (Control c in enGate) if (c.Enabled) enOk = false;
    Check("默认锁定：编辑区只读展示", roOk && enOk && diy.ReadOnly &&
      !btnUpd.Enabled && !btnEdit.Enabled && !btnSaveAs.Enabled && !btnDel.Enabled,
      "roGate=" + roGate.Count + " enGate=" + enGate.Count + " diyRO=" + diy.ReadOnly +
      " hint=" + hint.Text);

    // 预览栏：缩小/适应/放大单行三列（递归找全部 TLP）
    TableLayoutPanel pvBar = null;
    Stack<Control> q = new Stack<Control>();
    q.Push(f);
    while (q.Count > 0)
    {
      Control cur = q.Pop();
      TableLayoutPanel tlp = cur as TableLayoutPanel;
      if (tlp != null && tlp.ColumnCount == 4 && tlp.RowCount == 1 && tlp.Controls.Count == 4)
      {
        bool allBtn = true;
        foreach (Control c in tlp.Controls) if (!(c is Button)) allBtn = false;
        if (allBtn && ((Button)tlp.Controls[0]).Text == "缩小") { pvBar = tlp; break; }
      }
      foreach (Control c in cur.Controls) q.Push(c);
    }
    string pvText = "";
    if (pvBar != null)
      foreach (Control c in pvBar.Controls) pvText += ((Button)c).Text + ",";
    Check("预览栏四按钮单行并排、无点阵（含旋转90°）", pvBar != null && pvBar.Controls.Count == 4 && pvText == "缩小,适应,放大,旋转 90°,", pvText);

    AppData d0 = (AppData)Fld(f, "d");
    // 切到预设模式并选中一个非 DIY 预设：.24 起「更新预设」仅对生产/开封预设开放
    // （DIY 预设走自由填写草稿）。测试夹具可能被其它探针污染成全 DIY，
    // 探针必须自给自足：没有非 DIY 预设就现场补一个，不依赖夹具状态。
    Preset target = null;
    foreach (Preset pr in d0.presets) if (pr.t != "diy") { target = pr; break; }
    if (target == null)
    {
      target = new Preset("probe_prod_1", "探针·生产标签", "prod", "常温", 7, "day", 1);
      d0.presets.Insert(0, target);
    }
    d0.mode = "preset";
    d0.activePresetId = target.id;
    typeof(MainForm).GetField("lastPresetId", F).SetValue(f, "");
    Call(f, "BindEditor");
    Call(f, "ApplyMode");
    Console.WriteLine("INFO presetMode=" + (d0.mode == "preset") + " activePresetId=" + d0.activePresetId +
      " t=" + target.t + " presets=" + d0.presets.Count + " dirty=" + Fld(f, "editorDirty"));

    // 解锁编辑
    typeof(MainForm).GetField("editLocked", F).SetValue(f, false);
    Call(f, "ApplyLock");
    bool rwOk = true;
    foreach (Control c in roGate) { TextBox tb = c as TextBox; if (tb != null && tb.ReadOnly) rwOk = false; }
    foreach (Control c in enGate) if (!c.Enabled) rwOk = false;
    Check("解锁后可编辑、更新/编辑/存为/删除按钮启用", rwOk && !diy.ReadOnly &&
      !btnUpd.Enabled && btnEdit.Enabled && btnSaveAs.Enabled && btnDel.Enabled,
      "rwOk=" + rwOk + " diyRO=" + diy.ReadOnly + " btnUpd=" + btnUpd.Enabled +
      " btnEdit=" + btnEdit.Enabled + " btnSaveAs=" + btnSaveAs.Enabled + " btnDel=" + btnDel.Enabled);

    // 改字段触发脏标记 → 更新预设启用
    TextBox title = (TextBox)Fld(f, "txtTitle");
    title.Text = title.Text + "改";
    Application.DoEvents();
    Check("编辑过 → 更新预设按钮启用", btnUpd.Enabled,
      "btnUpd=" + btnUpd.Enabled + " dirty=" + Fld(f, "editorDirty") + " mode=" + d0.mode +
      " activePresetId=" + d0.activePresetId);

    // 更新预设写回
    Call(f, "UpdateCurrentPreset");
    Check("更新预设后脏标记清除", !btnUpd.Enabled, "btnUpd=" + btnUpd.Enabled);

    // Clone 保留 diyTitleShow
    Preset src = new Preset();
    src.diyTitleShow = true;
    Check("Preset.Clone 保留 DIY 标题打印开关", src.Clone().diyTitleShow, "clone=" + src.Clone().diyTitleShow);

    // ---- 开封预设镜像框双向同步：镜像框改文本 = 改主字段（sender 判源，防 foreach 闭包共享）----
    Preset openTarget = null;
    foreach (Preset pr in d0.presets) if (pr.t == "open") { openTarget = pr; break; }
    if (openTarget == null)
    {
      openTarget = new Preset("probe_open_1", "探针·开封标签", "open", "冷藏", 7, "day", 1);
      d0.presets.Insert(0, openTarget);
    }
    d0.mode = "preset";
    d0.activePresetId = openTarget.id;
    typeof(MainForm).GetField("lastPresetId", F).SetValue(f, "");
    Call(f, "BindEditor");
    Call(f, "ApplyMode");
    Application.DoEvents();

    Control[] fm = f.Controls.Find("txtTitleMirror", true);
    Control[] fs = f.Controls.Find("txtStorageMirror", true);
    TextBox mTitle = fm.Length > 0 ? fm[0] as TextBox : null;
    ComboBox mStorage = fs.Length > 0 ? fs[0] as ComboBox : null;
    TextBox mainTitle = (TextBox)Fld(f, "txtTitle");
    ComboBox mainStorage = (ComboBox)Fld(f, "txtStorage");
    bool mirrorOk = mTitle != null && mStorage != null;
    // 模拟在镜像框输入：程序化赋值同样走 TextChanged（sender=镜像框）→ 应写入主字段且镜像不被回写
    if (mirrorOk)
    {
      mTitle.Text = "探针改品名" + DateTime.Now.Ticks % 1000;
      Application.DoEvents();
      bool titleOk = mainTitle.Text == mTitle.Text && mTitle.Text.Length > 0;
      mStorage.Text = "阴凉干燥";
      Application.DoEvents();
      bool storageOk = mainStorage.Text == "阴凉干燥" && mStorage.Text == "阴凉干燥";
      // 主字段改 → 镜像跟随
      mainTitle.Text = mTitle.Text + "回写";
      Application.DoEvents();
      bool backOk = mTitle.Text == mainTitle.Text;
      Check("开封镜像框双向同步（镜像→主字段 + 主字段→镜像）", titleOk && storageOk && backOk,
        "titleOk=" + titleOk + " storageOk=" + storageOk + " backOk=" + backOk +
        " main=" + mainTitle.Text + " mirror=" + mTitle.Text);
    }
    else Check("开封镜像框双向同步（镜像→主字段 + 主字段→镜像）", false,
      "mTitle=" + (mTitle != null) + " mStorage=" + (mStorage != null));

    f.Close();
  }
}
