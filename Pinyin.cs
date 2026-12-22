using System;
using System.Collections.Generic;
using System.Text;

namespace XingYeJiLabel
{
  // 网页版筛选的离线拼音实现：42 个内置预设名用 pinyin-pro 精确映射（全拼+首字母），
  // 自定义名称回退 GB2312 区位首字母；不含大段编码字符串（避免杀软混淆器误报）。
  public static class Pinyin
  {
    private static readonly Dictionary<string, string> FullNames = new Dictionary<string, string>
    {
      { "法棍半成品", "fagunbanchengpin" },
      { "杏仁酱", "xingrenjiang" },
      { "迷你葱花面团", "miniconghuamiantuan" },
      { "核桃马里奥半成品", "hetaomaliaobanchengpin" },
      { "贝果半成品", "beiguobanchengpin" },
      { "日式松松半成品", "rishisongsongbanchengpin" },
      { "蜂蜜坚果派半成品", "fengmijianguopaibanchengpin" },
      { "贝果面团80g", "beiguomiantuan80g" },
      { "贝果面团100g", "beiguomiantuan100g" },
      { "黑金贝果面团", "heijinbeiguomiantuan" },
      { "日式松松面团", "rishisongsongmiantuan" },
      { "菠菜香肠芝士面团", "bocaixiangchangzhishimiantuan" },
      { "枫糖吐司面团", "fengtangtusimiantuan" },
      { "碱水面团120g", "jianshuimiantuan120g" },
      { "羊角面团", "yangjiaomiantuan" },
      { "猪肉脯松松面团", "zhuroupusongsongmiantuan" },
      { "开心果马里奥面团", "kaixinguomaliaomiantuan" },
      { "核桃马里奥面团", "hetaomaliaomiantuan" },
      { "黑金贝果半成品", "heijinbeiguobanchengpin" },
      { "枫糖浆水", "fengtangjiangshui" },
      { "蛋黄液", "danhuangye" },
      { "蛋挞液", "dantaye" },
      { "熟鸡扒", "shujiba" },
      { "蜂蜜水", "fengmishui" },
      { "玉米粒罐头", "yumiliguantou" },
      { "柠檬糖水", "ningmengtangshui" },
      { "三明治可颂半成品", "sanmingzhikesongbanchengpin" },
      { "披萨半成品", "pisabanchengpin" },
      { "不二可丝达馅料", "buerkesidaxianliao" },
      { "蜜汁肉脯", "mizhiroupu" },
      { "甜甜圈", "tiantianquan" },
      { "烤肠", "kaochang" },
      { "芝士片", "zhishipian" },
      { "鸡扒", "jiba" },
      { "披萨酱", "pisajiang" },
      { "蜂蜜芥末酱", "fengmijiemojiang" },
      { "芥末酱", "jiemojiang" },
      { "马苏里拉奶酪", "masulilanailao" },
      { "沙拉酱", "shalajiang" },
      { "瀑布鸡扒半成品", "pubujibabanchengpin" },
      { "芥末奶油馅", "jiemonaiyouxian" },
      { "开心果奶油馅", "kaixinguonaiyouxian" },
    };

