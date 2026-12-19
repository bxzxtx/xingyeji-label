using System;
using System.Drawing;
using System.IO;
using XingYeJiLabel;

internal static class Smoke
{
  private static void Main()
  {
    AppData d = AppData.CreateDefault();
    Console.WriteLine("presets=" + d.presets.Count + " lists=" + d.lists.Count + " dailyItems=" + d.lists[0].items.Count);

    string json = Json.Stringify(d);
    Console.WriteLine("jsonLength=" + json.Length);
    object raw = Json.Parse(json);
    Console.WriteLine("roundtripKeys=" + (Json.Get(raw, "presets") != null ? "presets" : "missing"));

    PresetValues v = new PresetValues();
    v.title = d.presets[0].name;
    v.prodDate = DateUtil.Today();
    v.shelf = DateUtil.DefaultShelf(d.presets[0].shelf);
    v.expiry = DateUtil.AddDays(v.prodDate, d.presets[0].shelf);
    v.storage = d.presets[0].storage;

    LabelJob presetJob = LabelBuilder.BuildPreset(d.layout, d.presets[0], v, 1);
    Console.WriteLine("presetElements=" + presetJob.elements.Count + " paper=" + presetJob.paperW + "x" + presetJob.paperH);
    using (Bitmap bmp = GdiEngine.RenderPreview(presetJob, 8))
      Console.WriteLine("preview=" + bmp.Width + "x" + bmp.Height);
    using (Bitmap dot = GdiEngine.RenderDotPreview(presetJob, d.layout.dotThreshold))
      Console.WriteLine("dot=" + dot.Width + "x" + dot.Height);

    FreeData f = new FreeData();
    f.name = "法棍半成品";
    f.date = DateUtil.Today();
    f.note = "冷冻保存，开封后尽快食用";
    f.diyRows.Add(new DiyRow { label = "品名", value = "法棍半成品" });
    f.diyRows.Add(new DiyRow { kind = "para", label = "说明", value = "开封后请尽快食用" });
    LabelJob freeJob = LabelBuilder.BuildFree(d.layout, f);
    Console.WriteLine("freeClassicElements=" + freeJob.elements.Count);
    f.freeLayout = "diy"; f.diyTitle = "星野记";
    LabelJob diyJob = LabelBuilder.BuildFree(d.layout, f);
    Console.WriteLine("diyElements=" + diyJob.elements.Count);

    using (Bitmap cal = GdiEngine.RenderPreview(PrintService.CalibrationJob(d.layout), 8))
      Console.WriteLine("calibration=" + cal.Width + "x" + cal.Height);

    DataStore.Save(d);
    AppData loaded = DataStore.Load();
    Console.WriteLine("reload presets=" + loaded.presets.Count + " lists=" + loaded.lists.Count +
      " queue=" + loaded.queue.Count + " layoutFont=" + loaded.layout.fontName);

    string importFile = "E:\\dayin\\_extract_presets.json";
    if (File.Exists(importFile))
    {
      System.Collections.Generic.List<Preset> imported = DataStore.ImportPresets(importFile);
      Console.WriteLine("imported=" + imported.Count + " first=" + imported[0].name);
    }

    // 网页版导出格式回归：优先用用户真实导出文件，否则用内置 fixture
    string webExport = "F:\\Users\\leyili\\Downloads\\xingyeji-labels-2026-12-19.json";
    if (!File.Exists(webExport))
      webExport = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "xingyeji-web-export-fixture.json");
    if (File.Exists(webExport))
    {
      System.Collections.Generic.List<Preset> web = DataStore.ImportPresets(webExport);
      int openN = 0, prodN = 0;
      foreach (Preset p in web) { if (p.t == "open") openN++; else if (p.t == "prod") prodN++; }
      Preset first = web[0];
      Console.WriteLine("webImport total=" + web.Count + " open=" + openN + " prod=" + prodN +
        " first=" + first.name + " shelf=" + first.shelf + DateUtil.ShelfText(first.shelf, first.unit) +
        " unit=" + first.unit + " storage=" + first.storage);
      if (openN == 0) throw new Exception("网页版导入丢失开封标签");
      if (first.shelf <= 0) throw new Exception("网页版导入保质期映射失败");
    }

    Console.WriteLine("SMOKE OK");
  }
}
