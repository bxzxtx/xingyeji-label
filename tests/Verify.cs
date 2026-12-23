using System;
using System.Collections.Generic;
using System.Drawing;
using XingYeJiLabel;
using NumericUpDown = System.Windows.Forms.NumericUpDown;
using ComboBox = System.Windows.Forms.ComboBox;

// 本轮修复专项回归：滚轮禁用 / 预览不裁切 / 纸张预设 / 自动拼版。
// 每条断言都尽量写成“不变量”，并给出可失败的细节。
internal static class Verify
{
  private static int fail = 0;

  private static void Check(string name, bool ok, string detail)
  {
    Console.WriteLine((ok ? "PASS " : "FAIL ") + name + (detail == null ? "" : " — " + detail));
    if (!ok) fail++;
  }

  private static PresetValues SampleValues(string title)
  {
    PresetValues v = new PresetValues();
    v.title = title;
    v.prodDate = DateUtil.Today();
    v.shelf = "7 天";
    v.expiry = "2026.12.24";
    v.storage = "冷冻";
    v.by = "张三";
    return v;
  }

  private static void Main()
  {
    // ---- 1) 纸张预设表完整、可查找 ----
    Check("纸张预设含 A4/A5/A6/40x30/自定义",
      PaperCatalog.Find("a4") != null && PaperCatalog.Find("a5") != null &&
      PaperCatalog.Find("a6") != null && PaperCatalog.Find("label4030") != null &&
      PaperCatalog.Find("custom") != null,
      "count=" + PaperCatalog.All.Length);
    PaperPreset a4 = PaperCatalog.Find("a4");
    Check("A4 尺寸=210x297", Math.Abs(a4.w - 210) < 0.01 && Math.Abs(a4.h - 297) < 0.01,
      a4.w + "x" + a4.h);
    Check("横放 A4(297x210) 也能反查到 a4 预设",
      PaperCatalog.MatchKey(297, 210) == "a4", PaperCatalog.MatchKey(297, 210));
    Check("任意尺寸反查为 custom", PaperCatalog.MatchKey(123.4, 88.8) == "custom",
      PaperCatalog.MatchKey(123.4, 88.8));

    // ---- 2) 自动拼版列数/行数 ----
    LayoutSettings L = new LayoutSettings();
    L.paperW = 210; L.paperH = 297; L.labelW = 40; L.labelH = 30;
    L.gap = 2; L.marginLeft = 5; L.marginTop = 5;
    LabelJob j = LabelBuilder.BuildPreset(L,
      new Preset("v1", "测试标签", "prod", "冷冻", 7, "day", 1), SampleValues("测试标签"), 1);
    // 预期：cols=floor((210-5+2)/(40+2))=floor(207/42)=4；rows=floor((297-5+2)/(30+2))=floor(294/32)=9
    Check("A4+40x30 拼版=4列x9行", j.Cols == 4 && j.Rows == 9 && j.PerSheet == 36,
      j.Cols + "x" + j.Rows + "=" + j.PerSheet);

    // 单标签纸：40x30 纸 + 40x30 标签 => 1x1
    LayoutSettings S = new LayoutSettings();
    S.paperW = 40; S.paperH = 30; S.labelW = 40; S.labelH = 30; S.gap = 0;
    LabelJob sj = LabelBuilder.BuildPreset(S,
      new Preset("v2", "单张", "prod", "冷冻", 7, "day", 1), SampleValues("单张"), 1);
    Check("40x30 标签纸=1列x1行", sj.Cols == 1 && sj.Rows == 1, sj.Cols + "x" + sj.Rows);

    // 间距增大列数应减少（不变量：gap 单调影响 cols）
    S.gap = 5;
    LabelJob sj2 = LabelBuilder.BuildPreset(S,
      new Preset("v3", "单张", "prod", "冷冻", 7, "day", 1), SampleValues("单张"), 1);
    Check("间距增大不会增加列数", sj2.Cols <= sj.Cols, sj.Cols + " -> " + sj2.Cols);

    // ---- 3) 预览位图宽高比 == 纸张宽高比（不会因纸宽 48.5 被裁剪） ----
    LayoutSettings P = new LayoutSettings();
    P.paperW = 210; P.paperH = 297; P.labelW = 40; P.labelH = 30; P.gap = 2;
    List<LabelJob> sheet = new List<LabelJob>();
    for (int i = 0; i < 36; i++)
      sheet.Add(LabelBuilder.BuildPreset(P, new Preset("p" + i, "标签" + i, "prod", "冷冻", 7, "day", 1),
        SampleValues("标签" + i), 1));
    using (Bitmap bmp = GdiEngine.RenderPreview(P, sheet, 4))
    {
      double imgAspect = (double)bmp.Width / bmp.Height;
      double paperAspect = P.paperW / P.paperH;
      Check("预览位图比例==纸张比例（A4 竖）", Math.Abs(imgAspect - paperAspect) < 0.01,
        "img=" + bmp.Width + "x" + bmp.Height + " aspect=" + imgAspect.ToString("0.000") +
        " paper=" + paperAspect.ToString("0.000"));
      Check("预览位图像素覆盖整纸（非 320x240 基准）",
        bmp.Width == 840 && bmp.Height == 1188, bmp.Width + "x" + bmp.Height);
    }

    // 横向 A4
    P.paperW = 297; P.paperH = 210;
    using (Bitmap bmp = GdiEngine.RenderPreview(P, sheet, 4))
    {
      double imgAspect = (double)bmp.Width / bmp.Height;
      double paperAspect = P.paperW / P.paperH;
      Check("预览位图比例==纸张比例（A4 横）", Math.Abs(imgAspect - paperAspect) < 0.01,
        "img=" + bmp.Width + "x" + bmp.Height + " aspect=" + imgAspect.ToString("0.000"));
    }

    // ---- 4) 单标签文字不越出标签边界 ----
    LayoutSettings T = new LayoutSettings();
    T.paperW = 40; T.paperH = 30; T.labelW = 40; T.labelH = 30;
    T.titleMm = 3.2; T.rowMm = 2.7;
    LabelJob tj = LabelBuilder.BuildPreset(T,
      new Preset("t1", "名称很长的法棍半成品测试", "prod", "冷冻", 7, "day", 1),
      SampleValues("名称很长的法棍半成品测试"), 1);
    double maxRight = 0, maxBottom = 0;
    foreach (LabelElement e in tj.elements)
    {
      if (e.kind != "text") continue;
      maxRight = Math.Max(maxRight, e.x + e.w);
      maxBottom = Math.Max(maxBottom, e.y + e.h);
    }
    Check("所有文字元素横向不超出标签宽(40mm)", maxRight <= 40.001,
      "maxRight=" + maxRight.ToString("0.00") + "mm");
    Check("所有文字元素纵向不超出标签高(30mm)", maxBottom <= 30.001,
      "maxBottom=" + maxBottom.ToString("0.00") + "mm");

    // ---- 5) 滚轮禁用控件的类型与行为 ----
    Check("WheelNumeric 继承 NumericUpDown",
      typeof(NumericUpDown).IsAssignableFrom(typeof(WheelNumeric)),
      typeof(WheelNumeric).BaseType.Name);
    WheelNumeric wn = new WheelNumeric();
    wn.Minimum = 0; wn.Maximum = 100; wn.Value = 50;
    decimal before = wn.Value;
    // 不发送滚轮消息时值稳定；WND_PROC 对 WM_MOUSEWHEEL 直接吞掉/转发，不改值。
    Check("数值控件初始值正常", before == 50, before.ToString());
    wn.Dispose();

    // ---- 6) 队列项按当前参数实时重建（修复“只有纸宽高有效果”） ----
    LayoutSettings A = new LayoutSettings();
    A.paperW = 40; A.paperH = 30; A.labelW = 40; A.labelH = 30; A.gap = 0;
    A.marginLeft = 0; A.marginTop = 0; A.titleMm = 3.0; A.rowMm = 2.5; A.fontName = "宋体";
    Preset qp = new Preset("q1", "队列标签", "prod", "冷冻", 7, "day", 1);
    PresetValues qv = SampleValues("队列标签");
    LabelJob enqueued = LabelBuilder.BuildPreset(A, qp, qv, 1);   // 入队瞬间的快照
    QueueItem qi = new QueueItem();
    qi.kind = "preset"; qi.preset = qp; qi.values = qv; qi.qty = 1; qi.job = enqueued;

    // 模拟用户随后在参数设置里改了字体、字号、边距、间距、标签高度、纸张
    LayoutSettings B = new LayoutSettings();
    B.paperW = 48.5; B.paperH = 30; B.labelW = 40; B.labelH = 28; B.gap = 3;
    B.marginLeft = 4; B.marginTop = 2; B.titleMm = 4.5; B.rowMm = 3.5; B.fontName = "微软雅黑";
    LabelJob rebuilt = LabelBuilder.RebuildQueueJob(B, qi, 1);

    Check("旧快照与新设置确实不同（对照有效）",
      enqueued.fontName == "宋体" && enqueued.marginLeft == 0 && enqueued.labelH == 30,
      "old font=" + enqueued.fontName + " margin=" + enqueued.marginLeft + " labelH=" + enqueued.labelH);
    Check("队列重建：字体跟随当前设置",
      rebuilt.elements.Count > 0 && rebuilt.elements[0].font == "微软雅黑",
      rebuilt.elements.Count > 0 ? rebuilt.elements[0].font : "no elements");
    Check("队列重建：标题字号跟随当前设置",
      rebuilt.elements.Count > 0 && rebuilt.elements[0].size > enqueued.elements[0].size + 0.5,
      "old=" + enqueued.elements[0].size.ToString("0.0") + " new=" + rebuilt.elements[0].size.ToString("0.0"));
    Check("队列重建：边距/标签高/间距跟随当前设置",
      Math.Abs(rebuilt.marginLeft - 4) < 0.01 && Math.Abs(rebuilt.marginTop - 2) < 0.01 &&
      Math.Abs(rebuilt.labelH - 28) < 0.01 && Math.Abs(rebuilt.gap - 3) < 0.01,
      "margin=" + rebuilt.marginLeft + "," + rebuilt.marginTop + " labelH=" + rebuilt.labelH + " gap=" + rebuilt.gap);
    Check("队列重建：纸张宽高跟随当前设置",
      Math.Abs(rebuilt.paperW - 48.5) < 0.01 && Math.Abs(rebuilt.paperH - 30) < 0.01,
      rebuilt.paperW + "x" + rebuilt.paperH);
    Check("队列重建：内容仍来自入队快照，不被当前编辑覆盖",
      rebuilt.elements.Count > 0 && rebuilt.elements[0].text == "队列标签",
      rebuilt.elements.Count > 0 ? rebuilt.elements[0].text : "no elements");

    // 老数据兜底：没有 preset/free 内容时不能变空白
    QueueItem legacy = new QueueItem();
    legacy.kind = "preset"; legacy.job = enqueued;
    Check("老数据仅有 job 快照时不空白",
      LabelBuilder.RebuildQueueJob(B, legacy, 1) == enqueued, "fallback to q.job");

    // ---- 7) 标签不得超出纸面（标题靠右/溢出的根因） ----
    LayoutSettings C = new LayoutSettings();
    C.paperW = 40; C.paperH = 30; C.labelW = 60.3; C.labelH = 30;
    bool adj = C.FitLabelToPaper(true);   // 用户改的是标签尺寸
    Check("改标签超纸时自动扩纸，不溢出", adj && Math.Abs(C.paperW - 60.3) < 0.01 && Math.Abs(C.labelW - 60.3) < 0.01,
      "paper=" + C.paperW + " label=" + C.labelW);
    LayoutSettings D = new LayoutSettings();
    D.paperW = 40; D.paperH = 30; D.labelW = 60.3; D.labelH = 30;
    adj = D.FitLabelToPaper(false);  // 用户改的是纸张尺寸
    Check("改纸小于标签时自动缩标签", adj && Math.Abs(D.labelW - 40) < 0.01 && Math.Abs(D.paperW - 40) < 0.01,
      "paper=" + D.paperW + " label=" + D.labelW);
    LayoutSettings E = new LayoutSettings();
    E.paperW = 40; E.paperH = 30; E.labelW = 40; E.labelH = 28;
    Check("尺寸正常时不误改", !E.FitLabelToPaper(true) && E.paperW == 40 && E.labelH == 28,
      E.paperW + "x" + E.paperH + " / " + E.labelW + "x" + E.labelH);

    // ---- 8) 预览第一格=当前编辑标签（切换预设立即更新） ----
    LayoutSettings V = new LayoutSettings();
    V.paperW = 40; V.paperH = 30; V.labelW = 40; V.labelH = 30;
    Preset vq = new Preset("vq", "队列标签", "prod", "冷冻", 7, "day", 1);
    QueueItem qitem = new QueueItem();
    qitem.kind = "preset"; qitem.preset = vq; qitem.values = SampleValues("队列标签"); qitem.qty = 1;
    List<QueueItem> qone = new List<QueueItem>();
    qone.Add(qitem);
    LabelJob curA = LabelBuilder.BuildPreset(V,
      new Preset("ca", "当前A", "prod", "冷冻", 7, "day", 1), SampleValues("当前A"), 1);
    LabelJob curB = LabelBuilder.BuildPreset(V,
      new Preset("cb", "当前B", "prod", "冷冻", 7, "day", 1), SampleValues("当前B"), 1);
    List<LabelJob> sheetA = LabelBuilder.BuildPreviewSheet(V, curA, qone, 1);
    List<LabelJob> sheetB = LabelBuilder.BuildPreviewSheet(V, curB, qone, 1);
    Check("预览第一格是当前编辑标签", sheetA.Count == 2 && sheetA[0].elements[0].text == "当前A",
      "count=" + sheetA.Count + " first=" + (sheetA.Count > 0 ? sheetA[0].elements[0].text : "-"));
    Check("切换标签后预览第一格立即变化",
      sheetB.Count == 2 && sheetB[0].elements[0].text == "当前B" && sheetB[0].elements[0].text != sheetA[0].elements[0].text,
      sheetA[0].elements[0].text + " -> " + sheetB[0].elements[0].text);
    Check("预览后续格仍是队列内容", sheetA[1].elements[0].text == "队列标签", sheetA[1].elements[0].text);
    Check("队列为空时预览仍有当前标签",
      LabelBuilder.BuildPreviewSheet(V, curA, null, 1).Count == 1, "sheet count");

    // ---- 9) 保质期天数解析与到期日自动计算 ----
    Check("'7 天' 解析为 7 天", DateUtil.ParseShelfDays("7 天") == 7,
      DateUtil.ParseShelfDays("7 天").ToString());
    Check("'7天'/'7'/'2 周'/'1 个月' 解析正确",
      DateUtil.ParseShelfDays("7天") == 7 && DateUtil.ParseShelfDays("7") == 7 &&
      DateUtil.ParseShelfDays("2 周") == 14 && DateUtil.ParseShelfDays("1 个月") == 30,
      DateUtil.ParseShelfDays("2 周") + "/" + DateUtil.ParseShelfDays("1 个月"));
    Check("到期日=生产日+7天", DateUtil.AddDays("2026-12-17", 7) == "2026-12-24",
      DateUtil.AddDays("2026-12-17", 7));
    Check("点分隔日期也能计算", DateUtil.AddDays("2026.12.17", 7) == "2026-12-24",
      DateUtil.AddDays("2026.12.17", 7));
    Check("自动到期日不等于生产日（旧 bug 会相等）",
      DateUtil.AddDays("2026-12-17", DateUtil.ParseShelfDays("7 天")) != "2026-12-17",
      DateUtil.AddDays("2026-12-17", DateUtil.ParseShelfDays("7 天")));

    // ---- 10) 下拉框禁滚轮 + 排版两列（类型与源码调用点） ----
    Check("WheelCombo 继承 ComboBox",
      typeof(ComboBox).IsAssignableFrom(typeof(WheelCombo)), typeof(WheelCombo).BaseType.Name);
    string appDir = ResolveAppDir();
    string mainCs = System.IO.File.ReadAllText(System.IO.Path.Combine(appDir, "MainForm.cs"));
    string logicCs = System.IO.File.ReadAllText(System.IO.Path.Combine(appDir, "MainForm.Logic.cs"));
    string themeCs = System.IO.File.ReadAllText(System.IO.Path.Combine(appDir, "Theme.cs"));
    string programCs = System.IO.File.ReadAllText(System.IO.Path.Combine(appDir, "Program.cs"));
    string wheelCs = System.IO.File.ReadAllText(System.IO.Path.Combine(appDir, "WheelNumeric.cs"));
    Check("所有下拉均换成 WheelCombo（源码级）",
      mainCs.IndexOf("new ComboBox") < 0 && logicCs.IndexOf("new ComboBox") < 0 &&
      mainCs.IndexOf("new WheelCombo") >= 0, "MainForm/Logic.cs");
    Check("排版设置为两列布局（源码级）",
      mainCs.IndexOf("Table2(13)") >= 0 && mainCs.IndexOf("Row2(t, 10,") >= 0, "Table2(13)");
    Check("排版标签列 AutoSize 紧贴输入框，不再随容器均分拉大距离（源码级）",
      mainCs.IndexOf("ColumnStyle(SizeType.AutoSize)") >= 0 &&
      mainCs.IndexOf("for (int i = 0; i < 4; i++) t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25))") < 0,
      "AutoSize label col");

    // ---- 11) 打印坐标单位（40mm 打成十几公分的根因） ----
    // Pixel 单位下 40mm 应对应 40*dpi/25.4 像素；Display 单位下 40mm 只需 40*100/25.4 单位。
    // 旧代码把 Pixel 系数用于默认 Display 单位 => 放大 dpi/100 倍（实测 dpi=360 -> 3.6 倍）。
    double pxPixel = GdiEngine.PrintPxPerMm(360, System.Drawing.GraphicsUnit.Pixel);
    double pxDisplay = GdiEngine.PrintPxPerMm(360, System.Drawing.GraphicsUnit.Display);
    Check("打印 Pixel 单位 px/mm = dpi/25.4",
      Math.Abs(pxPixel - 360.0 / 25.4) < 0.001, pxPixel.ToString("0.000"));
    Check("Display 单位 px/mm 恒为 100/25.4（与 dpi 无关）",
      Math.Abs(pxDisplay - 100.0 / 25.4) < 0.001 &&
      Math.Abs(GdiEngine.PrintPxPerMm(600, System.Drawing.GraphicsUnit.Display) - pxDisplay) < 0.001,
      pxDisplay.ToString("0.000"));
    Check("旧 bug 放大倍数 = dpi/100（360dpi -> 3.6x，40mm -> 144mm）",
      Math.Abs((pxPixel / pxDisplay) - 3.6) < 0.001 &&
      Math.Abs(40.0 * pxPixel / pxDisplay - 144.0) < 0.01,
      (40.0 * pxPixel / pxDisplay).ToString("0.0") + "mm");
    string printCs = System.IO.File.ReadAllText(System.IO.Path.Combine(appDir, "PrintService.cs"));
    Check("打印页显式设置 PageUnit=Pixel（源码级）",
      printCs.IndexOf("e.Graphics.PageUnit = GraphicsUnit.Pixel") >= 0, "PrintService.cs");

    // ---- 12) 顶部打印机 / 份数按钮 / 导入菜单 / 恢复默认（源码级） ----
    Check("打印机下拉在顶部工具条创建（源码级）",
      mainCs.IndexOf("BuildToolbar()") >= 0 && mainCs.IndexOf("ToolStripControlHost(cmbPrinter)") >= 0 &&
      mainCs.IndexOf("public static class PrintPxPerMm") < 0, "BuildToolbar+host");
    // 虚拟机/精简 Win7 常无 Print Spooler 服务：启动枚举打印机抛「RPC 服务器不可用」会崩掉整个程序，
    // 启动路径与打印路径都必须降级（默认选项兜底 / 保持空 PrinterName）
    Check("打印机枚举防 RPC 崩溃：启动降级 + 打印路径降级（源码级）",
      mainCs.IndexOf("枚举系统打印机失败（打印服务可能未启动）") >= 0 &&
      mainCs.IndexOf("仍可使用「系统默认打印机」继续编辑与预览") >= 0 &&
      printCs.IndexOf("找不到目标打印机：交给系统默认") >= 0, "printer enum rpc guard");
    Check("排版页不再重建/放置打印机控件（源码级）",
      mainCs.IndexOf("\"打印机\", cmbPrinter") < 0, "no Row2 printer");
    Check("数据菜单含导入预设 JSON（源码级）",
      mainCs.IndexOf("导入预设 JSON...") >= 0 && mainCs.IndexOf("ImportPresets();") >= 0, "menu item");
    Check("预设库底部移除导入JSON按钮（源码级）",
      mainCs.IndexOf("MakeBtn(\"导入JSON\"") < 0, "no bottom button");
    Check("队列份数支持 +/− 按钮调节（源码级）",
      mainCs.IndexOf("Name = \"Plus\"") >= 0 && mainCs.IndexOf("Name = \"Minus\"") >= 0 &&
      logicCs.IndexOf("col == \"Plus\" || col == \"Minus\"") >= 0, "Plus/Minus columns");
    Check("DataGridView 单击即进入编辑（源码级）",
      mainCs.IndexOf("DataGridViewEditMode.EditOnEnter") >= 0, "EditOnEnter");
    Check("恢复默认先 Reset 再 BindLayout，不再 ReadLayoutUI 覆盖（源码级）",
      mainCs.IndexOf("d.layout.Reset(); BindLayout();") >= 0 &&
      mainCs.IndexOf("d.layout.Reset(); ReadLayoutUI();") < 0, "Reset->BindLayout");

    // ---- 13) 队列按钮布局 / 方向随打印机（源码级） ----
    Check("队列移除 ↑↓ 顺序调整按钮（源码级）",
      mainCs.IndexOf("Name = \"Up\"") < 0 && mainCs.IndexOf("Name = \"Down\"") < 0 &&
      logicCs.IndexOf("col == \"Up\"") < 0 && logicCs.IndexOf("col == \"Down\"") < 0, "no Up/Down");
    Check("队列列序为 − | 份数 | + 且带网格线（源码级）",
      mainCs.IndexOf("dgvQueue.Columns.Add(new DataGridViewButtonColumn { Name = \"Minus\"") >= 0 &&
      mainCs.IndexOf("dgvQueue.Columns.Add(new DataGridViewTextBoxColumn { Name = \"Qty\"") >
        mainCs.IndexOf("dgvQueue.Columns.Add(new DataGridViewButtonColumn { Name = \"Minus\"") &&
      mainCs.IndexOf("dgvQueue.Columns.Add(new DataGridViewButtonColumn { Name = \"Plus\"") >
        mainCs.IndexOf("dgvQueue.Columns.Add(new DataGridViewTextBoxColumn { Name = \"Qty\"") &&
      logicCs.IndexOf("{ q.name, \"−\", q.qty, \"+\", \"×\" }") >= 0 &&
      mainCs.IndexOf("dgvQueue.GridColor = Color.Gainsboro") >= 0, "Minus|Qty|Plus + gridlines");
    Check("方向（横向/纵向）在顶部工具条与打印机并排（源码级）",
      mainCs.IndexOf("ToolStripControlHost(cmbOrientation)") >= 0 &&
      mainCs.IndexOf("\"横向\", \"纵向\"") >= 0, "toolbar orientation");
    Check("排版页不再放置走纸方向（源码级）",
      mainCs.IndexOf("\"走纸方向\", cmbOrientation") < 0 &&
      mainCs.IndexOf("landscape（横向）") < 0, "no layout orientation");
    Check("方向切换会交换纸宽/纸高（源码级）",
      mainCs.IndexOf("bool wantWide = cmbOrientation.SelectedIndex == 0") >= 0 &&
      logicCs.IndexOf("l.paperW >= l.paperH ? 0 : 1") >= 0, "swap dims");

    // ---- 14) Landscape 二次交换 / 校准页文字 / 份数居中与预览刷新 ----
    // 旧 bug：ApplyPaper 无条件 Landscape = paperW > paperH，对已按纸面方向匹配的介质二次交换，
    // 83x30 纸被驱动换成 30mm 宽页 → 40mm 校准框被裁成 30x30 正方形。
    Check("Landscape 只在介质反向匹配时为 true，不再无条件横排（源码级）",
      printCs.IndexOf("DefaultPageSettings.Landscape = swappedMedia") >= 0 &&
      printCs.IndexOf("DefaultPageSettings.Landscape = paperW > paperH") < 0 &&
      printCs.IndexOf("bool swappedMedia = false") >= 0, "swappedMedia");
    Check("校准页文字随实际标签尺寸，不再写死 40 x 30（源码级）",
      printCs.IndexOf("{0:0.#} x {1:0.#} mm 校准") >= 0 &&
      printCs.IndexOf("\"40 x 30 mm 校准\"") < 0, "calibration text");
    Check("删除队列项后刷新预览与保存（源码级）",
      logicCs.IndexOf("col == \"Del\"") >= 0 &&
      logicCs.IndexOf("RefreshQueue(); RefreshPreview(); Save();") >= 0, "refresh on del");

    // ---- 16) 队列闪烁修复 / 单击载入 / 编辑锁 / 清单编辑条 / 说明跨列 ----
    Check("份数±只改单元格+合计，不整表重建（源码级，防闪烁）",
      mainCs.IndexOf("dgvQueue.CellValueChanged") >= 0 &&
      logicCs.IndexOf("dgvQueue.Rows[e.RowIndex].Cells[\"Qty\"].Value = q.qty;") >= 0 &&
      mainCs.IndexOf("Save(); UpdateQueueTotals(); RefreshPreview();") >= 0 &&
      logicCs.IndexOf("private void UpdateQueueTotals()") >= 0, "no full rebuild on qty");
    Check("队列单击名称在 MouseDown 阶段载入（源码级，防 EditOnEnter 吃掉首击）",
      mainCs.IndexOf("CellMouseDown += delegate") >= 0 &&
      mainCs.IndexOf("if (dgvQueue.Columns[e.ColumnIndex].Name == \"Name\") LoadQueueItemToEditor(e.RowIndex);") >= 2,
      "cellmousedown");
    Check("编辑锁默认锁定且统一开关（源码级）",
      mainCs.IndexOf("private bool editLocked = true;") >= 0 &&
      logicCs.IndexOf("private void ApplyLock()") >= 0 &&
      logicCs.IndexOf("private bool EnsureUnlocked()") >= 0 &&
      mainCs.IndexOf("ApplyLock();   // 默认锁定编辑") >= 0, "edit lock");
    Check("编辑类操作全部挂锁守卫（源码级，7 处）",
      Count(logicCs, "if (!EnsureUnlocked()) return;") >= 7, "guards=" + Count(logicCs, "if (!EnsureUnlocked()) return;"));
    Check("删除均有不可恢复提示的二次确认（源码级）",
      logicCs.IndexOf("该操作不可恢复") >= 2 && logicCs.IndexOf("确认删除") >= 2, "delete confirm");
    Check("清单编辑条位于清单列表与标签列表之间（源码级）",
      mainCs.IndexOf("TableLayoutPanel listEditBar = MakeBtnBar(DockStyle.Top") >= 0 &&
      mainCs.IndexOf("p2.Controls.Add(listEditBar);") >= 0 &&
      mainCs.IndexOf("listActions.Controls.Add(MakeBtn(\"删除\"") < 0, "list edit bar");
    Check("删除入口只保留在顶部编辑菜单（源码级）",
      mainCs.IndexOf("mEdit.DropDownItems.Add(\"删除当前清单\", null, delegate { DeleteList(); });") >= 0 &&
      mainCs.IndexOf("miUnlock") >= 0, "menu delete");
    Check("排版说明整行跨 4 列完整显示（源码级）",
      mainCs.IndexOf("t.SetColumnSpan(layoutHint, 4);") >= 0 &&
      mainCs.IndexOf("Text = \"说明：改动立即保存并刷新预览") >= 0, "hint span");
    Check("一级模式单选加粗、二级版式小字缩进（源码级）",
      mainCs.IndexOf("rbModePreset = new RadioButton { Text = \"预设标签\", AutoSize = true, Margin = new Padding(0, 2, 18, 2), Font = new Font(\"Microsoft YaHei\", 9.5f, FontStyle.Bold) }") >= 0 &&
      mainCs.IndexOf("Text = \"版式：\"") >= 0, "radio hierarchy");
    Check("类型筛选为 tab 栏（下拉已移除，源码级）",
      mainCs.IndexOf("AddTypeChip(\"全部\", 0)") >= 0 && mainCs.IndexOf("AddTypeChip(\"DIY\", 3)") >= 0 &&
      logicCs.IndexOf("private void UpdateTypeChipStyles()") >= 0 &&
      logicCs.IndexOf("int f = typeFilter;") >= 0 &&
      mainCs.IndexOf("filter.BackColor") < 0, "type tab bar");

    // ---- 17) 条目间距全版式生效 / 编辑清单左右栏 / 行内垂直居中 / 按钮整行 ----
    string engCs = System.IO.File.ReadAllText(System.IO.Path.Combine(appDir, "Engine.cs"));
    string modelCs = System.IO.File.ReadAllText(System.IO.Path.Combine(appDir, "Model.cs"));
    Check("条目间距应用于预设版式（源码级，修复调了没反应）",
      engCs.IndexOf("double rowStep = rowH + rowGap;") >= 0 &&
      Count(engCs, "top + i * rowStep") >= 1, "preset rowGap");
    Check("条目间距应用于经典版式（源码级）",
      engCs.IndexOf("yPos += rowH + rowGap;") >= 1, "classic rowGap");
    Check("编辑清单改为左右栏：条目只读+加减按钮+预设库双击添加（源码级）",
      logicCs.IndexOf("预设库（搜索框可按名称/拼音筛选；双击添加到左侧）") >= 0 &&
      logicCs.IndexOf("p.name + \"（已在清单中）\"") >= 0 &&
      logicCs.IndexOf("if (it.name == pname) return;") >= 0, "list edit two-col");
    Check("编辑清单条目列不再使用下拉（源码级）",
      logicCs.IndexOf("DataGridViewTextBoxColumn { Name = \"Name\", HeaderText = \"品名\", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, ReadOnly = true }") >= 0 &&
      logicCs.IndexOf("DataGridViewComboBoxColumn col = new DataGridViewComboBoxColumn();") < 0, "no combo in list edit");
    Check("Row2 行内控件垂直居中（源码级）",
      mainCs.IndexOf("Anchor = AnchorStyles.Left, Margin = new Padding(2, 0, 0, 0)") >= 0 &&
      mainCs.IndexOf("if (c1.Dock != DockStyle.Fill) c1.Anchor = AnchorStyles.Left;") >= 0, "row2 vcenter");
    Check("清单“加入队列”整行按钮（源码级）",
      mainCs.IndexOf("Text = \"加入队列\",") >= 0 &&
      mainCs.IndexOf("btnAddListQueue.Click += delegate { AddListToQueue(); };") >= 0, "full-width add");
    Check("纸张预设文案紧凑（源码级）",
      modelCs.IndexOf("\"40×30 标签纸\"") >= 0, "paper label");

    // ---- 18) 字号不被行距偷改 / 编辑清单 SplitContainer 不再构造期抛异常 ----
    Check("预设版式不再用行距钳制字号（源码级，修复调字号无效果）",
      engCs.IndexOf("rowSize = Math.Min(rowSize, rowH * 0.72);") < 0 &&
      engCs.IndexOf("double needStep = rowSize * 1.15 + rowGap;") >= 0 &&
      engCs.IndexOf("rowStep = Math.Max(Math.Min(rowStep, fitStep), needStep);") >= 0, "font not clamped");
    Check("编辑清单 SplitContainer 最小宽度移到 Load 设置（源码级，修复打开弹错误）",
      logicCs.IndexOf("sc.SplitterDistance = Math.Max(300, Math.Min(340, sc.Width - 260 - sc.SplitterWidth));") >= 0 &&
      logicCs.IndexOf("sc.Panel1MinSize = 220;") >= 0 &&
      logicCs.IndexOf("Panel1MinSize = 220,") < 0, "splitcontainer load");

    // ---- 19) 字体下拉点选模式 / 编辑清单预设库列表可读 ----
    Check("字体下拉为列表点选模式（源码级，点击即可选择而非输入）",
      mainCs.IndexOf("cmbFont = new WheelCombo { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };") >= 0, "font dropdown list");
    Check("字体下拉兼容旧数据自定义字体（动态补入列表）",
      logicCs.IndexOf("if (cmbFont.Items.IndexOf(l.fontName) < 0) cmbFont.Items.Add(l.fontName);") >= 0 &&
      logicCs.IndexOf("cmbFont.SelectedItem = l.fontName;") >= 0, "font dyn add");
    Check("编辑清单预设库列表：固定行高+白底自绘+已在清单中灰字（源码级）",
      logicCs.IndexOf("lstPresets.DrawMode = DrawMode.OwnerDrawFixed;") >= 0 &&
      logicCs.IndexOf("lstPresets.ItemHeight = 24;") >= 0 &&
      logicCs.IndexOf("lstPresets.BackColor") < 0 &&
      logicCs.IndexOf("inList ? Theme.Muted : Theme.Text") >= 0, "preset list readable");

    // ---- 15) 日期分隔符自定义 / 预设字母索引筛选 ----
    Check("DateUtil.Format 默认点分隔（兼容旧行为）",
      DateUtil.Format("2026-12-18") == "2026.12.18", DateUtil.Format("2026-12-18"));
    Check("Format 支持横线/斜线/年月日",
      DateUtil.Format("2026-12-18", "-") == "2026-12-18" &&
      DateUtil.Format("2026-12-18", "/") == "2026/12/18" &&
      DateUtil.Format("2026-12-18", "年月日") == "2026年12月18日", "sep variants");
    Check("LayoutSettings 默认分隔符为横线", new LayoutSettings().dateSep == "-", new LayoutSettings().dateSep);
    string engineCs = System.IO.File.ReadAllText(System.IO.Path.Combine(appDir, "Engine.cs"));
    string storeCs = System.IO.File.ReadAllText(System.IO.Path.Combine(appDir, "DataStore.cs"));
    Check("引擎日期显示全部传入自定义分隔符（源码级）",
      engineCs.IndexOf("DateUtil.Format(v.prodDate, L.dateSep)") >= 0 &&
      engineCs.IndexOf("DateUtil.Format(f.date, L.dateSep)") >= 0 &&
      engineCs.IndexOf("DateUtil.Format(v.prodDate)") < 0 &&
      engineCs.IndexOf("DateUtil.Format(f.date)") < 0, "engine call sites");
    Check("DataStore 读取并校验 dateSep（源码级）",
      storeCs.IndexOf("Json.Str(Json.Get(o, \"dateSep\"))") >= 0 &&
      storeCs.IndexOf("l.dateSep != \"-\"") >= 0, "dateSep persist");
    // 真实往返：Json.Stringify → Json.Parse → DataStore.PresetFrom（反射私有方法）→ DIY 字段必须完整。
    // 旧格式（label/value，无 text）读回时必须迁移为 text="字段名：值"；新格式 text/rightOn 原样往返
    Preset diyP = new Preset("p1", "往返测试", "diy", "", 7, "day", 1);
    DiyRow dr = new DiyRow();
    dr.label = "生产日期"; dr.value = "2026-12-20"; dr.kind = "row"; dr.bold = true; dr.mm = 3.5;
    diyP.diyItems.Add(dr);
    DiyRow dr2 = new DiyRow();
    dr2.text = "今天是{today},明天是{today+2}"; dr2.kind = "row"; dr2.rightOn = true; dr2.right = "冷冻";
    diyP.diyItems.Add(dr2);
    diyP.diyCenter = true; diyP.diyVert = true; diyP.diyBold = true; diyP.diyMm = 4.2;
    object roundParsed = Json.Parse(Json.Stringify(diyP));
    System.Reflection.MethodInfo pfrom = typeof(DataStore).GetMethod("PresetFrom",
      System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
    Preset roundBack = (Preset)pfrom.Invoke(null, new object[] { roundParsed });
    Check("DIY 持久化往返：旧 label/value 自动迁移为 text，新 text/rightOn 原样保留",
      roundBack.diyItems.Count == 2 &&
      roundBack.diyItems[0].text == "生产日期：2026-12-20" &&     // 旧数据迁移（与旧渲染「字段名：值」一致）
      roundBack.diyItems[0].bold &&
      Math.Abs(roundBack.diyItems[0].mm - 3.5) < 0.01 &&
      roundBack.diyItems[1].text == "今天是{today},明天是{today+2}" &&
      roundBack.diyItems[1].rightOn && roundBack.diyItems[1].right == "冷冻" &&
      roundBack.diyCenter && roundBack.diyVert && roundBack.diyBold &&
      Math.Abs(roundBack.diyMm - 4.2) < 0.01, "roundtrip");
    Check("排版页有日期分隔符下拉（源码级）",
      mainCs.IndexOf("日期分隔符") >= 0 && mainCs.IndexOf("点（.）") >= 0, "dateSep combo");
    Check("拼音首字母推算（GB2312 区位）",
      MainForm.NameIndexLetter("蜂蜜坚果派") == "F" && MainForm.NameIndexLetter("Apple") == "A" &&
      MainForm.NameIndexLetter("123") == "#", MainForm.NameIndexLetter("蜂蜜坚果派"));
    Check("自定义名称首字母准确（PyCode 边界经 pinyin-pro 全量校准 3755 字）",
      Pinyin.Initials("土豆沙拉") == "tdsl" && Pinyin.Initials("蜂蜜坚果派") == "fmjgp" &&
      Pinyin.Initials("红薯奶酪") == "hsnl" && Pinyin.Initials("饼干") == "bg",
      "tudou=" + Pinyin.Initials("土豆沙拉"));
    Check("预设库字母索引条存在并参与过滤（源码级）",
      mainCs.IndexOf("AddLetterChip(\"全部\")") >= 0 &&
      mainCs.IndexOf("AddLetterChip(\"←\");") >= 0 &&
      logicCs.IndexOf("else search.Text += t.ToLowerInvariant();") >= 0, "letter bar");

    // ---- 20) 星野集品牌 / 帮助开发者信息 / 检查更新 / DIY 预设 / 分组 / 保质期单位 / 填写人储存方式换位 ----
    string engCs2 = System.IO.File.ReadAllText(System.IO.Path.Combine(appDir, "Engine.cs"));
    string modelCs2 = System.IO.File.ReadAllText(System.IO.Path.Combine(appDir, "Model.cs"));
    string diyCardsCs = System.IO.File.ReadAllText(System.IO.Path.Combine(appDir, "DiyCards.cs"));
    string updCs = System.IO.File.ReadAllText(System.IO.Path.Combine(appDir, "UpdateCheck.cs"));
    Check("品牌为星野集：窗口标题/菜单不再含旧名（源码级）",
      mainCs.IndexOf("星野集标签打印") >= 0 && mainCs.IndexOf("导入星野集 JSON") >= 0 &&
      mainCs.IndexOf("导入野集") < 0 && mainCs.IndexOf("Text = \"野集") < 0, "brand");
    Check("帮助对话框含口号与开发者信息（源码级）",
      mainCs.IndexOf("给我一滴水，润润我的喉") >= 0 &&
      mainCs.IndexOf("开发者：星野集") >= 0 && mainCs.IndexOf("UpdateCheck.CurrentVersion()") >= 0, "about box");
    Check("关于对话框含两个官网可点击链接（源码级）",
      mainCs.IndexOf("MakeAboutLink(\"星野集\", \"https://www.xingyeji.com\"") >= 0 &&
      mainCs.IndexOf("MakeAboutLink(\"活到老学到老\", \"https://www.hdlxdl.com\"") >= 0 &&
      mainCs.IndexOf("Process.Start((string)e.Link.LinkData)") >= 0, "about links");
    Check("检查更新：官网域名版本清单 + TLS1.2 + 版本比较（源码级）",
      updCs.IndexOf("https://www.xingyeji.com/label4030-version.json") >= 0 &&
      updCs.IndexOf("SecurityProtocol = (SecurityProtocolType)3072") >= 0 &&
      updCs.IndexOf("new Version(latest) > new Version(current)") >= 0, "update check");
    Check("检查更新/下载不含随机字符 r2.dev 桶域名（降杀软误报，源码级）",
      updCs.IndexOf("r2.dev") < 0, "no r2.dev in updater");
    Check("Preset 有 group/by 字段且随 JSON 持久化（源码级）",
      modelCs2.IndexOf("public string group") >= 0 && modelCs2.IndexOf("public string by") >= 0 &&
      storeCs.IndexOf("Json.Str(Json.Get(o, \"group\"))") >= 0, "preset group");
    Check("保质期单位：ShelfText 文本 / AddSpan 精确月年 / NormUnit 归一化",
      DateUtil.ShelfText(3, "month") == "3 个月" && DateUtil.ShelfText(1, "year") == "1 年" &&
      DateUtil.ShelfText(7, "day") == "7 天" && DateUtil.NormUnit("天") == "day" &&
      DateUtil.NormUnit("月") == "month", "shelf text");
    Check("月/年到期日精确计算（月用 AddMonths、年用 AddYears）",
      DateUtil.AddSpan("2026-01-31", 1, "month") == "2026-02-27" &&
      DateUtil.AddSpan("2026-12-18", 1, "year") == "2027-12-17" &&
      DateUtil.AddSpan("2026-12-11", 7, "day") == "2026-12-17" &&
      DateUtil.AddSpan("2026-12-11", 1, "day") == "2026-12-11", "add span");
    bool okUnit;
    int un; string uu;
    DateUtil.ParseShelfUnit("3 个月", out un, out uu); okUnit = un == 3 && uu == "month";
    DateUtil.ParseShelfUnit("2 年", out un, out uu); okUnit = okUnit && un == 2 && uu == "year";
    DateUtil.ParseShelfUnit("7 天", out un, out uu); okUnit = okUnit && un == 7 && uu == "day";
    DateUtil.ParseShelfUnit("2 周", out un, out uu); okUnit = okUnit && un == 14 && uu == "day";
    Check("保质期文本解析带单位（天/周/月/年）", okUnit, "parse shelf unit");
    Check("编辑标签区填写人/储存方式独立两行（源码级，编辑区与打印输出一致）",
      mainCs.IndexOf("OrderRow(prodTable, 4, \"储存方式\", txtStorage, \"storage\", false);") >= 0 &&
      mainCs.IndexOf("OrderRow(prodTable, 5, \"填写人\", txtBy, \"by\", false);") >= 0 &&
      mainCs.IndexOf("OrderRow(openTable, 6, \"填写人\", MakeByMirror(), \"by\", true);") >= 0 &&
      mainCs.IndexOf("OrderRow(openTable, 7, \"储存方式\", MakeStorageMirror(), \"storage\", true);") >= 0 &&
      engCs2.IndexOf("\"填写人\", v.by") >= 0 && engCs2.IndexOf("\"储存方式\", v.storage") >= 0 &&
      engCs2.IndexOf("tail = (open && i == count - 1)") < 0, "storage and by separate rows");
    // 开封标签：储存方式不再单独占行、不带「储存方式」字段名，作为填写人行第三元
    // 渲染成行尾右对齐文本（贴整行最右边）；生产标签保持储存方式单独一行在填写人之前
    Check("开封储存方式右对齐贴填写人行尾（不带字段名，源码级）",
      engCs2.IndexOf("rowList.Add(new string[] { \"填写人\", v.by, string.IsNullOrEmpty(v.storage) ? \"\" : v.storage });") >= 0 &&
      engCs2.IndexOf("string right = rowList[i].Length > 2 && !string.IsNullOrEmpty(rowList[i][2]) ? rowList[i][2] : null;") >= 0 &&
      engCs2.IndexOf("AddText(j, pad + L.indentMm + textW - rightW, top + i * rowStep, rightW, rowH, \"　\" + right,") >= 0 &&
      engCs2.IndexOf("OpenKeys = { \"openDate\", \"openShelf\", \"openExpiry\", \"origProdDate\", \"origShelf\", \"by\" };") >= 0 &&
      engCs2.IndexOf("rowList.Add(new string[] { \"储存方式\", v.storage });",
        engCs2.IndexOf("rowList.Add(new string[] { \"储存方式\", v.storage });") + 1) < 0, "open storage merged into by row");
    Check("新增标签对话框：DIY 空白标签 + 保质期单位 + 分组（源码级）",
      logicCs.IndexOf("DIY 空白标签（自由填写）") >= 0 &&
      logicCs.IndexOf("\"天\", \"月\", \"年\"") >= 0 &&
      logicCs.IndexOf("AddRow(t, r++, \"分组\", group);") >= 0 &&
      logicCs.IndexOf("RecalcAutoExpiry();") >= 0, "preset edit form");
    Check("DIY 预设应用：切自由填写清空 DIY 行（源码级）",
      logicCs.IndexOf("d.draft.freeLayout = \"diy\";") >= 0 &&
      logicCs.IndexOf("d.draft.diyRows.Clear();") >= 0, "diy preset apply");
    Check("预设筛选支持 DIY 与分组（源码级）",
      logicCs.IndexOf("if (f == 3 && p.t != \"diy\") continue;") >= 0 &&
      logicCs.IndexOf("p.group != gf") >= 0 && logicCs.IndexOf("BindGroupFilter();") >= 0 &&
      mainCs.IndexOf("AddTypeChip(\"DIY\", 3)") >= 0, "group filter");
    Check("DIY 预设有条目可入队、无条目拦截（源码级）",
      logicCs.IndexOf("private static bool DiyHasItems(Preset p)") >= 0 &&
      logicCs.IndexOf("if (p.t == \"diy\" && !DiyHasItems(p)) return;   // 无条目的 DIY 空白标签不入队，有条目照常入队") >= 0 &&
      logicCs.IndexOf("p == null || (p.t == \"diy\" && !DiyHasItems(p))) continue;") >= 0 &&
      logicCs.IndexOf("if (p.t == \"diy\" && !DiyHasItems(p))") >= 0, "diy queue with items");
    Check("默认值带单位：DefaultValuesFor 用 ShelfText/AddSpan（源码级）",
      logicCs.IndexOf("DateUtil.ShelfText(p.shelf, p.unit)") >= 1 &&
      logicCs.IndexOf("DateUtil.AddSpan(today, p.shelf, p.unit)") >= 1, "unit defaults");

    // ---- 21) 类型 tab 栏 / 分组管理 / 储存方式预置与留空不打印 / 原始日期默认留空 / 新增标签扁平布局 ----
    Check("新增标签对话框扁平布局：类型行共用标签列，行随类型显隐（源码级）",
      logicCs.IndexOf("dateRow = r; dateLbl = AddRow(t, r, \"生产日期\", dateField);") >= 0 &&
      logicCs.IndexOf("origRow = r; origLbl = AddRow(t, r, \"原始生产日期\", origHint);") >= 0 &&
      logicCs.IndexOf("private static void ShowRow(Control lbl, Control ctl, bool visible)") >= 0 &&
      logicCs.IndexOf("NewSubTable(") < 0, "flat preset edit form");
    Check("编辑模式有分组管理按钮与对话框（源码级）",
      mainCs.IndexOf("MakeBtn(\"分组管理\", 76, delegate { ManageGroups(); })") >= 0 &&
      mainCs.IndexOf("editGated.Add(btnGroupMgr)") >= 0 &&
      logicCs.IndexOf("GroupManageForm.Ask(this, groups") >= 0 &&
      logicCs.IndexOf("internal class GroupManageForm : Form") >= 0, "group manage");
    Check("储存方式为预置下拉（无常用的「留空」选项，清空输入=留空；新增+编辑两处，源码级）",
      logicCs.IndexOf("\"常温\", \"冷藏\", \"冷冻\", \"阴凉干燥\"") >= 0 &&
      logicCs.IndexOf("\"阴凉干燥\", \"留空\"") < 0 &&
      logicCs.IndexOf("if (storage.SelectedIndex == 4)") < 0 &&
      mainCs.IndexOf("\"常温\", \"冷藏\", \"冷冻\", \"阴凉干燥\"") >= 0 &&
      mainCs.IndexOf("private ComboBox txtStorage;") >= 0, "storage presets");
    Check("储存方式留空时标签整行不打印（生产标签，源码级）",
      engCs2.IndexOf("if (!string.IsNullOrEmpty(v.storage))") >= 0 &&
      engCs2.IndexOf("rowList.Add(new string[] { \"储存方式\", v.storage });") >= 0 &&
      engCs2.IndexOf("rowList.Add(new string[] { \"填写人\", v.by });") >
        engCs2.IndexOf("rowList.Add(new string[] { \"储存方式\", v.storage });"), "storage empty skip");
    Check("原始生产日期/原始保质期默认留空但始终打印（刚需字段，源码级）",
      logicCs.IndexOf("v.origProdDate = \"\"; v.origShelf = \"\";") >= 0 &&
      engCs2.IndexOf("rowList.Add(new string[] { \"原始生产日期\", DateUtil.Format(v.origProdDate") >= 0 &&
      engCs2.IndexOf("rowList.Add(new string[] { \"原始保质期\", v.origShelf }") >= 0 &&
      engCs2.IndexOf("if (!string.IsNullOrEmpty(v.origProdDate))") < 0 &&
      engCs2.IndexOf("if (!string.IsNullOrEmpty(v.origShelf))") < 0, "orig empty but printed");
    Check("标签行为动态构建（空值跳行，不再用固定二维数组，源码级）",
      engCs2.IndexOf("List<string[]> rowList = new List<string[]>();") >= 0 &&
      engCs2.IndexOf("int count = rowList.Count;") >= 0 &&
      engCs2.IndexOf("string[,] rows;") < 0, "dynamic rows");

    // ---- 22) 打印队列恢复份数列 / 预设库两行卡片（去掉 ×N） ----
    Check("预设库条目不再带 ×N 数量（源码级）",
      logicCs.IndexOf("\"  ×\" + p.qty") < 0 &&
      logicCs.IndexOf("lstPresets.Items.Add(p.name)") >= 0, "preset no qty suffix");
    Check("预设库两行卡片：品名行 + 常规信息行（源码级）",
      mainCs.IndexOf("DrawMode.OwnerDrawFixed") >= 0 &&
      logicCs.IndexOf("private void DrawPresetItem") >= 0 &&
      logicCs.IndexOf("private static string PresetInfoLine") >= 0 &&
      logicCs.IndexOf("默认 1 张") >= 0 && logicCs.IndexOf("保质期 \" + shelf") >= 0,
      "preset info card");
    Check("新增标签保质期行嵌套表格对齐（FlowLayoutPanel 已移除，源码级）",
      logicCs.IndexOf("TableLayoutPanel shelfRow") >= 0 &&
      logicCs.IndexOf("FlowLayoutPanel shelfRow") < 0, "shelf row aligned");

    // ---- 23) 生产默认序填写人在最后 / 字段顺序可自定义 ----
    Check("生产默认字段序：填写人在最后（储存方式在前，源码级）",
      engCs2.IndexOf("rowList.Add(new string[] { \"填写人\", v.by });") >
        engCs2.IndexOf("rowList.Add(new string[] { \"储存方式\", v.storage });"), "by last default");
    Check("字段顺序可自定义（AppData 配置 + 引擎注入 + 对话框，源码级）",
      modelCs2.IndexOf("fieldOrderProd") >= 0 && modelCs2.IndexOf("fieldOrderOpen") >= 0 &&
      engCs2.IndexOf("public static string FieldOrderProd") >= 0 &&
      engCs2.IndexOf("rowList = OrderRows(rowList, open);") >= 0 &&
      engCs2.IndexOf("OrderKeys(bool open)") >= 0 &&
      logicCs.IndexOf("internal class FieldOrderForm : Form") >= 0 &&
      logicCs.IndexOf("d.fieldOrderProd = f.OrderProd;") >= 0 &&
      mainCs.IndexOf("\"字段顺序...\"") >= 0, "field order customizable");

    // ---- 24) 真自由 DIY / 类型首行 / 到期日期算法 ----
    Check("真自由 DIY：条目存于预设（自由文本/行尾/样式）且引擎独立渲染（源码级）",
      modelCs2.IndexOf("diyItems") >= 0 && modelCs2.IndexOf("diyCenter") >= 0 &&
      modelCs2.IndexOf("diyVert") >= 0 && modelCs2.IndexOf("diyBold") >= 0 && modelCs2.IndexOf("diyMm") >= 0 &&
      engCs2.IndexOf("private static LabelJob BuildDiy") >= 0 &&
      engCs2.IndexOf("if (p.t == \"diy\") return BuildDiy(j, L, p, scale);") >= 0 &&
      engCs2.IndexOf("p.diyText") < 0 &&
      modelCs2.IndexOf("public string text = \"\";") >= 0 &&          // 条目 = 自由文本（不再拆字段名/值）
      logicCs.IndexOf("private DiyCards diyCards") >= 0 &&
      // DIY 条目添加入口：chips 改版后按钮由「+ 添加条目」更名为「+ 自定义条目」（预置条目走 chips），
      // 断言接受任一字面量，仍要求存在手工添加空白条目的入口
      (logicCs.IndexOf("\"+ 添加条目\"") >= 0 || logicCs.IndexOf("\"+ 自定义条目\"") >= 0) &&
      logicCs.IndexOf("tmp.diyItems = diyCards.Export();") >= 0 &&
      logicCs.IndexOf("result = CollectResult();") >= 0, "real diy");
    Check("DIY 段落整段文字超宽换行、行=单行+可选行尾（源码级）",
      engCs2.IndexOf("段落：整段自由文字输出") >= 0 &&
      engCs2.IndexOf("if (r.kind == \"para\" && tl.Length == 0)") >= 0 &&
      engCs2.IndexOf("行尾以 92% 字号右对齐贴行尾") >= 0, "diy para no colon");
    // 渲染级：多条分别设字号必须逐条生效；同字号不同文字长度必须一样大；显式字号不被 FitSize 压缩
    LayoutSettings DL = new LayoutSettings();
    DL.paperW = 40; DL.paperH = 30; DL.labelW = 40; DL.labelH = 30; DL.gap = 0;
    DL.rowMm = 3; DL.rowH = 5; DL.rowGap = 0;
    Preset dp = new Preset("d1", "字号测试", "diy", "", 7, "day", 1);
    dp.diyItems.Add(new DiyRow { text = "生产日期：2026.12.20", mm = 2 });
    dp.diyItems.Add(new DiyRow { text = "很长很长的字段名测试：很长很长的值内容测试内容", mm = 2 });
    dp.diyItems.Add(new DiyRow { text = "短：1", mm = 5 });
    LabelJob dj = LabelBuilder.BuildPreset(DL, dp, null, 1);
    // 找各条目对应 element（text 以字段名开头）；2mm 两条 size 必须相等，5mm 那条必须更大
    double sizeA = -1, sizeB = -1, sizeC = -1;
    foreach (LabelElement el in dj.elements)
    {
      if (el.text != null && el.text.StartsWith("生产日期：")) sizeA = el.size;
      if (el.text != null && el.text.StartsWith("很长很长的字段名测试：")) sizeB = el.size;
      if (el.text != null && el.text.StartsWith("短：")) sizeC = el.size;
    }
    Check("DIY 多条独立字号：同字号不同文字长度渲染同大小，不同字号大小不同（渲染级）",
      sizeA > 0 && sizeB > 0 && sizeC > 0 &&
      Math.Abs(sizeA - sizeB) < 0.05 && sizeC > sizeA + 1.5,
      "2mm短=" + sizeA.ToString("0.0") + " 2mm长=" + sizeB.ToString("0.0") + " 5mm=" + sizeC.ToString("0.0"));
    Check("DIY 显式字号不被 FitSize 按文字长度压缩（源码级）",
      engCs2.IndexOf("bool locked)") >= 0 &&
      engCs2.IndexOf("if (locked) return size;") >= 0 &&
      engCs2.IndexOf("explicitMm[k]") >= 0 &&
      engCs2.IndexOf("items[0].mm > 0 ? items[0].mm") < 0, "diy size locked");
    Check("新增标签 DIY 用自由流卡片编辑器（绑定/导出/种子副本，源码级）",
      logicCs.IndexOf("private DiyCards diyCards") >= 0 &&
      logicCs.IndexOf("diyCards.SetData(diySeed);") >= 0 &&
      logicCs.IndexOf("List<DiyRow> diySeed = new List<DiyRow>();") >= 0 &&
      logicCs.IndexOf("diySeed.Add(dr.Clone());") >= 0 &&
      logicCs.IndexOf("diyCards.Export()") >= 0, "dialog diy kind+commit");
    Check("编辑预设保存回写 DIY 全部字段（修「编辑后保存还是旧值」，源码级）",
      logicCs.IndexOf("p.diyItems = edited.diyItems;") >= 0 &&
      logicCs.IndexOf("p.diyCenter = edited.diyCenter;") >= 0 &&
      logicCs.IndexOf("p.diyVert = edited.diyVert;") >= 0 &&
      logicCs.IndexOf("p.diyBold = edited.diyBold;") >= 0 &&
      logicCs.IndexOf("p.diyMm = edited.diyMm;") >= 0, "edit preset diy copyback");
    Check("DIY 卡片工具栏（字号/对齐/粗/印）+ 条目预置库 chips 预填文字（源码级）",
      diyCardsCs.IndexOf("WheelNumeric { Minimum = 0, Maximum = 20, DecimalPlaces = 1") >= 0 &&
      diyCardsCs.IndexOf("cmbAlign = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList") >= 0 &&
      diyCardsCs.IndexOf("chkBold = new CheckBox { Text = \"粗\"") >= 0 &&
      diyCardsCs.IndexOf("chkShow = new CheckBox { Text = \"印\"") >= 0 &&
      logicCs.IndexOf("Action<FlowLayoutPanel, string, string, string> mkChip") >= 0 &&
      logicCs.IndexOf("mkChip(fl, \"生产日期\", \"生产日期：{today}\", \"\")") >= 0 &&
      logicCs.IndexOf("mkChip(fl, \"今天(自动)\", \"{today}\", \"\")") >= 0, "dialog diy mm bold chips");
    // DIY 条目自由流升级：卡片编辑器、日期代号 {today}/{today+N} 在光标处插入（编辑区高亮、打印解析）、
    // 条目「印」显隐、行尾区默认隐藏（＋行尾出现）、DIY 标题打印开关、旧数据自动迁移
    Check("DIY 自由流编辑器升级：光标插入代号/行尾显隐/显隐/标题开关/旧数据迁移（源码级）",
      engCs2.IndexOf("internal static string ExpandDiyTokens(string text, string sep)") >= 0 &&
      engCs2.IndexOf("if (!r.show) continue;") >= 0 &&
      engCs2.IndexOf("if (f.diyTitleShow && title.Length > 0)") >= 0 &&
      engCs2.IndexOf("if (tx.Length == 0 && tl.Length == 0) continue;") >= 0 &&   // 全空条目自动跳过
      modelCs2.IndexOf("public bool show = true;") >= 0 &&
      modelCs2.IndexOf("public int align = 0;") >= 0 &&
      modelCs2.IndexOf("public bool diyTitleShow = false;") >= 0 &&
      modelCs2.IndexOf("public bool rightOn = false;") >= 0 &&                     // 行尾显隐状态
      modelCs2.IndexOf("public void MigrateLegacy()") >= 0 &&                      // 旧 label/value 自动合并
      mainCs.IndexOf("private DiyCards diyCards;") >= 0 &&
      mainCs.IndexOf("diyCards = new DiyCards();") >= 0 &&
      diyCardsCs.IndexOf("target.SelectedText = tk;") >= 0 &&                      // 代号插到光标处（替换选中）
      diyCardsCs.IndexOf("private void ToggleTail()") >= 0 &&                      // ＋行尾/移除行尾
      storeCs.IndexOf("r.show = Json.Bool(Json.Get(it, \"show\"), true)") >= 0, "diy structured upgrade");
    Check("DIY 行尾默认隐藏、日期双击/下拉类型化已由自由文本取代（源码级）",
      diyCardsCs.IndexOf("tailPanel = new Panel { BackColor = Color.FromArgb(247, 247, 247), Visible = false };") >= 0 &&
      diyCardsCs.IndexOf("Row.rightOn = on;") >= 0 &&
      logicCs.IndexOf("static string DiyValueType(string label)") < 0 &&
      logicCs.IndexOf("DataGridViewComboBoxCell") < 0, "diy tail hidden by default");
    Check("DIY 卡片 ↑↓× 行内排序与删除（源码级）",
      diyCardsCs.IndexOf("internal void MoveCard(DiyCard card, int delta)") >= 0 &&
      diyCardsCs.IndexOf("rows.RemoveAt(i);") >= 0 &&
      diyCardsCs.IndexOf("rows.Insert(j, card.Row);") >= 0 &&
      diyCardsCs.IndexOf("IconBtn(\"↑\", small, delegate { owner.MoveCard(this, -1); })") >= 0 &&
      diyCardsCs.IndexOf("IconBtn(\"×\", small, delegate { owner.RemoveCard(this); })") >= 0, "diy swap 6 cols");
    Check("DIY 卡片下拉非 Flat 渲染 + 代号高亮着色（源码级）",
      diyCardsCs.IndexOf("DropDownStyle = ComboBoxStyle.DropDownList") >= 0 &&
      mainCs.IndexOf("FlatStyle = FlatStyle.Flat }") < 0 &&
      diyCardsCs.IndexOf("private static void Recolor(RichTextBox box)") >= 0 &&
      diyCardsCs.IndexOf("box.SelectionColor = TokenColor;") >= 0, "diy combo popup");
    Check("新增标签类型为第一项（源码级）",
      logicCs.IndexOf("AddRow(t, r++, \"类型\", type);") >= 0 &&
      logicCs.IndexOf("AddRow(t, r++, \"类型\", type);") < logicCs.IndexOf("AddRow(t, r++, \"品名\", name);"), "type first");
    Check("到期日期 = 生产/开封日期 + 保质期 - 1（源码级）",
      modelCs2.IndexOf("d.AddDays(n - 1)") >= 0 &&
      modelCs2.IndexOf("AddMonths(n).AddDays(-1)") >= 0 &&
      modelCs2.IndexOf("AddYears(n).AddDays(-1)") >= 0, "expiry minus one");

    // ---- 25) 导入网页版导出 JSON（开封/保质期映射） / DIY 编辑器自由化（隐藏固定字段+可见排序按钮） ----
    Check("导入兼容网页版导出格式：item 内层 + template→t + shelfVal/shelfUnit/storage/by/qty（源码级）",
      storeCs.IndexOf("Json.Get(o, \"item\")") >= 0 &&
      storeCs.IndexOf("Json.Get(o, \"template\")") >= 0 &&
      storeCs.IndexOf("Json.Get(src, \"shelfVal\")") >= 0 &&
      storeCs.IndexOf("Json.Get(src, \"shelfUnit\")") >= 0 &&
      storeCs.IndexOf("Json.Get(src, \"storage\")") >= 0 &&
      storeCs.IndexOf("Json.Get(src, \"qty\")") >= 0, "web export import");
    Check("导入的网页版开封预设能正确识别（运行时）",
      WebImportOpenCount() >= 2 && WebImportShelfOk(), "open imported=" + WebImportOpenCount());
    Check("DIY 编辑时隐藏生产/开封固定字段：分组/保质期/填写人/储存方式/份数（源码级）",
      logicCs.IndexOf("ShowRow(groupLbl, group, !diy)") >= 0 &&
      logicCs.IndexOf("ShowRow(shelfLbl, shelfRowCtl, shelfBar, !diy)") >= 0 &&
      logicCs.IndexOf("ShowRow(byLbl, by, byBar, !diy)") >= 0 &&
      logicCs.IndexOf("ShowRow(storageLbl, storage, storageBar, !diy)") >= 0 &&
      logicCs.IndexOf("ShowRow(qtyLbl, qty, !diy)") >= 0, "diy hides fixed rows");
    Check("DIY 卡片工具栏按钮可见（↑↓× 图标按钮、＋日期/＋行尾文字按钮，源码级）",
      diyCardsCs.IndexOf("IconBtn(\"↑\", small, delegate { owner.MoveCard(this, -1); })") >= 0 &&
      diyCardsCs.IndexOf("IconBtn(\"↓\", small, delegate { owner.MoveCard(this, 1); })") >= 0 &&
      diyCardsCs.IndexOf("IconBtn(\"×\", small, delegate { owner.RemoveCard(this); })") >= 0 &&
      diyCardsCs.IndexOf("\"＋日期\"") >= 0 &&
      (diyCardsCs.IndexOf("\"＋行尾\"") >= 0 && diyCardsCs.IndexOf("\"移除行尾\"") >= 0), "diy grid sort buttons visible");
    Check("DIY 卡片流自动排布（宽度跟随容器、高度按内容、重建后整体重排，源码级）",
      diyCardsCs.IndexOf("internal void LayoutCards()") >= 0 &&
      diyCardsCs.IndexOf("internal void LayoutCard(int w)") >= 0 &&
      diyCardsCs.IndexOf("Resize += delegate { LayoutCards(false, false); };") >= 0, "diy grid height auto");
    // 卡片紧凑化修复（用户实测三连：右侧空白+按钮不见 / 行编辑框 96px 太高 / 底部按钮巨大）：
    // ① 卡片 Width 必须显式跟随容器（漏设=默认 200px，右侧全被裁掉）；② 工具栏 AutoSize 关闭 +
    // 高度按引擎实排收高（GetPreferredSize 两个方向都预测不准）；③ 行条目编辑框压成单行；
    // ④ 底部按钮栏改左对齐单行小按钮（不再两列均分 × 64px 高）
    Check("DIY 卡片紧凑化：卡片宽度跟随容器 + 工具栏实排收高 + 行编辑框单行（源码级）",
      diyCardsCs.IndexOf("Width = w;") >= 0 &&
      diyCardsCs.IndexOf("AutoSize = false, Margin = new Padding(0), Padding = new Padding(0) }") >= 0 &&
      diyCardsCs.IndexOf("header.SetBounds(0, 0, w, 400);") >= 0 &&
      diyCardsCs.IndexOf("header.PerformLayout();") >= 0 &&
      diyCardsCs.IndexOf("if (c.Visible && c.Bottom + c.Margin.Bottom > hh) hh = c.Bottom + c.Margin.Bottom;") >= 0 &&
      diyCardsCs.IndexOf("if (row.kind != \"para\") ed.Height = ed.Font.Height + 9;") >= 0 &&
      diyCardsCs.IndexOf("y += c.Height + 3;") >= 0, "diy card compact layout");
    Check("DIY 底部按钮栏紧凑单行（非两列均分大按钮，源码级）",
      mainCs.IndexOf("FlowLayoutPanel diyBar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 30") >= 0 &&
      mainCs.IndexOf("btnAddDiy.Height = 26;") >= 0 &&
      mainCs.IndexOf("btnDiySample.Height = 26;") >= 0 &&
      mainCs.IndexOf("MakeBtnBar(DockStyle.Bottom, 64, 2,\n        btnAddDiy") < 0, "diy compact bar");
    // 自适应修复（用户实测：放大窗口后编辑区列宽卡死、右侧大片空白；下方空白不利用）：
    // 根因 = TLP 对 AutoSize 子控件按首选尺寸排（不铺满单元格）→ panelFree/panelPreset 移出 TLP
    // 直接 Dock=Top 挂 content；DIY 编辑区高度随窗口自适应（260~480 夹紧），＋添加/示例按钮 Dock=Bottom 自动贴下缘
    Check("编辑区列宽/高度自适应（面板移出 TLP + DIY 高度夹紧自适应，源码级）",
      mainCs.IndexOf("content.Controls.Add(panelPreset);") >= 0 &&
      mainCs.IndexOf("content.Controls.Add(panelFree);") >= 0 &&
      mainCs.IndexOf("stack.Controls.Add(modes, 0, 0);") >= 0 &&
      mainCs.IndexOf("if (panelDiy.Height != target) panelDiy.Height = target;") >= 0 &&
      mainCs.IndexOf("if (target > 480) target = 480;") >= 0 &&
      mainCs.IndexOf("panelFree.AutoSize = true;") >= 0, "adaptive edit column");
    Check("DIY 卡片滚动位置保持（重排/重建不把视图打回顶部，源码级）",
      diyCardsCs.IndexOf("private void RestoreScroll(Point sp, bool revealActive)") >= 0 &&
      Count(diyCardsCs, "Point sp = AutoScrollPosition;") == 1 &&
      diyCardsCs.IndexOf("RestoreScroll(sp, revealActive);") >= 1 &&
      diyCardsCs.IndexOf("LayoutCards(false, true, sp);") >= 1 &&
      diyCardsCs.IndexOf("ScrollControlIntoView(walk);") >= 0, "diy scroll keep");
    Check("弹窗实时标签预览（右侧 190px 预览栏 + CollectResult 保存/预览共用 + 输入事件刷新，源码级）",
      logicCs.IndexOf("private PictureBox picPrev") >= 0 &&
      logicCs.IndexOf("private Preset CollectResult()") >= 0 &&
      logicCs.IndexOf("private void RefreshDialogPreview()") >= 0 &&
      logicCs.IndexOf("LabelBuilder.BuildPreset(d.layout, tmp, v, scale)") >= 0 &&
      logicCs.IndexOf("diyCards.Changed += pvRefresh;") >= 0 &&
      logicCs.IndexOf("Dock = DockStyle.Right, Width = 190") >= 0 &&
      logicCs.IndexOf("PresetEditForm.AskNew(this, t, AllGroups(), d, out ordProd, out ordOpen);") >= 0, "dialog live preview");
    Check("打印队列底部按钮高度与间隙（Win7 文字不截断 + 打印全部与选择打印机不贴死，源码级）",
      mainCs.IndexOf("btnPrintAll.Margin = new Padding(0, 0, 0, 4);") >= 0 &&
      mainCs.IndexOf("btnSel.Margin = new Padding(0, 0, 0, 4);") >= 0 &&
      mainCs.IndexOf("actions.Height = 130;") >= 0, "queue bottom buttons");
    // 回归修复（用户实测：自由填写预览只有标题和行尾，主文字全消失）：BuildFree 的 diy 分支
    // 此前仍读旧字段 r.label/r.value，而自由流卡片写 r.text → 主文字全空。
    // 现在 BuildFree 与 BuildDiy 一致读 text/rightOn，且 Engine 里不允许再出现旧字段读取
    Check("自由填写 DIY 预览渲染 text（BuildFree 与 BuildDiy 同构，旧 label/value 读取清零，源码级）",
      engCs2.IndexOf("string tx = ExpandDiyTokens(r.text == null ? \"\" : r.text.Trim(), L.dateSep);") >= 0 &&
      engCs2.IndexOf("string tl = (r.rightOn && r.right != null ? ExpandDiyTokens(r.right.Trim(), L.dateSep) : \"\");") >= 0 &&
      engCs2.IndexOf("foreach (DiyRow r in f.diyRows)") >= 0 &&
      engCs2.IndexOf("r.label == null") < 0 &&
      engCs2.IndexOf("r.value == null") < 0, "free diy text render");

    // ---- 26) 网页版搜索移植 / 卡片两行不被截 / 「全部」按钮 / 排版默认值 ----
    Check("离线拼音表与网页版一致（全拼 / 首字母 / 子序列）",
      Pinyin.Full("法棍半成品").IndexOf("fagun") >= 0 &&
      Pinyin.Initials("法棍半成品") == "fgbcp" &&
      Pinyin.IsSubSeq("gc", Pinyin.Initials("法棍半成品")) &&
      !Pinyin.IsSubSeq("cg", Pinyin.Initials("法棍半成品")),
      "full=" + Pinyin.Full("法棍半成品") + " initials=" + Pinyin.Initials("法棍半成品"));
    System.Reflection.MethodInfo wls = typeof(MainForm).GetMethod("WebLikeSearch",
      System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
    Preset pinyinPreset = new Preset("v", "法棍半成品", "prod", "", 7, "day", 1);
    Check("搜索照搬网页版：任意字 / 全拼 / 首字母 / 子序列全命中（运行时）",
      wls != null &&
      (bool)wls.Invoke(null, new object[] { pinyinPreset, "棍" }) &&
      (bool)wls.Invoke(null, new object[] { pinyinPreset, "fagun" }) &&
      (bool)wls.Invoke(null, new object[] { pinyinPreset, "fgbc" }) &&
      !(bool)wls.Invoke(null, new object[] { pinyinPreset, "xyz" }), "web-like search");
    Check("字母索引按任意字首字母（非仅首字，源码级）",
      logicCs.IndexOf("internal static bool WebLikeSearch(Preset p, string q)") >= 0 &&
      logicCs.IndexOf("if (!WebLikeSearch(p, q)) continue;") >= 0, "letter any char");
    Check("预设库两行卡片 42px 行高 + 标题9pt/信息8.5pt 垂直居中（源码级）",
      mainCs.IndexOf("lstPresets.ItemHeight = 42") >= 0 &&
      logicCs.IndexOf("new Font(\"Microsoft YaHei\", 9f, FontStyle.Bold)") >= 0 &&
      logicCs.IndexOf("new Font(\"Microsoft YaHei\", 8.5f)") >= 0 &&
      logicCs.IndexOf("TextFormatFlags.VerticalCenter") >= 0, "2-line card not clipped");
    Check("字母/类型栏按钮 30px 高 + 中文 chip（全部/生产/开封）8.5pt 防截字（源码级）",
      mainCs.IndexOf("lstPresets.ItemHeight = 42") >= 0 &&
      Count(logicCs, "Height = 30,") >= 2 &&
      logicCs.IndexOf("private static float ChipFontSize(string text)") >= 0 &&
      logicCs.IndexOf("if (c > 0x7f) return 8.5f;") >= 0 &&
      Count(logicCs, "Font = new Font(\"Microsoft YaHei\", ChipFontSize(text))") >= 2, "chip all no clip");
    Check("字母/类型 tab「全部」按钮加宽到 58px（源码级）",
      logicCs.IndexOf("Width = text == \"全部\" ? 58 : 32") >= 0 &&
      logicCs.IndexOf("Width = text == \"全部\" ? 58 : 52") >= 0, "all chip width");
    Check("轻量现代主题接入：主窗+4 对话框调用 Theme.Apply、筛选 chip 走 Theme.Chip（源码级）",
      mainCs.IndexOf("Theme.Apply(this);") >= 0 &&
      Count(logicCs, "Theme.Apply(this);") >= 4 &&
      Count(logicCs, "Theme.Chip(c as Button, on);") >= 2 &&
      logicCs.IndexOf("float s = e.Bounds.Height / 42f;") >= 0, "theme apply");
    Check("清单编辑：左侧禁鼠标改行高 + 右侧预设库表格化（源码级）",
      logicCs.IndexOf("grid.AllowUserToResizeRows = false;") >= 0 &&
      logicCs.IndexOf("grid.RowTemplate.Height = 24;") >= 0 &&
      logicCs.IndexOf("private static int PresetTypeColWidth(float rowHeight)") >= 0 &&
      logicCs.IndexOf("presetHead.Paint +=") >= 0 &&
      logicCs.IndexOf("new Pen(Theme.GridLine)") >= 0 &&
      logicCs.IndexOf("lstPresets.ItemHeight = 24;") >= 0, "list edit grid");
    Check("界面流畅性：分隔条 Load 一次性布局 + 列表批量更新 + 镜像控件缓存 + 预览说明去重（源码级）",
      mainCs.IndexOf("Load += delegate { ApplySplitterLayout(); };") >= 0 &&
      logicCs.IndexOf("private void ApplySplitterLayout()") >= 0 &&
      logicCs.IndexOf("BeginInvoke(new Action") < 0 &&
      logicCs.IndexOf("lstPresets.BeginUpdate();") >= 0 &&
      logicCs.IndexOf("lstPresets.EndUpdate();") >= 0 &&
      logicCs.IndexOf("dgvQueue.SuspendLayout();") >= 0 &&
      logicCs.IndexOf("private TextBox mirrorTitle, mirrorBy;") >= 0 &&
      logicCs.IndexOf("private string PreviewNoteText(double paperW, double paperH)") >= 0 &&
      Count(logicCs, "string modeName = d.mode == \"free\"") == 1 &&
      mainCs.IndexOf("txtProdDate.TextChanged += delegate { RecalcExpiry(); };") >= 0, "ui流畅性");
    Check("编辑预设打开提速：主表/条目编辑器构造期挂起 + 卡片编辑器固定绝对行 + Load 用已布局高度（源码级）",
      logicCs.IndexOf("t.SuspendLayout();") >= 0 &&
      logicCs.IndexOf("diyEditor.SuspendLayout();") >= 0 &&
      logicCs.IndexOf("t.ResumeLayout(false);") >= 0 &&
      logicCs.IndexOf("diyEditor.ResumeLayout(false);") >= 0 &&
      logicCs.IndexOf("new RowStyle(SizeType.Absolute, 174)") >= 0 &&   // 卡片编辑器固定行高，TLP 不测它
      logicCs.IndexOf("row.GetPreferredSize(Size.Empty).Height + row.Padding.Top + row.Padding.Bottom;") >= 0 &&
      logicCs.IndexOf("chips.AutoSize = false;") >= 0 &&
      logicCs.IndexOf("internal sealed class FormLabel : Label") >= 0 &&
      logicCs.IndexOf("t.SetColumnSpan(diyEditor, 2);") >= 0 &&
      logicCs.IndexOf("t.Height + bar.PreferredSize.Height + 14") >= 0 &&
      logicCs.IndexOf("t.PreferredSize.Height") < 0, "diy编辑器提速");
    Check("分组独立实体：分组管理可创建 + 编辑标签下拉选择 + 持久化对称读写（源码级）",
      modelCs2.IndexOf("public List<string> groups = new List<string>();") >= 0 &&
      storeCs.IndexOf("Json.Get(raw, \"groups\")") >= 0 &&
      storeCs.IndexOf("d.groups.Add(g)") >= 0 &&
      logicCs.IndexOf("private List<string> AllGroups()") >= 0 &&
      logicCs.IndexOf("PresetEditForm.AskNew(this, t, AllGroups(), d, out ordProd, out ordOpen)") >= 0 &&
      logicCs.IndexOf("PresetEditForm.Ask(this, p, AllGroups(), d, out ordProd, out ordOpen)") >= 0 &&
      logicCs.IndexOf("group = new WheelCombo { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDown };") >= 0 &&
      logicCs.IndexOf("Button btnAdd = new Button { Text = \"新增分组\"") >= 0 &&
      logicCs.IndexOf("int gi = d.groups.IndexOf(oldName);") >= 0, "group entity");
    Check("截图体验修复：表单标签左对齐紧凑 + 窗高按内容 + 网格列宽（源码级）",
      // 取消两端对齐：左对齐 + 主标题实测紧凑列宽 + 括号说明换行
      logicCs.IndexOf("internal sealed class FormLabel : Label") >= 0 &&
      logicCs.IndexOf("private sealed class JustifyLabel : Label") < 0 &&
      logicCs.IndexOf("int gap = sum < r.Width") < 0 &&
      logicCs.IndexOf("int colW = FormLabel.CompactWidth(labels, 150);") >= 0 &&
      logicCs.IndexOf("t.ColumnStyles[0] = new ColumnStyle(SizeType.Absolute, Math.Min(maxLbl, 190));") < 0 &&
      // 窗体高度：+48 固定余量与 560 最小高曾造成底部大片空白
      logicCs.IndexOf("MinimumSize = new Size(700, 300);") >= 0 &&
      logicCs.IndexOf("MinimumSize = new Size(700, 560)") < 0 &&
      // 开封长标签通过括号/斜杠换行显示
      logicCs.IndexOf("SetLabelText(origLbl, open ? \"原始生产日期/原始保质期\" : \"原始生产日期\");") >= 0 &&
      // DIY 条目编辑器已换成自由流卡片（表格列宽断言随 DiySpinnerColumn 一起退役）
      diyCardsCs.IndexOf("class DiyCards : Panel") >= 0 &&
      diyCardsCs.IndexOf("class DiyCard : Panel") >= 0, "screenshot fixes");
    Check("表单标签左对齐紧凑：取消两端对齐 + 主标题列宽 + 括号换行与表单垂直居中（源码级）",
      logicCs.IndexOf("TextAlign = ContentAlignment.MiddleLeft; }") >= 0 &&
      logicCs.IndexOf("public static int CompactWidth(IEnumerable<FormLabel> labels, int maxCap)") >= 0 &&
      logicCs.IndexOf("Text = full.Substring(0, p).TrimEnd() + \"\\n\" + full.Substring(p);") >= 0 &&
      mainCs.IndexOf("FormLabel.TwoLineHeight(fl.Font)") >= 0 &&
      mainCs.IndexOf("private static void CompactFormLabels(TableLayoutPanel t, int maxCap)") >= 0 &&
      mainCs.IndexOf("CompactFormLabels(prodTable, 150);") >= 0 &&
      mainCs.IndexOf("CompactFormLabels(openTable, 150);") >= 0 &&
      mainCs.IndexOf("CompactFormLabels(t2, 90);") >= 0 &&
      mainCs.IndexOf("new ColumnStyle(SizeType.Absolute, 130)") < 0, "form labels");
    Check("Win7 125% 实拍修复：主窗按工作区贴合 + 三栏百分比 + 类型标签实测宽度 + DIY 切换重算高度（源码级）",
      // 主窗：Load 里按工作区 clamp，最小尺寸随屏幕收缩，不再写死 1080×760 下限
      mainCs.IndexOf("private void ApplyWindowFit()") >= 0 &&
      mainCs.IndexOf("Load += delegate { ApplyWindowFit(); ApplySplitterLayout(); ArrangeEditorRows(false); ArrangeEditorRows(true); };") >= 0 &&
      mainCs.IndexOf("Math.Min((wa.Width * 88) / 100, 1280)") >= 0 &&
      mainCs.IndexOf("MinimumSize = new Size(1080, 760);") < 0 &&
      // 三栏：按百分比分配，不再固定 290 / 420 像素
      logicCs.IndexOf("int left = (ow * 26) / 100;") >= 0 &&
      logicCs.IndexOf("int preview = (rw * 52) / 100;") >= 0 &&
      logicCs.IndexOf("outerSplit.SplitterDistance = Math.Min(290") < 0 &&
      // 预设库类型标签：按字体实测宽度分配，不再写死 32*s
      logicCs.IndexOf("TextRenderer.MeasureText(tag, fTag, new Size(int.MaxValue, headH), flags).Width") >= 0 &&
      logicCs.IndexOf("int tagW = Math.Max(26, (int)(32 * s));") < 0 &&
      // DIY 切换：类型变化后重算弹窗高度，消除滚动条
      logicCs.IndexOf("private void FitDialogHeight()") >= 0 &&
      logicCs.IndexOf("type.SelectedIndexChanged += delegate { ApplyTypeRows(); FitDialogHeight(); RefreshDialogPreview(); };") >= 0 &&
      logicCs.IndexOf("formTable.PerformLayout(this, \"Visible\");") >= 0, "win7 125% fixes");
    Check("网格线清晰统一：所有 DataGridView 横竖线可见 + 加深网格色（源码级）",
      themeCs.IndexOf("g.CellBorderStyle = DataGridViewCellBorderStyle.Single;") >= 0 &&
      themeCs.IndexOf("g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;") < 0 &&
      themeCs.IndexOf("Color.FromArgb(185, 196, 208)") >= 0 &&
      themeCs.IndexOf("Color.FromArgb(229, 234, 240)") < 0, "grid lines");
    Check("125% 不整窗放大：进程 DPI-aware + WinForms 自动缩放关闭（源码级）",
      programCs.IndexOf("try { SetProcessDPIAware(); } catch { }") >= 0 &&
      mainCs.IndexOf("AutoScaleMode = AutoScaleMode.None;") >= 0 &&
      logicCs.IndexOf("AutoScaleMode = AutoScaleMode.Dpi;") < 0 &&
      mainCs.IndexOf("AutoScaleDimensions") < 0 &&
      logicCs.IndexOf("AutoScaleDimensions") < 0 &&
      logicCs.IndexOf("Height = 32,") >= 0, "dpi strategy");
    Check("默认三栏比例：中间 48% / 右侧预览 52%（右栏加宽、中栏缩小）",
      logicCs.IndexOf("int preview = (rw * 52) / 100;") >= 0 &&
      logicCs.IndexOf("rightSplit.Panel1MinSize = (rw * 32) / 100;") >= 0 &&
      logicCs.IndexOf("rightSplit.Panel2MinSize = Math.Min(preview, (rw * 36) / 100);") >= 0 &&
      logicCs.IndexOf("int preview = (rw * 45) / 100;") < 0, "split ratio");
    Check("按钮文字不被截断：MakeBtn 与主题按钮按实测字体宽度自适应",
      mainCs.IndexOf("TextRenderer.MeasureText(text, f).Width + 18") >= 0 &&
      mainCs.IndexOf("b.Height = 30;") >= 0 &&
      themeCs.IndexOf("TextRenderer.MeasureText(b.Text, b.Font).Width + 16") >= 0 &&
      themeCs.IndexOf("if (b.Width < needW) b.Width = needW;") >= 0, "button text fit");
    Check("编辑清单预设库搜索：复用 WebLikeSearch + 过滤列表索引不错位（源码级）",
      logicCs.IndexOf("internal static bool WebLikeSearch(Preset p, string q)") >= 0 &&
      logicCs.IndexOf("private TextBox presetSearch;") >= 0 &&
      logicCs.IndexOf("presetSearch.TextChanged += delegate { RefreshRight(); };") >= 0 &&
      logicCs.IndexOf("if (MainForm.WebLikeSearch(p, q)) visiblePresets.Add(p);") >= 0 &&
      logicCs.IndexOf("Preset p = e.Index < visiblePresets.Count ? visiblePresets[e.Index] : null;") >= 0 &&
      logicCs.IndexOf("string pname = visiblePresets[i].name;") >= 0, "list edit search");
    Check("分组管理升级：左栏分组+右栏组内标签+勾选批量移动（源码级）",
      logicCs.IndexOf("private const string AllKey = \"全部预设\";") >= 0 &&
      logicCs.IndexOf("private const string NoneKey = \"未分组\";") >= 0 &&
      logicCs.IndexOf("GroupManageForm.Ask(this, groups, d.presets,") >= 0 &&
      logicCs.IndexOf("private DataGridView grid;") >= 0 &&
      logicCs.IndexOf("private ComboBox cmbTarget;") >= 0 &&
      logicCs.IndexOf("DataGridViewCheckBoxColumn { Name = \"Sel\"") >= 0 &&
      logicCs.IndexOf("private void MoveChecked()") >= 0 &&
      logicCs.IndexOf("foreach (Preset p in moved) p.group = target;") >= 0 &&
      logicCs.IndexOf("lst.SelectedIndexChanged += delegate { RefreshGrid(); };") >= 0, "group batch manage");
    Check("按钮栏整齐排版：等宽表格替代 FlowLayoutPanel 自动换行/裁切",
      mainCs.IndexOf("private static TableLayoutPanel MakeBtnBar(DockStyle dock, int height, int cols, params Button[] bs)") >= 0 &&
      mainCs.IndexOf("bs[i].Dock = DockStyle.Fill;") >= 0 &&
      mainCs.IndexOf("MakeBtnBar(DockStyle.Bottom, 68, 3,") >= 0 &&      // 预设库 6 按钮
      mainCs.IndexOf("MakeBtnBar(DockStyle.Top, 40, 2, btnNewList, btnEditList)") >= 0 && // 清单编辑
      mainCs.IndexOf("MakeBtnBar(DockStyle.Bottom, 40, 2,") >= 0 &&     // 最近打印
      mainCs.IndexOf("MakeBtnBar(DockStyle.Top, 40, 2,") >= 0 &&        // 队列更多（40px：32 在 Win7 文字被截）
      mainCs.IndexOf("MakeBtnBar(DockStyle.Bottom, 64, 2,") >= 0 &&     // 预览缩放 + DIY 条目（卡片后按钮减为 2）
      mainCs.IndexOf("TableLayoutPanel qtyPanel = new TableLayoutPanel();") >= 0 && // 份数行改三按钮等宽
      mainCs.IndexOf("qtyPanel.Controls.Add(btnDelPreset2, 2, 0);") >= 0 &&
      mainCs.IndexOf("FlowLayoutPanel qtyPanel") < 0, "button bars layout");
    Check("排版设置右下角裁切修复：CheckBox 不 AutoSize、恢复默认按钮撑满列",
      mainCs.IndexOf("AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft") >= 0 &&
      mainCs.IndexOf("private static CheckBox Cb(string text) { return new CheckBox { Text = text, AutoSize = true") < 0 &&
      mainCs.IndexOf("TableLayoutPanel actions = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1") >= 0 &&
      mainCs.IndexOf("FlowLayoutPanel actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false") < 0, "layout page right corner");
    Check("清除筛选/份数行对齐/开封可编辑/右栏加宽/条目行内排序（源码级）",
      logicCs.IndexOf("private void ClearPresetFilters()") >= 0 &&
      mainCs.IndexOf("MakeBtn(\"清除筛选\", 76, delegate { ClearPresetFilters(); })") >= 0 &&
      mainCs.IndexOf("btnClearFilter.BackColor = Theme.Accent;") >= 0 &&
      mainCs.IndexOf("searchRow.BackColor = Color.White;") >= 0 &&
      mainCs.IndexOf("bottomBar.Height = 38;") >= 0 &&
      logicCs.IndexOf("d.draft.qty = 1;") >= 0 &&
      mainCs.IndexOf("t.ReadOnly = true;") < 0 &&
      logicCs.IndexOf("\"txtTitleMirror\", \"txtStorageMirror\", \"txtByMirror\"") >= 0 &&
      logicCs.IndexOf("private bool mirrorSyncing;") >= 0 &&
      logicCs.IndexOf("int preview = (rw * 52) / 100;") >= 0 &&
      mainCs.IndexOf("private DiyCards diyCards;") >= 0 &&
      diyCardsCs.IndexOf("IconBtn(\"↑\", small, delegate { owner.MoveCard(this, -1); })") >= 0 &&
      diyCardsCs.IndexOf("IconBtn(\"↓\", small, delegate { owner.MoveCard(this, 1); })") >= 0, "interaction & layout polish");
    Check("完整字段名 + 预设字段行内排序 + 开封储存方式下拉 + 模式切换无重影 + 份数同高（源码级）",
      // 弹窗标签使用完整字段名，不再「开封到期」「原始生产/保质期」缩略
      logicCs.IndexOf("SetLabelText(autoLbl, open ? \"开封到期日期（自动）\" : \"到期日期（自动）\");") >= 0 &&
      logicCs.IndexOf("SetLabelText(origLbl, open ? \"原始生产日期/原始保质期\" : \"原始生产日期\");") >= 0 &&
      // 预设标签每一行都有 ↑↓ 行内排序，联动 fieldOrderProd/Open
      mainCs.IndexOf("private static TableLayoutPanel OrderTable(int rows)") >= 0 &&
      mainCs.IndexOf("private void OrderRow(TableLayoutPanel t, int idx, string label, Control c, string keys, bool open)") >= 0 &&
      mainCs.IndexOf("private void MoveOrderRow(TableLayoutPanel t, Control btnBar, int delta, bool open)") >= 0 &&
      mainCs.IndexOf("private static string RebuildFieldOrder(TableLayoutPanel t, bool open)") >= 0 &&
      mainCs.IndexOf("OrderRow(prodTable, 1, \"生产日期\", txtProdDate, \"prodDate\", false);") >= 0 &&
      mainCs.IndexOf("OrderRow(openTable, 3, \"开封到期日期（自动）\", txtOpenExpiry, \"openExpiry\", true);") >= 0 &&
      // 开封标签储存方式镜像框改为可下拉 WheelCombo
      mainCs.IndexOf("WheelCombo a = new WheelCombo { Dock = DockStyle.Fill, Margin = new Padding(2), Name = \"txtStorageMirror\", DropDownStyle = ComboBoxStyle.DropDown };") >= 0 &&
      logicCs.IndexOf("private ComboBox mirrorStorage;") >= 0 &&
      // 模式切换一次挂起布局 + 整块重绘 + RefreshPreview 内单次采集
      logicCs.IndexOf("content.Invalidate(true);") >= 0 &&
      logicCs.IndexOf("content.Update();") >= 0 &&
      mainCs.IndexOf("content.Layout += delegate") >= 0 &&
      mainCs.IndexOf("if (w > 40 && stack.Width != w)") >= 0 &&
      // NumericUpDown 固定高样式关闭，份数框与三按钮同高
      wheelCs.IndexOf("SetStyle(ControlStyles.FixedHeight, false)") >= 0, "full names + inline order + storage dropdown + no flicker");
    Check("新增标签弹窗字段行 ↑↓ 排序 + 主窗行内排序原子交换防抖（源码级）",
      // 弹窗：字段行带排序栏（键位与 LabelBuilder.ProdKeys/OpenKeys 对齐），按当前类型顺序排位
      logicCs.IndexOf("private Control AddSortBar(TableLayoutPanel t, int row, string prodKeys, string openKeys)") >= 0 &&
      logicCs.IndexOf("private void MoveDialogFieldRow(Control bar, int delta)") >= 0 &&
      logicCs.IndexOf("private void ArrangeDialogRows()") >= 0 &&
      logicCs.IndexOf("private static string RebuildDialogOrder(TableLayoutPanel t, bool open)") >= 0 &&
      logicCs.IndexOf("private static Control FindDialogBar(List<Control> bars, string key, bool open)") >= 0 &&
      logicCs.IndexOf("dateBar = AddSortBar(t, r, \"prodDate\", \"openDate\"); r++;") >= 0 &&
      logicCs.IndexOf("autoBar = AddSortBar(t, r, \"expiry\", \"openExpiry\"); r++;") >= 0 &&
      logicCs.IndexOf("origBar = AddSortBar(t, r, \"origProdDate\", \"origProdDate,origShelf\"); r++;") >= 0 &&
      logicCs.IndexOf("shelfBar = AddSortBar(t, r, \"shelf\", \"openShelf\"); r++;") >= 0 &&
      logicCs.IndexOf("byBar = AddSortBar(t, r, \"by\", \"by\"); r++;") >= 0 &&
      logicCs.IndexOf("storageBar = AddSortBar(t, r, \"storage\", \"storage\"); r++;") >= 0 &&
      // 行显隐带上排序栏（隐藏行的栏不参与顺序反推）
      logicCs.IndexOf("ShowRow(origLbl, origHint, origBar, open);") >= 0 &&
      logicCs.IndexOf("if (bar == null || !bar.Visible) continue;") >= 0 &&
      // 排序结果经 out 参数交给 MainForm 持久化
      logicCs.IndexOf("private void ApplyDialogFieldOrder(string ordProd, string ordOpen)") >= 0 &&
      logicCs.IndexOf("orderProd = f.OrderProdOut;") >= 0 &&
      // 主窗：六次 SetRow 挂起整条布局链一次交换 + 行高重置回 32px 基准（防 ↓ 方向逐次增高抖动）
      mainCs.IndexOf("if (content != null) content.SuspendLayout();") >= 0 &&
      mainCs.IndexOf("for (int r = 0; r < t.RowCount; r++) t.RowStyles[r].Height = 32;") >= 0 &&
      mainCs.IndexOf("CompactFormLabels(t, 150);") >= 0 &&
      mainCs.IndexOf("scrollHost.AutoScrollPosition = new Point(-scrollPos.X, -scrollPos.Y);") >= 0 &&
      mainCs.IndexOf("updating = prev;") >= 0, "dialog sort + atomic row swap");
    Check("排序按钮固定尺寸 + 排序交换显式落屏 + 主窗编辑区行序跟随保存顺序（源码级）",
      // 弹窗排序栏：固定尺寸小按钮的 FlowLayoutPanel，不再嵌套 Percent TLP + Dock=Fill
      //（行高与按钮高度互相反馈，行被撑到 ~120px、按钮巨大）
      logicCs.IndexOf("private Control AddSortBar(TableLayoutPanel t, int row, string prodKeys, string openKeys)") >= 0 &&
      logicCs.IndexOf("FlowLayoutPanel bar = new FlowLayoutPanel") >= 0 &&
      logicCs.IndexOf("AutoSize = false, Size = new Size(20, 24)") >= 0 &&
      logicCs.IndexOf("bar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));") < 0 &&
      logicCs.IndexOf("TableLayoutPanel bar = new TableLayoutPanel") < 0 &&
      // 排序交换后显式 PerformLayout+Invalidate+Update：ResumeLayout(false) 不触发布局，
      // 行位变了画面不动（用户反馈「看不到变化，只能在预览图上看到效果」）
      logicCs.IndexOf("t.PerformLayout();") >= 0 &&
      logicCs.IndexOf("t.Invalidate(true);") >= 0 &&
      logicCs.IndexOf("t.Update();") >= 0 &&
      mainCs.IndexOf("t.PerformLayout();") >= 0 &&
      mainCs.IndexOf("t.Invalidate(true);") >= 0 &&
      // 主窗编辑区行序跟随已保存顺序：启动 Load + 字段顺序对话框确认 + 弹窗带出顺序时重排
      logicCs.IndexOf("private void ArrangeEditorRows(bool open)") >= 0 &&
      logicCs.IndexOf("private static Control FindEditorBar(List<Control> bars, string key)") >= 0 &&
      mainCs.IndexOf("ArrangeEditorRows(false); ArrangeEditorRows(true); };") >= 0 &&
      logicCs.IndexOf("ArrangeEditorRows(false);\n        ArrangeEditorRows(true);\n        RefreshPreview(); Save();") >= 0, "sort bar size + explicit repaint + editor row order");
    Check("新增按钮二级菜单按类型专属界面 + 字段顺序对话框放大（源码级）",
      // 「新增」先弹 生产/开封/DIY 二级菜单，选定类型后弹固定类型的专属新增界面
      logicCs.IndexOf("private void NewPresetOfType(string t)") >= 0 &&
      logicCs.IndexOf("PresetEditForm.AskNew(this, t, AllGroups(), d, out ordProd, out ordOpen)") >= 0 &&
      logicCs.IndexOf("public static Preset AskNew(IWin32Window owner, string fixedType, List<string> groupNames,") >= 0 &&
      logicCs.IndexOf("private PresetEditForm(Preset p, List<string> groupNames, string fixedType, AppData app)") >= 0 &&
      logicCs.IndexOf("if (fixedType != null) { typeRowLbl.Visible = false; type.Visible = false; }") >= 0 &&
      logicCs.IndexOf("menu.Show(btnNewPreset, new Point(0, btnNewPreset.Height + 2));") >= 0 &&
      mainCs.IndexOf("btnNewPreset = MakeBtn(\"新增\", 52, delegate { NewPreset(); });") >= 0 &&
      // 字段顺序对话框：620×460 用满底部空白 + 外层表去掉空行
      logicCs.IndexOf("ClientSize = new Size(620, 460);") >= 0 &&
      logicCs.IndexOf("TableLayoutPanel t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(10) };") >= 0 &&
      logicCs.IndexOf("RowCount = 2, Padding = new Padding(10)") < 0, "new preset type menu + field order sizing");
    Check("搜索框垂直居中 + 新增菜单向上展开 + 弹窗收窄重居中（源码级）",
      // 搜索框：内面板按字体首选高度算上下留白 → 光标垂直居中、整行同白无高度差
      mainCs.IndexOf("Panel searchInner = new Panel();") >= 0 &&
      mainCs.IndexOf("searchInner.Padding = new Padding(4, top, 2, 0);") >= 0 &&
      mainCs.IndexOf("searchInner.Controls.Add(search);") >= 0 &&
      // 新增二级菜单：按钮在窗口底部，弹出后立即移到按钮上方（底边贴按钮顶边，Show 定位在 Opening 改锚后覆盖）
      logicCs.IndexOf("menu.Location = new Point(scr.X, Math.Max(0, scr.Y - menu.Height - 2));") >= 0 &&
      // 固定类型弹窗宽度含右侧 190px 实时预览栏：prod 710 / open 750 / diy 890
      logicCs.IndexOf("else if (fixedType == \"open\") { w = 750; h = 660; }") >= 0 &&
      logicCs.IndexOf("else if (fixedType == \"prod\") { w = 710; h = 580; }") >= 0 &&
      logicCs.IndexOf("else if (p != null) w = p.t == \"open\" ? 750 : (p.t == \"diy\" ? 890 : 710);") >= 0 &&
      // 编辑态切换类型宽度跟手（ApplyTypeRows 内同步）
      logicCs.IndexOf("ClientSize = new Size(diy ? 890 : (open ? 750 : 710), ClientSize.Height);") >= 0 &&
      // 主窗编辑区开封↔生产原子交换防抖
      logicCs.IndexOf("if (panelProdFields.Visible == wantProd && panelOpenFields.Visible == open) return;") >= 0 &&
      logicCs.IndexOf("Control host = panelProdFields.Parent;") >= 0 &&
      // DIY 卡片编辑器替换旧表格后，类型下拉黑块修复随 DataGridView 一起退役（卡片内是普通 ComboBox）
      diyCardsCs.IndexOf("cmbAlign = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList") >= 0 &&
      // 高度收敛后按 owner 重居中，消除「界面偏上」
      logicCs.IndexOf("this.Shown += delegate { FitDialogHeight(); RefreshDialogPreview(); };") >= 0 &&
      logicCs.IndexOf("if (Visible && Owner != null)") >= 0, "search center + upward menu + dialog width/center");
    Check("字母条并入搜索框组合首字母 + 修正表同步（源码级）",
      // 单击字母追加进搜索框连续组合（b→c→p 即「半成品」）：WebLikeSearch 已支持首字母串包含/子序列匹配
      mainCs.IndexOf("AddLetterChip(\"←\");") >= 0 &&
      mainCs.IndexOf("UpdateLetterChipStyles();   // 手输或字母条追加的字母都会同步点亮对应字母键") >= 0 &&
      logicCs.IndexOf("else search.Text += t.ToLowerInvariant();") >= 0 &&
      logicCs.IndexOf("if (stripped != search.Text) search.Text = stripped;") >= 0 &&
      logicCs.IndexOf("bool letterKey = tag.Length == 1") >= 0 &&
      // MainForm.Logic.cs 的 PyCode 与 Pinyin.cs 修正新表同步（旧表 N~Z 漂移「土」→X 的隐患副本）
      logicCs.IndexOf("49063, 49324, 49896, 50371, 50614, 50618") >= 0, "letter bar keyboard compose + synced py table");
    Check("字体切换刷新预览（源码级）",
      // DropDownList 切换选择不触发 TextChanged：必须同时挂 SelectedIndexChanged（与其它排版下拉一致）
      mainCs.IndexOf("cmbFont.SelectedIndexChanged += delegate { ReadLayoutUI(); RefreshPreview(); Save(); };") >= 0 &&
      mainCs.IndexOf("cmbFont.TextChanged += delegate { ReadLayoutUI(); RefreshPreview(); Save(); };") >= 0, "font switch preview");
    Check("排版默认值与网页版截图一致：正文3.0 / 粗细500 / 横线分隔符",
      Math.Abs(new LayoutSettings().rowMm - 3.0) < 0.01 &&
      new LayoutSettings().rowWeight == 500 && new LayoutSettings().dateSep == "-" &&
      Math.Abs(new LayoutSettings().rowH - 4.2) < 0.01 &&
      Math.Abs(new LayoutSettings().titleMm - 3.1) < 0.01 &&
      new LayoutSettings().titleWeight == 800 &&
      Math.Abs(new LayoutSettings().dotThreshold - 42) < 0.01 &&
      Math.Abs(new LayoutSettings().inkMm - 0.06) < 0.001, "layout defaults");

    // 防抖（用户实测：经典↔DIY 切换抖动、DIY ↑↓ 调行抖动）：
    // ① 双缓冲容器 + 布局链挂起 + 切前同步 DIY 高度 + fixWidth 防重入，消除一次切换多轮重排；
    // ② MoveCard 复用卡片控件 SetChildIndex，不再全量销毁重建 RichTextBox 句柄；
    // ③ 字段顺序弹窗 ListBox BeginUpdate/EndUpdate，RemoveAt+Insert 只重绘一次
    Check("模式切换与 ↑↓ 调行防抖（双缓冲 + 挂起布局链 + 卡片控件复用，源码级）",
      mainCs.IndexOf("class BufferedPanel : Panel") >= 0 &&
      mainCs.IndexOf("Panel content = new BufferedPanel();") >= 0 &&
      mainCs.IndexOf("if (fixingWidth) return;") >= 0 &&
      mainCs.IndexOf("private void ApplyDiyHeight(Panel content)") >= 0 &&
      logicCs.IndexOf("if (diy) ApplyDiyHeight(content as Panel);") >= 0 &&
      logicCs.IndexOf("if (object.ReferenceEquals(diyCards.Rows, d.draft.diyRows)) return;") >= 0 &&
      diyCardsCs.IndexOf("stack.Controls.SetChildIndex(card, j);") >= 0 &&
      diyCardsCs.IndexOf("OptimizedDoubleBuffer") >= 0 &&
      logicCs.IndexOf("lb.BeginUpdate();") >= 0, "no flicker on mode switch / row move");
    // 弹窗实时预览（用户实测：新增/编辑界面调节看不到效果、预览比例不对）：
    // ① 预览允许品名留空，否则新增界面未填品名时任何调节都返回 null 预览全空；
    // ② ↑↓ 调序后立刻刷新预览（此前仅保存后主窗才变）；
    // ③ picPrev 按纸张真实宽高比设 Size 并居中，不再 Dock=Fill + Zoom 缩成窄条
    Check("弹窗实时预览空品名可见 + 调序即时刷新 + 纸张等比（源码级）",
      logicCs.IndexOf("private Preset CollectResult(bool forPreview)") >= 0 &&
      logicCs.IndexOf("Preset tmp = CollectResult(true);") >= 0 &&
      logicCs.IndexOf("// ↑↓ 调序后预览要立刻跟着变") >= 0 &&
      logicCs.IndexOf("private void LayoutDialogPreview()") >= 0 &&
      logicCs.IndexOf("previewPane.Resize += delegate { LayoutDialogPreview(); };") >= 0 &&
      logicCs.IndexOf("picPrev = new PictureBox { BackColor = Color.White, SizeMode = PictureBoxSizeMode.Zoom") >= 0 &&
      logicCs.IndexOf("double fit = Math.Min(availW / pw, availH / ph);") >= 0, "dialog live preview + ratio");

    Check("帮助打印说明与当前排版/DIY/队列功能同步（源码级）",
      mainCs.IndexOf("f.ClientSize = new Size(620, 560);") >= 0 &&
      mainCs.IndexOf("txtHelp.Size = new Size(564, 310);") >= 0 &&
      mainCs.IndexOf("【排版】「排版」页可调纸张/标签尺寸") >= 0 &&
      mainCs.IndexOf("【标签】分「预设标签」与「自由填写」") >= 0 &&
      mainCs.IndexOf("{today} / {today+N}") >= 0 &&
      mainCs.IndexOf("【顺序】新增/编辑预设弹窗里用 ↑↓ 调字段行顺序") >= 0 &&
      mainCs.IndexOf("【打印】先「+ 加入队列」并设置份数") >= 0 &&
      mainCs.IndexOf("DataStore.DataPath") >= 0, "help print guide");

    Console.WriteLine("VERIFY " + (fail == 0 ? "OK" : ("FAILED " + fail)));
    if (fail > 0) Environment.Exit(1);
  }

  // 构造网页版导出格式（{presets:[{id,name,template,item:{...}}]}）写临时文件，走真实 ImportPresets 链路
  // exe 运行时基目录 = tests 的父目录；DLL 反射运行时基目录 = PowerShell 目录，
  // 因此从当前程序集所在目录反推，保证两种运行方式都能读源码。
  private static string ResolveAppDir()
  {
    string dir = System.IO.Path.GetDirectoryName(
      typeof(Verify).Assembly.Location.TrimEnd('\\'));
    string parent = System.IO.Path.GetDirectoryName(dir);
    if (System.IO.File.Exists(System.IO.Path.Combine(dir, "Model.cs"))) return dir;
    if (System.IO.File.Exists(System.IO.Path.Combine(parent, "Model.cs"))) return parent;
    return @"E:\dayin\winforms-app";
  }

  private static string WebFixturePath()
  {
    string p = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "xingyeji-web-export-fixture.json");
    string json = "{\"labels\":[],\"settings\":{},\"presets\":["
      + "{\"id\":\"wx01\",\"name\":\"烤肠\",\"template\":\"prod\",\"item\":{\"name\":\"烤肠\",\"shelfVal\":7,\"shelfUnit\":\"day\",\"storage\":\"冷冻\",\"by\":\"小李\",\"qty\":2}},"
      + "{\"id\":\"wx02\",\"name\":\"烤肠开封\",\"template\":\"open\",\"item\":{\"name\":\"烤肠开封\",\"shelfVal\":3,\"shelfUnit\":\"day\",\"storage\":\"冷藏\",\"qty\":1}},"
      + "{\"id\":\"wx03\",\"name\":\"果酱开封\",\"template\":\"open\",\"item\":{\"name\":\"果酱开封\",\"shelfVal\":2,\"shelfUnit\":\"month\",\"storage\":\"冷藏\",\"qty\":1}}"
      + "],\"lists\":[]}";
    System.IO.File.WriteAllText(p, json, System.Text.Encoding.UTF8);
    return p;
  }

  private static int WebImportOpenCount()
  {
    try
    {
      List<Preset> ps = DataStore.ImportPresets(WebFixturePath());
      int n = 0;
      foreach (Preset p in ps) if (p.t == "open") n++;
      return n;
    }
    catch { return -1; }
  }

  private static bool WebImportShelfOk()
  {
    try
    {
      List<Preset> ps = DataStore.ImportPresets(WebFixturePath());
      Preset prod = null, openM = null;
      foreach (Preset p in ps)
      {
        if (p.name == "烤肠") prod = p;
        if (p.name == "果酱开封") openM = p;
      }
      return prod != null && prod.t == "prod" && prod.shelf == 7 && prod.unit == "day" &&
          prod.storage == "冷冻" && prod.by == "小李" && prod.qty == 2 &&
        openM != null && openM.t == "open" && openM.shelf == 2 && openM.unit == "month" &&
          openM.storage == "冷藏" && openM.qty == 1;
    }
    catch { return false; }
  }

  private static int Count(string s, string sub)
  {
    int n = 0, i = 0;
    while ((i = s.IndexOf(sub, i)) >= 0) { n++; i += sub.Length; }
    return n;
  }
}
