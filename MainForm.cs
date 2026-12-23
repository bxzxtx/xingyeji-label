using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace XingYeJiLabel
{
  public partial class MainForm : Form
  {
    private AppData d;
    private SplitContainer outerSplit, rightSplit, previewSplit;
    private string lastPresetId = "";
    private bool updating = false;

    // 编辑锁：默认锁定，解锁后才能新增/编辑/删除预设与清单；删除一律二次确认
    private bool editLocked = true;
    private List<Control> editGated = new List<Control>();
    private ToolStripMenuItem miUnlock;

    // 左侧
    private TabControl leftTabs;
    private TextBox search;
    // 类型筛选 tab 栏（替代下拉）：0=全部 1=生产 2=开封 3=DIY
    private FlowLayoutPanel typeBar;
    private int typeFilter = 0;
    private ComboBox groupFilter;
    private ListBox lstPresets;
    private FlowLayoutPanel letterBar;
    // 字母条已并入搜索框：单击字母=追加进 search.Text 组合拼音首字母（旧 letterFilter 单字母过滤已废弃）
    private Label lblPresetCount;
    private ListBox lstLists;
    private DataGridView dgvListItems;
    private ListBox lstHistory;

    // 中间
    private DataGridView dgvQueue;
    private Label lblQueueCount;
    private Button btnPrintAll;

    // 右侧预览
    private PictureBox picPreview;
    private Label lblPreviewNote;
    private double previewZoom = 1.0;
    private bool previewAutoFit = true;
    private LabelJob currentJob;

    // 编辑页
    private RadioButton rbModePreset, rbModeFree;
    private Panel panelPreset, panelFree;
    private Panel panelProdFields, panelOpenFields;
    private TextBox txtTitle, txtProdDate, txtShelf, txtBy;
    private Button btnNewPreset;   // 「新增」按钮：二级菜单锚点（弹出 生产/开封/DIY 类型选择）
    private ComboBox txtStorage;   // 储存方式：可编辑下拉，预置常温/冷藏/冷冻/阴凉干燥，清空=留空不打印
    private TextBox txtOpenDate, txtOpenShelf, txtOpenExpiry, txtOrigProd, txtOrigShelf;
    private Label lblExpiry;
    private RadioButton rbClassic, rbDiy;
    private Panel panelClassic, panelDiy;
    private TextBox txtName, txtModel, txtSpec, txtPrice, txtDate, txtNote;
    private CheckBox cbShowModel, cbShowSpec, cbShowNote, cbShowPrice, cbShowDate, cbFreeBorder;
    private TextBox txtDiyTitle;
    private CheckBox chkDiyTitleShow;   // DIY 标题打印开关（标题仍用于列表识别）
    private DataGridView dgvDiy;

    // 排版页
    private ComboBox cmbPaper;
    private NumericUpDown numPaperW, numPaperH, numMarginL, numMarginT;
    private NumericUpDown numLabelW, numLabelH, numGap;
    private NumericUpDown numTitleMm, numRowMm, numRowH, numRowGap, numXScale;
    private NumericUpDown numIndent;
    private NumericUpDown numDotThreshold, numInk;
    private ComboBox cmbFont, cmbOrientation, cmbPrinter, cmbDateSep;
    private ComboBox cmbTitleWeight, cmbRowWeight;
    private CheckBox cbBorder;

    private ToolStripLabel statusText, statusPath;

    public MainForm()
    {
      try { d = DataStore.Load(); }
      catch (Exception ex)
      {
        MessageBox.Show(ex.Message, "读取数据失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        d = AppData.CreateDefault();
      }
      LabelBuilder.FieldOrderProd = d.fieldOrderProd;   // 字段顺序注入打印引擎（空 = 默认序）
      LabelBuilder.FieldOrderOpen = d.fieldOrderOpen;
      Text = "星野集标签打印 · 40×30mm · GDI 矢量文字";
      // 窗口/任务栏图标 = exe 内嵌的 app.ico（/win32icon 编译进资源）
      try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location); }
      catch { }
      StartPosition = FormStartPosition.CenterScreen;
      // 设计尺寸。程序入口已声明 DPI-aware（SetProcessDPIAware），字体按真实 DPI 渲染保持清晰；
      // 这里关闭 WinForms 自动缩放，控件尺寸保持设计像素——125% 下不再把整窗 ×1.25 导致
      // 「什么都放大、可用空间缩水」。贴合屏幕的尺寸在 Load 里按工作区 clamp（见 ApplyWindowFit）。
      MinimumSize = new Size(0, 0);
      Size = new Size(1140, 900);
      Font = new Font("Microsoft YaHei UI", 9F);
      // 关键：AutoScaleMode.None + 进程 DPI-aware。此前用 Dpi+基线 96 在 125% 下整窗 ×1.25，
      // 加上系统位图虚拟化形成两层放大，窗口/文字/间距全变大、一屏只剩几个字。
      // 防裁字改由「字号略降 + 控件留尺寸余量」手动保证（见 ChipFontSize / FitDialogHeight）。
      AutoScaleMode = AutoScaleMode.None;
      KeyPreview = true;
      // Dock=Top 的控件后添加者占据更靠上的位置：先工具条后菜单，保证菜单在最顶、工具条紧随其下
      BuildToolbar();
      BuildMenu();
      BuildBody();
      BuildStatus();
      BindAll();
      ApplyLock();   // 默认锁定编辑，解锁入口在顶部「编辑」菜单
      RefreshPreview();
      Theme.Apply(this);   // 轻量现代主题：全部控件构建完成后统一套用（零依赖、不影响业务逻辑）
      // 分隔条初始位置必须放在 Load（句柄已建、首帧绘制之前）完成。
      // 原实现在 OnShown 里 BeginInvoke 改 3 个 SplitterDistance：窗口先按默认位置显示一次，
      // 再连续重排三次，肉眼就是「翻书式」连闪。Load 阶段完成则首帧即最终布局。
      // 两条 Load handler 并存：ApplySplitterLayout 幂等，均在首帧前完成，不会闪烁。
      Load += delegate { ApplySplitterLayout(); };
      Load += delegate { ApplyWindowFit(); ApplySplitterLayout(); ArrangeEditorRows(false); ArrangeEditorRows(true); };
    }

    // 主窗体尺寸贴合屏幕：设计尺寸 1140×900 在 125%/150% DPI 下会被自动放大到
    // 1425×1125 / 1710×1350，Win7 常见 1366×768 屏幕直接超出高度、宽度也过宽，
    // 三栏比例跟着失衡。这里在句柄创建后按工作区取 90% 上限，最小尺寸也随屏幕收缩。
    private void ApplyWindowFit()
    {
      try
      {
        Rectangle wa = Screen.FromControl(this).WorkingArea;
        // 88% 工作区且物理像素封顶：大屏上不无限变宽，小屏（Win7 1366×768 @125%）不超屏
        int w = Math.Min(ClientSize.Width, Math.Min((wa.Width * 88) / 100, 1280));
        int h = Math.Min(ClientSize.Height, Math.Min((wa.Height * 88) / 100, 860));
        if (w < 900) w = Math.Min(900, wa.Width - 20);
        if (h < 600) h = Math.Min(600, wa.Height - 20);
        ClientSize = new Size(Math.Min(w, wa.Width - 16), Math.Min(h, wa.Height - 16));
        // 最小尺寸不能大于当前工作区，否则 125% 下窗口无法缩小到屏幕内
        int minW = Math.Min(900, ClientSize.Width - 40);
        int minH = Math.Min(600, ClientSize.Height - 40);
        MinimumSize = new Size(Math.Max(640, minW), Math.Max(480, minH));
      }
      catch { }
    }

    // 顶部工具条：打印机放在第一眼就能看见的位置，不再藏进「排版设置」里。
    private void BuildToolbar()
    {
      ToolStrip bar = new ToolStrip();
      bar.Dock = DockStyle.Top;
      bar.GripStyle = ToolStripGripStyle.Hidden;
      bar.RenderMode = ToolStripRenderMode.System;
      bar.Items.Add(new ToolStripLabel("打印机：") { Font = new Font(Font, FontStyle.Bold) });

      cmbPrinter = new WheelCombo { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300 };
      cmbPrinter.Items.Add("（使用系统默认打印机）");
      try
      {
        foreach (string pr in PrinterSettings.InstalledPrinters) cmbPrinter.Items.Add(pr);
      }
      catch (Exception ex)
      {
        // 虚拟机/精简系统常没开 Print Spooler 服务：枚举打印机走 spooler RPC，
        // 服务不在就抛「RPC 服务器不可用」。降级为只留默认选项，程序照常可用，
        // 具体打印错误留给真正打印时再按需提示
        MessageBox.Show("枚举系统打印机失败（打印服务可能未启动）\n" + ex.Message +
          "\n\n仍可使用「系统默认打印机」继续编辑与预览；如需打印请在系统服务里启动 Print Spooler。",
          "打印机列表不可用", MessageBoxButtons.OK, MessageBoxIcon.Information);
      }
      bar.Items.Add(new ToolStripControlHost(cmbPrinter));

      // 纸张方向与打印机放在一起：横向=宽纸（宽>高），纵向=高纸（高>宽）。
      // 切换时直接交换纸宽/纸高，预览、拼版、打印全部随之变化，不引入隐藏状态。
      bar.Items.Add(new ToolStripSeparator());
      bar.Items.Add(new ToolStripLabel("方向：") { Font = new Font(Font, FontStyle.Bold) });
      cmbOrientation = new WheelCombo { DropDownStyle = ComboBoxStyle.DropDownList, Width = 70 };
      cmbOrientation.Items.AddRange(new object[] { "横向", "纵向" });
      bar.Items.Add(new ToolStripControlHost(cmbOrientation));
      Controls.Add(bar);
    }

    private void BuildMenu()
    {
      MenuStrip menu = new MenuStrip();
      ToolStripMenuItem mFile = new ToolStripMenuItem("数据");
      mFile.DropDownItems.Add("导出备份...", null, delegate { ExportData(); });
      mFile.DropDownItems.Add("从备份恢复...", null, delegate { ImportData(); });
      mFile.DropDownItems.Add("导入预设 JSON...", null, delegate { ImportPresets(); });
      mFile.DropDownItems.Add("打开数据目录", null, delegate { OpenDataFolder(); });
      mFile.DropDownItems.Add(new ToolStripSeparator());
      mFile.DropDownItems.Add("退出", null, delegate { Close(); });

      ToolStripMenuItem mPrint = new ToolStripMenuItem("打印");
      mPrint.DropDownItems.Add("打印全部 (Ctrl+P)", null, delegate { PrintAll(); });
      mPrint.DropDownItems.Add("选择打印机打印...", null, delegate { PrintWithDialog(); });
      mPrint.DropDownItems.Add("打印校准页", null, delegate { PrintCalibration(); });
      mPrint.DropDownItems.Add("预览 203dpi 点阵", null, delegate { ShowDotPreview(); });

      ToolStripMenuItem mPreset = new ToolStripMenuItem("预设库");
      mPreset.DropDownItems.Add("新增预设...", null, delegate { NewPreset(); });
      mPreset.DropDownItems.Add("编辑当前预设...", null, delegate { EditPreset(); });
      mPreset.DropDownItems.Add("删除当前预设", null, delegate { DeletePreset(); });
      mPreset.DropDownItems.Add(new ToolStripSeparator());
      mPreset.DropDownItems.Add("导入星野集 JSON...", null, delegate { ImportPresets(); });
      mPreset.DropDownItems.Add("恢复内置 42 个预设", null, delegate { RestoreBuiltin(); });

      // 编辑菜单：解锁后才能编辑/删除（防误删）；删除类操作一律二次确认
      ToolStripMenuItem mEdit = new ToolStripMenuItem("编辑");
      miUnlock = (ToolStripMenuItem)mEdit.DropDownItems.Add("解锁编辑（当前已锁定）", null, delegate
      {
        editLocked = !editLocked;
        ApplyLock();
        Status(editLocked ? "编辑已锁定" : "编辑已解锁：新增/编辑/删除可用，删除有二次确认");
      });
      mEdit.DropDownItems.Add(new ToolStripSeparator());
      mEdit.DropDownItems.Add("编辑当前清单...", null, delegate { EditList(); });
      mEdit.DropDownItems.Add("删除当前清单", null, delegate { DeleteList(); });
      mEdit.DropDownItems.Add(new ToolStripSeparator());
      mEdit.DropDownItems.Add("字段顺序...", null, delegate { ShowFieldOrder(); });

      ToolStripMenuItem mHelp = new ToolStripMenuItem("帮助");
      mHelp.DropDownItems.Add("检查更新...", null, delegate { UpdateCheck.Check(this); });
      mHelp.DropDownItems.Add(new ToolStripSeparator());
      mHelp.DropDownItems.Add("关于 / 打印说明", null, delegate { ShowAbout(); });

      menu.Items.Add(mFile);
      menu.Items.Add(mPrint);
      menu.Items.Add(mEdit);
      menu.Items.Add(mPreset);
      menu.Items.Add(mHelp);
      Controls.Add(menu);
      MainMenuStrip = menu;
    }

    // 关于对话框：品牌信息 + 官网可点击链接 + 打印说明
    private void ShowAbout()
    {
      string ver = UpdateCheck.CurrentVersion();
      using (Form f = new Form())
      {
        f.Text = "关于 星野集标签打印";
        f.FormBorderStyle = FormBorderStyle.FixedDialog;
        f.MaximizeBox = false; f.MinimizeBox = false;
        f.ShowInTaskbar = false;
        f.StartPosition = FormStartPosition.CenterParent;
        f.ClientSize = new Size(540, 430);

        Label lbTitle = new Label();
        lbTitle.Text = "星野集标签打印";
        lbTitle.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Bold);
        lbTitle.AutoSize = true;
        lbTitle.Location = new Point(28, 18);
        f.Controls.Add(lbTitle);

        Label lbSlogan = new Label();
        lbSlogan.Text = "「给我一滴水，润润我的喉。」";
        lbSlogan.ForeColor = Color.Gray;
        lbSlogan.AutoSize = true;
        lbSlogan.Location = new Point(30, 58);
        f.Controls.Add(lbSlogan);

        Label lbVer = new Label();
        lbVer.Text = "版本 " + ver + "  ·  开发者：星野集";
        lbVer.AutoSize = true;
        lbVer.Location = new Point(30, 84);
        f.Controls.Add(lbVer);

        f.Controls.Add(MakeAboutLink("星野集", "https://www.xingyeji.com", 30, 112));
        f.Controls.Add(MakeAboutLink("活到老学到老", "https://www.hdlxdl.com", 30, 136));

        Label lbHelpTitle = new Label();
        lbHelpTitle.Text = "—— 打印说明 ——";
        lbHelpTitle.AutoSize = true;
        lbHelpTitle.Location = new Point(30, 168);
        f.Controls.Add(lbHelpTitle);

        TextBox txtHelp = new TextBox();
        txtHelp.Multiline = true;
        txtHelp.ReadOnly = true;
        txtHelp.BackColor = Color.White;
        txtHelp.ScrollBars = ScrollBars.Vertical;
        txtHelp.Location = new Point(28, 190);
        txtHelp.Size = new Size(484, 186);
        txtHelp.Text =
          "预览与打印共用同一套 GDI 排版引擎，文字以 Windows GDI/TrueType 轮廓交给打印驱动，观感与 WPS 一致。\n\n" +
          "纸张：40 × 30 mm；请在驱动里准备同名纸张，边距 0、缩放 100%。\n\n" +
          "数据只保存在本机：\n" + DataStore.DataPath;
        f.Controls.Add(txtHelp);

        Button btnOk = new Button();
        btnOk.Text = "知道了";
        btnOk.DialogResult = DialogResult.OK;
        btnOk.Size = new Size(96, 30);
        btnOk.Location = new Point(416, 388);
        f.Controls.Add(btnOk);
        f.AcceptButton = btnOk;
        Theme.Apply(f);
        f.ShowDialog(this);
      }
    }

    // 关于页里的可点击链接：整行可点，浏览器打开
    private LinkLabel MakeAboutLink(string name, string url, int x, int y)
    {
      LinkLabel lk = new LinkLabel();
      lk.Text = name + "：" + url;
      lk.AutoSize = true;
      lk.LinkBehavior = LinkBehavior.HoverUnderline;
      lk.Links.Add(0, lk.Text.Length, url);
      lk.Location = new Point(x, y);
      lk.LinkClicked += delegate(object sender, LinkLabelLinkClickedEventArgs e)
      {
        try { System.Diagnostics.Process.Start((string)e.Link.LinkData); }
        catch (Exception ex)
        {
          MessageBox.Show(this, "无法打开浏览器：" + ex.Message + "\n请手动访问：" + url,
            "打开链接", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
      };
      return lk;
    }

    private void BuildBody()
    {
      outerSplit = new SplitContainer();
      outerSplit.Dock = DockStyle.Fill;
      outerSplit.Orientation = Orientation.Vertical;
      outerSplit.SplitterWidth = 6;
      outerSplit.Panel1.Controls.Add(BuildLeft());

      rightSplit = new SplitContainer();
      rightSplit.Dock = DockStyle.Fill;
      rightSplit.Orientation = Orientation.Vertical;
      rightSplit.SplitterWidth = 6;
      rightSplit.Panel1.Controls.Add(BuildMiddle());
      rightSplit.Panel2.Controls.Add(BuildRight());
      outerSplit.Panel2.Controls.Add(rightSplit);

      Controls.Add(outerSplit);
      outerSplit.BringToFront();
    }

    private Control BuildLeft()
    {
      leftTabs = new TabControl();
      leftTabs.Dock = DockStyle.Fill;
      leftTabs.Padding = new Point(12, 5);

      TabPage tabPreset = new TabPage("预设库");
      tabPreset.Padding = new Padding(8);
      TabPage tabList = new TabPage("清单库");
      tabList.Padding = new Padding(8);
      TabPage tabHistory = new TabPage("最近打印");
      tabHistory.Padding = new Padding(8);

      leftTabs.TabPages.Add(tabPreset);
      leftTabs.TabPages.Add(tabList);
      leftTabs.TabPages.Add(tabHistory);

      // ---- 预设库 ----
      search = new TextBox();
      // 装进 searchRow 的内层面板（下面与内嵌「清除筛选」按钮同行）：无边框单行 TextBox
      // 是固定高度（Dock 只能拉宽、高度锁死且顶格摆放 → 光标贴顶），垂直居中由内面板留白完成
      search.Dock = DockStyle.Fill;
      search.BorderStyle = BorderStyle.None;
      search.Margin = new Padding(0);

      // 类型筛选 tab 栏（替代下拉）：全部 / 生产 / 开封 / DIY，点选即切换
      typeBar = new FlowLayoutPanel
      {
        Dock = DockStyle.Top,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        WrapContents = true,
        Margin = new Padding(0),
        Padding = new Padding(0, 0, 0, 4)
      };
      AddTypeChip("全部", 0);
      AddTypeChip("生产", 1);
      AddTypeChip("开封", 2);
      AddTypeChip("DIY", 3);
      UpdateTypeChipStyles();
      search.TextChanged += delegate
      {
        if (!updating) RefreshPresetList();
        UpdateLetterChipStyles();   // 手输或字母条追加的字母都会同步点亮对应字母键
      };

      // 分组筛选：选项按预设库实际分组动态生成（BindGroupFilter）
      groupFilter = new WheelCombo();
      groupFilter.Dock = DockStyle.Top;
      groupFilter.DropDownStyle = ComboBoxStyle.DropDownList;
      groupFilter.BackColor = Color.White;
      groupFilter.Margin = new Padding(0, 0, 0, 6);
      groupFilter.Items.Add("全部分组");
      groupFilter.SelectedIndex = 0;
      groupFilter.SelectedIndexChanged += delegate { if (!updating) RefreshPresetList(); };

      // 字母索引条：点击 A-Z 按名称首字母/拼音首字母过滤，再点同一字母或「全部」取消
      letterBar = new FlowLayoutPanel
      {
        Dock = DockStyle.Top,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        WrapContents = true,
        Margin = new Padding(0),
        Padding = new Padding(0, 0, 0, 2)
      };
      AddLetterChip("全部");
      AddLetterChip("←");   // 撤掉最后追加的一个字母
      for (char c = 'A'; c <= 'Z'; c++) AddLetterChip(c.ToString());
      UpdateLetterChipStyles();

      lstPresets = new ListBox();
      lstPresets.Dock = DockStyle.Fill;
      lstPresets.IntegralHeight = false;
      // 两行卡片式条目：第一行 类型+品名，第二行 常规信息（保质期 / 储存方式 / 默认张数）
      lstPresets.DrawMode = DrawMode.OwnerDrawFixed;
      // 两行卡片需要 42px：此前 34px 第二行「保质期 · 储存方式 · 默认 N 张」被截
      lstPresets.ItemHeight = 42;
      lstPresets.DrawItem += DrawPresetItem;
      lstPresets.DoubleClick += delegate { AddSelectedPresetToQueue(); };
      lstPresets.KeyDown += delegate(object sender, KeyEventArgs e)
      {
        if (e.KeyCode == Keys.Enter) { e.Handled = true; AddSelectedPresetToQueue(); }
      };

      lblPresetCount = new Label();
      lblPresetCount.Dock = DockStyle.Bottom;
      lblPresetCount.Height = 22;
      lblPresetCount.TextAlign = ContentAlignment.MiddleLeft;

      btnNewPreset = MakeBtn("新增", 52, delegate { NewPreset(); });
      Button btnEditPreset = MakeBtn("编辑", 52, delegate { EditPreset(); });
      Button btnGroupMgr = MakeBtn("分组管理", 76, delegate { ManageGroups(); });
      editGated.Add(btnNewPreset);
      editGated.Add(btnEditPreset);
      editGated.Add(btnGroupMgr);
      TableLayoutPanel presetActions = MakeBtnBar(DockStyle.Bottom, 68, 3,
        MakeBtn("+ 加入队列", 86, delegate { AddSelectedPresetToQueue(); }),
        MakeBtn("全部加入", 76, delegate { AddFilteredToQueue(); }),
        btnNewPreset, btnEditPreset, btnGroupMgr);

      // 搜索标题行：仅左侧说明文字（「清除筛选」已移到下面与输入框同一行）
      Panel searchHead = new Panel();
      searchHead.Dock = DockStyle.Top;
      searchHead.Height = 26;
      searchHead.Margin = new Padding(0);
      Label lblSearch = new Label();
      lblSearch.Text = "搜索 / 筛选（双击加入队列）";
      lblSearch.Dock = DockStyle.Fill;
      lblSearch.TextAlign = ContentAlignment.MiddleLeft;
      lblSearch.ForeColor = Color.DimGray;
      searchHead.Controls.Add(lblSearch);

      // 搜索输入行：外层面板画输入框边框并垫白底。无边框单行 TextBox 是固定高度控件
      //（Dock=Fill 只拉宽、高度锁在字体首选值且顶格摆放 → 光标贴顶、剩余露底色），
      // 套一层内面板按字体首选高度算上下留白，输入区垂直居中、整行同白无高度差；
      // 「清除筛选」内嵌居右（Dock=Right 自动与整行同高）：强调色底 + 白字，
      // Tag 非空让 Theme.Apply 跳过通用按钮样式，避免被盖回白底深字
      Panel searchRow = new Panel();
      searchRow.Dock = DockStyle.Top;
      searchRow.Height = 26;
      searchRow.Margin = new Padding(0, 0, 0, 6);
      searchRow.Padding = new Padding(0);
      searchRow.BorderStyle = BorderStyle.FixedSingle;
      searchRow.BackColor = Color.White;
      Panel searchInner = new Panel();
      searchInner.Dock = DockStyle.Fill;
      searchInner.BackColor = Color.White;
      searchInner.Resize += delegate
      {
        // 留白 = (行内高 − 字体首选高) / 2：输入框恰好占满居中区，文字/光标垂直居中
        int pref = search.PreferredHeight;
        int top = Math.Max(0, (searchInner.ClientSize.Height - pref) / 2);
        searchInner.Padding = new Padding(4, top, 2, 0);
      };
      searchRow.Controls.Add(searchInner);
      searchInner.Controls.Add(search);
      Button btnClearFilter = MakeBtn("清除筛选", 76, delegate { ClearPresetFilters(); });
      btnClearFilter.Tag = "embedded";
      btnClearFilter.FlatStyle = FlatStyle.Flat;
      btnClearFilter.FlatAppearance.BorderSize = 0;
      btnClearFilter.BackColor = Theme.Accent;
      btnClearFilter.ForeColor = Color.White;
      btnClearFilter.UseVisualStyleBackColor = false;
      btnClearFilter.Font = new Font("Microsoft YaHei UI", 8.25F);
      btnClearFilter.Dock = DockStyle.Right;
      btnClearFilter.Margin = new Padding(0);
      searchRow.Controls.Add(btnClearFilter);

      Panel p1 = new Panel();
      p1.Dock = DockStyle.Fill;
      p1.Padding = new Padding(0);
      p1.Controls.Add(lstPresets);
      p1.Controls.Add(lblPresetCount);
      p1.Controls.Add(presetActions);
      p1.Controls.Add(typeBar);
      p1.Controls.Add(groupFilter);   // 紧挨分类筛选（停靠为反向添加序，相邻添加即相邻显示）
      p1.Controls.Add(letterBar);
      p1.Controls.Add(searchRow);
      p1.Controls.Add(searchHead);
      tabPreset.Controls.Add(p1);

      // ---- 清单库 ----
      lstLists = new ListBox();
      lstLists.Dock = DockStyle.Top;
      lstLists.Height = 120;
      lstLists.IntegralHeight = false;
      lstLists.SelectedIndexChanged += delegate { RefreshListItems(); };

      dgvListItems = Grid();
      dgvListItems.Dock = DockStyle.Fill;
      dgvListItems.SelectionMode = DataGridViewSelectionMode.CellSelect;
      dgvListItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "On", HeaderText = "选", Width = 34, ReadOnly = true });
      dgvListItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "品名", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, ReadOnly = true });
      dgvListItems.Columns.Add(new DataGridViewTextBoxColumn { Name = "Qty", HeaderText = "份数", Width = 56 });
      dgvListItems.Columns["Qty"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
      dgvListItems.CellClick += delegate(object sender, DataGridViewCellEventArgs e)
      {
        if (e.RowIndex < 0 || e.ColumnIndex != 0) return;
        LabelList l = ActiveList();
        if (l == null || e.RowIndex >= l.items.Count) return;
        l.items[e.RowIndex].on = !l.items[e.RowIndex].on;
        RefreshListItems(); Save();
      };
      dgvListItems.CellValueChanged += delegate(object sender, DataGridViewCellEventArgs e)
      {
        if (updating || e.RowIndex < 0 || e.ColumnIndex != 2) return;
        LabelList l = ActiveList();
        if (l == null || e.RowIndex >= l.items.Count) return;
        int q;
        if (int.TryParse(Convert.ToString(dgvListItems.Rows[e.RowIndex].Cells[2].Value), out q))
          l.items[e.RowIndex].qty = Math.Max(1, Math.Min(99, q));
        Save();
      };

      // 底部整行“加入队列”按钮（只保留这一个：新建/编辑在上方编辑条，删除收进顶部「编辑」菜单防误删）
      Panel listActions = new Panel();
      listActions.Dock = DockStyle.Bottom;
      listActions.Height = 44;
      listActions.Padding = new Padding(0, 4, 4, 4);
      Button btnAddListQueue = new Button
      {
        Text = "加入队列",
        Dock = DockStyle.Fill,
        UseVisualStyleBackColor = true
      };
      btnAddListQueue.Click += delegate { AddListToQueue(); };
      listActions.Controls.Add(btnAddListQueue);

      // 清单编辑条：位于清单列表与标签列表之间（编辑的是“清单”本身，应靠近清单列表）
      Button btnNewList = MakeBtn("新建清单", 126, delegate { NewList(); });
      Button btnEditList = MakeBtn("编辑清单", 126, delegate { EditList(); });
      editGated.Add(btnNewList);
      editGated.Add(btnEditList);
      TableLayoutPanel listEditBar = MakeBtnBar(DockStyle.Top, 40, 2, btnNewList, btnEditList);

      Label lblListHint = new Label();
      lblListHint.Text = "点击“选”列勾选/取消，份数可直接改";
      lblListHint.Dock = DockStyle.Top;
      lblListHint.Height = 20;
      lblListHint.ForeColor = Color.DimGray;

      Panel p2 = new Panel();
      p2.Dock = DockStyle.Fill;
      // Dock=Top 后添加者更靠上 → 自上而下：清单列表 / 编辑条 / 提示 / 标签列表 / 底部操作
      p2.Controls.Add(dgvListItems);
      p2.Controls.Add(lblListHint);
      p2.Controls.Add(listEditBar);
      p2.Controls.Add(lstLists);
      p2.Controls.Add(listActions);
      tabList.Controls.Add(p2);

      // ---- 最近打印 ----
      lstHistory = new ListBox();
      lstHistory.Dock = DockStyle.Fill;
      lstHistory.IntegralHeight = false;
      lstHistory.HorizontalScrollbar = true;
      lstHistory.DoubleClick += delegate { ReloadHistory(); };

      TableLayoutPanel histActions = MakeBtnBar(DockStyle.Bottom, 40, 2,
        MakeBtn("重新载入", 86, delegate { ReloadHistory(); }),
        MakeBtn("清空记录", 86, delegate
        {
          if (d.history.Count == 0) return;
          if (MessageBox.Show("清空最近打印记录？", "确认", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
          { d.history.Clear(); RefreshHistory(); Save(); }
        }));

      Label lblHist = new Label();
      lblHist.Text = "双击记录可重新载入到队列";
      lblHist.Dock = DockStyle.Top;
      lblHist.Height = 20;
      lblHist.ForeColor = Color.DimGray;

      Panel p3 = new Panel();
      p3.Dock = DockStyle.Fill;
      p3.Controls.Add(lstHistory);
      p3.Controls.Add(histActions);
      p3.Controls.Add(lblHist);
      tabHistory.Controls.Add(p3);

      return leftTabs;
    }

    private Control BuildMiddle()
    {
      Panel host = new Panel();
      host.Dock = DockStyle.Fill;
      host.Padding = new Padding(8);

      Label title = new Label();
      title.Text = "打印队列";
      title.Font = new Font(Font, FontStyle.Bold);
      title.Dock = DockStyle.Top;
      title.Height = 26;

      Label hint = new Label();
      hint.Text = "单击名称回到编辑区；份数单击可改，或点 − / + 调节";
      hint.Dock = DockStyle.Top;
      hint.Height = 20;
      hint.ForeColor = Color.DimGray;

      dgvQueue = Grid();
      dgvQueue.Dock = DockStyle.Fill;
      dgvQueue.SelectionMode = DataGridViewSelectionMode.CellSelect;
      // 网格线：浅灰可见分隔，行与行、列与列一眼分清
      dgvQueue.CellBorderStyle = DataGridViewCellBorderStyle.Single;
      dgvQueue.GridColor = Color.Gainsboro;
      dgvQueue.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "标签", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, ReadOnly = true });
      dgvQueue.Columns.Add(new DataGridViewButtonColumn { Name = "Minus", HeaderText = "−", Width = 30, FlatStyle = FlatStyle.Popup });
      dgvQueue.Columns.Add(new DataGridViewTextBoxColumn { Name = "Qty", HeaderText = "份数", Width = 58 });
      dgvQueue.Columns.Add(new DataGridViewButtonColumn { Name = "Plus", HeaderText = "+", Width = 30, FlatStyle = FlatStyle.Popup });
      dgvQueue.Columns.Add(new DataGridViewButtonColumn { Name = "Del", HeaderText = "×", Width = 34, FlatStyle = FlatStyle.Popup });
      // 份数文字居中（− / + 按钮列本身居中）
      dgvQueue.Columns["Qty"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
      // 手输份数：只更新合计与预览，不整表重建（整表重建会闪烁、丢焦点）
      dgvQueue.CellValueChanged += delegate(object sender, DataGridViewCellEventArgs e)
      {
        if (updating || e.RowIndex < 0 || e.ColumnIndex != 2) return;
        if (e.RowIndex >= d.queue.Count) return;
        int q;
        if (int.TryParse(Convert.ToString(dgvQueue.Rows[e.RowIndex].Cells[2].Value), out q))
          d.queue[e.RowIndex].qty = Math.Max(1, Math.Min(99, q));
        Save(); UpdateQueueTotals(); RefreshPreview();
      };
      // 单击名称列在 MouseDown 阶段就载入：早于 EditOnEnter 编辑态，避免第一次单击被吃掉
      dgvQueue.CellMouseDown += delegate(object sender, DataGridViewCellMouseEventArgs e)
      {
        if (e.RowIndex < 0 || e.RowIndex >= d.queue.Count) return;
        if (dgvQueue.Columns[e.ColumnIndex].Name == "Name") LoadQueueItemToEditor(e.RowIndex);
      };
      dgvQueue.CellClick += QueueCellClick;
      dgvQueue.CellDoubleClick += delegate(object sender, DataGridViewCellEventArgs e)
      {
        if (e.RowIndex < 0 || e.RowIndex >= d.queue.Count) return;
        if (dgvQueue.Columns[e.ColumnIndex].Name == "Name") LoadQueueItemToEditor(e.RowIndex);
      };

      lblQueueCount = new Label();
      lblQueueCount.Dock = DockStyle.Bottom;
      lblQueueCount.Height = 24;
      lblQueueCount.TextAlign = ContentAlignment.MiddleLeft;

      Panel actions = new Panel();
      actions.Dock = DockStyle.Bottom;
      actions.Height = 110;
      actions.Padding = new Padding(0, 6, 0, 0);

      btnPrintAll = new Button();
      btnPrintAll.Text = "打印全部";
      btnPrintAll.Dock = DockStyle.Top;
      btnPrintAll.Height = 42;
      btnPrintAll.Font = new Font(Font, FontStyle.Bold);
      btnPrintAll.Click += delegate { PrintAll(); };

      Button btnSel = new Button();
      btnSel.Text = "选择打印机打印...";
      btnSel.Dock = DockStyle.Top;
      btnSel.Height = 30;
      btnSel.Click += delegate { PrintWithDialog(); };

      TableLayoutPanel more = MakeBtnBar(DockStyle.Top, 32, 2,
        MakeBtn("清空队列", 78, delegate
        {
          if (d.queue.Count == 0) return;
          if (MessageBox.Show("清空打印队列？", "确认", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
          { d.queue.Clear(); RefreshQueue(); Save(); }
        }),
        MakeBtn("打印校准页", 92, delegate { PrintCalibration(); }));

      actions.Controls.Add(more);
      actions.Controls.Add(btnSel);
      actions.Controls.Add(btnPrintAll);

      host.Controls.Add(dgvQueue);
      host.Controls.Add(lblQueueCount);
      host.Controls.Add(actions);
      host.Controls.Add(hint);
      host.Controls.Add(title);
      return host;
    }

    private Control BuildRight()
    {
      previewSplit = new SplitContainer();
      previewSplit.Dock = DockStyle.Fill;
      previewSplit.Orientation = Orientation.Horizontal;
      previewSplit.SplitterWidth = 6;

      Panel previewHost = new Panel();
      previewHost.Dock = DockStyle.Fill;
      previewHost.Padding = new Padding(8);

      Label pvTitle = new Label();
      pvTitle.Text = "标签预览";
      pvTitle.Font = new Font(Font, FontStyle.Bold);
      pvTitle.Dock = DockStyle.Top;
      pvTitle.Height = 24;

      Panel previewBox = new Panel();
      previewBox.Dock = DockStyle.Fill;
      previewBox.BorderStyle = BorderStyle.FixedSingle;
      // 深一点的灰底，衬托白纸边界与长宽比例（旧版整片白看不出纸张大小）
      previewBox.BackColor = Color.FromArgb(206, 210, 216);
      previewBox.AutoScroll = true;

      picPreview = new PictureBox();
      // SizeMode=Zoom：整张纸等比缩放填满显示框，永不裁切（Normal 会裁掉超出位图的部分）。
      // 显示框由 LayoutPreviewBox 按纸张真实宽高比计算，缩放只改框大小、不重绘位图。
      picPreview.SizeMode = PictureBoxSizeMode.Zoom;
      picPreview.BackColor = Color.White;
      picPreview.BorderStyle = BorderStyle.FixedSingle;
      picPreview.Location = new Point(12, 12);
      previewBox.Controls.Add(picPreview);
      previewBox.Resize += delegate { LayoutPreviewBox(); };
      previewBox.Tag = "previewBox";

      TableLayoutPanel pvBar = MakeBtnBar(DockStyle.Bottom, 64, 2,
        MakeBtn("缩小", 52, delegate { Zoom(-0.1); }),
        MakeBtn("适应", 52, delegate { ZoomFit(); }),
        MakeBtn("放大", 52, delegate { Zoom(0.1); }),
        MakeBtn("203dpi 点阵预览", 120, delegate { ShowDotPreview(); }));

      lblPreviewNote = new Label();
      lblPreviewNote.Dock = DockStyle.Bottom;
      lblPreviewNote.Height = 22;
      lblPreviewNote.ForeColor = Color.DimGray;
      lblPreviewNote.TextAlign = ContentAlignment.MiddleLeft;

      previewHost.Controls.Add(previewBox);
      previewHost.Controls.Add(pvBar);
      previewHost.Controls.Add(lblPreviewNote);
      previewHost.Controls.Add(pvTitle);

      TabControl tabs = new TabControl();
      tabs.Dock = DockStyle.Fill;
      tabs.Padding = new Point(12, 5);
      tabs.Controls.Add(BuildEditPage());
      tabs.Controls.Add(BuildLayoutPage());

      previewSplit.Panel1.Controls.Add(previewHost);
      previewSplit.Panel2.Controls.Add(tabs);
      return previewSplit;
    }

    private TabPage BuildEditPage()
    {
      TabPage page = new TabPage("编辑标签");
      Panel host = new Panel();
      host.Dock = DockStyle.Fill;
      host.Padding = new Padding(10);

      FlowLayoutPanel modes = new FlowLayoutPanel();
      modes.Dock = DockStyle.Top;
      modes.Height = 30;
      modes.Padding = new Padding(0, 4, 0, 0);
      // 一级模式单选加粗，与二级“版式”区分主次
      rbModePreset = new RadioButton { Text = "预设标签", AutoSize = true, Margin = new Padding(0, 2, 18, 2), Font = new Font("Microsoft YaHei", 9.5f, FontStyle.Bold) };
      rbModeFree = new RadioButton { Text = "自由填写", AutoSize = true, Margin = new Padding(0, 2, 0, 2), Font = new Font("Microsoft YaHei", 9.5f, FontStyle.Bold) };
      rbModePreset.CheckedChanged += delegate
      {
        if (updating) return;
        if (rbModePreset.Checked) { d.mode = "preset"; ApplyMode(); }
      };
      rbModeFree.CheckedChanged += delegate
      {
        if (updating) return;
        if (rbModeFree.Checked) { d.mode = "free"; ApplyMode(); }
      };
      modes.Controls.Add(rbModePreset);
      modes.Controls.Add(rbModeFree);

      // ---- 预设标签 ----
      panelPreset = new Panel();
      panelPreset.Dock = DockStyle.Top;
      panelPreset.AutoSize = true;
      panelPreset.AutoSizeMode = AutoSizeMode.GrowAndShrink;
      panelPreset.Padding = new Padding(0, 2, 0, 6);

      txtTitle = Tb(); txtProdDate = Tb(); txtShelf = Tb(); txtBy = Tb();
      // 储存方式：可编辑下拉，预置常用选项；清空文本即「留空」，标签上不打印该字段
      txtStorage = new WheelCombo();
      txtStorage.Dock = DockStyle.Fill;
      txtStorage.DropDownStyle = ComboBoxStyle.DropDown;
      txtStorage.Margin = new Padding(2);
      txtStorage.Items.AddRange(new object[] { "常温", "冷藏", "冷冻", "阴凉干燥" });
      txtOpenDate = Tb(); txtOpenShelf = Tb(); txtOpenExpiry = Tb(); txtOrigProd = Tb(); txtOrigShelf = Tb();
      lblExpiry = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };

      panelProdFields = new Panel(); panelProdFields.Dock = DockStyle.Top; panelProdFields.AutoSize = true;
      TableLayoutPanel prodTable = OrderTable(6);
      OrderRow(prodTable, 0, "品名 / 标题", txtTitle, "", false);
      OrderRow(prodTable, 1, "生产日期", txtProdDate, "prodDate", false);
      OrderRow(prodTable, 2, "保质期", txtShelf, "shelf", false);
      OrderRow(prodTable, 3, "到期日期（自动）", lblExpiry, "expiry", false);
      // 填写人与储存方式是两行内容：编辑区两行、打印输出也各占一行（不再合并）
      OrderRow(prodTable, 4, "储存方式", txtStorage, "storage", false);
      OrderRow(prodTable, 5, "填写人", txtBy, "by", false);
      CompactFormLabels(prodTable, 150);
      panelProdFields.Controls.Add(prodTable);

      panelOpenFields = new Panel(); panelOpenFields.Dock = DockStyle.Top; panelOpenFields.AutoSize = true;
      TableLayoutPanel openTable = OrderTable(8);
      OrderRow(openTable, 0, "品名 / 标题", MakeTitleMirror(), "", true);
      OrderRow(openTable, 1, "开封日期", txtOpenDate, "openDate", true);
      OrderRow(openTable, 2, "开封保质期", txtOpenShelf, "openShelf", true);
      OrderRow(openTable, 3, "开封到期日期（自动）", txtOpenExpiry, "openExpiry", true);
      OrderRow(openTable, 4, "原始生产日期", txtOrigProd, "origProdDate", true);
      OrderRow(openTable, 5, "原始保质期", txtOrigShelf, "origShelf", true);
      OrderRow(openTable, 6, "填写人", MakeByMirror(), "by", true);
      OrderRow(openTable, 7, "储存方式", MakeStorageMirror(), "storage", true);
      CompactFormLabels(openTable, 150);
      panelOpenFields.Controls.Add(openTable);

      Label hint = new Label();
      hint.Text = "提示：点左侧预设即可填入；加入队列默认 1 份，份数在打印队列里直接修改。";
      hint.Dock = DockStyle.Top;
      hint.Height = 20;
      hint.ForeColor = Color.DimGray;

      Panel presetStack = new Panel();
      presetStack.Dock = DockStyle.Top;
      presetStack.AutoSize = true;
      presetStack.AutoSizeMode = AutoSizeMode.GrowAndShrink;
      presetStack.Controls.Add(panelOpenFields);
      presetStack.Controls.Add(panelProdFields);
      presetStack.Controls.Add(hint);

      panelPreset.Controls.Add(presetStack);
      // 这 4 个字段已在 WireEditorChanges 的 editFields 里注册过 SyncMirrors，
      // 此处不再重复注册（原来每敲一个字符会跑两次镜像同步 + 两次全树 Find）。
      txtProdDate.TextChanged += delegate { RecalcExpiry(); };
      txtShelf.TextChanged += delegate { RecalcExpiry(); };
      txtOpenDate.TextChanged += delegate { RecalcOpenExpiry(); };
      txtOpenShelf.TextChanged += delegate { RecalcOpenExpiry(); };

      // ---- 自由填写 ----
      panelFree = new Panel();
      panelFree.Dock = DockStyle.Top;
      panelFree.AutoSize = true;
      panelFree.AutoSizeMode = AutoSizeMode.GrowAndShrink;
      panelFree.Padding = new Padding(0, 2, 0, 6);

      FlowLayoutPanel fmode = new FlowLayoutPanel();
      fmode.Dock = DockStyle.Top;
      fmode.Height = 30;
      fmode.Padding = new Padding(14, 4, 0, 0);
      // 二级“版式”单选：灰前缀 + 小字号 + 缩进，与一级模式区分主次
      fmode.Controls.Add(new Label { Text = "版式：", AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(0, 6, 2, 0) });
      rbClassic = new RadioButton { Text = "经典字段", AutoSize = true, Font = new Font("Microsoft YaHei", 8.5f), Margin = new Padding(0, 3, 14, 2) };
      rbDiy = new RadioButton { Text = "DIY 自定义行", AutoSize = true, Font = new Font("Microsoft YaHei", 8.5f), Margin = new Padding(0, 3, 0, 2) };
      rbClassic.CheckedChanged += delegate { if (!updating && rbClassic.Checked) { d.draft.freeLayout = "classic"; ApplyFreeLayout(); } };
      rbDiy.CheckedChanged += delegate { if (!updating && rbDiy.Checked) { d.draft.freeLayout = "diy"; ApplyFreeLayout(); } };
      fmode.Controls.Add(rbClassic);
      fmode.Controls.Add(rbDiy);

      panelClassic = new Panel();
      panelClassic.Dock = DockStyle.Top;
      panelClassic.AutoSize = true;
      txtName = Tb(); txtModel = Tb(); txtSpec = Tb(); txtPrice = Tb(); txtDate = Tb(); txtNote = Tb();
      cbShowModel = Cb("显示"); cbShowSpec = Cb("显示"); cbShowNote = Cb("显示");
      cbShowPrice = Cb("显示"); cbShowDate = Cb("显示"); cbFreeBorder = Cb("显示标签边框");
      TableLayoutPanel t2 = Table(7);
      Row(t2, 0, "品名", txtName);
      Row(t2, 1, "型号", Pair(txtModel, cbShowModel));
      Row(t2, 2, "规格", Pair(txtSpec, cbShowSpec));
      Row(t2, 3, "价格", Pair(txtPrice, cbShowPrice));
      Row(t2, 4, "日期", Pair(txtDate, cbShowDate));
      Row(t2, 5, "备注", Pair(txtNote, cbShowNote));
      Row(t2, 6, "边框", cbFreeBorder);
      CompactFormLabels(t2, 90);
      panelClassic.Controls.Add(t2);

      panelDiy = new Panel();
      panelDiy.Dock = DockStyle.Top;
      panelDiy.Height = 260;
      // DIY 标题行：标题仍用于预设列表识别，「印」= 打印时是否显示标题（默认开 = 旧行为）
      FlowLayoutPanel diyTitleRow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0), Padding = new Padding(0, 2, 0, 2) };
      Label diyTitleLbl = new Label { Text = "DIY 标题", AutoSize = true, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(1, 5, 4, 0) };
      txtDiyTitle = Tb(); txtDiyTitle.Width = 180; txtDiyTitle.Margin = new Padding(1, 3, 6, 0);
      chkDiyTitleShow = new CheckBox { Text = "打印标题", AutoSize = true, Margin = new Padding(1, 5, 0, 0), Checked = true };
      chkDiyTitleShow.CheckedChanged += delegate { if (!updating) { CollectEditor(); RefreshPreview(); Save(); } };
      diyTitleRow.Controls.Add(diyTitleLbl);
      diyTitleRow.Controls.Add(txtDiyTitle);
      diyTitleRow.Controls.Add(chkDiyTitleShow);
      dgvDiy = Grid();
      dgvDiy.Dock = DockStyle.Fill;
      dgvDiy.SelectionMode = DataGridViewSelectionMode.CellSelect;
      // 类型下拉显示中文、存储仍用 row/para（数据格式与引擎不变）；
      // FlatStyle 必须 Popup：Flat 在启用视觉样式时单元格与下拉列表会渲染成黑块（用户实测截图复现）
      DataTable kindTbl = new DataTable();
      kindTbl.Columns.Add("cn", typeof(string));
      kindTbl.Columns.Add("val", typeof(string));
      kindTbl.Rows.Add("行", "row");
      kindTbl.Rows.Add("段落", "para");
      dgvDiy.Columns.Add(new DataGridViewComboBoxColumn { Name = "Kind", HeaderText = "类型", Width = 62, DataSource = kindTbl, DisplayMember = "cn", ValueMember = "val", FlatStyle = FlatStyle.Popup });
      // 类型下拉弹出列表自绘：DataGridViewComboBox 的 Popup/Flat 弹出列表在 Win7 上
      // 未悬停项会被渲染成黑块（用户实测：鼠标一移出就全黑、「行」字不可见）。接管编辑控件
      // 的 DrawItem：常规项白底深字、悬停/选中项 Highlight 蓝底白字，主题内自绘可控。
      dgvDiy.EditingControlShowing += delegate(object sender, DataGridViewEditingControlShowingEventArgs e)
      {
        ComboBox cb = e.Control as ComboBox;
        if (cb == null) return;
        cb.DrawMode = DrawMode.OwnerDrawFixed;
        cb.DrawItem -= DrawKindComboItem;   // 每次进入编辑都会触发本事件，防重复挂接
        cb.DrawItem += DrawKindComboItem;
      };
      dgvDiy.Columns.Add(new DataGridViewTextBoxColumn { Name = "Label", HeaderText = "字段名", Width = 72 });
      dgvDiy.Columns.Add(new DataGridViewTextBoxColumn { Name = "Value", HeaderText = "内容（可含 {today} 日期代号）", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
      dgvDiy.Columns.Add(new DataGridViewTextBoxColumn { Name = "Right", HeaderText = "行尾", Width = 44 });
      dgvDiy.Columns.Add(new DiySpinnerColumn { Name = "Mm", HeaderText = "字号", Width = 46 });
      dgvDiy.Columns.Add(new DataGridViewComboBoxColumn { Name = "Align", HeaderText = "对齐", Width = 50, DataSource = AlignTable(), DisplayMember = "cn", ValueMember = "val", FlatStyle = FlatStyle.Popup });
      dgvDiy.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Bold", HeaderText = "粗", Width = 26 });
      dgvDiy.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Show", HeaderText = "印", Width = 26 });
      dgvDiy.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "id", Visible = false });
      // 「＋」按钮列：往该条目内容末尾插入日期代号（{today}/{today+N}），打印时解析成实际日期
      DataGridViewButtonColumn cDiyPlus = new DataGridViewButtonColumn { Name = "DiyPlus", HeaderText = "＋", Text = "＋", UseColumnTextForButtonValue = true, Width = 26, FlatStyle = FlatStyle.Popup };
      // 行尾 ↑↓ 按钮：每条 DIY 条目可直接调整顺序（此前只能靠底部「上移/下移」先选中再点）
      DataGridViewButtonColumn cDiyUp = new DataGridViewButtonColumn { Name = "DiyUp", HeaderText = "↑", Text = "↑", UseColumnTextForButtonValue = true, Width = 24, FlatStyle = FlatStyle.Popup };
      DataGridViewButtonColumn cDiyDown = new DataGridViewButtonColumn { Name = "DiyDown", HeaderText = "↓", Text = "↓", UseColumnTextForButtonValue = true, Width = 24, FlatStyle = FlatStyle.Popup };
      dgvDiy.Columns.Add(cDiyPlus);
      dgvDiy.Columns.Add(cDiyUp);
      dgvDiy.Columns.Add(cDiyDown);
      dgvDiy.CellValueChanged += delegate(object sender, DataGridViewCellEventArgs e)
      {
        if (updating) return;
        CollectDiy(); RefreshPreview(); Save();
      };
      dgvDiy.CellClick += delegate(object sender, DataGridViewCellEventArgs e)
      {
        if (e.RowIndex < 0 || e.ColumnIndex < 0 || updating) return;
        string cn = dgvDiy.Columns[e.ColumnIndex].Name;
        if (cn == "DiyUp" && e.RowIndex > 0) MoveDiyAt(e.RowIndex, -1);
        else if (cn == "DiyDown" && e.RowIndex < dgvDiy.Rows.Count - 1) MoveDiyAt(e.RowIndex, 1);
        else if (cn == "DiyPlus") InsertDiyTokenMenu(dgvDiy, e.RowIndex);
      };
      // 添加条目改为按类型选：行（键值对）/ 段落 / 日期·今天 / 日期·N天后
      //（日期条目值存 {today}/{today+N} 代号，打印时解析为实际日期）
      ContextMenuStrip diyAddMenu = new ContextMenuStrip();
      diyAddMenu.Items.Add("行（字段名：值）", null, delegate { AddDiyRow(false); });
      diyAddMenu.Items.Add("段落（整行文字）", null, delegate { AddDiyRow(true); });
      diyAddMenu.Items.Add(new ToolStripSeparator());
      diyAddMenu.Items.Add("日期 · 今天", null, delegate { AddDiyTokenRow("今天：", "{today}"); });
      diyAddMenu.Items.Add("日期 · 7天后", null, delegate { AddDiyTokenRow("到期：", "{today+7}"); });
      Button btnAddDiy = MakeBtn("＋ 添加 ▾", 66, null);
      btnAddDiy.Click += delegate { diyAddMenu.Show(btnAddDiy, new Point(0, btnAddDiy.Height + 2)); };
      TableLayoutPanel diyBar = MakeBtnBar(DockStyle.Bottom, 64, 3,
        btnAddDiy,
        MakeBtn("上移", 44, delegate { MoveDiy(-1); }),
        MakeBtn("下移", 44, delegate { MoveDiy(1); }),
        MakeBtn("删除", 44, delegate { DeleteDiy(); }),
        MakeBtn("示例", 44, delegate { FillDiySample(); }));
      panelDiy.Controls.Add(dgvDiy);
      panelDiy.Controls.Add(diyBar);
      panelDiy.Controls.Add(diyTitleRow);

      panelFree.Controls.Add(panelDiy);
      panelFree.Controls.Add(panelClassic);
      panelFree.Controls.Add(fmode);

      // 份数行已移除：加入队列固定 1 份，份数在打印队列里直接修改（−/+ 或手输）。
      // 三个操作按钮等宽表格布局撑满（原 FlowLayoutPanel WrapContents=false，
      // 窄栏里右侧「删除预设」被裁成「删除预」）。
      TableLayoutPanel qtyPanel = new TableLayoutPanel();
      qtyPanel.Dock = DockStyle.Fill;
      qtyPanel.ColumnCount = 3;
      qtyPanel.RowCount = 1;
      qtyPanel.Margin = Padding.Empty;
      qtyPanel.Padding = Padding.Empty;
      qtyPanel.ColumnStyles.Clear();
      for (int qc = 0; qc < 3; qc++) qtyPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / 3));
      qtyPanel.RowStyles.Clear();
      qtyPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
      Button btnAddQ = MakeBtn("+ 加入队列", 92, delegate { AddCurrentToQueue(); });
      Button btnEditPreset2 = MakeBtn("编辑预设", 76, delegate { EditPreset(); });
      Button btnDelPreset2 = MakeBtn("删除预设", 76, delegate { DeletePreset(); });
      editGated.Add(btnEditPreset2);
      editGated.Add(btnDelPreset2);
      qtyPanel.Controls.Add(btnAddQ, 0, 0);
      qtyPanel.Controls.Add(btnEditPreset2, 1, 0);
      qtyPanel.Controls.Add(btnDelPreset2, 2, 0);
      foreach (Control qc2 in qtyPanel.Controls)
      {
        Button qb = qc2 as Button;
        if (qb != null) { qb.Dock = DockStyle.Fill; qb.Margin = new Padding(2, 2, 2, 2); }
      }

      // 固定底部操作条：38px 单行紧凑布局（原 48px + 双重 Padding 造成顶部一大段空白，
      // 挤压编辑区可用高度；现在标签/输入框/三按钮同一水平线、同高对齐）
      Panel bottomBar = new Panel();
      bottomBar.Dock = DockStyle.Bottom;
      bottomBar.Height = 38;
      bottomBar.Padding = Padding.Empty;
      bottomBar.Controls.Add(qtyPanel);

      // 内容区（可滚动）
      Panel content = new Panel();
      content.Dock = DockStyle.Fill;
      content.AutoScroll = true;
      content.Padding = new Padding(0);

      // 用 TableLayoutPanel 保证宽度撑满，并在滚动容器中正确计算高度
      TableLayoutPanel stack = new TableLayoutPanel();
      stack.Dock = DockStyle.Top;
      stack.AutoSize = true;
      stack.AutoSizeMode = AutoSizeMode.GrowAndShrink;
      stack.ColumnCount = 1;
      stack.RowCount = 3;
      stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
      stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
      stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
      stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));

      modes.Dock = DockStyle.Fill;
      modes.Margin = new Padding(0);
      panelPreset.Dock = DockStyle.Fill;
      panelPreset.Margin = new Padding(0);
      panelFree.Dock = DockStyle.Fill;
      panelFree.Margin = new Padding(0);

      stack.Controls.Add(modes, 0, 0);
      stack.Controls.Add(panelPreset, 0, 1);
      stack.Controls.Add(panelFree, 0, 2);

      content.Controls.Add(stack);
      EventHandler fixWidth = delegate
      {
        int w = content.ClientSize.Width;
        if (content.VerticalScroll.Visible) w -= SystemInformation.VerticalScrollBarWidth;
        // 宽度未变时不重复赋值：content.Layout → stack.Width → 再次 Layout 会形成布局回环，
        // 是切换模式时经典字段多次重绘叠影的诱因之一
        if (w > 40 && stack.Width != w)
        {
          stack.SuspendLayout();
          stack.Width = w;
          stack.ResumeLayout(false);
        }
      };
      content.Resize += fixWidth;
      content.Layout += delegate(object sender, LayoutEventArgs e) { fixWidth(sender, e); };

      // Dock 顺序：先 Bottom 再 Fill（Fill 最后加，但要让 Bottom 先占位）
      host.Controls.Add(content);
      host.Controls.Add(bottomBar);
      bottomBar.BringToFront();

      page.Controls.Add(host);
      return page;
    }

    // 开封标签的品名/填写人/储存方式：此前是只读镜像（ReadOnly=true），导致开封标签
    // 「只能改日期、不能改品名储存方式」。改为可编辑输入框，通过 editFields 与主字段双向同步。
    private Control MakeTitleMirror()
    {
      TextBox t = new TextBox();
      t.Dock = DockStyle.Fill;
      t.Margin = new Padding(2);
      t.Name = "txtTitleMirror";
      return t;
    }

    private Control MakeByMirror()
    {
      // 开封标签「填写人」镜像框（独立一行，编辑主字段时双向同步）
      return new TextBox { Dock = DockStyle.Fill, Margin = new Padding(2), Name = "txtByMirror" };
    }

    private Control MakeStorageMirror()
    {
      // 开封标签的储存方式也能下拉选择（此前是纯 TextBox，只能手打），与生产标签一致
      WheelCombo a = new WheelCombo { Dock = DockStyle.Fill, Margin = new Padding(2), Name = "txtStorageMirror", DropDownStyle = ComboBoxStyle.DropDown };
      a.Items.AddRange(new object[] { "常温", "冷藏", "冷冻", "阴凉干燥" });
      return a;
    }

    private void FillDiySample()
    {
      d.draft.diyRows.Clear();
      d.draft.diyRows.Add(new DiyRow { label = "品名", value = "法棍半成品" });
      d.draft.diyRows.Add(new DiyRow { label = "生产日期", value = DateUtil.Today() });
      d.draft.diyRows.Add(new DiyRow { label = "保质期", value = "7 天" });
      d.draft.diyRows.Add(new DiyRow { label = "储存方式", value = "冷冻", bold = true });
      d.draft.diyRows.Add(new DiyRow { kind = "para", label = "储存说明", value = "开封后请尽快食用，未用完请密封冷藏，避免串味。" });
      RefreshDiyGrid(); RefreshPreview(); Save();
    }

    private TabPage BuildLayoutPage()
    {
      TabPage page = new TabPage("排版设置");
      Panel host = new Panel();
      host.Dock = DockStyle.Fill;
      host.AutoScroll = true;
      host.Padding = new Padding(10);

      cmbPaper = new WheelCombo { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
      foreach (PaperPreset pp in PaperCatalog.All) cmbPaper.Items.Add(pp.label);
      numPaperW = Num(10, 420, 40, 1);
      numPaperH = Num(10, 420, 30, 1);
      numMarginL = Num(-20, 50, 0, 1);
      numMarginT = Num(-20, 50, 0, 1);
      numLabelW = Num(10, 300, 40, 1);
      numLabelH = Num(10, 300, 30, 1);
      numGap = Num(0, 30, 0, 1);
      numTitleMm = Num(1, 12, 3.1, 1);
      numRowMm = Num(1, 12, 2.7, 1);
      numRowH = Num(1.5, 15, 4.2, 1);
      numRowGap = Num(0, 10, 0, 1);
      numXScale = Num(50, 150, 100, 0);
      cmbTitleWeight = new WheelCombo { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
      cmbRowWeight = new WheelCombo { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
      // GDI/TrueType 实际只有常规(Regular)与粗体(Bold)两态，>=600 判为粗体。
      // 下拉提供熟悉的字体权重档位供选择，300/400/500 均为常规，600+ 为粗体。
      object[] weights = new object[] { "300（细）", "400（常规）", "500（中等）", "600（半粗）", "700（粗体）", "800（特粗）", "900（黑体）" };
      cmbTitleWeight.Items.AddRange(weights);
      cmbRowWeight.Items.AddRange(weights);
      numIndent = Num(0, 20, 0, 1);
      numDotThreshold = Num(0, 100, 42, 0);
      numInk = Num(0, 0.5, 0.06, 2);

      cmbFont = new WheelCombo { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
      cmbFont.Items.AddRange(new object[] { "宋体", "华文中宋", "思源宋体 Heavy", "黑体", "微软雅黑", "SimSun" });
      // 方向（横向/纵向）已移到顶部工具条与打印机并排，排版页不再放置
      cbBorder = Cb("显示标签边框");
      cmbDateSep = new WheelCombo { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
      cmbDateSep.Items.AddRange(new object[] { "点（.）", "横线（-）", "斜线（/）", "年月日" });

      // 恢复默认按钮：撑满右控件列（原 FlowLayoutPanel 固定 90px 宽，窄列里被裁/贴边）
      Button btnRestore = MakeBtn("恢复默认", 90, delegate
      {
        if (MessageBox.Show("恢复全部排版默认值？", "确认", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
        {
          // 不能在这里 ReadLayoutUI()：那会把 UI 上的旧值读回，刚 Reset 的默认值立刻被覆盖。
          // Reset 后直接 BindLayout() 把默认值刷进控件即可。
          d.layout.Reset(); BindLayout(); RefreshPreview(); Save();
        }
      });
      btnRestore.Dock = DockStyle.Fill;
      btnRestore.Margin = new Padding(2);
      TableLayoutPanel actions = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 1, Margin = new Padding(0) };
      actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
      actions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
      actions.Controls.Add(btnRestore, 0, 0);

      // 两列参数：纸张预设/字体各占一整行（下拉长文案不挤压右侧），行内控件垂直居中
      TableLayoutPanel t = Table2(13);
      Row2(t, 0, "纸张预设", cmbPaper, null, null);
      t.SetColumnSpan(cmbPaper, 3);
      Row2(t, 1, "纸宽 (mm)", numPaperW, "纸高 (mm)", numPaperH);
      Row2(t, 2, "左边距 (mm)", numMarginL, "上边距 (mm)", numMarginT);
      Row2(t, 3, "标签宽 (mm)", numLabelW, "标签高 (mm)", numLabelH);
      Row2(t, 4, "标签间距 (mm)", numGap, "横向压缩 (%)", numXScale);
      Row2(t, 5, "字体", cmbFont, null, null);
      t.SetColumnSpan(cmbFont, 3);
      Row2(t, 6, "标题字号 (mm)", numTitleMm, "正文字号 (mm)", numRowMm);
      Row2(t, 7, "条目行高 (mm)", numRowH, "条目行间距 (mm)", numRowGap);
      Row2(t, 8, "标题粗细", cmbTitleWeight, "条目粗细", cmbRowWeight);
      Row2(t, 9, "条目缩进 (mm)", numIndent, "点阵阈值 (%)", numDotThreshold);
      Row2(t, 10, "墨迹宽度 (mm)", numInk, "边框", cbBorder);
      Row2(t, 11, "日期分隔符", cmbDateSep, "操作", actions);
      // 说明整行跨 4 列，文字紧跟“说明：”前缀，不再被标签列拉出大段空白
      Label layoutHint = new Label { Text = "说明：改动立即保存并刷新预览；打印机在顶部工具条。", Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.DimGray, Margin = new Padding(2) };
      t.Controls.Add(layoutHint, 0, 12);
      t.SetColumnSpan(layoutHint, 4);

      NumericUpDown[] nums = new NumericUpDown[] { numPaperW, numPaperH, numMarginL, numMarginT,
        numGap, numTitleMm, numRowMm, numRowH, numRowGap, numXScale, numIndent, numDotThreshold, numInk };
      foreach (NumericUpDown n in nums)
      {
        n.ValueChanged += delegate { ReadLayoutUI(); RefreshPreview(); Save(); };
      }
      // 标签尺寸与纸张尺寸互相协调：改标签自动扩纸，改纸自动缩标签，避免标签超出纸面
      numLabelW.ValueChanged += delegate { ReadLayoutUI(true); RefreshPreview(); Save(); };
      numLabelH.ValueChanged += delegate { ReadLayoutUI(true); RefreshPreview(); Save(); };
      cmbPaper.SelectedIndexChanged += delegate { ApplyPaperPreset(); };
      // DropDownList 下拉切换选择不触发 TextChanged（.NET 已知怪癖），字体换了预览不刷新；
      // 与其它下拉一致挂 SelectedIndexChanged，TextChanged 保留兜底程序化赋值路径（幂等，重复触发无害）
      cmbFont.SelectedIndexChanged += delegate { ReadLayoutUI(); RefreshPreview(); Save(); };
      cmbFont.TextChanged += delegate { ReadLayoutUI(); RefreshPreview(); Save(); };
      // 方向切换：横向=宽纸、纵向=高纸，直接交换纸宽/纸高（不引入隐藏状态）
      cmbOrientation.SelectedIndexChanged += delegate
      {
        if (updating || cmbOrientation.SelectedIndex < 0) return;
        double w = (double)numPaperW.Value, h = (double)numPaperH.Value;
        bool wantWide = cmbOrientation.SelectedIndex == 0;
        if ((wantWide && w < h) || (!wantWide && w > h))
        {
          double tmp = w; w = h; h = tmp;
          numPaperW.Value = Clamp(w, numPaperW);
          numPaperH.Value = Clamp(h, numPaperH);
        }
        ReadLayoutUI(); RefreshPreview(); Save();
      };
      cmbPrinter.SelectedIndexChanged += delegate { ReadLayoutUI(); RefreshPreview(); Save(); };
      cmbTitleWeight.SelectedIndexChanged += delegate { ReadLayoutUI(); RefreshPreview(); Save(); };
      cmbRowWeight.SelectedIndexChanged += delegate { ReadLayoutUI(); RefreshPreview(); Save(); };
      cbBorder.CheckedChanged += delegate { ReadLayoutUI(); RefreshPreview(); Save(); };
      cmbDateSep.SelectedIndexChanged += delegate { ReadLayoutUI(); RefreshPreview(); Save(); };

      host.Controls.Add(t);
      page.Controls.Add(host);
      return page;
    }

    private void BuildStatus()
    {
      StatusStrip st = new StatusStrip();
      statusText = new ToolStripLabel("就绪");
      statusPath = new ToolStripLabel("数据：" + DataStore.DataPath);
      statusPath.Alignment = ToolStripItemAlignment.Right;
      st.Items.Add(statusText);
      st.Items.Add(new ToolStripStatusLabelSpring());
      st.Items.Add(statusPath);
      Controls.Add(st);
    }

    private sealed class ToolStripStatusLabelSpring : ToolStripStatusLabel
    {
      public ToolStripStatusLabelSpring() { Spring = true; }
    }

    private static Button MakeBtn(string text, int width, EventHandler click)
    {
      Button b = new Button();
      b.Text = text;
      // DPI-aware 后字体按真实 DPI 渲染：125% 下 9pt 中文字约 15px/个，
      // 硬编码宽度（76/86/92px）扣掉边框内边距装不下 4 个中文字 → 文字被截。
      // 按实测字体宽度补足（只增不减），保证任何 DPI 下文字完整显示。
      int need;
      using (Font f = new Font("Microsoft YaHei UI", 9F))
        need = TextRenderer.MeasureText(text, f).Width + 18;
      b.Width = Math.Max(width, need);
      b.Height = 30;   // 28→30，给 15px 字体留上下余量
      b.Margin = new Padding(0, 0, 6, 4);
      b.Click += click;
      return b;
    }

    // 整齐按钮栏：TableLayoutPanel 均分列宽，按钮 Dock=Fill 撑满单元格。
    // 替代 FlowLayoutPanel 的自动换行/裁切：窄栏里按钮按 cols 分行、等宽铺满，
    // 不裁字、不参差换行。cols=每行按钮列数，按钮多时自动折成多行。
    private static TableLayoutPanel MakeBtnBar(DockStyle dock, int height, int cols, params Button[] bs)
    {
      TableLayoutPanel t = new TableLayoutPanel();
      t.Dock = dock;
      t.Height = height;
      t.ColumnCount = cols;
      t.RowCount = (bs.Length + cols - 1) / cols;
      t.Margin = Padding.Empty;
      t.Padding = new Padding(0, 2, 0, 2);
      t.RowStyles.Clear();
      for (int r = 0; r < t.RowCount; r++)
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100F / t.RowCount));
      t.ColumnStyles.Clear();
      for (int c = 0; c < cols; c++)
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / cols));
      for (int i = 0; i < bs.Length; i++)
      {
        bs[i].Dock = DockStyle.Fill;
        bs[i].Margin = new Padding(2, 2, 2, 2);
        t.Controls.Add(bs[i], i % cols, i / cols);
      }
      return t;
    }

    private static DataGridView Grid()
    {
      DataGridView g = new DataGridView();
      g.AllowUserToAddRows = false;
      g.AllowUserToDeleteRows = false;
      g.AutoGenerateColumns = false;
      g.RowHeadersVisible = false;
      g.BackgroundColor = Color.White;
      g.BorderStyle = BorderStyle.FixedSingle;
      // 单击单元格即进入编辑（默认要双击/先选中再输入，改份数很别扭）
      g.EditMode = DataGridViewEditMode.EditOnEnter;
      g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
      g.MultiSelect = false;
      g.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
      g.CurrentCellDirtyStateChanged += delegate
      {
        if (g.IsCurrentCellDirty) g.CommitEdit(DataGridViewDataErrorContexts.Commit);
      };
      return g;
    }

    private static TextBox Tb() { return new TextBox { Dock = DockStyle.Fill, Margin = new Padding(2) }; }

    // DIY「类型」下拉弹出项自绘（配合 EditingControlShowing 挂接）：
    // 常规项白底深字（Popup 弹出列表默认把未悬停项画成黑块），悬停/选中项系统 Highlight 蓝底白字
    private static void DrawKindComboItem(object s, DrawItemEventArgs e)
    {
      ComboBox cb = (ComboBox)s;
      if (e.Index < 0) return;
      bool sel = (e.State & DrawItemState.Selected) != DrawItemState.None;
      using (SolidBrush bg = new SolidBrush(sel ? SystemColors.Highlight : Color.White))
        e.Graphics.FillRectangle(bg, e.Bounds);
      string text = cb.GetItemText(cb.Items[e.Index]);
      using (SolidBrush fg = new SolidBrush(sel ? Color.White : Theme.Text))
        e.Graphics.DrawString(text, e.Font, fg, e.Bounds.X + 2, e.Bounds.Y + 1);
    }
    // AutoSize + Dock=Fill 会互相打架：AutoSize 按文字理想宽度算、Dock 又拉伸，
    // 窄列里 CheckBox 文字被裁（截图「显示标签边框」→「显示标」）。
    // 去掉 AutoSize，纯 Fill + 左对齐，文字随列宽完整显示。
    private static CheckBox Cb(string text) { return new CheckBox { Text = text, AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(4, 0, 2, 2) }; }

    private static NumericUpDown Num(double min, double max, double val, int dec)
    {
      NumericUpDown n = new WheelNumeric();
      n.Minimum = (decimal)min; n.Maximum = (decimal)max; n.Value = (decimal)val;
      n.DecimalPlaces = dec;
      n.Increment = dec >= 2 ? 0.01m : (dec == 1 ? 0.1m : 1m);
      n.Dock = DockStyle.Fill;
      n.Margin = new Padding(2);
      return n;
    }

    private static TableLayoutPanel Table(int rows)
    {
      TableLayoutPanel t = new TableLayoutPanel();
      t.Dock = DockStyle.Top;
      t.ColumnCount = 2;
      t.RowCount = rows;
      t.AutoSize = true;
      t.AutoSizeMode = AutoSizeMode.GrowAndShrink;
      t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));   // 初值，随后 CompactFormLabels 按实测主标题收紧
      t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
      for (int i = 0; i < rows; i++) t.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
      return t;
    }

    private static void Row(TableLayoutPanel t, int idx, string label, Control c)
    {
      FormLabel l = new FormLabel { Text = label, Dock = DockStyle.Fill, Padding = new Padding(0, 0, 6, 0) };
      l.FullText = label;
      t.Controls.Add(l, 0, idx);
      c.Margin = new Padding(2);
      t.Controls.Add(c, 1, idx);
    }

    // 表单标签紧凑左对齐：列宽按最长「主标题」实测（去掉（自动）等说明），
    // 与输入框保持紧凑距离；超长标题换行后按字体实测增高所在行，两行与表单垂直居中对齐。
    private static void CompactFormLabels(TableLayoutPanel t, int maxCap)
    {
      List<FormLabel> labels = new List<FormLabel>();
      foreach (Control c in t.Controls)
      {
        FormLabel fl = c as FormLabel;
        if (fl != null) labels.Add(fl);
      }
      int colW = FormLabel.CompactWidth(labels, maxCap);
      t.ColumnStyles[0] = new ColumnStyle(SizeType.Absolute, colW);
      for (int i = 0; i < t.RowCount; i++)
      {
        foreach (FormLabel fl in labels)
        {
          if (t.GetRow(fl) != i) continue;
          fl.Layout(colW);
          if (fl.Text.IndexOf('\n') >= 0 && t.RowStyles[i].SizeType == SizeType.Absolute)
          {
            int h = FormLabel.TwoLineHeight(fl.Font);
            if (t.RowStyles[i].Height < h) t.RowStyles[i].Height = h;
          }
        }
      }
    }

    // 预设标签字段行：三列 = 标签 / 输入框 / ↑↓ 行内排序按钮。
    // 行内排序直接改 d.fieldOrderProd / fieldOrderOpen（与菜单「字段顺序...」共用同一配置），
    // 打印引擎按此顺序输出，所见即所得。
    private static TableLayoutPanel OrderTable(int rows)
    {
      TableLayoutPanel t = new TableLayoutPanel();
      t.Dock = DockStyle.Top;
      t.ColumnCount = 3;
      t.RowCount = rows;
      t.AutoSize = true;
      t.AutoSizeMode = AutoSizeMode.GrowAndShrink;
      t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
      t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
      t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 52));
      for (int i = 0; i < rows; i++) t.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
      return t;
    }

    private void OrderRow(TableLayoutPanel t, int idx, string label, Control c, string keys, bool open)
    {
      Row(t, idx, label, c);
      TableLayoutPanel btns = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 3, 0, 3), ColumnCount = 2, RowCount = 1, Tag = keys };
      btns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
      btns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
      btns.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
      Font f = new Font("Microsoft YaHei UI", 8F);
      Button up = new Button { Text = "↑", Dock = DockStyle.Fill, Margin = new Padding(0, 0, 1, 0), Font = f, FlatStyle = FlatStyle.Popup };
      Button down = new Button { Text = "↓", Dock = DockStyle.Fill, Margin = new Padding(1, 0, 0, 0), Font = f, FlatStyle = FlatStyle.Popup };
      up.Click += delegate { MoveOrderRow(t, btns, -1, open); };
      down.Click += delegate { MoveOrderRow(t, btns, 1, open); };
      btns.Controls.Add(up, 0, 0);
      btns.Controls.Add(down, 1, 0);
      t.Controls.Add(btns, 2, idx);
    }

    private void MoveOrderRow(TableLayoutPanel t, Control btnBar, int delta, bool open)
    {
      int i = t.GetRow(btnBar), j = i + delta;
      if (i < 0 || j < 0 || j >= t.RowCount) return;
      // ↓ 方向抖动厉害的两个根因：
      // ① 六次 SetRow 逐列交换，每次都触发一次中间布局/局部重绘，控件在中间位置闪帧（重影）；
      // ② 双行标签（如「到期日期（自动）」）所在行被 CompactFormLabels 增高后「只增不减」，
      //    向下交换把双行需求带进新行、旧行保留多余高度 → 表逐次变高 → content 滚动条反复
      //    出现/消失 → 栏宽反复变化 → 全面板重新换行，连续抖动。向上交换通常落入已增高
      //    的行所以看不出来。修复：挂起整条布局链一次交换，交换后把行高重置回 32px 基准
      //    再跑 CompactFormLabels（高度只取决于双行标签数量，与排列顺序无关，不再累计增高）。
      bool prev = updating; updating = true;
      TableLayoutPanel stack = panelPreset.Parent as TableLayoutPanel;
      Control content = stack == null ? null : stack.Parent;
      Panel scrollHost = content as Panel;
      Point scrollPos = scrollHost != null ? scrollHost.AutoScrollPosition : Point.Empty;
      if (content != null) content.SuspendLayout();
      if (stack != null) stack.SuspendLayout();
      if (t.Parent != null) t.Parent.SuspendLayout();
      t.SuspendLayout();
      try
      {
        // 三列整体互换（标签 + 输入框 + 按钮栏），行的 keys 随按钮栏 Tag 一起交换
        for (int col = 0; col < 3; col++)
        {
          Control a = t.GetControlFromPosition(col, i);
          Control b = t.GetControlFromPosition(col, j);
          if (a != null) t.SetRow(a, j);
          if (b != null) t.SetRow(b, i);
        }
        for (int r = 0; r < t.RowCount; r++) t.RowStyles[r].Height = 32;
        CompactFormLabels(t, 150);
      }
      finally
      {
        t.ResumeLayout(false);
        if (t.Parent != null) t.Parent.ResumeLayout(false);
        if (stack != null) stack.ResumeLayout(false);
        if (content != null) content.ResumeLayout(false);
      }
      // 显式重排 + 重绘：ResumeLayout(false) 不触发布局，确保交换后的行位立即上屏
      t.PerformLayout();
      t.Invalidate(true);
      t.Update();
      if (content != null)
      {
        content.PerformLayout();
        // 焦点随按钮移到可视区外会让 AutoScroll 跳一下：恢复交换前的滚动位置
        if (scrollHost != null && scrollPos.Y != 0)
          scrollHost.AutoScrollPosition = new Point(-scrollPos.X, -scrollPos.Y);
        content.Invalidate(true);
        content.Update();
      }
      string order = RebuildFieldOrder(t, open);
      if (open) { d.fieldOrderOpen = order; LabelBuilder.FieldOrderOpen = order; }
      else { d.fieldOrderProd = order; LabelBuilder.FieldOrderProd = order; }
      updating = prev;
      RefreshPreview(); Save();
      Status("字段顺序已更新");
    }

    private static string RebuildFieldOrder(TableLayoutPanel t, bool open)
    {
      List<string> keys = new List<string>();
      for (int r = 0; r < t.RowCount; r++)
      {
        Control bar = t.GetControlFromPosition(2, r);
        string ks = bar == null ? "" : (bar.Tag as string ?? "");
        foreach (string raw in ks.Split(','))
        {
          string k = raw.Trim();
          if (k.Length > 0 && !keys.Contains(k)) keys.Add(k);
        }
      }
      foreach (string k in LabelBuilder.OrderKeys(open)) if (!keys.Contains(k)) keys.Add(k);
      return string.Join(",", keys.ToArray());
    }

    // 排版设置专用：一行两组“标签 + 控件”，共 4 列，让参数一屏显示更多
    // 标签列 AutoSize（紧贴文字），控件列各占 50%——容器再宽也不会拉开标签与输入框的距离
    private static TableLayoutPanel Table2(int rows)
    {
      TableLayoutPanel t = new TableLayoutPanel();
      t.Dock = DockStyle.Top;
      t.ColumnCount = 4;
      t.RowCount = rows;
      t.AutoSize = true;
      t.AutoSizeMode = AutoSizeMode.GrowAndShrink;
      t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
      t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
      t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
      t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
      for (int i = 0; i < rows; i++) t.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
      return t;
    }

    private static void Row2(TableLayoutPanel t, int idx, string l1, Control c1, string l2, Control c2)
    {
      // Anchor=Left => 水平靠左 + 垂直居中：标签(高15)与勾选框(高24)在 32px 行内不再顶部对齐错位
      t.Controls.Add(new Label { Text = l1, AutoSize = true, TextAlign = ContentAlignment.MiddleLeft, Anchor = AnchorStyles.Left, Margin = new Padding(2, 0, 0, 0) }, 0, idx);
      c1.Margin = new Padding(2);
      if (c1.Dock != DockStyle.Fill) c1.Anchor = AnchorStyles.Left;
      t.Controls.Add(c1, 1, idx);
      if (l2 != null)
        t.Controls.Add(new Label { Text = l2, AutoSize = true, TextAlign = ContentAlignment.MiddleLeft, Anchor = AnchorStyles.Left, Margin = new Padding(6, 0, 0, 0) }, 2, idx);
      if (c2 != null)
      {
        c2.Margin = new Padding(2);
        if (c2.Dock != DockStyle.Fill) c2.Anchor = AnchorStyles.Left;
        t.Controls.Add(c2, 3, idx);
      }
    }

    private static Control Pair(Control a, Control b)
    {
      TableLayoutPanel p = new TableLayoutPanel();
      p.Dock = DockStyle.Fill;
      p.ColumnCount = 2;
      p.RowCount = 1;
      p.Margin = new Padding(0);
      p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
      p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
      a.Dock = DockStyle.Fill; b.Dock = DockStyle.Fill;
      a.Margin = new Padding(2); b.Margin = new Padding(2);
      p.Controls.Add(a, 0, 0);
      p.Controls.Add(b, 1, 0);
      return p;
    }
  }
}
