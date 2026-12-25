// LicenseGen.cs — 注册码签发工具（开发者自用，不随程序分发）
//
// 双击直接运行 = 交互模式：按提示粘贴机器码 → 选到期 → 输用户名 → 出注册码，可连续发码。
//
// 编译（.NET Framework 自带编译器，在 winforms-app 目录执行）：
//   powershell -File tools\build_licgen.ps1
//
// 命令行用法（在 tools 目录，需 license_private.xml）：
//   LicenseGen sign <机器码> [到期 yyyy-MM-dd | 0=永久] [用户名]
//     到期省略时默认 = 发码日起 1 年（一年期授权）
//     例：LicenseGen sign A1B2-C3D4-E5F6-0708 老客户            （默认一年）
//     例：LicenseGen sign A1B2-C3D4-E5F6-0708 2027-12-31 张三   （指定到期）
//     例：LicenseGen sign A1B2-C3D4-E5F6-0708 0                 （永久）
//   LicenseGen keygen            重新生成密钥对（谨慎：旧注册码全部作废）
//
// 私钥 license_private.xml = 授权体系根，务必备份到安全位置、绝不外传。
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

static class LicenseGen
{
  static int Main(string[] args)
  {
    if (args.Length >= 1 && args[0] == "keygen") return DoKeygen();
    if (args.Length >= 2 && args[0] == "sign")
    {
      // sign <机器码> [到期|0] [用户名]：到期省略 = 发码日起 1 年
      string expiry = args.Length >= 3 ? args[2] : "";
      string name = args.Length >= 4 ? args[3] : (args.Length == 3 && args[2] != "0" && args[2].IndexOf('-') < 0 ? "" : "");
      // 边界：`sign 机器码 用户名`（3 参数但第 2 个不是日期/0）→ 用户名误放到 expiry 位
      DateTime probe;
      bool looksDate = expiry == "0" || expiry == "perm" || expiry == "永久" ||
        DateTime.TryParseExact(expiry, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out probe);
      if (!looksDate) { name = expiry; expiry = ""; }
      return DoSign(args[1], expiry, name);
    }
    return Interactive();
  }

  // 双击（无参数）= 交互模式：循环发码，不闪退
  static int Interactive()
  {
    Console.WriteLine("==============================================");
    Console.WriteLine("  星野集标签打印 · 注册码签发工具（交互模式）");
    Console.WriteLine("==============================================");
    Console.WriteLine("命令行用法：LicenseGen sign <机器码> [到期|0] [用户名]");
    int n = 0;
    while (true)
    {
      Console.WriteLine();
      Console.Write("机器码（粘贴 XXXX-XXXX-XXXX-XXXX，直接回车 = 退出）：");
      string machine = Console.ReadLine();
      if (string.IsNullOrEmpty(machine)) break;
      Console.Write("到期（直接回车 = 一年；0 = 永久；或 yyyy-MM-dd）：");
      string expiry = Console.ReadLine();
      if (expiry == null) expiry = "";
      expiry = expiry.Trim();
      Console.Write("用户名/备注（可空，直接回车跳过）：");
      string name = Console.ReadLine();
      if (name == null) name = "";
      Console.WriteLine();
      // 日期/永久单独先校验，不合格不进 DoSign（错误信息更直接）
      if (!(expiry == "" || expiry == "0" || expiry == "perm" || expiry == "永久"))
      {
        DateTime dt;
        if (!DateTime.TryParseExact(expiry, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out dt))
        {
          Console.WriteLine("✗ 到期日格式应为 yyyy-MM-dd 或 0（永久）或直接回车（一年），请重试");
          continue;
        }
      }
      int rc = DoSign(machine, expiry, name.Trim());
      if (rc == 0) n++;
    }
    Console.WriteLine();
    Console.WriteLine("本次共签发 " + n + " 个注册码。按回车关闭窗口…");
    Console.ReadLine();
    return 0;
  }

  static int DoKeygen()
  {
    using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider(2048))
    {
      File.WriteAllText("license_private.xml", rsa.ToXmlString(true));
      File.WriteAllText("license_public.txt", rsa.ToXmlString(false));
    }
    Console.WriteLine("已生成 license_private.xml（保密！）与 license_public.txt");
    Console.WriteLine("注意：更换密钥后需同步更新 License.cs 的 PublicKeyXml 并重编程序，旧注册码全部作废。");
    return 0;
  }

  static int DoSign(string machine, string expiry, string userName)
  {
    if (!File.Exists("license_private.xml"))
    {
      Console.WriteLine("错误：当前目录找不到 license_private.xml");
      return 1;
    }
    // 机器码归一化：只留 16 进制字符，转大写
    StringBuilder mb = new StringBuilder();
    foreach (char c in machine)
      if ((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')) mb.Append(char.ToUpperInvariant(c));
    string m = mb.ToString();
    if (m.Length != 16)
    {
      Console.WriteLine("错误：机器码应为 16 位十六进制（形如 XXXX-XXXX-XXXX-XXXX），当前归一化后 " + m.Length + " 位");
      return 1;
    }
    string ymd;
    if (expiry == "0" || expiry == "perm" || expiry == "永久") ymd = "00000000";
    else if (string.IsNullOrEmpty(expiry))
    {
      // 默认：发码日起 1 年
      ymd = DateTime.Today.AddYears(1).ToString("yyyyMMdd");
      Console.WriteLine("（未指定到期日，按发码日起 1 年 = " + ymd.Substring(0, 4) + "-" + ymd.Substring(4, 2) + "-" + ymd.Substring(6, 2) + "）");
    }
    else
    {
      DateTime dt;
      if (!DateTime.TryParseExact(expiry, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out dt))
      {
        Console.WriteLine("错误：到期日格式应为 yyyy-MM-dd 或 0（永久），省略则默认一年");
        return 1;
      }
      ymd = dt.ToString("yyyyMMdd");
    }
    string payload = m + "|" + ymd + "|" + userName;
    string sig;
    using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider(2048))
    {
      rsa.FromXmlString(File.ReadAllText("license_private.xml"));
      // .NET 3.5 的 SignData(Object halg) 只接受算法名/类型，传实例会抛 ArgumentException
      sig = Convert.ToBase64String(rsa.SignData(Encoding.UTF8.GetBytes(payload), "SHA256"));
    }
    string code = Convert.ToBase64String(Encoding.UTF8.GetBytes(payload)) + "." + sig;
    Console.WriteLine(payload);
    Console.WriteLine("---- 注册码（整段复制发给用户）----");
    Console.WriteLine(code);
    return 0;
  }
}
