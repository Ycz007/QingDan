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
[assembly:System.Reflection.AssemblyVersion("1.5.1.0")]
[assembly:System.Reflection.AssemblyFileVersion("1.5.1.0")]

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
    Grid body, titles, editorHost = new Grid(), journalHost = new Grid();
    Forms.NotifyIcon tray;
    bool exit;
    string status = "";
    DateTime lastTick;
    const int JournalPage = 4;
    static readonly string[] names = { "清单", "每日", "日历", "完成", "手记" };
    static readonly int[] navigation = { 0, 1, 2, JournalPage, 3 };
    static readonly string[] icons = { "list", "repeat", "calendar", "done", "journal" };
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
                win.StartDesktop();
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
        journalTimer.Tick += delegate { SaveNote(false); };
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
            if (page == JournalPage && !SaveNote(true))
            {
                e.Cancel = true;
                return;
            }
            if (!exit && tray != null)
            {
                e.Cancel = true;
                if (KeepDraft())
                    Hide();
            }
        };
        PreviewKeyDown += delegate(object s, KeyEventArgs e)
        {
            if (page == JournalPage && modal == null && Keyboard.Modifiers == ModifierKeys.Control &&
                (e.Key == Key.S || e.Key == Key.N))
            {
                if (e.Key == Key.S)
                    SaveNote(true);
                else
                    StartPlan();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                if (clockPopup != null && clockPopup.IsOpen)
                    clockPopup.IsOpen = false;
                else if (draftDay != null && draftDay.IsDropDownOpen)
                    draftDay.IsDropDownOpen = false;
                else if (modal != null)
                    Dismiss();
                else if (page == JournalPage)
                    CloseJournalTool();
                else
                    FoldEditor();
                e.Handled = true;
            }
            else if (e.Key == Key.N && Keyboard.Modifiers == ModifierKeys.Control && modal == null)
            {
                BeginAdd();
                e.Handled = true;
            }
        };
        root.PreviewMouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
        {
            if (e.GetPosition(root).Y >= 34 && HandleBlank(e.OriginalSource as DependencyObject))
                e.Handled = true;
        };
        At(root, layout);
        layout.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(37, GridUnitType.Star), MaxWidth = 455 });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(63, GridUnitType.Star) });
        var bg = Fade("#694637", "#C38A6C");
        bg.GradientStops.Insert(1, new GradientStop(C("#915C45").Color, .52));
        homeRail = At(layout, new Grid { Background = bg });
        MakePaper(homeRail);
        pageRail = At(layout, new Grid { ClipToBounds = true });
        sheet = At(layout, new Grid { Background = Fade("#F7EEE8", "#F2F3F9") });
        Grid.SetColumn(sheet, 1);
        body = At(sheet, new Grid { MaxWidth = 940 });
        body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(100) });
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        body.RowDefinitions.Add(new RowDefinition());
        body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(84) });
        titles = At(body, new Grid(), 30, 31, 32, 0);
        At(titles, heading);
        Right(At(titles, progress, 0, 7));
        input = At(body, Box("#FCFFFFFF", 17), 29, 0, 29, 13);
        Grid.SetRow(input, 1);
        Shadow(input, 3, 13, .05);
        input.Child = editorHost;
        editorHost.Margin = new Thickness(10, 3, 10, 3);
        ResetEditor();
        scroll.Content = rows;
        At(body, scroll, 20, 0, 10, 0);
        Grid.SetRow(scroll, 2);
        At(body, journalHost);
        Grid.SetRowSpan(journalHost, 3);
        var dock = At(body, Box("#F5FFFFFF", 32), 0, 3, 0, 20);
        Grid.SetRow(dock, 3);
        dock.Padding = new Thickness(6);
        Center(dock);
        dock.Child = menu;
        Shadow(dock, 5, 19, .09);
        var drag = At(root, new Border { Background = Brushes.Transparent, Height = 29 }, 4, 4, 201);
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
        At(buttons, Btn(I("bookmark", ink, 17), Favorites, "Transparent", 36, 29, "收藏"));
        desktopButton = At(buttons, Btn(I("desktop", ink, 17), ToggleDesktop, "Transparent", 36, 29, "桌面清单"));
        At(buttons, Box("#25000000", 0), 4, 7, 4, 7).Width = 1;
        At(buttons,
           Btn(I("min", ink, 17), () => WindowState = WindowState.Minimized, "Transparent", 38, 29, "最小化"));
        At(buttons, Btn(I("max", ink, 16), Maximize, "Transparent", 38, 29, "最大化 / 还原"));
        At(buttons, Btn(I("close", ink, 18), Close, "Transparent", 38, 29, "收起到托盘"));
        Closed += delegate
        {
            if (desktop != null)
                desktop.Close();
            ClearCopiedPassword();
        };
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
        desktopToggle = new Forms.ToolStripMenuItem("桌面清单", null, delegate { ToggleDesktop(); });
        m.Items.Add(desktopToggle);
        m.Items.Add("收藏", null, delegate { Restore(); Favorites(); });
        m.Items.Add("新建任务", null, delegate {
            Restore();
            Dismiss();
            BeginAdd();
        });
        m.Items.Add("退出晴单并停止提醒", null, delegate {
            if (!KeepDraft())
                return;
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
        if (!KeepDraft())
            return;
        Dismiss();
        if (p == JournalPage && page != JournalPage)
        {
            journalDay = DateTime.Today;
            taskMode = false;
        }
        page = p;
        scroll.ScrollToTop();
        if (page == JournalPage)
        {
            readBuffer = null;
            expandedEditor = null;
            editing = null;
        }
        else
        {
            journalHost.Children.Clear();
            refreshJournalDate = null;
            notePicker = null;
            cancelTool = null;
            journalTool = null;
            ResetEditor();
        }
        Draw(DateTime.Now);
    }
    bool ForDate(Entry t, DateTime now)
    {
        return OnDate(t, selected, now);
    }
    static bool OnDate(Entry t, DateTime day, DateTime now)
    {
        if (day == now.Date)
            return t.Today(now);
        if (t.Daily)
            return t.Since() <= day;
        return t.Since() == day || t.Done.Contains(Entry.Day(day));
    }
    bool IsDone(Entry t, DateTime now)
    {
        if (selected == now.Date)
            return t.Finished(now);
        return t.Done.Contains(Entry.Day(selected));
    }
    void Draw(DateTime now)
    {
        RefreshDesk(now);
        var today = book.Items.Where(t => ForDate(t, now)).ToList();
        var daily = book.Items.Where(t => t.Daily).ToList();
        var future = book.Items.Where(t => t.Since() > now.Date).ToList();
        int finished = today.Count(t => IsDone(t, now));
        ApplyTheme();
        if (page == 0)
            PaintPaper(now);
        menu.Children.Clear();
        foreach (int i in navigation)
        {
            var col = page == i ? Accent : ink;
            var tab = Box(page == i ? ActiveFill : "Transparent", 25);
            tab.Child = Label(icons[i], names[i], col, 14);
            Center((FrameworkElement)tab.Child);
            tab.Width = 88;
            tab.Height = 45;
            var b = At(menu, Btn(tab, () => OpenSection(i), "Transparent", tab.Width, 45));
            AutomationProperties.SetName(b, names[i]);
        }
        if (page == JournalPage)
        {
            DrawJournal();
            return;
        }
        heading.Text = new[] { selected == now.Date ? "今日清单" : selected.ToString("M月d日") + "清单",
                               "每日任务", "日历", "已完成" }[page];
        phoneStatus.Text = book.ProtectedToken == ""                      ? "未设置"
                           : status != "" && !status.StartsWith("已受理") ? "推送异常"
                                                                          : "已开启";
        rows.Children.Clear();
        progress.Text =
            new[] { "已完成  " + finished + " / " + today.Count, "每天重复   ·   " + daily.Count + " 项",
                    "尚未开始   ·   " + future.Count + " 项", "" }[page];
        if (page == 3)
            History(now);
        else if (page == 2)
            Planner(now);
        else if (page == 1)
            Routines(now, daily);
        else
        {
            bool sep = false;
            foreach (var e in today.OrderBy(t => IsDone(t, now))
                         .ThenBy(t => t.ScheduleTime(selected != now.Date ? selected : now)))
            {
                if (!sep && IsDone(e, now))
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
                          "还没有任务", "还没有每日任务", "这天还没有安排", "这段时间还没有完成记录"
                      }[page], 17, ink, true)));
            Center(At(empty, Txt(new[] {
                          "在上面写下第一件事，按回车保存。", "在这里新增的任务会每天重复。",
                              "在上方输入任务，就能加到这一天。", "勾选完成的任务会保存在这里。"
                      }[page], 14, muted), 0, 9));
        }
    }
    Grid TicketRow(string tint, bool done, Action toggle, bool enabled, out Border stub)
    {
        var g = At(rows, new Grid { Height = 74 }, 9, 2, 19, 9);
        var bg = At(g, Box(white, 15));
        Shadow(bg, 3, 11, .038);
        stub = At(g, Box(tint));
        Right(stub);
        stub.CornerRadius = new CornerRadius(0, 15, 15, 0);
        stub.Height = 74;
        stub.Width = 112;
        var seam = At(g,
                      new System.Windows.Shapes.Line { X1 = 0, X2 = 0, Y1 = 0, Y2 = 52, Stroke = C("#27000000"),
                                                       StrokeDashArray = new DoubleCollection { 3, 4 },
                                                       StrokeThickness = 1 },
                      0, 0, 111, 0);
        Right(seam);
        seam.IsHitTestVisible = false;
        // Pending tasks have a quiet checkmark. Only a completed one gets a filled green stamp.
        var mark = Box(done ? "#378363" : "#F4F3F1", 9);
        mark.Width = mark.Height = 29;
        mark.Child = I("check", done ? white : "#918D88", 20);
        var check = At(g, Btn(mark, toggle, "Transparent", 44, 44, done ? "撤销完成" : "标为完成"), 8);
        check.HorizontalAlignment = HorizontalAlignment.Left;
        check.IsEnabled = enabled;
        if (!done)
        {
            check.MouseEnter += delegate
            {
                mark.Background = C("#E2F3E9");
                mark.Child = I("check", "#24744F", 21);
            };
            check.MouseLeave += delegate
            {
                mark.Background = C("#F4F3F1");
                mark.Child = I("check", "#918D88", 20);
            };
        }
        return g;
    }
    void Row(Entry t, DateTime now, string history)
    {
        bool past = (page == 0 || page == 2) && selected != now.Date;
        var refTime = past ? selected.AddMinutes(t.DisplayMinute()) : now;
        bool done = history != null || (past ? IsDone(t, now) : t.Finished(now));
        string tint = done ? "#F0F7F2" : t.Daily ? "#FCF1EA" : "#EFF4FD";
        if (!done && page == 1)
            tint = SlotTints[Slot(t)];
        if (!done && page == 2)
            tint = t.Daily ? "#E9F1FC" : "#FCF2EA";
        if (page == 3)
            tint = "#F1EFFF";
        bool pending = t.Remind && !done && !(past && selected < now.Date);
        Border stub;
        bool enabled = !past && t.Since() <= now.Date && (history == null || !t.Daily || history == t.Cycle(now));
        var g = TicketRow(tint, done, () => Toggle(t), enabled, out stub);
        g.ContextMenu = TaskMenu(t);
        var p = At(g, Stack(), 58, 0, 124, 0);
        p.VerticalAlignment = VerticalAlignment.Center;
        var title = Txt(t.Title, 16, done ? muted : ink, true);
        title.ToolTip = String.IsNullOrWhiteSpace(t.Note) ? t.Title : t.Title + "\n" + t.Note;
        if (done)
            title.TextDecorations = TextDecorations.Strikethrough;
        var line = At(p, new DockPanel { LastChildFill = true });
        if (t.Pending != null)
        {
            var badge = At(
                line, Btn(Txt("草稿", 11.5, Accent, true), () => Edit(t), ActiveFill, 44, 21, "继续编辑草稿"), 7);
            DockPanel.SetDock(badge, Dock.Right);
        }
        var nameButton = At(line, Btn(title, () => Edit(t), "Transparent", double.NaN, double.NaN, "编辑任务"));
        nameButton.HorizontalAlignment = HorizontalAlignment.Left;
        nameButton.HorizontalContentAlignment = HorizontalAlignment.Left;
        var detail = At(p, new DockPanel { LastChildFill = true }, 0, 6);
        var when = (t.Since() > now.Date || !t.Daily && t.Since() < now.Date ? t.Since().ToString("M/d ") : "") +
                   (t.FixedDaily ? "全天" : (t.Daily ? "每天 " : "") + t.Begins(refTime).ToString("HH:mm"));
        At(detail, Label(t.Daily ? "repeat" : "clock", when, muted, 12.5));
        if (pending)
            At(detail, Txt("·   " + (t.FixedDaily ? ClockText(t.DisplayMinute()) + " 提醒" : t.Frequency()), 12.5, muted), 9);
        At(detail, Txt(t.Note == "" ? "" : "·   " + t.Note.Replace("\n", " ").Replace("\r", ""), 12.5, muted), 9);
        var tail = Stack();
        if (done)
            Center(At(tail, Txt("已完成", 14, page == 3 ? Accent : "#37775C", true)));
        else if (pending)
        {
            var due = t.Next(refTime);
            var desc = due.Date > refTime.Date ? due.ToString("M/d") + " 提醒" : "下次提醒";
            Center(At(tail, Txt(desc, 11.5, "#646677")));
            Center(At(tail, Number(due.ToString("HH:mm"), 20, t.Daily ? "#643F35" : "#344D7C"), 0, 1));
        }
        else
            Center(At(tail, Txt(past && selected < now.Date ? "未完成" : "不提醒", 14, muted)));
        if (pending)
        {
            // Shade the whole stub, but keep blank space outside the edit button.
            var shade = new Border { CornerRadius = stub.CornerRadius };
            stub.Child = shade;
            var adjust = Btn(tail, () => Edit(t), "Transparent", double.NaN, double.NaN,
                             t.FixedDaily ? "修改提醒时间" : "修改提醒间隔");
            adjust.Style = (Style)FindResource("ReminderTime");
            Center(adjust);
            shade.Child = adjust;
            stub.MouseEnter += delegate { shade.Background = C("#17042E74"); };
            stub.MouseLeave += delegate { shade.Background = null; };
        }
        else
        {
            Center(tail);
            stub.Child = tail;
        }
    }
    void Toggle(Entry e)
    {
        var old = new List<string>(e.Done);
        e.Toggle(DateTime.Now);
        if (!Save())
            e.Done = old;
        if (page == JournalPage)
            RefreshDesk(DateTime.Now);
        else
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
        CheckDesktop();
        if (page == JournalPage && refreshJournalDate != null && lastTick.Date != now.Date)
            refreshJournalDate(now.Date);
        if (lastTick != default(DateTime) && selected == lastTick.Date && now.Date != lastTick.Date)
        {
            selected = now.Date;
            if (page != JournalPage && editing == null && draft.Text.Length == 0)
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
            if (page != JournalPage)
                Draw(now);
            else
                RefreshDesk(now);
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
                if (page != JournalPage)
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
