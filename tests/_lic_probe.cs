// _lic_probe.cs — 授权模块运行时探针：机器码/验签/试用期/过期续期引导全链
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

static class LicProbe
{
  static int pass = 0, fail = 0;

  static void Check(bool ok, string name, string info)
  {
    if (ok) { pass++; Console.WriteLine("PASS " + name); }
    else { fail++; Console.WriteLine("FAIL " + name + " :: " + info); }
  }

  static void Main()
  {
    // 确定性钩子：机器码与"今天"均可注入
    License.MachineCodeHook = delegate { return "A1B2-C3D4-E5F6-0708"; };
    DateTime fakeToday = new DateTime(2026, 12, 25);
    // 一年期码由 LicenseGen 以「签发当日真实日期」+1 年为到期日，探针断言必须按真实日期
    // 推算（曾写死 20271225，两天后运行即误报 FAIL——环境事实遮住代码分支）
    DateTime realToday = DateTime.Today;
    License.TodayHook = delegate { return fakeToday; };

    Check(License.MachineCode().Length == 19 && License.NormMachine(License.MachineCode()) == "A1B2C3D4E5F60708",
      "机器码钩子与归一化", License.MachineCode());

    // 读 LicenseGen 真实签发的注册码（默认一年 / 指定到期 / 永久 / 已过期 / 换机器）
    string codesPath = Path.GetFullPath("codes.txt");
    if (!File.Exists(codesPath) && File.Exists(@"..\tools\codes.txt")) codesPath = Path.GetFullPath(@"..\tools\codes.txt");
    string[] codes = File.Exists(codesPath) ? File.ReadAllLines(codesPath) : new string[0];
    Check(codes.Length >= 3, "LicenseGen 注册码文件已生成", "count=" + codes.Length);

    // codes 约定：0=默认一年(测试用户) 1=2027-06-30 2=0永久 3=过期 4=换机器
    if (codes.Length >= 3)
    {
      string code1y = codes[0], codeExp = codes[1], codePerm = codes[2];

      License.LicenseState s1 = License.Evaluate(code1y, fakeToday.AddDays(-3));
      Check(s1.licensed && s1.expiry == realToday.AddYears(1).ToString("yyyyMMdd") && s1.name == "测试用户",
        "默认一年期注册码有效", "licensed=" + s1.licensed + " expiry=" + s1.expiry + " name=" + s1.name);

      License.LicenseState s2 = License.Evaluate(codeExp, fakeToday);
      Check(s2.licensed && s2.expiry == "20270630",
        "指定到期注册码有效", "licensed=" + s2.licensed + " expiry=" + s2.expiry);

      License.LicenseState s3 = License.Evaluate(codePerm, fakeToday);
      Check(s3.licensed && s3.expiry == "" && s3.name == "永久用户",
        "永久注册码有效", "licensed=" + s3.licensed + " expiry=" + s3.expiry + " name=" + s3.name);

      // 一年期到点（真实签发日 +1 年的次日）→ 失效 + codeExpired 引导续期
      License.TodayHook = delegate { return realToday.AddYears(1).AddDays(1); };
      License.LicenseState s4 = License.Evaluate(code1y, fakeToday);
      License.TodayHook = delegate { return fakeToday; };
      Check(!s4.licensed && s4.codeExpired,
        "一年到期后失效并标记 codeExpired", "licensed=" + s4.licensed + " codeExpired=" + s4.codeExpired);

      // 篡改签名 → 拒绝
      string tampered = code1y.Substring(0, code1y.Length - 4) + (code1y.EndsWith("AAAA") ? "BBBB" : "AAAA");
      License.LicenseState s5 = License.Evaluate(tampered, fakeToday);
      Check(!s5.licensed && !s5.codeExpired, "篡改注册码被拒绝", "licensed=" + s5.licensed + " codeExpired=" + s5.codeExpired);
    }
    if (codes.Length >= 5)
    {
      License.LicenseState s6 = License.Evaluate(codes[4], fakeToday);
      Check(!s6.licensed && !s6.codeExpired, "他机注册码被拒绝", "licensed=" + s6.licensed + " codeExpired=" + s6.codeExpired);
    }

    // 试用期：起点今天 → 剩 30 天；用满 31 天 → 过期
    License.LicenseState t1 = License.Evaluate("", fakeToday);
    Check(!t1.licensed && t1.trialLeft == 30 && !t1.trialExpired, "试用第 1 天剩 30 天", "trialLeft=" + t1.trialLeft);
    License.LicenseState t2 = License.Evaluate("", fakeToday.AddDays(-30));
    Check(!t2.licensed && !t2.trialExpired && t2.trialLeft == 0, "试用第 31 天剩 0 天仍可用", "trialLeft=" + t2.trialLeft);
    License.LicenseState t3 = License.Evaluate("", fakeToday.AddDays(-31));
    Check(!t3.licensed && t3.trialExpired && t3.trialLeft == -1, "试用 32 天起过期", "trialExpired=" + t3.trialExpired);

    // TryUnpackCode 边界：空串/无签名段
    string p2, s2b;
    Check(!License.TryUnpackCode("", out p2, out s2b) && !License.TryUnpackCode("AAAA", out p2, out s2b),
      "空串/残码解包拒绝", "");

    Console.WriteLine("LICPROBE DONE pass=" + pass + " fail=" + fail);
    Environment.Exit(fail == 0 ? 0 : 1);
  }
}
