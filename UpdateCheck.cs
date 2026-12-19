using System;
using System.Net;
using System.Threading;
using System.Windows.Forms;

namespace XingYeJiLabel
{
  // 检查更新：从 R2 版本清单拉取最新版本号，与 exe 内嵌版本比较，
  // 有新版时引导用户到下载地址（浏览器直接下载 zip）。
  internal static class UpdateCheck
  {
    // 版本清单 JSON：{"version":"2026.12.18.0","url":"...zip","notes":"..."}
    // 用官网域名而非随机字符的公共桶域名：后者是杀软「下载器/银狐木马」启发式的高危特征。
    public const string VersionUrl = "https://www.xingyeji.com/label4030-version.json";

    public static string CurrentVersion()
    {
      try { return System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString(); }
      catch { return "0.0.0.0"; }
    }

    public static void Check(Form owner)
    {
      string current = CurrentVersion();
      Status(owner, "正在检查更新（当前版本 " + current + "）...");
      try
      {
        // HTTPS 端点强制 TLS 1.2+；.NET 3.5 默认不含 3072，需显式开启
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
        HttpWebRequest req = (HttpWebRequest)WebRequest.Create(VersionUrl);
        req.Timeout = 12000;
        req.ReadWriteTimeout = 12000;
        req.Proxy = null;
        ThreadPool.QueueUserWorkItem(delegate
        {
          string body = null;
          string err = null;
          try
          {
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (System.IO.Stream s = resp.GetResponseStream())
            using (System.IO.StreamReader r = new System.IO.StreamReader(s, System.Text.Encoding.UTF8))
              body = r.ReadToEnd();
          }
          catch (Exception ex) { err = ex.Message; }
          owner.BeginInvoke((MethodInvoker)delegate
          {
            if (err != null)
            {
              MessageBox.Show(owner, "检查更新失败：网络不可用。\n当前版本 " + current +
                "\n可手动访问下载地址检查：\n" + VersionUrl, "检查更新",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
              return;
            }
            ShowResult(owner, current, body);
          });
        });
      }
      catch (Exception ex)
      {
        MessageBox.Show(owner, "检查更新失败：" + ex.Message, "检查更新",
          MessageBoxButtons.OK, MessageBoxIcon.Warning);
      }
    }

    private static void ShowResult(Form owner, string current, string body)
    {
      string latest = "", url = "", notes = "";
      try
      {
        object o = Json.Parse(body);
        latest = Json.Str(Json.Get(o, "version"));
        url = Json.Str(Json.Get(o, "url"));
        notes = Json.Str(Json.Get(o, "notes"));
      }
      catch { /* 解析失败按最新版未知处理 */ }

      // .NET 3.5 无 Version.TryParse，用 try/catch 解析比较
      bool newer = false;
      try { newer = new Version(latest) > new Version(current); }
      catch { newer = false; }
      if (!newer)
      {
        MessageBox.Show(owner, "当前已是最新版本：" + current + "。", "检查更新",
          MessageBoxButtons.OK, MessageBoxIcon.Information);
        return;
      }
      DialogResult dr = MessageBox.Show(owner,
        "发现新版本！\n\n当前版本：" + current + "\n最新版本：" + latest +
        (notes.Length > 0 ? "\n\n更新说明：" + notes : "") +
        "\n\n是否前往下载？", "检查更新", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
      if (dr == DialogResult.Yes)
      {
        try
        {
          string target = url.Length > 0 ? url : VersionUrl;
          System.Diagnostics.Process.Start(target);
        }
        catch (Exception ex)
        {
          MessageBox.Show(owner, "无法打开浏览器：" + ex.Message +
            "\n请手动访问：\n" + (url.Length > 0 ? url : VersionUrl), "检查更新");
        }
      }
    }

    private static void Status(Form owner, string text)
    {
      try
      {
        string oldTitle = owner.Text;
        owner.Text = text;
        System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = 3000 };
        t.Tick += delegate
        {
          t.Stop();
          t.Dispose();
          try { owner.Text = oldTitle; }
          catch { }
        };
        t.Start();
      }
      catch { }
    }
  }
}
