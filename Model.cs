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
    public int qty = 1;
    // 真自由 DIY（t=diy 时生效）：条目=字段名/值/行尾文字（值留空=整行自由文字，无冒号），
    // 可增删排序；样式：水平居中 / 垂直显示（逐字竖排）/ 加粗 / 字号（0=跟随排版正文字号）
    public List<DiyRow> diyItems = new List<DiyRow>();
    public bool diyCenter = false;
    public bool diyVert = false;
    public bool diyBold = false;
    public double diyMm = 0;
    public bool diyTitleShow = false;   // 打印时显示标题（p.name 兼作打印标题；默认不打印，仅作列表识别）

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
      foreach (DiyRow r in diyItems) p.diyItems.Add(r.Clone());
      p.diyCenter = diyCenter; p.diyVert = diyVert; p.diyBold = diyBold; p.diyMm = diyMm;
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
    public string kind = "row";     // row | para
    public string text = "";        // 自由文本（可含日期代号 {today} / {today+N}，打印时解析为实际日期）
    public bool rightOn = false;    // 行尾区显隐（UI 状态；false = 未启用行尾）
    public string right = "";       // 行尾文字（右对齐贴行尾；rightOn=false 时忽略）
    // 旧字段（仅兼容读入：旧数据 label+value 合并迁移为 text，保存时保留空串）
    public string label = "";
    public string value = "";
    public double mm = 0;           // 0=使用默认字号
    public bool bold = false;
    public bool show = true;        // 打印显示开关（false = 仅在编辑区保留、不打印）
    public int align = 0;           // 0=左（跟随） 1=居中 2=右

    public DiyRow Clone()
    {
      DiyRow r = new DiyRow();
      r.id = id; r.kind = kind; r.text = text; r.rightOn = rightOn; r.right = right;
      r.label = label; r.value = value;
      r.mm = mm; r.bold = bold; r.show = show; r.align = align;
      return r;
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

    public FreeData Clone()
    {
      FreeData d = new FreeData();
      d.name = name; d.model = model; d.spec = spec; d.price = price;
      d.date = date; d.note = note; d.show = show.Clone();
      d.scale = scale; d.qty = qty; d.border = border;
      d.freeLayout = freeLayout; d.diyTitle = diyTitle; d.diyTitleShow = diyTitleShow;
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

    public LabelElement Clone()
    {
      LabelElement e = new LabelElement();
      e.kind = kind; e.x = x; e.y = y; e.w = w; e.h = h; e.text = text;
      e.font = font; e.size = size; e.bold = bold; e.align = align;
      e.xScale = xScale; e.para = para; e.stroke = stroke;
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

    public static AppData CreateDefault()
    {
      AppData d = new AppData();
      d.presets = BuiltinPresets();
      d.lists = DefaultListLibrary();
      d.activeListId = "list_daily";
      d.layout = new LayoutSettings();
      return d;
    }

    public static List<Preset> BuiltinPresets()
    {
      List<Preset> p = new List<Preset>();
      p.AddRange(new Preset[] {
              new Preset("pxlsx01", "法棍半成品", "prod", "冷冻", 7, "day", 2),
      new Preset("pxlsx02", "杏仁酱", "prod", "冷藏", 3, "day", 1),
      new Preset("pxlsx03", "迷你葱花面团", "prod", "冷冻", 7, "day", 1),
      new Preset("pxlsx04", "核桃马里奥半成品", "prod", "冷冻", 7, "day", 1),
      new Preset("pxlsx05", "贝果半成品", "prod", "冷冻", 7, "day", 1),
      new Preset("pxlsx06", "日式松松半成品", "prod", "冷冻", 7, "day", 1),
      new Preset("pxlsx07", "蜂蜜坚果派半成品", "prod", "冷冻", 7, "day", 1),
      new Preset("pxlsx08", "贝果面团80g", "prod", "冷冻", 7, "day", 1),
      new Preset("pxlsx09", "贝果面团100g", "prod", "冷冻", 7, "day", 1),
      new Preset("pxlsx10", "黑金贝果面团", "prod", "冷冻", 7, "day", 1),
      new Preset("pxlsx11", "日式松松面团", "prod", "冷冻", 7, "day", 1),
      new Preset("pxlsx12", "菠菜香肠芝士面团", "prod", "冷冻", 7, "day", 1),
      new Preset("pxlsx13", "枫糖吐司面团", "prod", "冷冻", 7, "day", 1),
      new Preset("pxlsx14", "碱水面团120g", "prod", "冷冻", 7, "day", 1),
      new Preset("pxlsx15", "羊角面团", "prod", "冷冻", 7, "day", 1),
      new Preset("pxlsx16", "猪肉脯松松面团", "prod", "冷冻", 7, "day", 1),
      new Preset("pxlsx17", "开心果马里奥面团", "prod", "冷冻", 7, "day", 1),
      new Preset("pxlsx18", "核桃马里奥面团", "prod", "冷冻", 7, "day", 1),
      new Preset("p1796456953886_9", "黑金贝果半成品", "prod", "冷冻", 7, "day", 1),
      new Preset("p1796628014832_13", "枫糖浆水", "prod", "冷藏", 3, "day", 1),
      new Preset("p1796628017166_14", "蛋黄液", "prod", "冷藏", 3, "day", 1),
      new Preset("p1796628018151_15", "蛋挞液", "prod", "冷藏", 3, "day", 1),
      new Preset("p1796628019392_16", "熟鸡扒", "prod", "冷藏", 2, "day", 1),
      new Preset("p1796628020599_17", "蜂蜜水", "prod", "冷藏", 3, "day", 1),
      new Preset("p1796628021697_18", "玉米粒罐头", "open", "冷藏", 2, "天", 1),
      new Preset("p1796628022624_19", "柠檬糖水", "prod", "冷藏", 3, "day", 1),
      new Preset("p1796628201631_20", "三明治可颂半成品", "prod", "冷藏", 3, "day", 1),
      new Preset("p1796628204735_21", "披萨半成品", "prod", "冷藏", 2, "day", 1),
      new Preset("p1796656208544_30", "不二可丝达馅料", "open", "冷藏", 7, "天", 1),
      new Preset("p1796656231080_31", "蜜汁肉脯", "open", "冷冻", 7, "天", 1),
      new Preset("p1796656245648_32", "甜甜圈", "open", "冷冻", 7, "天", 1),
      new Preset("p1796656266048_33", "烤肠", "open", "冷藏", 3, "天", 1),
      new Preset("p1796656364271_34", "芝士片", "open", "冷藏", 7, "天", 1),
      new Preset("p1796656394543_35", "鸡扒", "open", "冷冻", 7, "天", 1),
      new Preset("p1796656418223_36", "披萨酱", "open", "冷藏", 7, "天", 1),
      new Preset("p1796656442542_37", "蜂蜜芥末酱", "open", "冷藏", 7, "天", 1),
      new Preset("p1796656466414_38", "芥末酱", "open", "冷藏", 15, "天", 1),
      new Preset("p1796656487126_39", "马苏里拉奶酪", "open", "冷藏", 7, "天", 1),
      new Preset("p1796656501054_40", "沙拉酱", "open", "冷藏", 7, "天", 1),
      new Preset("p1796656617821_42", "瀑布鸡扒半成品", "prod", "冷藏", 3, "day", 1),
      new Preset("p1796657442168_67", "芥末奶油馅", "prod", "冷藏", 3, "day", 1),
      new Preset("p1796657473984_69", "开心果奶油馅", "prod", "冷藏", 3, "day", 1),
      });
      return p;
    }

    public static List<LabelList> DefaultListLibrary()
    {
      List<ListItem> items = new List<ListItem>();
      string[] names = new string[] {
        "贝果半成品", "蜂蜜坚果派半成品", "枫糖浆水", "蛋黄液", "蛋挞液", "熟鸡扒",
        "蜂蜜水", "玉米粒罐头", "柠檬糖水", "三明治可颂半成品", "披萨半成品", "不二可丝达馅料",
        "蜜汁肉脯", "甜甜圈", "烤肠", "芝士片", "鸡扒", "披萨酱", "蜂蜜芥末酱", "芥末酱",
        "马苏里拉奶酪", "沙拉酱", "瀑布鸡扒半成品", "杏仁酱", "芥末奶油馅", "开心果奶油馅"
      };
      int[] qty = new int[] {
        3, 2, 1, 1, 3, 3, 1, 1, 1, 1, 3, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 3, 1, 1, 1
      };
      for (int i = 0; i < names.Length; i++) items.Add(new ListItem(names[i], qty[i], true));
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
