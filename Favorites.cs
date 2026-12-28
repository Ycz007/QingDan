using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Threading;
using System.Collections.Generic;

public class Favorite
{
    public string Name = "", Address = "", Account = "", Password = "";
}

partial class Main
{
    string FavoriteFile { get { return Path.ChangeExtension(file, "favorites.json"); } }
    DataObject copiedPassword;
    DispatcherTimer copyTimer;

    // A saved link can open a web page, never a file or custom URI handler.
    static string WebAddress(string input)
    {
        string value = input.Trim();
        if (value == "") return "";
        if (value.Contains("\\") || value.Any(Char.IsControl)) return null;
        if (!value.Contains("://")) value = "https://" + value;
        Uri uri;
        if (!Uri.TryCreate(value, UriKind.Absolute, out uri) || uri.Host == "" ||
            uri.UserInfo != "" || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return null;
        return uri.AbsoluteUri;
    }

    static DataObject PasswordData(string text)
    {
        var data = new DataObject();
        data.SetText(text);
        data.SetData("CanIncludeInClipboardHistory", new MemoryStream(new byte[4]));
        data.SetData("CanUploadToCloudClipboard", new MemoryStream(new byte[4]));
        return data;
    }

    void ClearCopiedPassword()
    {
        if (copyTimer != null) copyTimer.Stop();
        if (copiedPassword == null) return;
        try
        {
            if (Clipboard.IsCurrent(copiedPassword))
                Clipboard.Clear();
            copiedPassword = null;
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            if (copyTimer != null) copyTimer.Start();
        }
    }

    void CopyFavorite(string value, bool secret, TextBlock feedback)
    {
        try
        {
            if (secret)
            {
                var data = PasswordData(value);
                Clipboard.SetDataObject(data, false);
                copiedPassword = data;
                if (copyTimer == null)
                {
                    copyTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
                    copyTimer.Tick += delegate { ClearCopiedPassword(); };
                }
                copyTimer.Stop();
                copyTimer.Start();
            }
            else Clipboard.SetText(value);
            feedback.Text = secret ? "密码已复制，30 秒后尝试清除" : "已复制";
        }
        catch { feedback.Text = "剪贴板正忙，请重试"; }
    }

    // Never put favorites in the task notebook, backups, journal or notification payloads.
    void SaveFavorites(List<Favorite> entries)
    {
        string dest = FavoriteFile;
        Directory.CreateDirectory(Path.GetDirectoryName(dest));
        string temp = dest + ".tmp";
        try
        {
            File.WriteAllText(temp, Notebook.Json().Serialize(entries));
            if (File.Exists(dest)) File.Replace(temp, dest, null);
            else File.Move(temp, dest);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    void Favorites()
    {
        if (modal != null) return;
        var card = ModalCard(462);
        var box = new Grid();
        card.Child = box;
        box.Margin = new Thickness(23, 17, 23, 20);
        List<Favorite> entries;
        try
        {
            entries = File.Exists(FavoriteFile)
                ? Notebook.Json().Deserialize<List<Favorite>>(File.ReadAllText(FavoriteFile))
                : new List<Favorite>();
            if (entries.Any(f => f.Name == null || f.Address == null || f.Account == null || f.Password == null))
                throw new InvalidDataException();
        }
        catch
        {
            At(box, Txt("收藏文件读取失败，已保留原文件。", 15, red));
            Right(At(box, Btn(I("close", muted, 18), Dismiss, fog, 32, 32, "关闭收藏")));
            return;
        }
        Action<Favorite> edit = null;
        Action list = null;
        Func<string, StackPanel> page = caption =>
        {
            box.Children.Clear();
            var body = At(box, Stack());
            var head = At(body, new Grid { Height = 40 }, 0, 0, 0, 13);
            At(head, Txt(caption, 22, ink, true));
            Right(At(head, Btn(I("close", muted, 18), Dismiss, "Transparent", 30, 32, "关闭收藏")));
            return body;
        };
        string query = "";
        list = delegate
        {
            var panel = page("收藏");
            var head = (Grid)panel.Children[0];
            Right(At(head, Btn(Label("add", "添加", blue, 13), () => edit(null), "#F7EEE6", 74, 31,
                               "添加收藏"), 0, 0, 43));
            var search = At(panel, Box("#F5F4F2", 11));
            search.Height = 39;
            var line = new Grid();
            search.Child = line;
            At(line, I("search", muted, 17), 11).HorizontalAlignment = HorizontalAlignment.Left;
            var slot = At(line, new Grid(), 34, 0, 10);
            var input = At(slot, PlainText(query, 150, 14, "搜索收藏"));
            Hint(slot, input, "搜索名称、网址或账号");
            var view = At(panel, JournalScroll(), 0, 9);
            view.MaxHeight = 289;
            view.MinHeight = 139;
            var rows = Stack();
            view.Content = rows;
            var feedback = At(panel, Txt("仅保存在本机  ·  未加密", 12, muted), 2, 13);
            Action show = delegate
            {
                rows.Children.Clear();
                query = input.Text.Trim();
                foreach (var item in entries.Where(f => new[] { f.Name, f.Address, f.Account }
                             .Any(v => v.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)))
                {
                    var row = At(rows, new Grid { Height = 69, Background = Brushes.Transparent });
                    bool url = item.Address != "";
                    var icon = At(row, Box(url ? "#E7EFFB" : "#F7EDE2", 12), 1);
                    icon.Width = icon.Height = 37;
                    icon.HorizontalAlignment = HorizontalAlignment.Left;
                    icon.Child = I(url ? "link" : "bookmark", url ? "#43649C" : blue, 20);
                    var tools = At(row, Stack(true));
                    Right(tools);
                    int space = 40;
                    if (item.Account != "")
                    {
                        At(tools, Btn(I("copy", muted, 17), () => CopyFavorite(item.Account, false, feedback),
                                      "Transparent", 32, 32, "复制账号"));
                        space += 32;
                    }
                    if (item.Password != "")
                    {
                        At(tools, Btn(I("key", blue, 19), () => CopyFavorite(item.Password, true, feedback),
                                      "#F8EEE8", 32, 32, "复制密码"));
                        space += 32;
                    }
                    if (url)
                    {
                        At(tools, Btn(I("open", "#43649C", 17), delegate
                        {
                            string safe = WebAddress(item.Address);
                            if (String.IsNullOrEmpty(safe)) { feedback.Text = "网址格式不正确"; return; }
                            try { System.Diagnostics.Process.Start(safe); }
                            catch { feedback.Text = "无法打开，请检查默认浏览器"; }
                        }, "Transparent", 32, 32, "打开网址"));
                        space += 32;
                    }
                    At(tools, Btn(I("edit", muted, 16), () => edit(item), "Transparent", 32, 32, "编辑收藏"));
                    var detail = Stack();
                    At(detail, Txt(item.Name, 15, ink, true));
                    string secondary = item.Account != "" ? item.Account : item.Address;
                    if (secondary != "")
                        At(detail, Txt(secondary, 12.5, muted), 0, 4);
                    var label = At(row, Btn(detail, () => edit(item), "Transparent", double.NaN, 54,
                                            item.Address == "" ? item.Name : item.Address), 50, 0, space);
                    label.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                    At(rows, Box("#F0EDEA", 0)).Height = 1;
                }
                if (rows.Children.Count == 0)
                    Center(At(rows, Txt(entries.Count == 0 ? "还没有收藏" : "没有匹配的收藏", 14, muted), 0, 47));
            };
            input.TextChanged += delegate { show(); };
            show();
            input.Focus();
            input.CaretIndex = input.Text.Length;
        };
        edit = old =>
        {
            var item = old ?? new Favorite();
            var panel = page(old == null ? "添加收藏" : "编辑收藏");
            var fields = At(panel, Box("#F8F6F3", 13));
            var lines = Stack();
            fields.Child = lines;
            Func<string, Grid> field = name =>
            {
                var row = At(lines, new Grid { Height = 48 }, 14, 0, 14);
                At(row, Txt(name, 14, muted));
                if (name != "密码") At(lines, Box("#E9E5DF", 0), 14, 0, 14).Height = 1;
                return At(row, new Grid(), 54);
            };
            Func<string, string, string, TextBox> line = (name, value, hint) =>
            {
                var slot = field(name);
                var input = At(slot, PlainText(value, name == "网址" ? 8192 : 256, 14, name));
                Hint(slot, input, hint);
                return input;
            };
            var url = line("网址", item.Address, "example.com");
            var title = line("名称", item.Name, "留空使用网站名");
            var account = line("账号", item.Account, "选填");
            var passSlot = field("密码");
            var password = At(passSlot, new PasswordBox { Password = item.Password, Background = Brushes.Transparent,
                BorderThickness = new Thickness(0), FontSize = 14, VerticalContentAlignment = VerticalAlignment.Center }, 0, 0, 36);
            AutomationProperties.SetName(password, "密码");
            var prompt = At(passSlot, Txt("选填", 14, muted), 6);
            prompt.IsHitTestVisible = false;
            Action update = () => prompt.Visibility = password.Password.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            password.PasswordChanged += delegate { update(); };
            update();
            var readable = At(passSlot, Txt("", 14, ink), 2, 0, 36);
            readable.Visibility = Visibility.Collapsed;
            var eye = At(passSlot, Btn(I("eye", muted, 18), delegate {}, "Transparent", 32, 32, "按住查看密码"));
            Right(eye);
            eye.IsEnabled = password.Password.Length > 0;
            password.PasswordChanged += delegate { eye.IsEnabled = password.Password.Length > 0; };
            Action mask = delegate
            {
                readable.Text = "";
                readable.Visibility = Visibility.Collapsed;
                password.Visibility = Visibility.Visible;
            };
            eye.PreviewMouseLeftButtonDown += delegate
            {
                readable.Text = password.Password;
                readable.Visibility = Visibility.Visible;
                password.Visibility = Visibility.Hidden;
            };
            eye.PreviewMouseLeftButtonUp += delegate { mask(); };
            eye.LostMouseCapture += delegate { mask(); };
            eye.MouseLeave += delegate { mask(); };
            var feedback = Info(panel, "仅保存在本机，账号和密码均为明文。", 13);
            var actions = At(panel, new Grid(), 0, 17);
            Action<Favorite> commit = value =>
            {
                var next = new List<Favorite>(entries);
                if (value == null) next.Remove(old);
                else if (old != null) next[next.IndexOf(old)] = value;
                else next.Insert(0, value);
                try { SaveFavorites(next); }
                catch { feedback.Text = "保存失败，请检查磁盘空间和目录权限。"; return; }
                entries = next;
                query = "";
                list();
            };
            if (old != null)
            {
                var delete = At(actions, new Button { Content = Label("trash", "删除", red, 13),
                    Width = 92, Height = 35, HorizontalAlignment = HorizontalAlignment.Left });
                AutomationProperties.SetName(delete, "删除收藏");
                bool confirm = false;
                delete.Click += delegate
                {
                    if (confirm) { commit(null); return; }
                    confirm = true;
                    delete.Content = Txt("确认删除", 13, white, true);
                    delete.Background = C(red);
                    feedback.Text = "再次点击将永久删除这条收藏。";
                };
            }
            var buttons = At(actions, Stack(true));
            Right(buttons);
            At(buttons, Btn("取消", list, "Transparent", 64, 36));
            Action save = delegate
            {
                string address = WebAddress(url.Text);
                string name = title.Text.Trim();
                if (address == null)
                {
                    feedback.Text = "请填写有效的 HTTP 或 HTTPS 网址。";
                    url.Focus();
                    return;
                }
                if (address == "" && account.Text.Trim() == "" && password.Password.Length == 0)
                {
                    feedback.Text = "请填写网址、账号或密码。";
                    return;
                }
                if (name == "" && address == "")
                {
                    feedback.Text = "没有网址时，请给账号起个名字。";
                    title.Focus();
                    return;
                }
                commit(new Favorite { Name = name == "" ? new Uri(address).Host : name, Address = address,
                                      Account = account.Text.Trim(), Password = password.Password });
            };
            At(buttons, Btn(Txt("保存", 14, white, true), save, blue, 80, 36, "保存收藏"), 6);
            fields.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter) { e.Handled = true; save(); }
            };
            url.Focus();
        };
        if (entries.Count == 0) edit(null);
        else list();
    }
}
