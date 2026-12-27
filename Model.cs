using System;
using System.Collections.Generic;

namespace XingYeJiLabel
{
  // ---------------- 基础数据 ----------------

  public class Preset
  {
    public string id = "";
    public string name = "";
    public string t = "prod";       // prod=生产标签 | open=开封标签 | diy=空白标签（自由填写）
    public string group = "";       // 自定义分组（可空）；同组预设归为一类，可按分组筛选
    public string storage = "";
    public string by = "";          // 默认填写人（可空，应用预设时带入编辑区）
    public int shelf = 7;
    public string unit = "day";     // 保质期单位：day | month | year（旧数据“天”归一化为 day）
    public int openShelf = 0;       // 开封保质期数值（0=未单独设置，开封保质期跟随保质期 shelf/unit）
    public string openUnit = "day"; // 开封保质期单位：day | month | year
    public int qty = 1;
    // 真自由 DIY（t=diy 时生效）：条目=一段自由文字+可选行尾文字，可增删排序；
    // 样式：水平居中 / 垂直居中（内容整体在标签正中）/ 垂直显示（逐字竖排）/ 加粗 / 字号（0=跟随排版正文字号）
    public List<DiyRow> diyItems = new List<DiyRow>();
    public bool diyCenter = false;
    public bool diyVCenter = false;
    public bool diyVert = false;
    public bool diyBold = false;
    public double diyMm = 0;
    public bool diyTitleShow = false;   // 打印时显示标题（p.name 兼作打印标题；默认不打印，仅作列表识别）
    public string diyOrient = "landscape";  // landscape=横版排版 | portrait=竖版排版（按竖版设计，输出整体旋转 90°）

    public Preset() { }
    public Preset(string id, string name, string t, string storage, int shelf, string unit, int qty)
    {
      this.id = id; this.name = name; this.t = t; this.storage = storage;
      this.shelf = shelf; this.unit = unit; this.qty = qty;
    }

    public Preset Clone()
    {
      Preset p = new Preset(id, name, t, storage, shelf, unit, qty);
      p.group = group;
      p.openShelf = openShelf; p.openUnit = openUnit;   // 开封保质期独立设置要跟随克隆（否则另存/编辑后丢）
      foreach (DiyRow r in diyItems) p.diyItems.Add(r.Clone());
      p.diyCenter = diyCenter; p.diyVCenter = diyVCenter;
      p.diyVert = diyVert; p.diyBold = diyBold; p.diyMm = diyMm;
      p.diyTitleShow = diyTitleShow; p.diyOrient = diyOrient;
      return p;
    }
  }

  public class ListItem
  {
    public string name = "";
    public int qty = 1;
    public bool on = true;

    public ListItem() { }
    public ListItem(string name, int qty, bool on)
    {
      this.name = name; this.qty = qty; this.on = on;
    }
    public ListItem Clone() { return new ListItem(name, qty, on); }
  }

  public class LabelList
  {
    public string id = "";
    public string name = "";
    public List<ListItem> items = new List<ListItem>();

    public LabelList() { }
    public LabelList(string id, string name, List<ListItem> items)
    {
      this.id = id; this.name = name; this.items = items;
    }
    public LabelList Clone()
    {
      List<ListItem> copy = new List<ListItem>();
      foreach (ListItem it in items) copy.Add(it.Clone());
      return new LabelList(id, name, copy);
    }
  }

  public class ShowFlags
  {
    public bool model = true;
    public bool spec = true;
    public bool note = true;
    public bool price = true;
    public bool date = true;

    public ShowFlags Clone()
    {
      ShowFlags s = new ShowFlags();
      s.model = model; s.spec = spec; s.note = note; s.price = price; s.date = date;
      return s;
    }
  }

  public class DiyRow
  {
    public string id = "";
    public string kind = "row";     // row | kv | para（kv=键值对：字段+值同一行，打印为「字段：值」一行）
    public string text = "";        // 自由文本（可含日期代号 {today} / {today+N}，打印时解析为实际日期）
    public bool rightOn = false;    // 行尾区显隐（UI 状态；false = 未启用行尾）
    public string right = "";       // 行尾文字（右对齐贴行尾；rightOn=false 时忽略）
    // 旧字段（仅兼容读入：旧数据 label+value 合并迁移为 text，保存时保留空串）
    public string label = "";
    public string value = "";
    public double mm = 0;           // 0=使用默认字号
    public string font = "";        // 0/空 = 跟随排版页全局字体；否则该条目单独使用此字体
    public bool bold = false;
    public bool show = true;        // 打印显示开关（false = 仅在编辑区保留、不打印）
    public int align = 0;           // 0=左（跟随） 1=居中 2=右

