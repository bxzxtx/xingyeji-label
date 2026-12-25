// 更新预设持久化链路探针：右下角编辑 → 更新预设 → 切走再切回，逐字段核对是否落盘
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using XingYeJiLabel;

internal static class UpdatePersistProbe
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

    AppData d0 = (AppData)Fld(f, "d");
    // 自给自足：现场造一个生产 + 一个开封预设
    Preset prod = new Preset("up_prod", "探针生产A", "prod", "常温", 7, "day", 1);
    Preset open = new Preset("up_open", "探针开封B", "open", "冷藏", 7, "day", 1);
    d0.presets.Insert(0, open);
    d0.presets.Insert(0, prod);

    typeof(MainForm).GetField("editLocked", F).SetValue(f, false);
    Call(f, "ApplyLock");

    // ---- 生产预设：编辑 → 更新 → 切走 → 切回 ----
    d0.mode = "preset";
    d0.activePresetId = prod.id;
    typeof(MainForm).GetField("lastPresetId", F).SetValue(f, "");
    Call(f, "BindEditor");
    Call(f, "ApplyMode");
    Application.DoEvents();

    TextBox tTitle = (TextBox)Fld(f, "txtTitle");
    TextBox tProdDate = (TextBox)Fld(f, "txtProdDate");
    TextBox tShelf = (TextBox)Fld(f, "txtShelf");
    ComboBox tStorage = (ComboBox)Fld(f, "txtStorage");
    TextBox tBy = (TextBox)Fld(f, "txtBy");
    tTitle.Text = "探针生产改";
    tProdDate.Text = "2026-01-02";
    tShelf.Text = "15";
    tStorage.Text = "冷冻";
    tBy.Text = "小李";
    Application.DoEvents();
    Call(f, "UpdateCurrentPreset");
    Application.DoEvents();
    Console.WriteLine("INFO prod after update: name=" + prod.name + " storage=" + prod.storage +
      " by=" + prod.by + " shelf=" + prod.shelf + " unit=" + prod.unit);

    // 切走到开封再切回生产（触发 ApplyPresetDefaults 重置）
    d0.activePresetId = open.id;
    typeof(MainForm).GetField("lastPresetId", F).SetValue(f, "");
    Call(f, "BindEditor");
    Application.DoEvents();
    d0.activePresetId = prod.id;
    typeof(MainForm).GetField("lastPresetId", F).SetValue(f, "");
    Call(f, "BindEditor");
    Application.DoEvents();

    PresetValues v = d0.presetState;
    Console.WriteLine("INFO prod after roundtrip: title=" + v.title + " prodDate=" + v.prodDate +
      " shelf=" + v.shelf + " storage=" + v.storage + " by=" + v.by);
    Check("生产预设：品名/储存/填写人/保质期 更新后持久", v.title == "探针生产改" && v.storage == "冷冻" &&
      v.by == "小李" && v.shelf == "15 天", "title=" + v.title + " storage=" + v.storage +
      " by=" + v.by + " shelf=" + v.shelf);
    Check("生产预设：生产日期按设计重置为今天（不随预设持久）", v.prodDate == DateUtil.Today(),
      "prodDate=" + v.prodDate);

    // ---- 开封预设：镜像框编辑 → 更新 → 切回 ----
    d0.activePresetId = open.id;
    typeof(MainForm).GetField("lastPresetId", F).SetValue(f, "");
    Call(f, "BindEditor");
    Application.DoEvents();
    Control[] fm = f.Controls.Find("txtTitleMirror", true);
    Control[] fs = f.Controls.Find("txtStorageMirror", true);
    Control[] fb = f.Controls.Find("txtByMirror", true);
    TextBox mTitle = fm.Length > 0 ? fm[0] as TextBox : null;
    ComboBox mStorage = fs.Length > 0 ? fs[0] as ComboBox : null;
    TextBox mBy = fb.Length > 0 ? fb[0] as TextBox : null;
    TextBox tOpenDate = (TextBox)Fld(f, "txtOpenDate");
    TextBox tOpenShelf = (TextBox)Fld(f, "txtOpenShelf");
    TextBox tOrigProd = (TextBox)Fld(f, "txtOrigProd");
    TextBox tOrigShelf = (TextBox)Fld(f, "txtOrigShelf");
    if (mTitle != null) mTitle.Text = "探针开封改";
    if (mStorage != null) mStorage.Text = "阴凉干燥";
    if (mBy != null) mBy.Text = "小王";
    tOpenDate.Text = "2026-03-04";
    tOpenShelf.Text = "30";
    tOrigProd.Text = "2026-01-01";
    tOrigShelf.Text = "90 天";
    Application.DoEvents();
    Call(f, "UpdateCurrentPreset");
    Application.DoEvents();
    Console.WriteLine("INFO open after update: name=" + open.name + " storage=" + open.storage +
      " by=" + open.by + " shelf=" + open.shelf);

    d0.activePresetId = prod.id;
    typeof(MainForm).GetField("lastPresetId", F).SetValue(f, "");
    Call(f, "BindEditor");
    Application.DoEvents();
    d0.activePresetId = open.id;
    typeof(MainForm).GetField("lastPresetId", F).SetValue(f, "");
    Call(f, "BindEditor");
    Application.DoEvents();
    v = d0.presetState;
    Console.WriteLine("INFO open after roundtrip: title=" + v.title + " openDate=" + v.openDate +
      " openShelf=" + v.openShelf + " storage=" + v.storage + " by=" + v.by +
      " origProd=" + v.origProdDate + " origShelf=" + v.origShelf);
    Check("开封预设：镜像框品名/储存/填写人 更新后持久", v.title == "探针开封改" && v.storage == "阴凉干燥" &&
      v.by == "小王", "title=" + v.title + " storage=" + v.storage + " by=" + v.by);
    Check("开封预设：开封保质期（独立于保质期）更新后持久", v.openShelf == "30 天", "openShelf=" + v.openShelf);
    Check("开封预设：开封日期按设计重置为今天", v.openDate == DateUtil.Today(), "openDate=" + v.openDate);
    Check("开封预设：原始生产日期/原始保质期按设计重置为空（手写字段）",
      v.origProdDate == "" && v.origShelf == "", "origProd=" + v.origProdDate + " origShelf=" + v.origShelf);

    // 收尾：移除探针预设，不污染夹具
    d0.presets.Remove(prod); d0.presets.Remove(open);
    f.Close();
  }
}
