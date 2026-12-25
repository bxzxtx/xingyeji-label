// LicenseForm.cs — 注册/授权弹窗：显示机器码、录入注册码、显示试用/授权状态
// 未授权试用到期后打印被拦截时弹出；也可从「帮助」菜单手动打开
using System;
using System.Drawing;
using System.Windows.Forms;

public class LicenseForm : Form
{
  private License.LicenseState st;
  private DateTime trialFirstRun;
  private TextBox txtMachine, txtCode;
  private Button btnCopy, btnRegister;
  private Label lblState, lblMsg;
  public string ResultCode = "";   // 注册成功后由主窗读取并落盘

  public LicenseForm(License.LicenseState state, DateTime firstRun)
  {
    st = state;
    trialFirstRun = firstRun;
    Text = "授权注册";
    FormBorderStyle = FormBorderStyle.FixedDialog;
    MaximizeBox = false; MinimizeBox = false;
    StartPosition = FormStartPosition.CenterParent;
    ClientSize = new Size(460, 296);
    Font = new Font("Microsoft YaHei UI", 9F);

    lblState = new Label { Left = 16, Top = 12, Width = 430, Height = 40 };
    lblState.Text = StateText();
    Controls.Add(lblState);

    // 申请渠道：到期/试用结束后的免费换发入口（QQ 群 + 官网申请页）
    // 「复制渠道」给会自己加群的人；「打开官网申请页」直接跳浏览器——只给一行文字很多人不会操作，必须可点击引导
    Label lblApply = new Label { Left = 16, Top = 52, Width = 430, Height = 20, ForeColor = Color.Teal, Text = License.ApplyGuide };
    Controls.Add(lblApply);
    Button btnCopyApply = new Button { Left = 16, Top = 76, Width = 90, Height = 26, Text = "复制群号", UseVisualStyleBackColor = true };
    btnCopyApply.Click += delegate
    {
      try { Clipboard.SetText(License.QQGroup); lblMsg.ForeColor = Color.Green; lblMsg.Text = "群号已复制：" + License.QQGroup; } catch { }
    };
    Controls.Add(btnCopyApply);
    Button btnOpenApply = new Button { Left = 116, Top = 76, Width = 150, Height = 26, Text = "打开官网申请页", UseVisualStyleBackColor = true };
    btnOpenApply.Click += delegate
    {
      try { System.Diagnostics.Process.Start(License.ApplyUrl); }
      catch (Exception ex) { lblMsg.ForeColor = Color.Firebrick; lblMsg.Text = "打开浏览器失败：" + ex.Message + "，请手动访问 " + License.ApplyUrl; }
    };
    Controls.Add(btnOpenApply);
    Label lblApplyTip = new Label { Left = 276, Top = 80, Width = 172, Height = 20, ForeColor = Color.DimGray, Text = "官网页有群二维码与分步引导", TextAlign = ContentAlignment.MiddleLeft };
    Controls.Add(lblApplyTip);

    Label l1 = new Label { Left = 16, Top = 104, Width = 430, Height = 18, Text = "本机机器码（发给开发者索要注册码）：", TextAlign = ContentAlignment.MiddleLeft };
    Controls.Add(l1);
    txtMachine = new TextBox { Left = 16, Top = 126, Width = 340, ReadOnly = true, Text = st.machine };
    Controls.Add(txtMachine);
    btnCopy = new Button { Left = 366, Top = 125, Width = 78, Height = 25, Text = "复制", UseVisualStyleBackColor = true };
    btnCopy.Click += delegate
    {
      try { Clipboard.SetText(txtMachine.Text); lblMsg.Text = "机器码已复制到剪贴板。"; } catch { }
    };
    Controls.Add(btnCopy);

    Label l2 = new Label { Left = 16, Top = 158, Width = 430, Height = 18, Text = "注册码（整段粘贴，含末尾签名）：", TextAlign = ContentAlignment.MiddleLeft };
    Controls.Add(l2);
    txtCode = new TextBox { Left = 16, Top = 180, Width = 428, Height = 60, Multiline = true, ScrollBars = ScrollBars.Vertical };
    Controls.Add(txtCode);
    btnRegister = new Button { Left = 16, Top = 248, Width = 96, Height = 28, Text = "注 册", UseVisualStyleBackColor = true };
    btnRegister.Click += delegate { OnRegister(); };
    Controls.Add(btnRegister);
    Button btnCancel = new Button { Left = 124, Top = 248, Width = 80, Height = 28, Text = "关闭", UseVisualStyleBackColor = true, DialogResult = DialogResult.Cancel };
    Controls.Add(btnCancel);

    lblMsg = new Label { Left = 216, Top = 252, Width = 228, Height = 22, ForeColor = Color.Firebrick };
    Controls.Add(lblMsg);

    AcceptButton = btnRegister;
    CancelButton = btnCancel;
  }

  private string StateText()
  {
    if (st.licensed)
      return "已授权：" + (st.name.Length > 0 ? st.name + "，" : "") + (st.expiry.Length == 0 ? "永久有效" : "有效期至 " + FormatYmd(st.expiry));
    if (st.codeExpired)
      return "注册码已过期（有效期一年）。可免费申请换发新码，渠道见下方。";
    if (!st.trialExpired)
      return "试用中，剩余 " + st.trialLeft + " 天（全功能可用）。试用到期后打印功能需注册解锁。";
    return "试用期已结束，打印功能需注册解锁。编辑与预览不受影响。";
  }

  private static string FormatYmd(string ymd)
  {
    if (ymd == null || ymd.Length != 8) return ymd;
    return ymd.Substring(0, 4) + "-" + ymd.Substring(4, 2) + "-" + ymd.Substring(6, 2);
  }

  private void OnRegister()
  {
    string payload, sig;
    if (!License.TryUnpackCode(txtCode.Text, out payload, out sig) || !License.VerifySig(payload, sig))
    {
      lblMsg.ForeColor = Color.Firebrick;
      lblMsg.Text = "注册码无效：请检查是否完整复制。";
      return;
    }
    License.LicenseState ns = License.Evaluate(License.PackCode(payload, sig), trialFirstRun);
    if (!ns.licensed)
    {
      lblMsg.ForeColor = Color.Firebrick;
      lblMsg.Text = ns.codeExpired ? "该注册码已过期，请申请换发新码。" : "注册码与本机不匹配或已过期。";
      return;
    }
    ResultCode = License.PackCode(payload, sig);
    lblMsg.ForeColor = Color.Green;
    MessageBox.Show(this, "注册成功！" + (ns.name.Length > 0 ? "授权给 " + ns.name + "。\n" : "\n") +
      (ns.expiry.Length == 0 ? "永久有效。" : "有效期至 " + FormatYmd(ns.expiry) + "。"), "授权注册",
      MessageBoxButtons.OK, MessageBoxIcon.Information);
    DialogResult = DialogResult.OK;
    Close();
  }
}