    public DiyRow Clone()
    {
      DiyRow r = new DiyRow();
      r.id = id; r.kind = kind; r.text = text; r.rightOn = rightOn; r.right = right;
      r.label = label; r.value = value;
      r.mm = mm; r.font = font; r.bold = bold; r.show = show; r.align = align;
      return r;
    }

    // 键值对条目：把字段/值实时合成单行 text，打印/预览/竖排/JSON 全部沿用同一份 text，
    // 不需要改动渲染引擎与序列化结构。字段为空时只输出值；两者都空时清空，避免打印出孤立冒号。
    public void SyncKvText()
    {
      // 行改为单行：粘贴进来的换行一律压成空格，保证打印内容始终为一行
      string lb = (label == null ? "" : label).Replace("\r\n", " ").Replace("\r", " ").Replace("\n", " ");
      string vl = (value == null ? "" : value).Replace("\r\n", " ").Replace("\r", " ").Replace("\n", " ");
      text = lb.Length == 0 ? vl : (lb + "：" + vl);
    }

    // 旧数据迁移：text 为空且 label/value 非空 → 合并为一段文字（与旧渲染「字段名：值」一致）
    public void MigrateLegacy()
    {
      if (text != null && text.Trim().Length > 0) return;
      string lb = label == null ? "" : label.Trim();
      string vl = value == null ? "" : value.Trim();
      if (lb.Length == 0 && vl.Length == 0) return;
      text = lb.Length > 0 && vl.Length > 0 ? lb + "：" + vl : (lb.Length > 0 ? lb : vl);
      if (right != null && right.Trim().Length > 0) rightOn = true;
    }
  }

  public class FreeData
  {
    public string name = "";
    public string model = "";
    public string spec = "";
    public string price = "";
    public string date = "";
    public string note = "";
    public ShowFlags show = new ShowFlags();
    public double scale = 1;
    public int qty = 1;
    public bool border = false;
    public string freeLayout = "classic";   // classic | diy
    public string diyTitle = "";
    public bool diyTitleShow = true;    // 打印时显示 DIY 标题（旧版总是打印，默认保持 true）
    public List<DiyRow> diyRows = new List<DiyRow>();
    // 自由填写 DIY 的全局排版（与 Preset 同名字段一一对应：选中 DIY 预设时整份带入草稿）
    public bool diyCenter = false;
    public bool diyVCenter = false;
    public bool diyVert = false;
    public bool diyBold = false;
    public double diyMm = 0;
    public string diyOrient = "landscape";  // 与 Preset.diyOrient 一一对应

    public FreeData Clone()
    {
      FreeData d = new FreeData();
      d.name = name; d.model = model; d.spec = spec; d.price = price;
      d.date = date; d.note = note; d.show = show.Clone();
      d.scale = scale; d.qty = qty; d.border = border;
      d.freeLayout = freeLayout; d.diyTitle = diyTitle; d.diyTitleShow = diyTitleShow;
      d.diyCenter = diyCenter; d.diyVCenter = diyVCenter; d.diyVert = diyVert;
      d.diyBold = diyBold; d.diyMm = diyMm; d.diyOrient = diyOrient;
      foreach (DiyRow r in diyRows) d.diyRows.Add(r.Clone());
      return d;
    }
  }

  // 预设标签的填写值（生产 / 开封共用）
  public class PresetValues
  {
    public string title = "";
    public string prodDate = "";
    public string shelf = "";
    public string expiry = "";
    public string storage = "";
    public string by = "";
    public string openDate = "";
    public string openShelf = "";
    public string openExpiry = "";
    public string origProdDate = "";
    public string origShelf = "";

    public PresetValues Clone()
    {
      PresetValues v = new PresetValues();
      v.title = title; v.prodDate = prodDate; v.shelf = shelf; v.expiry = expiry;
      v.storage = storage; v.by = by; v.openDate = openDate; v.openShelf = openShelf;
      v.openExpiry = openExpiry; v.origProdDate = origProdDate; v.origShelf = origShelf;
      return v;
    }
  }

  // ---------------- 排版 + 打印内容 ----------------

