using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace XingYeJiLabel
{
  // 所有数据只在本机读写：优先 EXE 旁，不能写时回退到 %APPDATA%。
  public static class DataStore
  {
    private static string cachedPath;

    public static string DataPath
    {
      get
      {
        if (cachedPath != null) return cachedPath;
        string exeDir = AppDomain.CurrentDomain.BaseDirectory;
        string local = Path.Combine(exeDir, "XingYeJiLabel-data.json");
        if (CanWrite(exeDir)) cachedPath = local;
        else
        {
          string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
          string dir = Path.Combine(appData, "XingYeJiLabel");
          try { if (!Directory.Exists(dir)) Directory.CreateDirectory(dir); }
          catch { /* 使用原目录，保存时再报错 */ }
          cachedPath = Path.Combine(dir, "XingYeJiLabel-data.json");
        }
        return cachedPath;
      }
    }

    private static bool CanWrite(string dir)
    {
      try
      {
        string probe = Path.Combine(dir, ".lp_write_probe_" + Guid.NewGuid().ToString("N"));
        File.WriteAllText(probe, "1");
        File.Delete(probe);
        return true;
      }
      catch { return false; }
    }

    public static AppData Load()
    {
      string path = DataPath;
      if (!File.Exists(path)) return AppData.CreateDefault();
      try
      {
        string text = File.ReadAllText(path);
        object raw = Json.Parse(text);
        AppData d = FromObject(raw);
        Normalize(d);
        return d;
      }
      catch (Exception ex)
      {
        throw new Exception("读取本地数据失败：" + ex.Message + "\n文件：" + path);
      }
    }

    private static AppData FromObject(object raw)
    {
      AppData d = new AppData();
      if (raw == null) return AppData.CreateDefault();
      object v;
      v = Json.Get(raw, "presets");
      if (Json.AsList(v) != null)
        foreach (object o in Json.AsList(v)) d.presets.Add(PresetFrom(o));
      // 分组列表（与 AppData.groups 对称；写入靠 Json.Stringify 反射，读取必须显式补）
      v = Json.Get(raw, "groups");
      if (Json.AsList(v) != null)
        foreach (object o in Json.AsList(v))
        {
          string g = Json.Str(o).Trim();
          if (g.Length > 0 && d.groups.IndexOf(g) < 0) d.groups.Add(g);
        }
      v = Json.Get(raw, "lists");
      if (Json.AsList(v) != null)
        foreach (object o in Json.AsList(v)) d.lists.Add(ListFrom(o));
      d.activeListId = Json.Str(Json.Get(raw, "activeListId"));
      v = Json.Get(raw, "layout");
      if (v != null) d.layout = LayoutFrom(v);
      v = Json.Get(raw, "queue");
      if (Json.AsList(v) != null)
        foreach (object o in Json.AsList(v)) d.queue.Add(QueueFrom(o));
      v = Json.Get(raw, "history");
      if (Json.AsList(v) != null)
        foreach (object o in Json.AsList(v)) d.history.Add(HistoryFrom(o));
      v = Json.Get(raw, "draft");
      if (v != null) d.draft = FreeFrom(v);
      v = Json.Get(raw, "presetState");
      if (v != null) d.presetState = ValuesFrom(v);
      d.activePresetId = Json.Str(Json.Get(raw, "activePresetId"));
      d.mode = Json.Str(Json.Get(raw, "mode"));
      d.presetFirstRun = Json.Bool(Json.Get(raw, "presetFirstRun"), true);
      // 授权字段（写出靠 Json.Stringify 反射，读取必须显式补）
      d.licCode = Json.Str(Json.Get(raw, "licCode"));
      d.trialFirstRun = Json.Str(Json.Get(raw, "trialFirstRun"));
      return d;
    }

    private static Preset PresetFrom(object o)
    {
      Preset p = new Preset();
      p.id = Json.Str(Json.Get(o, "id"));
      p.name = Json.Str(Json.Get(o, "name"));
      p.t = Json.Str(Json.Get(o, "t"));
      p.group = Json.Str(Json.Get(o, "group"));
      p.storage = Json.Str(Json.Get(o, "storage"));
      p.shelf = Json.Int(Json.Get(o, "shelf"), 7);
      p.unit = DateUtil.NormUnit(Json.Str(Json.Get(o, "unit")));
      p.qty = Json.Int(Json.Get(o, "qty"), 1);
      // 开封保质期独立设置（0=未单独设置，开封保质期跟随保质期）：旧数据无此键 = 0，行为不变
      p.openShelf = Json.Int(Json.Get(o, "openShelf"), 0);
      p.openUnit = DateUtil.NormUnit(Json.Str(Json.Get(o, "openUnit")));
      // DIY 条目与排版：Json.Stringify 反射写入了这 5 个字段，读回必须对称，
      // 否则关掉重开后 DIY 标签只剩名称（数据“丢失”其实是没读回来）
      ReadDiyFields(p, o);
      return p;
    }

    // 同时用于 PresetFrom（本地数据/队列预设）与 ImportPresets（导入自有备份）
    private static void ReadDiyFields(Preset p, object o)
    {
      p.diyCenter = Json.Bool(Json.Get(o, "diyCenter"), false);
      p.diyVCenter = Json.Bool(Json.Get(o, "diyVCenter"), false);
      p.diyVert = Json.Bool(Json.Get(o, "diyVert"), false);
      p.diyBold = Json.Bool(Json.Get(o, "diyBold"), false);
      p.diyMm = Json.Num(Json.Get(o, "diyMm"), 0);
      p.diyTitleShow = Json.Bool(Json.Get(o, "diyTitleShow"), false);   // 旧数据无此键 = 默认不打印标题（旧行为）
      p.diyOrient = Json.Str(Json.Get(o, "diyOrient")) == "portrait" ? "portrait" : "landscape";
      System.Collections.IList arr = Json.AsList(Json.Get(o, "diyItems"));
      if (arr != null)
        foreach (object it in arr)
        {
          DiyRow r = new DiyRow();
          r.id = Json.Str(Json.Get(it, "id"));
          r.kind = Json.Str(Json.Get(it, "kind"));
          if (r.kind.Length == 0) r.kind = "row";
          r.label = Json.Str(Json.Get(it, "label"));
          r.value = Json.Str(Json.Get(it, "value"));
          r.right = Json.Str(Json.Get(it, "right"));
          r.text = Json.Str(Json.Get(it, "text"));                       // 自由文本（新格式）
          r.rightOn = Json.Bool(Json.Get(it, "rightOn"), r.right.Trim().Length > 0);
          r.MigrateLegacy();   // 旧数据只有 label/value → 合并为一段 text（打印效果不变）
          r.mm = Json.Num(Json.Get(it, "mm"), 0);
          r.font = Json.Str(Json.Get(it, "font"));   // 条目字体（旧数据无键 = 跟随全局）
          r.bold = Json.Bool(Json.Get(it, "bold"), false);
          r.show = Json.Bool(Json.Get(it, "show"), true);               // 旧数据无此键 = 打印（旧行为）
          r.align = Json.Int(Json.Get(it, "align"), 0);
          p.diyItems.Add(r);
        }
    }

    private static LabelList ListFrom(object o)
    {
      LabelList l = new LabelList();
      l.id = Json.Str(Json.Get(o, "id"));
      l.name = Json.Str(Json.Get(o, "name"));
      System.Collections.IList arr = Json.AsList(Json.Get(o, "items"));
      if (arr != null)
        foreach (object it in arr)
        {
          ListItem li = new ListItem();
          li.name = Json.Str(Json.Get(it, "name"));
          li.qty = Json.Int(Json.Get(it, "qty"), 1);
          li.on = Json.Bool(Json.Get(it, "on"), true);
          if (li.name.Length > 0) l.items.Add(li);
        }
      return l;
    }

    private static LayoutSettings LayoutFrom(object o)
    {
      LayoutSettings l = new LayoutSettings();
      l.paper = Json.Str(Json.Get(o, "paper"));
      l.paperW = Json.Num(Json.Get(o, "paperW"), 40);
      l.paperH = Json.Num(Json.Get(o, "paperH"), 30);
      l.marginLeft = Json.Num(Json.Get(o, "marginLeft"), 0);
      l.marginTop = Json.Num(Json.Get(o, "marginTop"), 0);
      l.labelW = Json.Num(Json.Get(o, "labelW"), 40);
      l.labelH = Json.Num(Json.Get(o, "labelH"), 30);
      l.gap = Json.Num(Json.Get(o, "gap"), 0);
      l.titleMm = Json.Num(Json.Get(o, "titleMm"), 3.1);
      l.rowMm = Json.Num(Json.Get(o, "rowMm"), 2.7);
      l.rowH = Json.Num(Json.Get(o, "rowH"), 4.2);
      l.rowGap = Json.Num(Json.Get(o, "rowGap"), 0);
      l.xScale = Json.Int(Json.Get(o, "xScale"), 100);
      l.titleWeight = Json.Int(Json.Get(o, "titleWeight"), 800);
      l.rowWeight = Json.Int(Json.Get(o, "rowWeight"), 700);
      l.indentMm = Json.Num(Json.Get(o, "indentMm"), 0);
      l.border = Json.Bool(Json.Get(o, "border"), false);
      l.fontName = Json.Str(Json.Get(o, "fontName"));
      l.orientation = Json.Str(Json.Get(o, "orientation"));
      l.dateSep = Json.Str(Json.Get(o, "dateSep"));
      l.dotThreshold = Json.Num(Json.Get(o, "dotThreshold"), 42);
      l.inkMm = Json.Num(Json.Get(o, "inkMm"), 0.06);
      l.printerName = Json.Str(Json.Get(o, "printerName"));
      l.zoom = Json.Num(Json.Get(o, "zoom"), 1);
      NormalizeLayout(l);
      return l;
    }

    private static PresetValues ValuesFrom(object o)
    {
      PresetValues v = new PresetValues();
      v.title = Json.Str(Json.Get(o, "title"));
      v.prodDate = Json.Str(Json.Get(o, "prodDate"));
      v.shelf = Json.Str(Json.Get(o, "shelf"));
      v.expiry = Json.Str(Json.Get(o, "expiry"));
      v.storage = Json.Str(Json.Get(o, "storage"));
      v.by = Json.Str(Json.Get(o, "by"));
      v.openDate = Json.Str(Json.Get(o, "openDate"));
      v.openShelf = Json.Str(Json.Get(o, "openShelf"));
      v.openExpiry = Json.Str(Json.Get(o, "openExpiry"));
      v.origProdDate = Json.Str(Json.Get(o, "origProdDate"));
      v.origShelf = Json.Str(Json.Get(o, "origShelf"));
      return v;
    }

    private static FreeData FreeFrom(object o)
    {
      FreeData f = new FreeData();
      f.name = Json.Str(Json.Get(o, "name"));
      f.model = Json.Str(Json.Get(o, "model"));
      f.spec = Json.Str(Json.Get(o, "spec"));
      f.price = Json.Str(Json.Get(o, "price"));
      f.date = Json.Str(Json.Get(o, "date"));
      f.note = Json.Str(Json.Get(o, "note"));
      object sh = Json.Get(o, "show");
      if (sh != null)
      {
        f.show.model = Json.Bool(Json.Get(sh, "model"), true);
        f.show.spec = Json.Bool(Json.Get(sh, "spec"), true);
        f.show.note = Json.Bool(Json.Get(sh, "note"), true);
        f.show.price = Json.Bool(Json.Get(sh, "price"), true);
        f.show.date = Json.Bool(Json.Get(sh, "date"), true);
      }
      f.scale = Json.Num(Json.Get(o, "scale"), 1);
      f.qty = Json.Int(Json.Get(o, "qty"), 1);
      f.border = Json.Bool(Json.Get(o, "border"), false);
      f.freeLayout = Json.Str(Json.Get(o, "freeLayout"));
      f.diyTitle = Json.Str(Json.Get(o, "diyTitle"));
      f.diyTitleShow = Json.Bool(Json.Get(o, "diyTitleShow"), true);   // 旧数据无此键 = 总是打印标题（旧行为）
      f.diyCenter = Json.Bool(Json.Get(o, "diyCenter"), false);
      f.diyVCenter = Json.Bool(Json.Get(o, "diyVCenter"), false);
      f.diyVert = Json.Bool(Json.Get(o, "diyVert"), false);
      f.diyBold = Json.Bool(Json.Get(o, "diyBold"), false);
      f.diyMm = Json.Num(Json.Get(o, "diyMm"), 0);
      f.diyOrient = Json.Str(Json.Get(o, "diyOrient")) == "portrait" ? "portrait" : "landscape";
      System.Collections.IList rows = Json.AsList(Json.Get(o, "diyRows"));
      if (rows != null)
        foreach (object r in rows)
        {
          DiyRow dr = new DiyRow();
          dr.id = Json.Str(Json.Get(r, "id"));
          dr.kind = Json.Str(Json.Get(r, "kind"));
          dr.label = Json.Str(Json.Get(r, "label"));
          dr.value = Json.Str(Json.Get(r, "value"));
          dr.right = Json.Str(Json.Get(r, "right"));
          dr.text = Json.Str(Json.Get(r, "text"));                       // 自由文本（新格式）
          dr.rightOn = Json.Bool(Json.Get(r, "rightOn"), dr.right.Trim().Length > 0);
          dr.MigrateLegacy();   // 旧数据只有 label/value → 合并为一段 text（打印效果不变）
          dr.mm = Json.Num(Json.Get(r, "mm"), 0);
          dr.font = Json.Str(Json.Get(r, "font"));   // 条目字体（旧数据无键 = 跟随全局）
          dr.bold = Json.Bool(Json.Get(r, "bold"), false);
          dr.show = Json.Bool(Json.Get(r, "show"), true);
          dr.align = Json.Int(Json.Get(r, "align"), 0);
          f.diyRows.Add(dr);
        }
      return f;
    }

    private static QueueItem QueueFrom(object o)
    {
      QueueItem q = new QueueItem();
      q.id = Json.Str(Json.Get(o, "id"));
      q.kind = Json.Str(Json.Get(o, "kind"));
      q.name = Json.Str(Json.Get(o, "name"));
      q.qty = Json.Int(Json.Get(o, "qty"), 1);
      object p = Json.Get(o, "preset");
      if (p != null) q.preset = PresetFrom(p);
      object v = Json.Get(o, "values");
      if (v != null) q.values = ValuesFrom(v);
      object f = Json.Get(o, "free");
      if (f != null) q.free = FreeFrom(f);
      object j = Json.Get(o, "job");
      if (j != null) q.job = JobFrom(j);
      return q;
    }

    private static LabelJob JobFrom(object o)
    {
      LabelJob j = new LabelJob();
      j.paperW = Json.Num(Json.Get(o, "paperW"), 40);
      j.paperH = Json.Num(Json.Get(o, "paperH"), 30);
      j.marginLeft = Json.Num(Json.Get(o, "marginLeft"), 0);
      j.marginTop = Json.Num(Json.Get(o, "marginTop"), 0);
      j.labelW = Json.Num(Json.Get(o, "labelW"), 40);
      j.labelH = Json.Num(Json.Get(o, "labelH"), 30);
      j.gap = Json.Num(Json.Get(o, "gap"), 0);
      j.border = Json.Bool(Json.Get(o, "border"), false);
      j.orientation = Json.Str(Json.Get(o, "orientation"));
      j.fontName = Json.Str(Json.Get(o, "fontName"));
      System.Collections.IList arr = Json.AsList(Json.Get(o, "elements"));
      if (arr != null)
        foreach (object e in arr)
        {
          LabelElement le = new LabelElement();
          le.kind = Json.Str(Json.Get(e, "kind"));
          le.x = Json.Num(Json.Get(e, "x"), 0);
          le.y = Json.Num(Json.Get(e, "y"), 0);
          le.w = Json.Num(Json.Get(e, "w"), 0);
          le.h = Json.Num(Json.Get(e, "h"), 0);
          le.text = Json.Str(Json.Get(e, "text"));
          le.font = Json.Str(Json.Get(e, "font"));
          le.size = Json.Num(Json.Get(e, "size"), 0);
          le.bold = Json.Bool(Json.Get(e, "bold"), false);
          le.align = Json.Int(Json.Get(e, "align"), 0);
          le.xScale = Json.Num(Json.Get(e, "xScale"), 1);
          le.para = Json.Bool(Json.Get(e, "para"), false);
          le.stroke = Json.Num(Json.Get(e, "stroke"), 0);
          j.elements.Add(le);
        }
      return j;
    }

    private static HistoryEntry HistoryFrom(object o)
    {
      HistoryEntry h = new HistoryEntry();
      h.time = Json.Str(Json.Get(o, "time"));
      h.name = Json.Str(Json.Get(o, "name"));
      h.qty = Json.Int(Json.Get(o, "qty"), 1);
      System.Collections.IList arr = Json.AsList(Json.Get(o, "items"));
      if (arr != null)
        foreach (object it in arr) h.items.Add(QueueFrom(it));
      return h;
    }

    private static void NormalizeLayout(LayoutSettings l)
    {
      // 旧版默认值自动迁移
      if (l.xScale == 93) l.xScale = 100;
      if (Math.Abs(l.dotThreshold - 45) < 0.01) l.dotThreshold = 42;
      if (Math.Abs(l.inkMm - 0.05) < 0.001) l.inkMm = 0.06;
      if (string.IsNullOrEmpty(l.fontName)) l.fontName = "宋体";
      if (l.fontName == "Source Han Serif Heavy" || l.fontName == "思源宋体 Heavy") l.fontName = "思源宋体 Heavy";
      if (l.orientation != "portrait") l.orientation = "landscape";
      // 日期分隔符：只接受 . - / 年月日，其它一律回退为点
      if (l.dateSep != "-" && l.dateSep != "/" && l.dateSep != "年月日") l.dateSep = ".";
      if (l.xScale < 50) l.xScale = 50;
      if (l.xScale > 150) l.xScale = 150;
      if (l.zoom <= 0) l.zoom = 1;
      if (l.paperW <= 0) l.paperW = 40;
      if (l.paperH <= 0) l.paperH = 30;
      if (l.labelW <= 0) l.labelW = 40;
      if (l.labelH <= 0) l.labelH = 30;
    }

    private static void Normalize(AppData d)
    {
      // 尊重用户把预设清空的操作：不再在 presets 为空时自动回填内置示例（需要时点「恢复示例标签」）
      // if (d.presets.Count == 0) d.presets = AppData.BuiltinPresets();
      if (d.lists.Count == 0)
      {
        d.lists = AppData.DefaultListLibrary();
        d.activeListId = "list_daily";
      }
      bool found = false;
      foreach (LabelList l in d.lists) if (l.id == d.activeListId) found = true;
      if (!found) d.activeListId = d.lists.Count > 0 ? d.lists[0].id : "";
      NormalizeLayout(d.layout);
      if (d.mode != "free") d.mode = "preset";
      if (string.IsNullOrEmpty(d.draft.freeLayout)) d.draft.freeLayout = "classic";
      if (d.draft.scale <= 0) d.draft.scale = 1;
      if (d.draft.qty < 1) d.draft.qty = 1;
      // 清理已不存在的预设队列项
      List<QueueItem> keep = new List<QueueItem>();
      foreach (QueueItem q in d.queue)
      {
        if (q.kind == "preset" && q.preset != null && !HasPreset(d, q.preset.name)) continue;
        keep.Add(q);
      }
      d.queue = keep;
    }

    private static bool HasPreset(AppData d, string name)
    {
      foreach (Preset p in d.presets) if (p.name == name) return true;
      return false;
    }

    public static void Save(AppData d)
    {
      string path = DataPath;
      try
      {
        string dir = Path.GetDirectoryName(path);
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, Json.Stringify(d));
        if (File.Exists(path)) File.Delete(path);
        File.Move(tmp, path);
      }
      catch (Exception ex)
      {
        throw new Exception("保存本地数据失败：" + ex.Message + "\n文件：" + path);
      }
    }

    public static string Export(AppData d)
    {
      return Json.Stringify(d);
    }

    // 从星野记导出的 JSON 里读取预设；支持数组、{presets:[...]} 或 {data:[...]}
    public static List<Preset> ImportPresets(string file)
    {
      string text = File.ReadAllText(file);
      object raw = Json.Parse(text);
      object arrObj = Json.Get(raw, "presets");
      if (arrObj == null) arrObj = Json.Get(raw, "data");
      System.Collections.IList arr = Json.AsList(arrObj);
      if (arr == null) arr = Json.AsList(raw);
      if (arr == null) throw new Exception("文件里没有找到预设数组");
      List<Preset> result = new List<Preset>();
      foreach (object o in arr)
      {
        // 兼容两种格式：
        // ① 星野集网页版导出：{ id, name, template: "prod"|"open", item: { name, shelfVal, shelfUnit, storage, by, qty, ... } }
        // ② 客户端自有备份：{ id, name, t, group, storage, shelf, unit, qty, ... }（字段平铺）
        object item = Json.Get(o, "item");
        if (!(item is IDictionary)) item = null;
        object src = item != null ? item : o;
        string name = Json.Str(Json.Get(o, "name"));
        if (string.IsNullOrEmpty(name) && item != null) name = Json.Str(Json.Get(src, "name"));
        if (string.IsNullOrEmpty(name)) continue;
        Preset p = new Preset();
        p.name = name;
        p.id = Json.Str(Json.Get(o, "id"));
        if (string.IsNullOrEmpty(p.id)) p.id = "p" + Guid.NewGuid().ToString("N").Substring(0, 10);
        string t = Json.Str(Json.Get(o, "t"));
        if (string.IsNullOrEmpty(t)) t = Json.Str(Json.Get(o, "template")); // 网页版字段名为 template
        p.t = t;
        if (p.t != "open" && p.t != "diy") p.t = "prod";
        p.group = Json.Str(Json.Get(o, "group"));
        if (item != null && string.IsNullOrEmpty(p.group)) p.group = Json.Str(Json.Get(src, "group"));
        // 保质期：网页版放 item.shelfVal/shelfUnit；自有格式为 shelf/unit
        object shelfRaw = Json.Get(src, "shelfVal");
        if (shelfRaw == null) shelfRaw = Json.Get(src, "shelf");
        int shelf = Json.Int(shelfRaw, 7);
        p.shelf = shelf <= 0 ? 7 : shelf;
        object unitRaw = Json.Get(src, "shelfUnit");
        if (unitRaw == null) unitRaw = Json.Get(src, "unit");
        p.unit = DateUtil.NormUnit(Json.Str(unitRaw));
        p.storage = Json.Str(Json.Get(src, "storage"));
        p.by = Json.Str(Json.Get(src, "by"));
        p.qty = Json.Int(Json.Get(src, "qty"), 1);
        if (p.qty < 1) p.qty = 1;
        ReadDiyFields(p, o);   // 自有备份/导出格式：带 diyItems 时一并恢复
        result.Add(p);
      }
      if (result.Count == 0) throw new Exception("没有读到有效的预设");
      return result;
    }
  }
}
