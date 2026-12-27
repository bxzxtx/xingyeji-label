// License.cs — 离线机器码注册 + 试用期授权
// 设计：程序内置 RSA 公钥，只验签不加密；注册码 = Base64(payload) + "." + Base64(RSA-SHA256 签名)
// payload = 机器码(16位hex,可含-) + "|" + 到期日(yyyyMMdd，00000000=永久) + "|" + 用户名
// 私钥在 tools/license_private.xml（务必备份，泄露=授权体系作废）；发码工具 tools/LicenseGen.cs
using System;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

public static class License
{
  // 试用期天数（从首次运行算起，全功能可用）
  public const int TrialDays = 30;

  // 注册码默认有效期：一年（签发侧 LicenseGen sign 不传到期日时按此默认）
  // 到期后免费换发渠道：QQ 群 + 官网申请页（程序内可一键打开）
  public const string QQGroup = "QQ 群 1139124077";
  public const string ApplyUrl = "https://www.xingyeji.com/label#lic";
  public const string ApplyGuide = "免费申请：加 QQ 群 1139124077 发机器码给群主，或点下方按钮打开官网申请页";

  // 签名验签公钥（与 tools/license_private.xml 配对）。私钥泄露=授权体系作废。
  public const string PublicKeyXml =
    "<RSAKeyValue><Modulus>rr0DxROZaIPv2HSnqwXiKLm7AtGMocqUDRYsdLEo5PYOMmr5uzTMOYjqyDFuolvdFwFkR0/W0f/QFPqNBFtsrBJFZ3tVrtazlEYJhJ5j/eCiEBj7OSjlOlZ3sniQsqTG/oQTDRqJpKWXT9FnlsPbnmEZa2oIQjAW05T5vbhkN48RQ/P9ayEYfU+oQS2cOipQnU41947MXMUvTTTaFXc6qmHEzzR26tDKuJ7omTc7qqGTrli1zU8p9L/+IFPP8AIMOBwwElsgvqiJQW2fzvshzfuWwr/NF/l2vv+Fs9ktxIh1QDiKSbUcq5DQh1VVBCYUHihJlZs2ZsfKkqRZFsBGwQ==</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";

  // 注册表位置：数据文件 + 注册表双备份，删任一处都无法重置试用期/授权
  private const string RegKey = @"HKEY_CURRENT_USER\Software\XingYeJiLabel";
  public const string RegFirstRun = "FirstRun";
  public const string RegLicCode = "LicCode";

  // 第三备份：%APPDATA%\XingYeJiLabel\trial-first.txt（用户级，与安装目录/版本无关）。
  // 只有「数据文件（随 exe 目录）+ 注册表」两处时，安全软件拦下注册表写入（RegSet 静默失败）
  // 再换目录/换版本安装，两处全空 → 试用期重新计 30 天（用户实测）。三处取最早者兜底。
  public static string AppDataTrialPath()
  {
    return System.IO.Path.Combine(
      System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XingYeJiLabel"),
      "trial-first.txt");
  }

  public static string FileGet()
  {
    try
    {
      string p = AppDataTrialPath();
      return System.IO.File.Exists(p) ? System.IO.File.ReadAllText(p).Trim() : null;
    }
    catch { return null; }
  }