  public class LabelElement
  {
    public string kind = "text";    // text | fill
    public double x, y, w, h;       // mm，相对标签左上角
    public string text = "";
    public string font = "";
    public double size = 0;         // mm
    public bool bold = false;
    public int align = 0;           // 0=左 1=中 2=右
    public double xScale = 1;       // 横向压缩/拉伸
    public bool para = false;       // 段落自动换行
    public double stroke = 0;       // 描边增强 mm（矢量模式下通过加粗模拟）
    public int rotate = 0;          // 文字旋转角度（0 / 90）：竖版 DIY 整体旋转 90° 时同步旋转文字

    public LabelElement Clone()
    {
      LabelElement e = new LabelElement();
      e.kind = kind; e.x = x; e.y = y; e.w = w; e.h = h; e.text = text;
      e.font = font; e.size = size; e.bold = bold; e.align = align;
      e.xScale = xScale; e.para = para; e.stroke = stroke; e.rotate = rotate;
      return e;
    }
  }

  public class LabelJob
  {
    public double paperW = 40;
    public double paperH = 30;
    public double marginLeft = 0;
    public double marginTop = 0;
    public double labelW = 40;
    public double labelH = 30;
    public double gap = 0;
    public bool border = false;
    public string orientation = "landscape";
    public string fontName = "宋体";
    public List<LabelElement> elements = new List<LabelElement>();

    // 一张纸能排的列数 / 行数（自动拼版）。paperW/paperH 在 portrait 时已由 NewJob 交换。
    public int Cols
    {
      get
      {
        if (labelW <= 0 || paperW <= 0) return 1;
        double g = gap > 0 ? gap : 0;
        int c = (int)Math.Floor((paperW - marginLeft + g + 0.001) / (labelW + g));
        return c < 1 ? 1 : c;
      }
    }
    public int Rows
    {
      get
      {
        if (labelH <= 0 || paperH <= 0) return 1;
        double g = gap > 0 ? gap : 0;
        int r = (int)Math.Floor((paperH - marginTop + g + 0.001) / (labelH + g));
        return r < 1 ? 1 : r;
      }
    }
    public int PerSheet { get { return Cols * Rows; } }

    public LabelJob Clone()
    {
      LabelJob j = new LabelJob();
      j.paperW = paperW; j.paperH = paperH; j.marginLeft = marginLeft; j.marginTop = marginTop;
      j.labelW = labelW; j.labelH = labelH; j.gap = gap; j.border = border;
      j.orientation = orientation; j.fontName = fontName;
      foreach (LabelElement e in elements) j.elements.Add(e.Clone());
      return j;
    }
  }

  public class LayoutSettings
  {
    public string paper = "label4030";
    public double paperW = 40;
    public double paperH = 30;
    public double marginLeft = 0;
    public double marginTop = 0;
    public double labelW = 40;
    public double labelH = 30;
    public double gap = 0;
    public double titleMm = 3.1;
    public double rowMm = 3.0;      // 正文字号（与网页版截图一致）
    public double rowH = 4.2;
    public double rowGap = 0;
    public int xScale = 100;
    public int titleWeight = 800;
    public int rowWeight = 500;     // 条目粗细 500（网页版截图默认值）
    public double indentMm = 0;
    public bool border = false;
    public string fontName = "宋体";
    public string orientation = "landscape";
    public string dateSep = "-";   // 日期显示分隔符默认横线（网页版截图默认值）：- / . / / / 年月日
    public double dotThreshold = 42;
    public double inkMm = 0.06;
    public string printerName = "";
    public double zoom = 1;

    // 保证标签完整落在纸内。用户改的是标签尺寸就自动扩纸，改的是纸张尺寸就自动缩标签，
    // 避免“纸 40mm、标签 60mm”这种标签被推到右侧并溢出纸面的情况。
    // 返回 true 表示有字段被调整，调用方需要同步 UI 控件。
    public bool FitLabelToPaper(bool labelWasChanged)
    {
      if (paperW <= 0 || paperH <= 0) return false;
      bool changed = false;
      if (labelW > paperW)
      {
        if (labelWasChanged) paperW = labelW; else labelW = paperW;
        changed = true;
      }
      if (labelH > paperH)
      {
        if (labelWasChanged) paperH = labelH; else labelH = paperH;
        changed = true;
      }
      return changed;
    }

