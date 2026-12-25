using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Globalization;

public class Entry
{
    public string Title = "", Note = "";
    public bool Daily, Remind = true;
    public int Minute;
    public string Start = "", Last = "";
    public List<string> Done = new List<string>();
    public static string Day(DateTime d)
    {
        return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
    public DateTime Since()
    {
        return DateTime.ParseExact(Start, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
    // Each daily occurrence lasts until the next scheduled start, including after midnight.
    public DateTime Begins(DateTime now)
    {
        if (!Daily || now.Date <= Since())
            return Since().AddMinutes(Minute);
        DateTime start = now.Date.AddMinutes(Minute);
        return start > now ? start.AddDays(-1) : start;
    }
    public string Cycle(DateTime now)
    {
        return Daily ? Day(Begins(now)) : Day(now);
    }
    public bool Finished(DateTime now)
    {
        return Daily ? Done.Contains(Cycle(now)) : Done.Count > 0;
    }
    public bool Today(DateTime now)
    {
        return Since() <= now.Date && (Daily || !Finished(now) || Done.Contains(Day(now)));
    }
    public void Toggle(DateTime now)
    {
        if (Finished(now))
        {
            if (Daily)
                Done.Remove(Cycle(now));
            else
                Done.Clear();
        }
        else
            Done.Add(Cycle(now));
    }
    // Collapse missed intervals to the most recent scheduled hour.
    public DateTime? Due(DateTime now)
    {
        if (!Remind || Finished(now))
            return null;
        DateTime start = Begins(now);
        int n = (int)Math.Floor((now - start).TotalHours);
        if (n < 1)
            return null;
        var t = start.AddHours(n);
        return String.CompareOrdinal(Key(t), Last) > 0 ? t : (DateTime?)null;
    }
    public static string Key(DateTime at)
    {
        return at.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture);
    }
    public DateTime Next(DateTime now)
    {
        var start = Begins(now);
        var result = Due(now) ?? start.AddHours(Math.Max(1, 1 + Math.Floor((now - start).TotalHours)));
        return Daily && result == start.AddDays(1) ? result.AddHours(1) : result;
    }
}
public class Notebook
{
    public List<Entry> Items = new List<Entry>();
    public string ProtectedToken = "";
    public bool PrivateMode;
    public static string Protect(string value)
    {
        return value == "" ? ""
                           : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null,
                                                                          DataProtectionScope.CurrentUser));
    }
    public string ReadToken()
    {
        return ProtectedToken == ""
                   ? ""
                   : Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(ProtectedToken),
                                                                     null, DataProtectionScope.CurrentUser));
    }
    static JavaScriptSerializer Json()
    {
        return new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };
    }
    public static Notebook Load(string file)
    {
        if (!File.Exists(file))
            return new Notebook();
        var data = Json().Deserialize<Notebook>(File.ReadAllText(file));
        foreach (var e in data.Items)
        {
            if (String.IsNullOrWhiteSpace(e.Title) || e.Done == null || e.Minute < 0 || e.Minute >= 1440)
                throw new InvalidDataException();
            e.Since();
        }
        return data;
    }
    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllText(file + ".tmp", Json().Serialize(this), new UTF8Encoding(false));
        if (File.Exists(file))
            File.Replace(file + ".tmp", file, file + ".bak", true);
        else
            File.Move(file + ".tmp", file);
    }
}
static class WeChat
{
    static readonly HttpClient client =
        new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(15) };
    public static string Result(string raw)
    {
        var o = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(raw);
        int code = Convert.ToInt32(o["code"]);
        if (code == 200)
            return "已受理，请在微信确认是否收到。";
        if (code == 905)
            return "请先在 PushPlus 完成实名认证。";
        return "推送失败（" + code + "），请检查令牌和推送额度。";
    }
    public static string Message(List<Entry> tasks, bool hide, DateTime now)
    {
        string s = now.ToString("M月d日 HH:mm") + "，还有 " + tasks.Count + " 项任务未完成。";
        if (!hide)
            s += "\n" + String.Join("\n", tasks.Take(15).Select(t => "· " + t.Title)) +
                 (tasks.Count > 15 ? "\n其余任务请在电脑上查看。" : "");
        return s;
    }
    public static async Task<string> Send(string token, string message, bool test)
    {
        try
        {
            var body = new { token = token, channel = "wechat", template = "txt",
                             title = test ? "晴单 · 测试提醒" : "晴单 · 任务提醒", content = message };
            using (var content = new StringContent(
                       new JavaScriptSerializer().Serialize(body), Encoding.UTF8,
                       "application/json")) using (var r = await client.PostAsync("https://www.pushplus.plus/send",
                                                                                  content))
            {
                r.EnsureSuccessStatusCode();
                return Result(await r.Content.ReadAsStringAsync());
            }
        }
        catch
        {
            return "推送失败，请检查网络和服务状态。";
        }
    }
}