  public static void FileSet(string val)
  {
    try
    {
      string p = AppDataTrialPath();
      System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(p));
      System.IO.File.WriteAllText(p, val == null ? "" : val);
    }
    catch { }
  }

  // 测试注入钩子（运行时探针用；主程序不赋值）
  public static Func<string> MachineCodeHook = null;
  public static Func<DateTime> TodayHook = null;

  public static DateTime Today()
  {
    return TodayHook != null ? TodayHook() : DateTime.Today;
  }

  public static string RegGet(string name)
  {
    try
    {
      object v = Registry.GetValue(RegKey, name, null);
      return v == null ? null : v.ToString();
    }
    catch { return null; }
  }

  public static void RegSet(string name, string val)
  {
    try { Registry.SetValue(RegKey, name, val == null ? "" : val); } catch { }
  }

  // 机器码：MachineGuid（系统安装级，重装系统才变）+ 计算机名 → SHA256 前 16 位 hex → XXXX-XXXX-XXXX-XXXX
  public static string MachineCode()
  {
    if (MachineCodeHook != null) return MachineCodeHook();
    string raw = "";
    try
    {
      object v = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography", "MachineGuid", null);
      if (v != null) raw += v.ToString();
    }
    catch { }
    try { raw += "|" + Environment.MachineName; } catch { }
    string hex = Sha256Hex(raw).Substring(0, 16).ToUpperInvariant();
    return hex.Substring(0, 4) + "-" + hex.Substring(4, 4) + "-" + hex.Substring(8, 4) + "-" + hex.Substring(12, 4);
  }

  public static string Sha256Hex(string s)
  {
    using (SHA256 sha = SHA256.Create())
    {
      byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(s == null ? "" : s));
      StringBuilder sb = new StringBuilder();
      for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2"));
      return sb.ToString();
    }
  }

  // 机器码比较归一化：去掉所有非十六进制字符并转大写
  public static string NormMachine(string s)
  {
    if (s == null) return "";
    StringBuilder sb = new StringBuilder();
    foreach (char c in s)
      if ((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')) sb.Append(char.ToUpperInvariant(c));
    return sb.ToString();
  }

  // ---- 注册码打包/解包 ----

  public static string BuildPayload(string machineCode, string expiryYmd, string userName)
  {
    return NormMachine(machineCode) + "|" + (expiryYmd == null ? "00000000" : expiryYmd) + "|" + (userName == null ? "" : userName);
  }

  public static string PackCode(string payload, string sigB64)
  {
    return Convert.ToBase64String(Encoding.UTF8.GetBytes(payload)) + "." + sigB64;
  }

  public static bool TryUnpackCode(string code, out string payload, out string sigB64)
  {
    payload = null; sigB64 = null;
    if (code == null) return false;
    string c = code.Trim().Replace("\r", "").Replace("\n", "").Replace(" ", "");
    int dot = c.LastIndexOf('.');
    if (dot <= 0 || dot == c.Length - 1) return false;
    try
    {
      payload = Encoding.UTF8.GetString(Convert.FromBase64String(c.Substring(0, dot)));
      sigB64 = c.Substring(dot + 1);
      return payload.Split('|').Length >= 3;
    }
    catch { return false; }
  }

  public static bool VerifySig(string payload, string sigB64)
  {
    try
    {
      using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider(2048))
      {
        rsa.FromXmlString(PublicKeyXml);
        // .NET 3.5 的 VerifyData(Object halg) 只接受算法名/类型，传哈希实例会抛 ArgumentException（必被 catch 吞成 false）
        return rsa.VerifyData(Encoding.UTF8.GetBytes(payload), "SHA256", Convert.FromBase64String(sigB64));
      }
    }
    catch { return false; }
  }

  // 注册码有效期：0 = 永久；非法日期视为无效注册码
  public static bool TryParseExpiry(string ymd, out DateTime dt)
  {
    dt = DateTime.MinValue;
    if (ymd == null || ymd.Length != 8) return false;
    return DateTime.TryParseExact(ymd, "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out dt);
  }

  // ---- 状态评估 ----

  public class LicenseState
  {
    public bool licensed;
    public bool codeExpired;          // 注册码签名与机器匹配但已过期（一年期到点）——单独标记供 UI 引导续期
    public string name = "";
    public string expiry = "";        // "" = 永久
    public int trialLeft;             // 未授权时剩余试用天数（可为负=已过期）
    public bool trialExpired;
    public string machine = "";
  }

  // storedCode：数据文件/注册表里的注册码；trialFirstRun：试用期起点（yyyy-MM-dd）
  public static LicenseState Evaluate(string storedCode, DateTime trialFirstRun)
  {
    LicenseState s = new LicenseState();
    s.machine = MachineCode();
    string payload, sig;
    if (!string.IsNullOrEmpty(storedCode) && TryUnpackCode(storedCode, out payload, out sig) && VerifySig(payload, sig))
    {
      string[] parts = payload.Split('|');
      if (parts.Length >= 3 && NormMachine(parts[0]) == NormMachine(s.machine))
      {
        bool perm = parts[1] == "00000000";
        DateTime exp;
        if (perm || (TryParseExpiry(parts[1], out exp) && exp >= Today()))
        {
          s.licensed = true;
          s.expiry = perm ? "" : parts[1];
          s.name = parts[2];
        }
        else if (TryParseExpiry(parts[1], out exp))
        {
          s.codeExpired = true;   // 签名与机器都对，只是一年期到点 → 引导续期而非当无效码处理
        }
      }
    }
    if (!s.licensed)
    {
      int used = (int)(Today().Date - trialFirstRun.Date).TotalDays;
      if (used < 0) used = 0;   // 系统时间被拨回时按 0 计
      s.trialLeft = TrialDays - used;
      s.trialExpired = s.trialLeft < 0;
    }
    return s;
  }
}