    public LayoutSettings Clone()
    {
      LayoutSettings l = new LayoutSettings();
      l.paper = paper; l.paperW = paperW; l.paperH = paperH;
      l.marginLeft = marginLeft; l.marginTop = marginTop;
      l.labelW = labelW; l.labelH = labelH; l.gap = gap;
      l.titleMm = titleMm; l.rowMm = rowMm; l.rowH = rowH; l.rowGap = rowGap;
      l.xScale = xScale; l.titleWeight = titleWeight; l.rowWeight = rowWeight;
      l.indentMm = indentMm; l.border = border; l.fontName = fontName;
      l.orientation = orientation; l.dotThreshold = dotThreshold; l.inkMm = inkMm;
      l.printerName = printerName; l.zoom = zoom; l.dateSep = dateSep;
      return l;
    }

    public void Reset()
    {
      LayoutSettings d = new LayoutSettings();
      paper = d.paper; paperW = d.paperW; paperH = d.paperH;
      marginLeft = d.marginLeft; marginTop = d.marginTop;
      labelW = d.labelW; labelH = d.labelH; gap = d.gap;
      titleMm = d.titleMm; rowMm = d.rowMm; rowH = d.rowH; rowGap = d.rowGap;
      xScale = d.xScale; titleWeight = d.titleWeight; rowWeight = d.rowWeight;
      indentMm = d.indentMm; border = d.border; fontName = d.fontName;
      orientation = d.orientation; dotThreshold = d.dotThreshold; inkMm = d.inkMm;
      printerName = d.printerName; zoom = d.zoom; dateSep = d.dateSep;
    }
  }

  public class QueueItem
  {
    public string id = "";
    public string kind = "preset";        // preset | free
    public string name = "";
    public int qty = 1;
    public Preset preset;
    public PresetValues values;
    public FreeData free;
    public LabelJob job;                 // 加入队列时生成的快照，预览与打印共用

    public QueueItem Clone()
    {
      QueueItem q = new QueueItem();
      q.id = id; q.kind = kind; q.name = name; q.qty = qty;
      q.preset = preset == null ? null : preset.Clone();
      q.values = values == null ? null : values.Clone();
      q.free = free == null ? null : free.Clone();
      q.job = job == null ? null : job.Clone();
      return q;
    }
  }

  public class HistoryEntry
  {
    public string time = "";
    public string name = "";
    public int qty = 1;
    public List<QueueItem> items = new List<QueueItem>();

    public HistoryEntry Clone()
    {
      HistoryEntry h = new HistoryEntry();
      h.time = time; h.name = name; h.qty = qty;
      foreach (QueueItem q in items) h.items.Add(q.Clone());
      return h;
    }
  }

  public class AppData
  {
    public int version = 1;
    public List<Preset> presets = new List<Preset>();
    // 分组独立实体：在「分组管理」里创建/重命名/删除，新增标签时下拉选择；
    // 分组可以暂时没有预设（此前分组只隐式存在于预设字段里，必须先建带分组的标签才能有组）
    public List<string> groups = new List<string>();
    public List<LabelList> lists = new List<LabelList>();
    public string activeListId = "list_daily";
    public LayoutSettings layout = new LayoutSettings();
    public List<QueueItem> queue = new List<QueueItem>();
    public List<HistoryEntry> history = new List<HistoryEntry>();
    public FreeData draft = new FreeData();
    public PresetValues presetState = new PresetValues();
    public string activePresetId = "";
    public string mode = "preset";
    public bool presetFirstRun = true;
    // 字段打印顺序（自由调整）：逗号分隔字段键，空 = 默认序；生产/开封两组独立
    public string fieldOrderProd = "";
    public string fieldOrderOpen = "";
    // 授权：注册码（RSA 验签，绑定机器码）与试用期起点（yyyy-MM-dd）
    // 数据文件 + 注册表双备份；trialFirstRun 取两处最早者，删任一处都无法重置试用
    public string licCode = "";
    public string trialFirstRun = "";

    public static AppData CreateDefault()
    {
      AppData d = new AppData();
      d.presets = BuiltinPresets();
      d.lists = DefaultListLibrary();
      d.activeListId = "list_daily";
      d.layout = new LayoutSettings();
      return d;
    }

