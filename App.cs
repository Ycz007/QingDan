using System;
using System.Linq;
using System.Windows.Automation;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Shell;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using Forms = System.Windows.Forms;

[assembly:System.Reflection.AssemblyTitle("晴单")]
[assembly:System.Reflection.AssemblyProduct("QingDan")]
[assembly:System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly:System.Reflection.AssemblyFileVersion("1.0.0.0")]

partial class Main : Window
{
    Notebook book;
    readonly string file;
    int page;
    Grid root = new Grid(), layout = new Grid();
    StackPanel menu = Stack(true), rows = Stack();
    ScrollViewer scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                                             HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    TextBlock heading = Txt("", 28, ink, true), progress = Txt("", 14, muted), phoneStatus = Txt("", 12, white);
    Grid modal;
    Grid body, editorHost = new Grid();
    Forms.NotifyIcon tray;
    bool exit;
    string status = "";
    DateTime lastTick;
    static readonly string[] names = { "清单", "每日", "计划", "完成" };
    static readonly string[] icons = { "list", "repeat", "calendar", "done" };
    static readonly CultureInfo zh = CultureInfo.GetCultureInfo("zh-CN");
    static EventWaitHandle signal;
    [STAThread]
    public static void MainEntry()
    {
        bool created;
        using (var single = new Mutex(true, @"Local\QingDanDesktop_v1", out created))
        {
            signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\QingDanShow_v1");
            if (!created)
            {
                signal.Set();
                return;
            }
            System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12;
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            Styles();
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                       "QingDan", "tasks.json");
            Notebook data;
            try
            {
                data = Notebook.Load(path);
            }
            catch
            {
                MessageBox.Show("无法读取清单，已保留原文件。请检查文件权限或从 tasks.json.bak 恢复。\n" + path,
                                "晴单");
                return;
            }
            var win = new Main(data, path);
            win.InitTray();
            var clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            clock.Tick += delegate
            {
                if (signal.WaitOne(0))
                    win.Restore();
                win.Tick(DateTime.Now);
            };
            win.Loaded += delegate
            {
                clock.Start();
                win.Tick(DateTime.Now);
            };
            app.SessionEnding += delegate
            {
                win.exit = true;
            };
            app.Exit += delegate
            {
                win.tray.Dispose();
            };
            app.Run(win);
        }
    }
    public Main(Notebook data, string path)
    {
        book = data;
        file = path;
        Title = "晴单";
        Icon = Logo();
        FontFamily = new FontFamily("Microsoft YaHei UI, Microsoft YaHei, Segoe UI");
        FontSize = 14;
        Language = System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN");
        Width = Math.Min(960, SystemParameters.WorkArea.Width);
        Height = Math.Min(704, SystemParameters.WorkArea.Height);
        MinWidth = 800;
        MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowStyle = WindowStyle.None;
        WindowChrome.SetWindowChrome(
            this, new WindowChrome { CaptionHeight = 0, CornerRadius = new CornerRadius(0),
                                     ResizeBorderThickness = new Thickness(5),
                                     GlassFrameThickness = new Thickness(0), UseAeroCaptionButtons = false });
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);
        Background = C(white);
        root.Background = C(white);
        Content = root;
        StateChanged += delegate
        {
            root.Margin = new Thickness(WindowState == WindowState.Maximized ? 7 : 0);
        };
        Closing += delegate(object s, System.ComponentModel.CancelEventArgs e)
        {
            if (!exit && tray != null)
            {
                e.Cancel = true;
                Hide();
            }
        };
        PreviewKeyDown += delegate(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                if (modal != null)
                    Dismiss();
                else
                    ResetEditor();
                e.Handled = true;
            }
            else if (e.Key == Key.N && Keyboard.Modifiers == ModifierKeys.Control && modal == null)
            {
                BeginAdd();
                e.Handled = true;
            }
        };
        At(root, layout);
        layout.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(37, GridUnitType.Star), MaxWidth = 455 });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(63, GridUnitType.Star) });
        var bg = Fade("#694637", "#C38A6C");
        bg.GradientStops.Insert(1, new GradientStop(C("#915C45").Color, .52));
        var rail = At(layout, new Grid { Background = bg });
        MakePaper(rail);
        var sheet = At(layout, new Grid { Background = Fade("#F7EEE8", "#F2F3F9") });
        Grid.SetColumn(sheet, 1);
        body = At(sheet, new Grid { MaxWidth = 940 });
        body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(100) });
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        body.RowDefinitions.Add(new RowDefinition());
        body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(84) });
        var titles = At(body, new Grid(), 30, 31, 32, 0);
        At(titles, heading);
        Right(At(titles, progress, 0, 7));
        var input = At(body, Box("#FCFFFFFF", 17), 29, 0, 29, 13);
        Grid.SetRow(input, 1);
        Shadow(input, 3, 13, .05);
        input.Child = editorHost;
        editorHost.Margin = new Thickness(10, 3, 10, 3);
        ResetEditor();
        scroll.Content = rows;
        At(body, scroll, 20, 0, 10, 0);
        Grid.SetRow(scroll, 2);
        var dock = At(body, Box("#F5FFFFFF", 32), 0, 3, 0, 20);
        Grid.SetRow(dock, 3);
        dock.Padding = new Thickness(6);
        Center(dock);
        dock.Child = menu;
        Shadow(dock, 5, 19, .09);
        var drag = At(root, new Border { Background = Brushes.Transparent, Height = 29 }, 4, 4, 124);
        drag.VerticalAlignment = VerticalAlignment.Top;
        drag.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
                Maximize();
            else if (e.LeftButton == MouseButtonState.Pressed)
                DragMove();
        };
        var buttons = At(root, Stack(true), 0, 5, 6);
        buttons.HorizontalAlignment = HorizontalAlignment.Right;
        buttons.VerticalAlignment = VerticalAlignment.Top;
        At(buttons,
           Btn(I("min", ink, 17), () => WindowState = WindowState.Minimized, "Transparent", 38, 29, "最小化"));
        At(buttons, Btn(I("max", ink, 16), Maximize, "Transparent", 38, 29, "最大化 / 还原"));
        At(buttons, Btn(I("close", ink, 18), Close, "Transparent", 38, 29, "收起到托盘"));
        Draw(DateTime.Now);
    }
    void Maximize()
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }
    void Restore()
    {
        Show();
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        Activate();
    }
    void InitTray()
    {
        tray = new Forms.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(
                                          Forms.Application.ExecutablePath),
                                      Text = "晴单 · 双击打开", Visible = true };
        var m = new Forms.ContextMenuStrip();
        m.Items.Add("打开晴单", null, delegate { Restore(); });
        m.Items.Add("新建任务", null, delegate {
            Restore();
            Dismiss();
            BeginAdd();
        });
        m.Items.Add("退出晴单并停止提醒", null, delegate {
            exit = true;
            Close();
        });
        tray.ContextMenuStrip = m;
        tray.DoubleClick += delegate
        {
            Restore();
        };
        tray.BalloonTipClicked += delegate
        {
            Restore();
            Flip(0);
        };
    }
    void Go(int p)
    {
        Dismiss();
        page = p;
        scroll.ScrollToTop();
        ResetEditor();
        Draw(DateTime.Now);
    }
    bool ForDate(Entry t, DateTime now)
    {
        if (selected == now.Date)
            return t.Today(now);
        if (t.Daily)
            return t.Since() <= selected;
        return t.Since() == selected || t.Done.Contains(Entry.Day(selected));
    }
    bool IsDone(Entry t, DateTime now)
    {
        if (selected == now.Date)
            return t.Finished(now);
        return t.Done.Contains(Entry.Day(selected));
    }
    void Draw(DateTime now)
    {
        var today = book.Items.Where(t => ForDate(t, now)).ToList();
        var daily = book.Items.Where(t => t.Daily).ToList();
        var future = book.Items.Where(t => t.Since() > now.Date).ToList();
        int completed = book.Items.Sum(t => t.Done.Count);
        int finished = today.Count(t => IsDone(t, now));
        PaintPaper(now);
        menu.Children.Clear();
        for (int i = 0; i < names.Length; i++)
        {
            int n = i;
            var col = page == i ? blue : ink;
            var tab = Box(page == i ? "#F4E8DF" : "Transparent", 25);
            tab.Child = Label(icons[i], names[i], col, 14);
            Center((FrameworkElement)tab.Child);
            tab.Width = 96;
            tab.Height = 45;
            var b = At(menu, Btn(tab,
                                 () =>
                                 {
                                     if (n == 0)
                                         selected = DateTime.Today;
                                     Go(n);
                                 },
                                 "Transparent", 96, 45));
            AutomationProperties.SetName(b, names[i]);
        }
        heading.Text = new[] { selected == now.Date ? "今日清单" : selected.ToString("M月d日") + "清单",
                               "每日任务", "计划中", "已完成" }[page];
        phoneStatus.Text = book.ProtectedToken == ""                      ? "未设置"
                           : status != "" && !status.StartsWith("已受理") ? "推送异常"
                                                                          : "已开启";
        rows.Children.Clear();
        progress.Text =
            new[] { "已完成  " + finished + " / " + today.Count, "每天重复   ·   " + daily.Count + " 项",
                    "尚未开始   ·   " + future.Count + " 项", "完成记录   ·   " + completed + " 条" }[page];
        if (page == 3)
        {
            string last = "";
            foreach (var x in book.Items.SelectMany(t => t.Done.Select(d => new { Task = t, Day = d }))
                         .OrderByDescending(x => x.Day))
            {
                if (last != x.Day)
                {
                    last = x.Day;
                    At(rows, Txt(last == Entry.Day(now) ? "今天" : last, 13, muted, true), 11, 10, 0, 8);
                }
                Row(x.Task, now, x.Day);
            }
        }
        else
        {
            var list = page == 0 ? today : page == 1 ? daily : future;
            bool sep = false;
            foreach (var e in list.OrderBy(t => page == 0 ? IsDone(t, now) : t.Finished(now))
                         .ThenBy(t => t.Begins(page == 0 && selected != now.Date ? selected : now)))
            {
                if (page == 0 && !sep && IsDone(e, now))
                {
                    sep = true;
                    At(rows, Txt("已完成   " + finished, 14, muted, true), 12, 11, 0, 10);
                }
                Row(e, now, null);
            }
        }
        if (rows.Children.Count == 0)
        {
            var empty = At(rows, Stack(), 0, 64, 10, 0);
            Center(empty);
            Center(At(empty, Txt(new[] {
                          "还没有任务", "还没有每日任务", "还没有未来的安排", "还没有完成记录"
                      }[page], 17, ink, true)));
            Center(At(empty, Txt(new[] {
                          "在上面写下第一件事，按回车保存。", "在这里新增的任务会每天重复。",
                              "点击日历图标，选择开始日期。", "勾选完成的任务会保存在这里。"
                      }[page], 14, muted), 0, 9));
        }
    }
    void Row(Entry t, DateTime now, string history)
    {
        bool past = page == 0 && selected != now.Date;
        var refTime = past ? selected.AddMinutes(t.Minute) : now;
        bool done = history != null || (past ? IsDone(t, now) : t.Finished(now));
        var g = At(rows, new Grid { Height = 76 }, 9, 2, 19, 10);
        var bg = At(g, Box(white, 18));
        Shadow(bg, 4, 11, .045);
        string tint = done ? "#E7F1E9" : t.Daily ? "#FCEAE0" : "#E8EEFA";
        var stub = At(g, Box(tint));
        Right(stub);
        stub.CornerRadius = new CornerRadius(0, 18, 18, 0);
        stub.Height = 76;
        stub.Width = 110;
        var seam = At(g, new Canvas { Width = 8, Height = 76 }, 0, 0, 106);
        Right(seam);
        for (int j = 0; j < 10; j++)
        {
            var tooth = At(seam, Box(white, 0));
            tooth.Width = tooth.Height = 5.4;
            tooth.RenderTransform = new RotateTransform(45, 2.7, 2.7);
            Canvas.SetTop(tooth, .95 + 7.6 * j);
            Canvas.SetLeft(tooth, 1.3);
        }
        var circle = Box(done ? "#568968" : white, 12);
        circle.Width = circle.Height = 23;
        if (done)
            circle.Child = I("check", white, 16);
        else
        {
            circle.BorderBrush = C("#BFB9B4");
            circle.BorderThickness = new Thickness(1.65);
        }
        var check = At(g, Btn(circle, () => Toggle(t), "Transparent", 48, 48, done ? "撤销完成" : "标为完成"), 6);
        check.HorizontalAlignment = HorizontalAlignment.Left;
        check.IsEnabled =
            !past && t.Since() <= now.Date && (history == null || !t.Daily || history == t.Cycle(now));
        var p = Stack();
        var title = At(p, Txt(t.Title, 16, done ? muted : ink, true));
        title.ToolTip = t.Title;
        if (done)
            title.TextDecorations = TextDecorations.Strikethrough;
        var detail = At(p, new Grid(), 0, 6);
        var when = (t.Since() > now.Date || !t.Daily && t.Since() < now.Date ? t.Since().ToString("M/d ") : "") +
                   (t.Daily ? "每天 " : "") + t.Begins(refTime).ToString("HH:mm");
        var detailLabel = Label(t.Daily ? "repeat" : "clock", when, muted, 13);
        At(detail, detailLabel);
        if (t.Note != "")
            At(detail, Txt("·   " + t.Note.Replace("\n", " ").Replace("\r", ""), 13, muted),
               when.Length > 9 ? 139
               : t.Daily       ? 104
                               : 73);
        var edit = At(g, Btn(p, () => Edit(t), "Transparent", double.NaN, 65, "编辑任务"), 57, 0, 120, 0);
        edit.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        var tail = Stack();
        if (done)
            Center(At(tail, Txt("已完成", 14, "#437357", true)));
        else if (t.Remind && !(past && selected < now.Date))
        {
            var due = t.Next(refTime);
            Center(At(tail, Number(due.ToString("HH:mm"), 21)));
            Center(
                At(tail, Txt(due.Date > refTime.Date ? due.ToString("M/d") + " 提醒" : "提醒", 12, muted), 0, 1));
        }
        else
            Center(At(tail, Txt(past && selected < now.Date ? "未完成" : "不提醒", 14, muted)));
        var adjust = At(g, Btn(tail, () => Edit(t), "Transparent", 105, 70, "修改提醒时间"));
        Right(adjust);
    }
    void Toggle(Entry e)
    {
        var old = new List<string>(e.Done);
        e.Toggle(DateTime.Now);
        if (!Save())
            e.Done = old;
        Draw(DateTime.Now);
    }
    bool Save()
    {
        try
        {
            book.Save(file);
            return true;
        }
        catch
        {
            MessageBox.Show("无法保存更改，请检查磁盘空间或目录权限。\n" + file, "晴单");
            return false;
        }
    }
    async void Tick(DateTime now)
    {
        if (lastTick != default(DateTime) && selected == lastTick.Date && now.Date != lastTick.Date)
        {
            selected = now.Date;
            if (editing == null && draft.Text.Length == 0)
                ResetEditor();
        }
        var due = book.Items.Where(t => t.Due(now).HasValue).ToList();
        if (due.Count > 0)
        {
            foreach (var t in due)
                t.Last = Entry.Key(t.Due(now).Value);
            Save();
            if (tray != null)
                tray.ShowBalloonTip(
                    15000, "晴单 · 还有 " + due.Count + " 项待完成",
                    String.Join("\n", due.Take(3).Select(t => t.Title.Substring(0, Math.Min(45, t.Title.Length)))),
                    Forms.ToolTipIcon.Info);
        }
        if (lastTick.Date != now.Date || lastTick.Hour != now.Hour || lastTick.Minute != now.Minute ||
            due.Count > 0)
        {
            lastTick = now;
            Draw(now);
        }
        if (due.Count > 0 && book.ProtectedToken != "")
        {
            var key = book.ProtectedToken;
            string result;
            try
            {
                result = await WeChat.Send(book.ReadToken(), WeChat.Message(due, book.PrivateMode, now), false);
            }
            catch
            {
                result = "令牌不可用，请重新绑定。";
            }
            if (book.ProtectedToken == key)
            {
                status = result;
                Draw(DateTime.Now);
            }
        }
    }
}
class Program
{
    [STAThread]
    public static void Main()
    {
        global::Main.MainEntry();
    }
}
