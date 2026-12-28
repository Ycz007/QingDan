using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Automation;
using Forms = System.Windows.Forms;

public class DeskOptions
{
    public bool Visible = true;
    public bool Pinned;
    public double? X, Y;
}

partial class Main
{
    Button desktopButton, deskPin;
    Forms.ToolStripMenuItem desktopToggle;
    Window desktop;
    DeskOptions deskOptions = new DeskOptions();
    StackPanel deskItems;
    TextBlock deskDate, deskCount;
    string DeskFile { get { return Path.ChangeExtension(file, "desktop.json"); } }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr h, StringBuilder name, int capacity);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint relation);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y,
                                                              int width, int height, uint flags);
    IntPtr lastForeground;
    void StartDesktop()
    {
        try
        {
            if (File.Exists(DeskFile))
                deskOptions = Notebook.Json().Deserialize<DeskOptions>(File.ReadAllText(DeskFile)) ?? new DeskOptions();
        }
        catch { deskOptions = new DeskOptions(); }
        ShowDesktop(deskOptions.Visible);
    }

    void SaveDeskPosition()
    {
        deskOptions.X = desktop.Left;
        deskOptions.Y = desktop.Top;
        try { Notebook.WriteLocal(DeskFile, deskOptions); }
        catch { desktopButton.ToolTip = "未能保存桌面清单设置"; }
    }

    void ApplyDeskPin()
    {
        bool pinned = deskOptions.Pinned;
        desktop.Topmost = pinned;
        var icon = I("pin", pinned ? blue : muted, 17);
        icon.RenderTransformOrigin = new Point(.5, .5);
        icon.RenderTransform = new RotateTransform(pinned ? 0 : 35);
        deskPin.Content = icon;
        deskPin.Background = C(pinned ? "#F4E5D9" : "Transparent");
        string action = pinned ? "取消置顶" : "置顶桌面清单";
        deskPin.ToolTip = action;
        AutomationProperties.SetName(deskPin, action);
    }

    void ToggleDeskPin()
    {
        deskOptions.Pinned = !deskOptions.Pinned;
        ApplyDeskPin();
        SaveDeskPosition();
        lastForeground = IntPtr.Zero;
        if (!deskOptions.Pinned)
            CheckDesktop(true);
    }

    void ToggleDesktop()
    {
        ShowDesktop(desktop == null || !desktop.IsVisible);
        SaveDeskPosition();
    }

    void ShowDesktop(bool visible)
    {
        deskOptions.Visible = visible;
        if (desktopToggle != null) desktopToggle.Checked = visible;
        desktopButton.Content = I("desktop", visible ? blue : ink, 17);
        desktopButton.ToolTip = visible ? "隐藏桌面清单" : "显示桌面清单";
        if (!visible)
        {
            if (desktop != null) desktop.Hide();
            return;
        }
        if (desktop == null)
        {
            BuildDesktop();
            desktop.SizeChanged += delegate { FitDesktop(); };
        }
        var area = SystemParameters.WorkArea;
        desktop.Left = deskOptions.X ?? area.Right - desktop.Width - 24;
        desktop.Top = deskOptions.Y ?? area.Top + 28;
        var source = PresentationSource.FromVisual(this);
        var scale = source == null ? Matrix.Identity : source.CompositionTarget.TransformToDevice;
        var point = scale.Transform(new Point(desktop.Left + 145, desktop.Top + 35));
        if (!Forms.Screen.AllScreens.Any(s => s.WorkingArea.Contains((int)point.X, (int)point.Y)))
        {
            desktop.Left = Math.Max(area.Left, area.Right - desktop.Width - 24);
            desktop.Top = area.Top + 28;
        }
        ApplyDeskPin();
        desktop.Show();
        RefreshDesk(DateTime.Now);
        FitDesktop();
        lastForeground = IntPtr.Zero;
        CheckDesktop();
    }

    static Point InsideWorkArea(Rect bounds, Point anchor, double width, double height)
    {
        return new Point(Math.Max(bounds.Left, Math.Min(anchor.X, bounds.Right - width)),
                         Math.Max(bounds.Top, Math.Min(anchor.Y, bounds.Bottom - height)));
    }
    void FitDesktop()
    {
        if (!desktop.IsVisible || desktop.ActualHeight == 0) return;
        var source = PresentationSource.FromVisual(desktop);
        if (source == null) return;
        var point = desktop.PointToScreen(new Point(145, 35));
        var area = Forms.Screen.FromPoint(new System.Drawing.Point((int)point.X, (int)point.Y)).WorkingArea;
        var transform = source.CompositionTarget.TransformFromDevice;
        var bounds = new Rect(transform.Transform(new Point(area.Left, area.Top)),
                              transform.Transform(new Point(area.Right, area.Bottom)));
        var pos = InsideWorkArea(bounds, new Point(desktop.Left, desktop.Top), desktop.Width, desktop.ActualHeight);
        if (desktop.Left != pos.X) desktop.Left = pos.X;
        if (desktop.Top != pos.Y) desktop.Top = pos.Y;
    }

    // Keep this an independent non-topmost window. When Explorer raises the desktop
    // (Win+D), place the list immediately above that surface without activating it.
    void CheckDesktop(bool unpinning = false)
    {
        if (desktop == null || !desktop.IsVisible || desktop.Topmost || (desktop.IsActive && !unpinning)) return;
        var foreground = GetForegroundWindow();
        if (foreground == IntPtr.Zero || foreground == lastForeground) return;
        lastForeground = foreground;
        var h = new WindowInteropHelper(desktop).Handle;
        var name = new StringBuilder(64);
        GetClassName(foreground, name, name.Capacity);
        bool shell = name.ToString() == "Progman" || name.ToString() == "WorkerW";
        var after = shell ? GetWindow(foreground, 3 /* GW_HWNDPREV */) : new IntPtr(1 /* HWND_BOTTOM */);
        if (after != h) SetWindowPos(h, after, 0, 0, 0, 0, 0x13 /* NOSIZE | NOMOVE | NOACTIVATE */);
    }

    void BuildDesktop()
    {
        desktop = new Window {
            Title = "晴单 · 桌面清单", FontFamily = FontFamily, Language = Language,
            ShowActivated = false, ShowInTaskbar = false, WindowStyle = WindowStyle.None,
            WindowStartupLocation = WindowStartupLocation.Manual, ResizeMode = ResizeMode.NoResize,
            AllowsTransparency = true, Background = Brushes.Transparent, UseLayoutRounding = true,
            Width = 320, SizeToContent = SizeToContent.Height
        };
        desktop.Deactivated += delegate { lastForeground = IntPtr.Zero; };
        desktop.Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!exit && IsLoaded)
            {
                e.Cancel = true;
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (desktop.IsVisible) ToggleDesktop();
                }));
            }
        };
        var panel = Box("#FCFFFCF7", 19);
        panel.BorderBrush = C("#DFFFFFFF");
        panel.BorderThickness = new Thickness(1);
        panel.Margin = new Thickness(11, 9, 11, 14);
        Shadow(panel, 4, 13, .16);
        desktop.Content = panel;
        var content = Stack();
        panel.Child = content;
        var bar = At(content, new Grid { Background = Brushes.Transparent, Height = 62 }, 16, 3, 10);
        var name = At(bar, Stack(true));
        At(name, Txt("今天", 21, ink, true));
        deskDate = At(name, Txt("", 12, muted), 10, 4);
        var controls = At(bar, Stack(true));
        Right(controls);
        deskPin = At(controls, Btn(null, ToggleDeskPin, "Transparent", 29, 29), 0, 0, 2);
        At(controls, Btn(I("open", muted, 16), Restore, "Transparent", 29, 31, "打开晴单"));
        At(controls, Btn(I("close", muted, 16), ToggleDesktop, "Transparent", 29, 31, "隐藏桌面清单"));
        name.Background = Brushes.Transparent;
        name.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2) Restore();
            else if (e.LeftButton == MouseButtonState.Pressed)
            {
                desktop.DragMove();
                FitDesktop();
                SaveDeskPosition();
            }
        };
        At(content, Box("#EDE6DD", 0), 16, 0, 16, 4).Height = 1;
        var feed = At(content, JournalScroll(), 9, 0, 6, 6);
        feed.MaxHeight = Math.Min(480, Math.Max(140, SystemParameters.WorkArea.Height - 180));
        deskItems = Stack();
        feed.Content = deskItems;
        var footer = At(content, new Grid(), 17, 1, 13, 10);
        deskCount = At(footer, Txt("", 12, muted));
        Right(At(footer, Btn(Label("add", "写任务", blue, 13), delegate
        {
            Restore();
            if (modal != null) return;
            OpenSection(0);
            BeginAdd();
        }, "Transparent", 75, 30, "写任务")));
    }

    void DeskRow(string name, string time, bool done, string color, Action toggle)
    {
        var row = At(deskItems, new Grid { Height = 38 }, 0, 0, 5);
        var mark = Box(done ? "#378363" : "#EFEDE7", 7);
        mark.Width = mark.Height = 22;
        mark.Child = I("check", done ? white : "#958F86", 16);
        var check = At(row, Btn(mark, toggle, "Transparent", 34, 33,
                                (done ? "撤销完成 " : "完成 ") + name));
        check.HorizontalAlignment = HorizontalAlignment.Left;
        var title = At(row, Txt(name, 14, done ? "#988F85" : ink), 40, 0, time == "" ? 8 : 57);
        if (done) title.TextDecorations = TextDecorations.Strikethrough;
        title.ToolTip = name;
        Right(At(row, Txt(time, 12, color), 0, 0, 7));
    }

    void RefreshDesk(DateTime now)
    {
        if (desktop == null || !desktop.IsVisible) return;
        deskDate.Text = now.ToString("M月d日  ddd", zh);
        deskItems.Children.Clear();
        var tasks = book.Items.Where(t => t.Today(now)).OrderBy(t => t.Finished(now))
            .ThenBy(t => t.ScheduleTime(now)).ToList();
        int count = tasks.Count(t => !t.Finished(now));
        foreach (var t in tasks)
        {
            DeskRow(t.Title, t.FixedDaily ? "全天" : ClockText(t.Minute), t.Finished(now), muted, () => Toggle(t));
        }
        if (tasks.Count == 0)
            At(deskItems, Txt("今天没有待办", 13, muted), 9, 12, 0, 10);
        if (!LoadPlans())
            At(deskItems, Txt("暂时无法读取手记计划", 13, red), 9, 10);
        else foreach (var p in plans)
        {
            var todo = p.Tasks.Where(t => t.Done == "").ToList();
            if (todo.Count == 0) continue;
            count += todo.Count;
            var group = At(deskItems, new Grid(), 8, 12, 12, 5);
            At(group, I("journal", "#326C57", 16)).HorizontalAlignment = HorizontalAlignment.Left;
            At(group, Txt(p.Title, 13, "#326C57", true), 22, 0, 44).ToolTip = p.Title;
            Right(At(group, Txt(p.CountText(), 12, "#548171")));
            foreach (var t in todo)
                DeskRow(t.Title, "", false, muted, delegate
                {
                    if (!plans.Contains(p) || !p.Tasks.Contains(t) || t.Done != "") return;
                    if (ChangePlans(() => t.Done = Entry.Day(DateTime.Today), () => t.Done = ""))
                        SyncJournal(p);
                });
        }
        deskCount.Text = count == 0 ? "没有未完成的任务" : "还剩 " + count + " 项";
    }
}