    // 内置标签已清空：不再预置 42 个真实商品预设，只保留 3 个示例
    // （生产 / 开封 / DIY 自由流），覆盖三种标签类型并演示行/键值对/段落条目。
    public static List<Preset> BuiltinPresets()
    {
      List<Preset> p = new List<Preset>();
      Preset demoProd = new Preset("demo_prod", "示例·生产标签", "prod", "冷冻", 7, "day", 1);
      Preset demoOpen = new Preset("demo_open", "示例·开封标签", "open", "冷藏", 3, "天", 1);
      Preset demoDiy = new Preset("demo_diy", "示例·DIY 自由标签", "diy", "", 0, "", 1);
      demoDiy.diyTitleShow = true;
      demoDiy.diyItems.Add(new DiyRow { id = "dd1", kind = "row", text = "品名：{today} 烘焙示例" });
      demoDiy.diyItems.Add(new DiyRow { id = "dd2", kind = "kv", label = "保质期", value = "7 天", text = "保质期：7 天" });
      demoDiy.diyItems.Add(new DiyRow { id = "dd3", kind = "para", text = "储存方式：阴凉干燥处密封保存，开封后请尽快食用。" });
      p.AddRange(new Preset[] { demoProd, demoOpen, demoDiy });
      return p;
    }

    public static List<LabelList> DefaultListLibrary()
    {
      // 与内置示例配套：默认清单只放示例项，不再预填 26 个真实商品
      List<ListItem> items = new List<ListItem>();
      items.Add(new ListItem("示例·生产标签", 1, true));
      items.Add(new ListItem("示例·开封标签", 1, true));
      items.Add(new ListItem("示例·DIY 自由标签", 1, true));
      List<LabelList> lists = new List<LabelList>();
      lists.Add(new LabelList("list_daily", "日常清单", items));
      return lists;
    }
  }

  // 常用纸张预设。选择后自动填纸宽/纸高，标签尺寸保持不变即可自动拼版。
  public class PaperPreset
  {
    public string key;
    public string label;   // 下拉显示文本
    public double w;
    public double h;

    public PaperPreset(string key, string label, double w, double h)
    {
      this.key = key; this.label = label; this.w = w; this.h = h;
    }
  }

  // 内置手写字体（SIL OFL 1.1 开源可合法分发）：马善政毛笔楷书，随发行包放在 fonts/ 目录。
  // 通过 GDI+ PrivateFontCollection 直接从 exe 旁 fonts/ 加载，Win7 无需安装字体也能打印手写体；
  // 同时提供「安装手写字体到系统」入口（当前用户字体目录，无需管理员）。
  public static class PrivateFonts
  {
    public const string FileName = "MaShanZheng-Regular.ttf";
    public const string Family = "Ma Shan Zheng";
    public const string Label = "手写体（内置）";
    public const string LicenseName = "OFL-MaShanZheng.txt";
    private static System.Drawing.Text.PrivateFontCollection pfc;