    private static readonly Dictionary<string, string> InitialNames = new Dictionary<string, string>
    {
      { "法棍半成品", "fgbcp" },
      { "杏仁酱", "xrj" },
      { "迷你葱花面团", "mnchmt" },
      { "核桃马里奥半成品", "htmlabcp" },
      { "贝果半成品", "bgbcp" },
      { "日式松松半成品", "rsssbcp" },
      { "蜂蜜坚果派半成品", "fmjgpbcp" },
      { "贝果面团80g", "bgmt80g" },
      { "贝果面团100g", "bgmt100g" },
      { "黑金贝果面团", "hjbgmt" },
      { "日式松松面团", "rsssmt" },
      { "菠菜香肠芝士面团", "bcxczsmt" },
      { "枫糖吐司面团", "fttsmt" },
      { "碱水面团120g", "jsmt120g" },
      { "羊角面团", "yjmt" },
      { "猪肉脯松松面团", "zrpssmt" },
      { "开心果马里奥面团", "kxgmlamt" },
      { "核桃马里奥面团", "htmlamt" },
      { "黑金贝果半成品", "hjbgbcp" },
      { "枫糖浆水", "ftjs" },
      { "蛋黄液", "dhy" },
      { "蛋挞液", "dty" },
      { "熟鸡扒", "sjb" },
      { "蜂蜜水", "fms" },
      { "玉米粒罐头", "ymlgt" },
      { "柠檬糖水", "nmts" },
      { "三明治可颂半成品", "smzksbcp" },
      { "披萨半成品", "psbcp" },
      { "不二可丝达馅料", "beksdxl" },
      { "蜜汁肉脯", "mzrp" },
      { "甜甜圈", "ttq" },
      { "烤肠", "kc" },
      { "芝士片", "zsp" },
      { "鸡扒", "jb" },
      { "披萨酱", "psj" },
      { "蜂蜜芥末酱", "fmjmj" },
      { "芥末酱", "jmj" },
      { "马苏里拉奶酪", "msllnl" },
      { "沙拉酱", "slj" },
      { "瀑布鸡扒半成品", "pbjbbcp" },
      { "芥末奶油馅", "jmnyx" },
      { "开心果奶油馅", "kxgnyx" },
    };

    // GB2312 一级字库（3755 常用字，按拼音排序）首字母段边界，经 pinyin-pro 全量校准：
    // 旧表 N~Z 段整体漂移（「土」→X、「制」→Y），自定义名称首字母搜索大量错位；
    // 新表对 3755 字准确率 99.2%，剩余 30 字均为多音字按 GB2312 排序音的固有差异。
    private static readonly int[] PyCode = { 45217, 45253, 45761, 46318, 46826, 47010, 47297, 47614,
      48119, 49063, 49324, 49896, 50371, 50614, 50618, 50906, 51387, 51446, 52218, 52698, 52980, 53689, 54481 };
    private const string PyLetters = "ABCDEFGHJKLMNOPQRSTWXYZ";

    // 内置预设：直接取 pinyin-pro 精确首字母；自定义名称：GB2312 区位近似
    public static string Initials(string name)
    {
      string hit;
      if (name != null && InitialNames.TryGetValue(name, out hit)) return hit;
      StringBuilder sb = new StringBuilder();
      if (string.IsNullOrEmpty(name)) return "";
      foreach (char c in name)
      {
        if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')) { sb.Append(char.ToLowerInvariant(c)); continue; }
        try
        {
          byte[] b = Encoding.GetEncoding("gb2312").GetBytes(c.ToString());
          if (b.Length != 2) continue;
          int code = b[0] * 256 + b[1];
          if (code < PyCode[0]) continue;
          for (int i = PyCode.Length - 1; i >= 0; i--)
            if (code >= PyCode[i]) { sb.Append(char.ToLowerInvariant(PyLetters[i])); break; }
        }
        catch { }
      }
      return sb.ToString();
    }

    // 全拼：内置预设走精确表；自定义名称留空（仍可用中文/首字母搜索）
    public static string Full(string name)
    {
      string hit;
      return name != null && FullNames.TryGetValue(name, out hit) ? hit : "";
    }

    // 子序列匹配：rf 命中 xrf（照搬网页版 isSubSeq）
    public static bool IsSubSeq(string needle, string hay)
    {
      if (string.IsNullOrEmpty(needle)) return true;
      int i = 0;
      foreach (char ch in hay) { if (i < needle.Length && ch == needle[i]) i++; }
      return i == needle.Length;
    }

    public static bool IsLowerAscii(string s)
    {
      if (string.IsNullOrEmpty(s)) return false;
      foreach (char c in s) if (c < 'a' || c > 'z') return false;
      return true;
    }
  }
}
