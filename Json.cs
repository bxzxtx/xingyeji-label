using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace XingYeJiLabel
{
  // 标记不需要写入数据文件的字段
  [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
  public sealed class JsonIgnore : Attribute { }

  // 轻量 JSON 读写：不依赖 System.Web / DataContract，
  // .NET Framework 3.5 + Win7 SP1 直接可用。
  public static class Json
  {
    public static object Parse(string text)
    {
      if (text == null) return null;
      Parser p = new Parser(text);
      object v = p.ReadValue();
      p.SkipSpace();
      if (p.Pos < text.Length)
        throw new Exception("JSON 尾部有多余内容（位置 " + p.Pos + "）");
      return v;
    }

    public static string Stringify(object value)
    {
      StringBuilder sb = new StringBuilder(4096);
      Write(value, sb);
      return sb.ToString();
    }

    public static object Get(object obj, string key)
    {
      IDictionary d = obj as IDictionary;
      if (d == null) return null;
      if (!d.Contains(key)) return null;
      return d[key];
    }

    public static System.Collections.IList AsList(object v) { return v as System.Collections.IList; }

    public static string Str(object v)
    {
      return v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture);
    }

    public static double Num(object v, double def)
    {
      if (v == null) return def;
      double d;
      if (double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture),
        NumberStyles.Any, CultureInfo.InvariantCulture, out d)) return d;
      return def;
    }

    public static int Int(object v, int def)
    {
      return (int)Num(v, def);
    }

    public static bool Bool(object v, bool def)
    {
      if (v == null) return def;
      if (v is bool) return (bool)v;
      string s = Str(v).Trim().ToLowerInvariant();
      if (s == "true" || s == "1" || s == "yes") return true;
      if (s == "false" || s == "0" || s == "no") return false;
      return def;
    }

    private static void Write(object v, StringBuilder sb)
    {
      if (v == null) { sb.Append("null"); return; }
      if (v is string) { WriteString((string)v, sb); return; }
      if (v is bool) { sb.Append((bool)v ? "true" : "false"); return; }
      if (v is char) { WriteString(((char)v).ToString(), sb); return; }
      if (v is byte || v is sbyte || v is short || v is ushort ||
          v is int || v is uint || v is long || v is ulong || v is float || v is double || v is decimal)
      {
        sb.Append(Convert.ToString(v, CultureInfo.InvariantCulture));
        return;
      }
      if (v is IDictionary)
      {
        sb.Append('{');
        bool first = true;
        foreach (DictionaryEntry e in (IDictionary)v)
        {
          if (!first) sb.Append(',');
          first = false;
          WriteString(Convert.ToString(e.Key, CultureInfo.InvariantCulture), sb);
          sb.Append(':');
          Write(e.Value, sb);
        }
        sb.Append('}');
        return;
      }
      if (v is IEnumerable)
      {
        sb.Append('[');
        bool first = true;
        foreach (object item in (IEnumerable)v)
        {
          if (!first) sb.Append(',');
          first = false;
          Write(item, sb);
        }
        sb.Append(']');
        return;
      }

      Type t = v.GetType();
      if (t.IsEnum) { WriteString(v.ToString(), sb); return; }

      sb.Append('{');
      bool firstField = true;
      FieldInfo[] fields = t.GetFields(BindingFlags.Public | BindingFlags.Instance);
      Array.Sort(fields, delegate(FieldInfo a, FieldInfo b) { return string.CompareOrdinal(a.Name, b.Name); });
      foreach (FieldInfo f in fields)
      {
        if (f.IsDefined(typeof(JsonIgnore), false)) continue;
        if (!firstField) sb.Append(',');
        firstField = false;
        WriteString(f.Name, sb);
        sb.Append(':');
        Write(f.GetValue(v), sb);
      }
      PropertyInfo[] props = t.GetProperties(BindingFlags.Public | BindingFlags.Instance);
      Array.Sort(props, delegate(PropertyInfo a, PropertyInfo b) { return string.CompareOrdinal(a.Name, b.Name); });
      foreach (PropertyInfo pr in props)
      {
        if (pr.IsDefined(typeof(JsonIgnore), false)) continue;
        if (!pr.CanRead) continue;
        if (pr.GetIndexParameters().Length > 0) continue;
        if (!firstField) sb.Append(',');
        firstField = false;
        WriteString(pr.Name, sb);
        sb.Append(':');
        Write(pr.GetValue(v, null), sb);
      }
      sb.Append('}');
    }

    private static void WriteString(string s, StringBuilder sb)
    {
      if (s == null) { sb.Append("null"); return; }
      sb.Append('"');
      for (int i = 0; i < s.Length; i++)
      {
        char c = s[i];
        switch (c)
        {
          case '"': sb.Append("\\\""); break;
          case '\\': sb.Append("\\\\"); break;
          case '\b': sb.Append("\\b"); break;
          case '\f': sb.Append("\\f"); break;
          case '\n': sb.Append("\\n"); break;
          case '\r': sb.Append("\\r"); break;
          case '\t': sb.Append("\\t"); break;
          default:
            if (c < 0x20) sb.Append("\\u" + ((int)c).ToString("x4", CultureInfo.InvariantCulture));
            else sb.Append(c);
            break;
        }
      }
      sb.Append('"');
    }

    private sealed class Parser
    {
      private readonly string s;
      public int Pos { get { return pos; } }
      private int pos;

      public Parser(string text) { s = text; pos = 0; }

      public void SkipSpace()
      {
        while (pos < s.Length && char.IsWhiteSpace(s[pos])) pos++;
      }

      private char Peek()
      {
        SkipSpace();
        return pos < s.Length ? s[pos] : '\0';
      }

      public object ReadValue()
      {
        char c = Peek();
        if (pos >= s.Length) throw new Exception("JSON 意外结束");
        if (c == '{') return ReadObject();
        if (c == '[') return ReadArray();
        if (c == '"') return ReadString();
        if (c == 't') { Expect("true"); return true; }
        if (c == 'f') { Expect("false"); return false; }
        if (c == 'n') { Expect("null"); return null; }
        return ReadNumber();
      }

      private void Expect(string word)
      {
        if (pos + word.Length > s.Length || s.Substring(pos, word.Length) != word)
          throw new Exception("JSON 格式错误（位置 " + pos + "）");
        pos += word.Length;
      }

      private object ReadObject()
      {
        pos++; // {
        Dictionary<string, object> d = new Dictionary<string, object>();
        while (true)
        {
          char c = Peek();
          if (c == '}') { pos++; break; }
          if (c == ',') { pos++; continue; }
          if (c != '"') throw new Exception("JSON 对象键格式错误（位置 " + pos + "）");
          string key = ReadString();
          if (Peek() != ':') throw new Exception("JSON 对象缺少 :（位置 " + pos + "）");
          pos++;
          d[key] = ReadValue();
        }
        return d;
      }

      private object ReadArray()
      {
        pos++; // [
        List<object> a = new List<object>();
        while (true)
        {
          char c = Peek();
          if (c == ']') { pos++; break; }
          if (c == ',') { pos++; continue; }
          a.Add(ReadValue());
        }
        return a;
      }

      private string ReadString()
      {
        pos++; // "
        StringBuilder sb = new StringBuilder();
        while (pos < s.Length)
        {
          char c = s[pos++];
          if (c == '"') return sb.ToString();
          if (c == '\\')
          {
            if (pos >= s.Length) break;
            char e = s[pos++];
            switch (e)
            {
              case '"': sb.Append('"'); break;
              case '\\': sb.Append('\\'); break;
              case '/': sb.Append('/'); break;
              case 'b': sb.Append('\b'); break;
              case 'f': sb.Append('\f'); break;
              case 'n': sb.Append('\n'); break;
              case 'r': sb.Append('\r'); break;
              case 't': sb.Append('\t'); break;
              case 'u':
                if (pos + 4 <= s.Length)
                {
                  string hex = s.Substring(pos, 4);
                  int code;
                  if (int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                  { sb.Append((char)code); pos += 4; }
                }
                break;
              default: sb.Append(e); break;
            }
          }
          else sb.Append(c);
        }
        throw new Exception("JSON 字符串未闭合");
      }

      private object ReadNumber()
      {
        int start = pos;
        while (pos < s.Length)
        {
          char c = s[pos];
          if ((c >= '0' && c <= '9') || c == '-' || c == '+' || c == '.' || c == 'e' || c == 'E') pos++;
          else break;
        }
        if (start == pos) throw new Exception("JSON 数字格式错误（位置 " + pos + "）");
        string num = s.Substring(start, pos - start);
        double d;
        if (double.TryParse(num, NumberStyles.Any, CultureInfo.InvariantCulture, out d)) return d;
        throw new Exception("JSON 数字无法解析：" + num);
      }
    }
  }
}