    public static string FontPath
    {
      get { return System.IO.Path.Combine(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fonts"), FileName); }
    }
    public static bool Available { get { return pfc != null && pfc.Families.Length > 0; } }

    public static void Load()
    {
      if (pfc != null) return;
      string path = FontPath;
      if (!System.IO.File.Exists(path)) return;
      try
      {
        System.Drawing.Text.PrivateFontCollection c = new System.Drawing.Text.PrivateFontCollection();
        c.AddFontFile(path);
        if (c.Families.Length > 0) pfc = c;
      }
      catch { pfc = null; }
    }

    // 供 GdiEngine.MakeFont 使用：命中内置字体时返回对应 FontFamily（无需系统安装）
    public static System.Drawing.FontFamily Find(string family)
    {
      if (pfc == null || string.IsNullOrEmpty(family)) return null;
      foreach (System.Drawing.FontFamily f in pfc.Families) if (f.Name == family) return f;
      return null;
    }
  }

  // 统一字库：排版页全局字体与 DIY 条目字体共用这一份列表，避免两处漂移。
  // 手写/书法风格：华文行楷（STXINGKA.TTF）、楷体、隶书、华文隶书（STLITI）、华文新魏（STXINWEI），
  // 中文版 Windows / Office 环境通常自带；若目标机未安装，
  // GdiEngine.MakeFont 会捕获异常回退 SimSun，不会崩。
  // 另附「手写体（内置）」= 随包分发的 OFL 字体，Win7 精简版也能直接用。
  public static class FontCatalog
  {
    public static readonly string[] All = new string[] {
      "宋体", "华文中宋", "思源宋体 Heavy", "黑体", "微软雅黑", "SimSun",
      "华文行楷", "楷体", "隶书", "华文隶书", "华文新魏"
    };
    public const string Handwriting = "华文行楷";

    private static string[] installed;
    // 只保留本机实际安装的字体：未安装的字体选了也只是静默回退默认字体
    // （用户 Win7 实测「选华文行楷没效果」——华文系列字体来自 Office，精简 Win7 没有），
    // 直接从字库里过滤掉，避免误选；枚举失败时全保留，行为与旧版一致。
    public static string[] Installed()
    {
      if (installed == null)
      {
        List<string> ok = new List<string>();
        try
        {
          System.Drawing.Text.InstalledFontCollection fc = new System.Drawing.Text.InstalledFontCollection();
          List<string> fams = new List<string>();
          foreach (System.Drawing.FontFamily f in fc.Families) fams.Add(f.Name);
          foreach (string n in All)
          {
            bool hit = false;
            foreach (string fam in fams) { if (fam == n) { hit = true; break; } }
            if (hit) ok.Add(n);
          }
        }
        catch { foreach (string n in All) ok.Add(n); }
        // 内置手写体排在首位：只要 fonts/ 下的字体文件存在，任何 Win7 都能选到
        if (PrivateFonts.Available) ok.Insert(0, PrivateFonts.Label);
        installed = ok.ToArray();
      }
      return installed;
    }

    public static void Reset() { installed = null; }

    // UI 显示名 → GDI+ 实际字体族名（内置手写体标签映射到 Ma Shan Zheng）
    public static string FamilyOf(string name)
    {
      return name == PrivateFonts.Label ? PrivateFonts.Family : name;
    }
  }

  public static class PaperCatalog
  {
    public static readonly PaperPreset[] All = new PaperPreset[] {
      new PaperPreset("label4030", "40×30 标签纸", 40, 30),
      new PaperPreset("label5050", "50×50 标签纸", 50, 50),
      new PaperPreset("label7050", "70×50 标签纸", 70, 50),
      new PaperPreset("label10080", "100×80 标签纸", 100, 80),
      new PaperPreset("a4", "A4 (210×297)", 210, 297),
      new PaperPreset("a5", "A5 (148×210)", 148, 210),
      new PaperPreset("a6", "A6 (105×148)", 105, 148),
      new PaperPreset("custom", "自定义（手动填宽高）", 0, 0)
    };

    public static PaperPreset Find(string key)
    {
      foreach (PaperPreset p in All) if (p.key == key) return p;
      return null;
    }

    // 根据当前宽高反推最接近的预设 key（用于旧数据兼容）
    public static string MatchKey(double w, double h)
    {
      foreach (PaperPreset p in All)
      {
        if (p.w <= 0) continue;
        if (Math.Abs(p.w - w) <= 1 && Math.Abs(p.h - h) <= 1) return p.key;
        // 横竖互换也算匹配（A4 横放）
        if (Math.Abs(p.w - h) <= 1 && Math.Abs(p.h - w) <= 1) return p.key;
      }
      return "custom";
    }
  }

  public static class DateUtil
  {
    public static string Today()
    {
      DateTime n = DateTime.Now;
      return n.Year.ToString("D4") + "-" + n.Month.ToString("D2") + "-" + n.Day.ToString("D2");
    }

    public static string Format(string s)
    {
      return Format(s, ".");
    }

    // 日期显示格式：内部一律存 "yyyy-MM-dd"，显示时按分隔符转换。
    // sep 支持 "." / "-" / "/"，"年月日" 输出 2026年12月18日。
    public static string Format(string s, string sep)
    {
      if (string.IsNullOrEmpty(s)) return "";
      if (string.IsNullOrEmpty(sep)) sep = ".";
      if (sep == "年月日")
      {
        string[] parts = s.Split('-');
        if (parts.Length == 3) return parts[0] + "年" + parts[1] + "月" + parts[2] + "日";
        return s;   // 非标准日期（用户手输）原样返回
      }
      return s.Replace('-', sep[0]);
    }

    public static string AddDays(string date, int days)
    {
      DateTime d;
      string[] formats = new string[] { "yyyy-MM-dd", "yyyy.MM.dd", "yyyy/MM/dd", "yyyy-M-d" };
      if (!DateTime.TryParseExact(date, formats, System.Globalization.CultureInfo.InvariantCulture,
        System.Globalization.DateTimeStyles.None, out d))
      {
        if (!DateTime.TryParse(date, out d)) return "";
      }
      d = d.AddDays(days);
      return d.Year.ToString("D4") + "-" + d.Month.ToString("D2") + "-" + d.Day.ToString("D2");
    }

    // 从 "7 天" / "7天" / "7" / "2 周" / "1 个月" 中解析天数；解析不出返回 0。
    // 保质期输入框显示的是 DefaultShelf 生成的 "N 天"，旧代码直接 int.TryParse 会失败，
    // 导致天数恒为 0、到期日期被算成等于生产日期。
    public static int ParseShelfDays(string text)
    {
      if (string.IsNullOrEmpty(text)) return 0;
      string s = text.Trim();
      int i = 0;
      while (i < s.Length && !char.IsDigit(s[i])) i++;
      int j = i;
      while (j < s.Length && char.IsDigit(s[j])) j++;
      if (i >= j) return 0;
      int n;
      if (!int.TryParse(s.Substring(i, j - i), out n)) return 0;
      string rest = s.Substring(j);
      if (rest.IndexOf("周") >= 0 || rest.IndexOf("星期") >= 0) return n * 7;
      if (rest.IndexOf("月") >= 0) return n * 30;
      return n;
    }

    public static string DefaultShelf(int n)
    {
      return n > 0 ? n.ToString() + " 天" : "";
    }

    // ---------------- 保质期单位（天 / 月 / 年） ----------------

    // 单位归一化：旧数据可能存“天”，统一为 day | month | year
    public static string NormUnit(string unit)
    {
      if (string.IsNullOrEmpty(unit)) return "day";
      string u = unit.Trim().ToLowerInvariant();
      if (u == "day" || u == "天") return "day";
      if (u == "month" || u == "月") return "month";
      if (u == "year" || u == "年") return "year";
      return "day";
    }

    // 保质期显示文本："7 天" / "3 个月" / "1 年"
    public static string ShelfText(int n, string unit)
    {
      if (n <= 0) return "";
      string u = NormUnit(unit);
      if (u == "month") return n + " 个月";
      if (u == "year") return n + " 年";
      return n + " 天";
    }

    // 起始日期 + 保质期（按单位精确计算：月用 AddMonths、年用 AddYears，不做 30/365 近似）
    public static string AddSpan(string date, int n, string unit)
    {
      if (n <= 0) return "";
      string u = NormUnit(unit);
      DateTime d;
      string[] formats = new string[] { "yyyy-MM-dd", "yyyy.MM.dd", "yyyy/MM/dd", "yyyy-M-d" };
      if (!DateTime.TryParseExact(date, formats, System.Globalization.CultureInfo.InvariantCulture,
        System.Globalization.DateTimeStyles.None, out d))
      {
        if (!DateTime.TryParse(date, out d)) return "";
      }
      // 到期日 = 生产/开封日期 + 保质期 - 1（生产当天算第 1 天，食品标签惯例）
      if (u == "month") d = d.AddMonths(n).AddDays(-1);
      else if (u == "year") d = d.AddYears(n).AddDays(-1);
      else d = d.AddDays(n - 1);
      return d.Year.ToString("D4") + "-" + d.Month.ToString("D2") + "-" + d.Day.ToString("D2");
    }

    // 从 "7 天" / "3 个月" / "1 年" / "7" / "2 周" 解析出数值与单位
    public static void ParseShelfUnit(string text, out int n, out string unit)
    {
      n = 0; unit = "day";
      if (string.IsNullOrEmpty(text)) return;
      string s = text.Trim();
      int i = 0;
      while (i < s.Length && !char.IsDigit(s[i])) i++;
      int j = i;
      while (j < s.Length && char.IsDigit(s[j])) j++;
      if (i < j)
      {
        int.TryParse(s.Substring(i, j - i), out n);
        string rest = s.Substring(j);
        if (rest.IndexOf("月") >= 0) unit = "month";
        else if (rest.IndexOf("年") >= 0) unit = "year";
        else if (rest.IndexOf("周") >= 0 || rest.IndexOf("星期") >= 0) { unit = "day"; n = n * 7; }
      }
      if (n <= 0) { n = 0; unit = "day"; }
    }

    // 解析保质期文本并精确加到日期（月/年不走天数近似）
    public static string AddShelf(string date, string text)
    {
      int n; string unit;
      ParseShelfUnit(text, out n, out unit);
      return AddSpan(date, n, unit);
    }
  }
}
